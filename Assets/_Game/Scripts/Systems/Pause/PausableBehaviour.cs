using UnityEngine;
using UnityEngine.SceneManagement;
using Generic.Core.Interface;
using Generic.System;

namespace Generic.Core.Abstract
{
    /// <summary>
    /// Base <see cref="MonoBehaviour"/> that automatically registers with <see cref="PauseSystem"/>
    /// per scene on enable, guards duplicate pause/resume calls, and auto-resumes before unregistering on disable.
    /// </summary>
    public abstract class PausableBehaviour : MonoBehaviour, IPausable
    {
        private Scene _registeredScene;

        /// <summary>
        /// Gets whether this behaviour is currently in a paused state.
        /// </summary>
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

        public void OnPause()
        {
            if (IsPaused)
                return;

            IsPaused = true;
            HandlePause();
        }

        public void OnResume()
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            HandleResume();
        }

        /// <summary>
        /// Executes pause logic when the scene or system pauses.
        /// </summary>
        protected abstract void HandlePause();

        /// <summary>
        /// Executes resume logic when the scene or system resumes.
        /// </summary>
        protected abstract void HandleResume();
    }
}