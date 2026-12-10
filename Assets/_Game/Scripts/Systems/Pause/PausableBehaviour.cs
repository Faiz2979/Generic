using UnityEngine;
using UnityEngine.SceneManagement;
using Generic.Core.Interface;
using Generic.System;

namespace Generic.Core.Abstract
{
    public abstract class PausableBehaviour : MonoBehaviour, IPausable
    {
        private Scene _registeredScene;

        public bool IsPaused { get; private set; }

        protected virtual void OnEnable()
        {
            RegisterToPauseSystem();
        }

        protected virtual void OnDisable()
        {
            if (IsPaused)
                OnResume();

            UnregisterFromPauseSystem();
        }

        private void RegisterToPauseSystem()
        {
            if (PauseSystem.Instance == null)
            {
                Debug.LogWarning(
                    $"{nameof(PausableBehaviour)} cannot register because " +
                    "PauseSystem is not available.",
                    this
                );
                return;
            }

            _registeredScene = gameObject.scene;

            PauseSystem.Instance.Register(_registeredScene, this);
        }

        private void UnregisterFromPauseSystem()
        {
            if (PauseSystem.Instance == null)
                return;

            if (!_registeredScene.IsValid())
                return;

            PauseSystem.Instance.Unregister(_registeredScene, this);

            _registeredScene = default;
        }

        // Dipanggil oleh PauseSystem.
        public void OnPause()
        {
            if (IsPaused)
                return;

            IsPaused = true;
            HandlePause();
        }

        // Dipanggil oleh PauseSystem.
        public void OnResume()
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            HandleResume();
        }

        protected abstract void HandlePause();
        protected abstract void HandleResume();
    }
}