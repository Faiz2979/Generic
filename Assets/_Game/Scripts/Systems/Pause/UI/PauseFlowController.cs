using UnityEngine;
using UnityEngine.SceneManagement;
using Generic.System;

namespace Generic.UI
{
    public class PauseFlowController : MonoBehaviour
    {
        public static PauseFlowController Instance { get; private set; }

        private PauseToken _gameplayPauseToken;
        private Scene _pausedScene;

        public bool IsPauseSessionActive =>
            _gameplayPauseToken != null;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        public bool BeginPauseSession()
        {
            // Jangan membuat request pause kedua jika sesi sudah aktif.
            if (_gameplayPauseToken != null)
                return true;

            if (PauseSystem.Instance == null ||
                SceneSystem.Instance == null)
            {
                Debug.LogError(
                    "PauseSystem or SceneSystem is not available.",
                    this
                );
                return false;
            }

            Scene gameplayScene = SceneSystem.Instance.CurrentScene;

            if (!gameplayScene.IsValid() || !gameplayScene.isLoaded)
            {
                Debug.LogWarning("No active gameplay scene to pause.", this);
                return false;
            }

            _gameplayPauseToken =
                PauseSystem.Instance.RequestPause(gameplayScene);

            if (_gameplayPauseToken == null)
                return false;

            _pausedScene = gameplayScene;
            return true;
        }

        public void EndPauseSession()
        {
            _gameplayPauseToken?.Dispose();

            _gameplayPauseToken = null;
            _pausedScene = default;
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            if (!_pausedScene.IsValid())
                return;

            if (scene.handle != _pausedScene.handle)
                return;

            // Gameplay sudah di-unload, jadi sesi pause lama berakhir.
            EndPauseSession();
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            EndPauseSession();

            Instance = null;
        }
    }
}