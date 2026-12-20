using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Generic.System
{
    /// <summary>
    /// Singleton system that initializes all <see cref="BaseSystemBehaviour"/> instances in priority
    /// order using a single serialized worker coroutine and real-time per-system timeouts.
    /// </summary>
    public class LoadingSystem : SystemBehaviour<LoadingSystem>
    {
        [Header("Loading Settings")]
        [Tooltip("Values less than or equal to 0 disable the timeout.")]
        [SerializeField] private float perObjectTimeoutSeconds = 10f;

        private readonly List<BaseSystemBehaviour> _pending = new();

        private bool _started;
        private bool _workerRunning;

        // Initial loading events (for the main loading screen).
        /// <summary>Raised with normalized initial loading progress in the <c>[0, 1]</c> range.</summary>
        public event Action<float> OnProgressChanged;

        /// <summary>Raised when the initial loading status label changes.</summary>
        public event Action<string> OnStatusChanged;

        /// <summary>Raised once the initial system batch finishes initializing.</summary>
        public event Action OnLoadingComplete;

        // Late loading events (for systems registered after initial load).
        /// <summary>Raised when a post-initial batch of late-registered systems begins initializing.</summary>
        public event Action OnLateLoadingStarted;

        /// <summary>Raised when all pending late-loading batches finish.</summary>
        public event Action OnLateLoadingComplete;

        /// <summary>Gets the latest normalized initial loading progress.</summary>
        public float CurrentProgress { get; private set; }

        /// <summary>Gets the latest initial loading status message.</summary>
        public string CurrentStatus { get; private set; }

        /// <summary>Gets whether the initial system batch has completed.</summary>
        public bool IsLoadingComplete { get; private set; }

        /// <summary>Gets whether a late-loading batch is currently active.</summary>
        public bool IsLateLoading { get; private set; }

        /// <summary>Gets whether the worker is running or systems are waiting to be initialized.</summary>
        public bool IsBusy => _workerRunning || _pending.Count > 0;

        /// <inheritdoc/>
        public override void OnAwake()
        {
            State = SystemState.Ready; // LoadingSystem does not initialize itself.
        }

        private void Start()
        {
            BeginLoading();
        }

        /// <inheritdoc/>
        public override void OnSystemDestroy()
        {
            SystemRegistry.Registered -= HandleRegistered;
            SystemRegistry.Unregistered -= HandleUnregistered;
        }

        /// <summary>
        /// Yields until initial loading completes and no systems remain in the queue.
        /// </summary>
        public IEnumerator WaitUntilIdle()
        {
            while (!IsLoadingComplete || IsBusy)
                yield return null;
        }

        #region Registration

        private void HandleRegistered(BaseSystemBehaviour system)
        {
            if (system == null || ReferenceEquals(system, this))
                return;

            if (system.State != SystemState.Created || _pending.Contains(system))
                return;

            _pending.Add(system);

            // Trigger a late-loading batch immediately for systems arriving after initial load.
            if (_started && IsLoadingComplete)
                EnsureWorker();
        }

        private void HandleUnregistered(BaseSystemBehaviour system)
        {
            _pending.Remove(system);
        }

        #endregion

        #region Worker

        private void EnsureWorker()
        {
            if (_workerRunning)
                return;

            _workerRunning = true;
            StartCoroutine(Worker());
        }

        private IEnumerator Worker()
        {
            bool lateStarted = false;

            while (!IsLoadingComplete || _pending.Count > 0)
            {
                bool isInitial = !IsLoadingComplete;

                if (!isInitial && !lateStarted)
                {
                    lateStarted = true;
                    IsLateLoading = true;
                    OnLateLoadingStarted?.Invoke();
                }

                var batch = TakePending();

                yield return InitializeBatch(batch, isInitial);

                if (isInitial)
                {
                    IsLoadingComplete = true;
                    SetProgress(1f);
                    SetStatus("Ready!");
                    OnLoadingComplete?.Invoke();
                }

                // Yield one frame so newly registered systems can join the next batch.
                yield return null;
            }

            _workerRunning = false;

            if (lateStarted)
            {
                IsLateLoading = false;
                OnLateLoadingComplete?.Invoke();
            }
        }

        private List<BaseSystemBehaviour> TakePending()
        {
            // OrderBy is stable here: registration order is preserved for equal priorities.
            var batch = _pending
                .Where(s => s != null)
                .OrderBy(s => s.Priority)
                .ToList();

            _pending.Clear();
            return batch;
        }

        #endregion

        #region Initialization

        private IEnumerator InitializeBatch(List<BaseSystemBehaviour> systems, bool report)
        {
            int total = Mathf.Max(systems.Count, 1);

            // Phase 1: OnInitialize (ordered by Priority).
            for (int i = 0; i < systems.Count; i++)
            {
                var system = systems[i];

                if (system == null)
                    continue;

                if (report)
                    SetStatus($"Initializing {system.GetType().Name}...");

                yield return InitializeOne(system);

                if (report)
                    SetProgress((i + 1f) / total * 0.8f);

                yield return null;
            }

            // Phase 2: PostInitialize (only for systems that reached Ready).
            if (report)
                SetStatus("Finalizing...");

            for (int i = 0; i < systems.Count; i++)
            {
                var system = systems[i];

                if (system == null || system.State != SystemState.Ready)
                    continue;

                try
                {
                    system.PostInitialize();
                }
                catch (Exception e)
                {
                    Debug.LogError($"PostInitialize failed on {system.GetType().Name}: {e}");
                }

                if (report)
                    SetProgress(0.8f + (i + 1f) / total * 0.2f);

                yield return null;
            }
        }

        private sealed class InitResult
        {
            public bool Done;
            public bool Failed;
        }

        private IEnumerator InitializeOne(BaseSystemBehaviour system)
        {
            if (system == null || system.State != SystemState.Created)
                yield break;

            system.State = SystemState.Initializing;

            var result = new InitResult();
            Coroutine routine = StartCoroutine(RunGuarded(system, result));

            float start = Time.realtimeSinceStartup;

            while (!result.Done)
            {
                if (system == null)
                {
                    StopCoroutine(routine);
                    yield break; // System was destroyed mid-initialization.
                }

                if (perObjectTimeoutSeconds > 0f &&
                    Time.realtimeSinceStartup - start > perObjectTimeoutSeconds)
                {
                    StopCoroutine(routine);
                    Debug.LogWarning(
                        $"{system.GetType().Name} timed out during OnInitialize() " +
                        $"after {perObjectTimeoutSeconds}s"
                    );
                    result.Failed = true;
                    break;
                }

                yield return null;
            }

            if (system != null)
                system.State = result.Failed ? SystemState.Failed : SystemState.Ready;
        }

        /// <summary>
        /// Runs <see cref="BaseSystemBehaviour.OnInitialize"/> under the loader so step exceptions are caught.
        /// </summary>
        private IEnumerator RunGuarded(BaseSystemBehaviour system, InitResult result)
        {
            IEnumerator routine = null;

            try
            {
                routine = system.OnInitialize();
            }
            catch (Exception e)
            {
                Debug.LogError($"Initialize failed on {system.GetType().Name}: {e}");
                result.Failed = true;
            }

            while (routine != null && !result.Failed)
            {
                object current = null;
                bool moved = false;

                try
                {
                    moved = routine.MoveNext();
                    if (moved)
                        current = routine.Current;
                }
                catch (Exception e)
                {
                    Debug.LogError($"Initialize failed on {system.GetType().Name}: {e}");
                    result.Failed = true;
                }

                if (!moved || result.Failed)
                    break;

                yield return current;
            }

            result.Done = true;
        }

        #endregion

        #region Reporting

        private void SetProgress(float value)
        {
            CurrentProgress = value;
            OnProgressChanged?.Invoke(value);
        }

        private void SetStatus(string status)
        {
            CurrentStatus = status;
            OnStatusChanged?.Invoke(status);
        }

        #endregion

        /// <summary>
        /// Subscribes to <see cref="SystemRegistry"/>, snapshots existing systems, and starts the worker once.
        /// </summary>
        public void BeginLoading()
        {
            if (_started)
                return;

            // Snapshot and subscribe together after initial Awakes so no system is missed.
            SystemRegistry.Registered += HandleRegistered;
            SystemRegistry.Unregistered += HandleUnregistered;

            _started = true;

            foreach (var system in SystemRegistry.Snapshot())
                HandleRegistered(system);

            EnsureWorker();
        }
    }
}