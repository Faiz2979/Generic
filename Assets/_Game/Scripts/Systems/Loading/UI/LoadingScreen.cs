using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Generic.System;

namespace Generic.UI
{
    /// <summary>
    /// Main loading screen UI controller that subscribes in <c>Start</c> to
    /// <see cref="LoadingSystem"/> initial load events and <see cref="SceneSystem"/>
    /// transition events, smoothing progress bar updates with unscaled time.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private Slider progressBar;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private CanvasGroup loadingRoot;

        [Header("Settings")]
        [SerializeField] private float progressSmoothSpeed = 5f;

        private LoadingSystem _loading;
        private SceneSystem _scenes;

        private bool _started;
        private float _targetProgress;

        private void Start()
        {
            _started = true;
            Subscribe();

            // Show immediately while initial loading is still pending.
            if (_loading != null && !_loading.IsLoadingComplete)
                Show("Loading...");
        }

        private void OnEnable()
        {
            if (_started)
                Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_loading != null || _scenes != null)
                return; // Already subscribed.

            _loading = LoadingSystem.Instance;
            _scenes = SceneSystem.Instance;

            if (_loading != null)
            {
                _loading.OnProgressChanged += SetProgress;
                _loading.OnStatusChanged += SetStatus;
                _loading.OnLoadingComplete += HandleLoadingComplete;
            }

            if (_scenes != null)
            {
                _scenes.TransitionStarted += HandleTransitionStarted;
                _scenes.ProgressChanged += SetProgress;
                _scenes.StatusChanged += SetStatus;
                _scenes.TransitionCompleted += HandleTransitionEnded;
                _scenes.TransitionFailed += HandleTransitionEnded;
            }
        }

        private void Unsubscribe()
        {
            if (_loading != null)
            {
                _loading.OnProgressChanged -= SetProgress;
                _loading.OnStatusChanged -= SetStatus;
                _loading.OnLoadingComplete -= HandleLoadingComplete;
            }

            if (_scenes != null)
            {
                _scenes.TransitionStarted -= HandleTransitionStarted;
                _scenes.ProgressChanged -= SetProgress;
                _scenes.StatusChanged -= SetStatus;
                _scenes.TransitionCompleted -= HandleTransitionEnded;
                _scenes.TransitionFailed -= HandleTransitionEnded;
            }

            _loading = null;
            _scenes = null;
        }

        private void Update()
        {
            if (progressBar == null)
                return;

            progressBar.value = Mathf.MoveTowards(
                progressBar.value,
                _targetProgress,
                progressSmoothSpeed * Time.unscaledDeltaTime
            );
        }

        #region Public API

        public void Show(string message = "Loading...")
        {
            _targetProgress = 0f;

            if (progressBar != null)
                progressBar.value = 0f;

            SetStatus(message);
            SetVisible(true);
        }

        public void SetProgress(float progress)
        {
            _targetProgress = Mathf.Clamp01(progress);
        }

        public void SetStatus(string status)
        {
            if (statusText != null)
                statusText.text = status;
        }
        public void Hide()
        {
            SetVisible(false);
        }

        #endregion

        #region Event Handlers

        private void HandleLoadingComplete()
        {
            // Keep the overlay visible if the initial scene transition is already running
            // to avoid flickering between phases.
            if (_scenes != null && _scenes.IsTransitioning)
                return;

            Hide();
        }

        private void HandleTransitionStarted(string sceneName)
        {
            Show("Loading scene...");
        }

        private void HandleTransitionEnded(string sceneName)
        {
            Hide();
        }

        #endregion

        private void SetVisible(bool visible)
        {
            if (loadingRoot == null)
                return;

            loadingRoot.alpha = visible ? 1f : 0f;
            loadingRoot.interactable = visible;
            loadingRoot.blocksRaycasts = visible;
        }
    }
}