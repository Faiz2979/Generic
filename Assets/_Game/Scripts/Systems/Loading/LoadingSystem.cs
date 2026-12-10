using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Generic.System
{
    /// <summary>
    /// Menginisialisasi semua system. Tidak bergantung pada UI.
    ///
    /// - System mendaftar sendiri lewat SystemRegistry (tanpa polling / Find).
    /// - Satu worker coroutine memproses antrean: batch pertama = initial load,
    ///   batch berikutnya = late load. Tidak pernah ada dua proses bersamaan.
    /// - Timeout memakai waktu nyata dan tidak bisa menggantung proses.
    /// </summary>
    public class LoadingSystem : SystemBehaviour<LoadingSystem>
    {
        [Header("Loading Settings")]
        [Tooltip("<= 0 berarti tanpa timeout.")]
        [SerializeField] private float perObjectTimeoutSeconds = 10f;

        private readonly List<BaseSystemBehaviour> _pending = new();

        private bool _started;
        private bool _workerRunning;

        // Initial loading (untuk loading screen utama)
        public event Action<float> OnProgressChanged;
        public event Action<string> OnStatusChanged;
        public event Action OnLoadingComplete;

        // Late loading (system yang muncul setelah initial load)
        public event Action OnLateLoadingStarted;
        public event Action OnLateLoadingComplete;

        public float CurrentProgress { get; private set; }
        public string CurrentStatus { get; private set; }

        public bool IsLoadingComplete { get; private set; }
        public bool IsLateLoading { get; private set; }

        /// <summary>True jika masih ada system yang antre atau sedang diproses.</summary>
        public bool IsBusy => _workerRunning || _pending.Count > 0;

        public override void OnAwake()
        {
            State = SystemState.Ready; // LoadingSystem tidak menginisialisasi dirinya sendiri.
        }

        private void Start()
        {
            // Snapshot + subscribe dilakukan atomik: semua Awake scene awal
            // sudah selesai, dan tidak ada system yang terlewat.
            SystemRegistry.Registered += HandleRegistered;
            SystemRegistry.Unregistered += HandleUnregistered;

            _started = true;

            foreach (var system in SystemRegistry.Snapshot())
                HandleRegistered(system);

            EnsureWorker();
        }

        public override void OnSystemDestroy()
        {
            SystemRegistry.Registered -= HandleRegistered;
            SystemRegistry.Unregistered -= HandleUnregistered;
        }

        /// <summary>Tunggu sampai initial load selesai dan antrean kosong.</summary>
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

            // Setelah initial load, system baru langsung memicu late batch.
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

                // Beri kesempatan system yang baru terdaftar masuk batch berikutnya.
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
            // OrderBy stabil: urutan registrasi dipertahankan untuk Priority yang sama.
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

            // Phase 1: OnInitialize (berurutan sesuai Priority).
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

            // Phase 2: PostInitialize (hanya untuk system yang Ready).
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
                    yield break; // system dihancurkan saat inisialisasi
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
        /// Menjalankan OnInitialize di LoadingSystem (bukan di system itu),
        /// dengan exception ditangkap per langkah.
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


        public void BeginLoading()
        {
            if (_started)
                return;

            SystemRegistry.Registered += HandleRegistered;
            SystemRegistry.Unregistered += HandleUnregistered;

            _started = true;

            foreach (var system in SystemRegistry.Snapshot())
                HandleRegistered(system);

            EnsureWorker();
        }

    }
}