using UnityEngine;
using Generic.System;

namespace Generic.UI
{
    /// <summary>
    /// Compact UI indicator for late-loading <see cref="BaseSystemBehaviour"/> batches
    /// registered at runtime, suppressed while <see cref="SceneSystem"/> is transitioning.
    /// </summary>
    public class LateLoadingScreen : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject loadingIndicator;

        [Header("Animation")]
        [SerializeField] private RectTransform indicator;
        [SerializeField] private float rotationSpeed = 240f;

        private LoadingSystem _loading;
        private bool _started;

        private void Awake()
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);
        }

        private void Start()
        {
            _started = true;
            Subscribe();
        }

        private void OnEnable()
        {
            if (_started)
                Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            Hide();
        }

        private void Subscribe()
        {
            if (_loading != null)
                return;

            _loading = LoadingSystem.Instance;

            if (_loading == null)
                return;

            _loading.OnLateLoadingStarted += Show;
            _loading.OnLateLoadingComplete += Hide;

            // Show immediately if a late-loading batch is already in progress.
            if (_loading.IsLateLoading)
                Show();
        }

        private void Unsubscribe()
        {
            if (_loading != null)
            {
                _loading.OnLateLoadingStarted -= Show;
                _loading.OnLateLoadingComplete -= Hide;
            }

            _loading = null;
        }

        private void Update()
        {
            if (indicator == null || loadingIndicator == null)
                return;

            if (!loadingIndicator.activeSelf)
                return;

            indicator.Rotate(
                Vector3.forward,
                -rotationSpeed * Time.unscaledDeltaTime
            );
        }

        private void Show()
        {
            var scenes = SceneSystem.Instance;

            if (scenes != null && scenes.IsTransitioning)
                return;

            if (loadingIndicator != null)
                loadingIndicator.SetActive(true);
        }

        private void Hide()
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);
        }
    }
}