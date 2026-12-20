using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Generic.System
{
    /// <summary>
    /// Singleton system managing gameplay and additive menu scene lifecycles.
    /// Keeps one active gameplay scene at a time while switching or unloading menu scenes.
    /// </summary>
    public class SceneSystem : SystemBehaviour<SceneSystem>
    {
        [Header("Gameplay Scene Settings")]
        [SerializeField] private string initialScene;
        [SerializeField] private bool unloadUnusedAssets = true;

        private Scene _currentScene;

        /// <summary>
        /// Gets the currently loaded gameplay scene, or a default invalid <see cref="Scene"/> if none is active.
        /// </summary>
        public Scene CurrentScene => _currentScene;

        private bool _isTransitioning;

        /// <summary>
        /// Gets whether a gameplay or menu scene transition is currently in progress.
        /// </summary>
        public bool IsTransitioning => _isTransitioning;

        /// <summary>
        /// Gets the name of the active gameplay scene, or <see cref="string.Empty"/> if none is valid.
        /// </summary>
        public string CurrentSceneName =>
            _currentScene.IsValid()
                ? _currentScene.name
                : string.Empty;

        // Tracks handles for menu scenes managed by this system.
        private readonly HashSet<int> _menuSceneHandles = new();

        #region Gameplay Events

        /// <summary>Raised when a gameplay scene transition begins, passing the target scene name.</summary>
        public event Action<string> TransitionStarted;

        /// <summary>Raised with normalized transition progress in the <c>[0, 1]</c> range.</summary>
        public event Action<float> ProgressChanged;

        /// <summary>Raised when the transition status message updates.</summary>
        public event Action<string> StatusChanged;

        /// <summary>Raised when a gameplay scene transition finishes, passing the loaded scene name.</summary>
        public event Action<string> TransitionCompleted;

        /// <summary>Raised when a gameplay scene transition fails, passing the target scene name.</summary>
        public event Action<string> TransitionFailed;

        #endregion

        #region Menu Events

        /// <summary>Raised when an additive menu scene load begins.</summary>
        public event Action<string> MenuSceneLoadStarted;

        /// <summary>Raised when an additive menu scene finishes loading and initializing.</summary>
        public event Action<string> MenuSceneLoadCompleted;

        /// <summary>Raised when an additive menu scene load fails.</summary>
        public event Action<string> MenuSceneLoadFailed;

        /// <summary>Raised when switching between menu scenes begins, passing source and target names.</summary>
        public event Action<string, string> MenuSceneSwitchStarted;

        /// <summary>Raised when switching between menu scenes finishes, passing source and target names.</summary>
        public event Action<string, string> MenuSceneSwitchCompleted;

        /// <summary>Raised when switching between menu scenes fails, passing source and target names.</summary>
        public event Action<string, string> MenuSceneSwitchFailed;

        #endregion

        /// <inheritdoc/>
        public override void PostInitialize()
        {
            if (!string.IsNullOrEmpty(initialScene))
                LoadScene(initialScene);
        }

        #region Gameplay Scene Management

        /// <summary>
        /// Replaces the current gameplay scene after <see cref="LoadingSystem"/> finishes initial loading.
        /// </summary>
        /// <param name="sceneName">Build-enabled name of the gameplay scene to load.</param>
        /// <returns><c>true</c> if the transition coroutine started; otherwise <c>false</c>.</returns>
        public bool LoadScene(string sceneName)
        {
            if (_isTransitioning)
            {
                Debug.LogWarning(
                    $"Scene transition in progress. Ignoring '{sceneName}'."
                );
                return false;
            }

            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError("Scene name cannot be empty.");
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError(
                    $"Scene '{sceneName}' cannot be loaded."
                );
                return false;
            }

            if (_currentScene.IsValid() &&
                _currentScene.isLoaded &&
                _currentScene.name == sceneName)
            {
                return false;
            }

            _isTransitioning = true;

            StartCoroutine(LoadSceneRoutine(sceneName));

            return true;
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            var loading = LoadingSystem.Instance;

            while (loading != null && !loading.IsLoadingComplete)
                yield return null;

            TransitionStarted?.Invoke(sceneName);

            Report(0f, "Loading scene...");

            yield return null;

            // Unload the previous gameplay scene before loading the replacement.
            if (_currentScene.IsValid() && _currentScene.isLoaded)
            {
                Report(0.05f, "Unloading scene...");

                var unload = SceneManager.UnloadSceneAsync(_currentScene);

                if (unload != null)
                    yield return unload;

                _currentScene = default;
            }

            if (unloadUnusedAssets)
                yield return Resources.UnloadUnusedAssets();

            Report(0.2f);

            // Load the new gameplay scene additively so persistent systems remain alive.
            var load = SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Additive
            );

            if (load == null)
            {
                Fail(
                    sceneName,
                    $"Failed to start loading scene '{sceneName}'."
                );
                yield break;
            }

            while (!load.isDone)
            {
                Report(
                    0.2f + 0.6f *
                    Mathf.Clamp01(load.progress / 0.9f)
                );

                yield return null;
            }

            Scene newScene = SceneManager.GetSceneByName(sceneName);

            if (!newScene.IsValid() || !newScene.isLoaded)
            {
                Fail(
                    sceneName,
                    $"Failed to activate scene '{sceneName}'."
                );
                yield break;
            }

            SceneManager.SetActiveScene(newScene);

            _currentScene = newScene;

            Report(0.8f, "Initializing systems...");

            yield return null;

            if (loading != null)
            {
                while (loading.IsBusy)
                    yield return null;
            }

            Report(1f, "Done");

            _isTransitioning = false;

            TransitionCompleted?.Invoke(sceneName);
        }

        #endregion

        #region Menu Scene Management

        /// <summary>
        /// Loads a menu scene additively without replacing <see cref="CurrentScene"/>.
        /// </summary>
        /// <param name="sceneName">Build-enabled name of the menu scene to load.</param>
        /// <returns><c>true</c> if the load coroutine started; otherwise <c>false</c>.</returns>
        public bool LoadMenuScene(string sceneName)
        {
            if (_isTransitioning)
            {
                Debug.LogWarning("Another scene transition is in progress.");
                return false;
            }

            if (!CanLoadMenuScene(sceneName))
                return false;

            Scene existingScene = SceneManager.GetSceneByName(sceneName);

            if (existingScene.IsValid() && existingScene.isLoaded)
            {
                Debug.LogWarning(
                    $"Menu Scene '{sceneName}' is already loaded."
                );
                return false;
            }

            _isTransitioning = true;

            StartCoroutine(LoadMenuSceneRoutine(sceneName));

            return true;
        }

        private IEnumerator LoadMenuSceneRoutine(string sceneName)
        {
            MenuSceneLoadStarted?.Invoke(sceneName);

            var load = SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Additive
            );

            if (load == null)
            {
                MenuSceneLoadFailed?.Invoke(sceneName);
                _isTransitioning = false;
                yield break;
            }

            yield return load;

            Scene menuScene = SceneManager.GetSceneByName(sceneName);

            if (!menuScene.IsValid() || !menuScene.isLoaded)
            {
                MenuSceneLoadFailed?.Invoke(sceneName);
                _isTransitioning = false;
                yield break;
            }

            _menuSceneHandles.Add(menuScene.handle);

            SceneManager.SetActiveScene(menuScene);

            // Wait for systems introduced by the menu scene to finish initializing.
            var loading = LoadingSystem.Instance;

            if (loading != null)
            {
                while (loading.IsBusy)
                    yield return null;
            }

            MenuSceneLoadCompleted?.Invoke(sceneName);

            _isTransitioning = false;
        }

        /// <summary>
        /// Unloads a menu scene tracked by <see cref="SceneSystem"/> and restores gameplay as active if valid.
        /// </summary>
        /// <param name="sceneName">Name of the managed menu scene to unload.</param>
        /// <returns><c>true</c> if the unload coroutine started; otherwise <c>false</c>.</returns>
        public bool UnloadMenuScene(string sceneName)
        {
            if (_isTransitioning)
            {
                Debug.LogWarning("Another scene transition is in progress.");
                return false;
            }

            Scene menuScene = SceneManager.GetSceneByName(sceneName);

            if (!menuScene.IsValid() ||
                !menuScene.isLoaded ||
                !_menuSceneHandles.Contains(menuScene.handle))
            {
                Debug.LogWarning(
                    $"Menu Scene '{sceneName}' is not managed by SceneSystem."
                );
                return false;
            }

            _isTransitioning = true;

            StartCoroutine(UnloadMenuSceneRoutine(menuScene));

            return true;
        }

        private IEnumerator UnloadMenuSceneRoutine(Scene menuScene)
        {
            // Restore the gameplay scene as active before unloading the overlay menu.
            if (_currentScene.IsValid() && _currentScene.isLoaded)
                SceneManager.SetActiveScene(_currentScene);

            var unload = SceneManager.UnloadSceneAsync(menuScene);

            if (unload != null)
            {
                yield return unload;
                _menuSceneHandles.Remove(menuScene.handle);
            }

            _isTransitioning = false;
        }

        /// <summary>
        /// Loads <paramref name="targetScene"/> additively before unloading <paramref name="currentScene"/>.
        /// </summary>
        /// <param name="currentScene">Name of the currently loaded managed menu scene.</param>
        /// <param name="targetScene">Build-enabled name of the replacement menu scene.</param>
        /// <returns><c>true</c> if the switch coroutine started; otherwise <c>false</c>.</returns>
        public bool SwitchMenuScene(
            string currentScene,
            string targetScene)
        {
            if (_isTransitioning)
            {
                Debug.LogWarning("Another scene transition is in progress.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(currentScene) ||
                !CanLoadMenuScene(targetScene))
            {
                return false;
            }

            Scene source = SceneManager.GetSceneByName(currentScene);

            if (!source.IsValid() ||
                !source.isLoaded ||
                !_menuSceneHandles.Contains(source.handle))
            {
                Debug.LogWarning(
                    $"Source Menu Scene '{currentScene}' is not managed by SceneSystem."
                );
                return false;
            }

            if (currentScene == targetScene)
                return false;

            Scene existingTarget = SceneManager.GetSceneByName(targetScene);

            if (existingTarget.IsValid() && existingTarget.isLoaded)
            {
                Debug.LogWarning(
                    $"Target Menu Scene '{targetScene}' is already loaded."
                );
                return false;
            }

            _isTransitioning = true;

            StartCoroutine(
                SwitchMenuSceneRoutine(currentScene, targetScene, source)
            );

            return true;
        }

        private IEnumerator SwitchMenuSceneRoutine(
            string currentScene,
            string targetScene,
            Scene source)
        {
            MenuSceneSwitchStarted?.Invoke(
                currentScene,
                targetScene
            );

            // Load the target menu first so the UI stays covered during the swap.
            var load = SceneManager.LoadSceneAsync(
                targetScene,
                LoadSceneMode.Additive
            );

            if (load == null)
            {
                MenuSceneSwitchFailed?.Invoke(
                    currentScene,
                    targetScene
                );

                _isTransitioning = false;
                yield break;
            }

            yield return load;

            Scene target = SceneManager.GetSceneByName(targetScene);

            if (!target.IsValid() || !target.isLoaded)
            {
                MenuSceneSwitchFailed?.Invoke(
                    currentScene,
                    targetScene
                );

                _isTransitioning = false;
                yield break;
            }

            _menuSceneHandles.Add(target.handle);

            SceneManager.SetActiveScene(target);

            // Wait for systems in the incoming menu scene before unloading the source.
            var loading = LoadingSystem.Instance;

            if (loading != null)
            {
                while (loading.IsBusy)
                    yield return null;
            }

            // Unload the source menu only after the target is loaded and ready.
            if (source.IsValid() && source.isLoaded)
            {
                var unload = SceneManager.UnloadSceneAsync(source);

                if (unload != null)
                    yield return unload;
            }

            _menuSceneHandles.Remove(source.handle);

            MenuSceneSwitchCompleted?.Invoke(
                currentScene,
                targetScene
            );

            _isTransitioning = false;
        }

        #endregion

        #region Validation

        private bool CanLoadMenuScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogError("Menu Scene name cannot be empty.");
                return false;
            }

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError(
                    $"Menu Scene '{sceneName}' cannot be loaded. " +
                    "Check Build Profiles."
                );
                return false;
            }

            if (_currentScene.IsValid() &&
                _currentScene.name == sceneName)
            {
                Debug.LogWarning(
                    "Gameplay Scene cannot be loaded as a Menu Scene."
                );
                return false;
            }

            return true;
        }

        #endregion

        #region Internal

        private void Fail(string sceneName, string message)
        {
            Debug.LogError(message);

            _isTransitioning = false;

            TransitionFailed?.Invoke(sceneName);
        }

        private void Report(float progress, string status = null)
        {
            ProgressChanged?.Invoke(progress);

            if (status != null)
                StatusChanged?.Invoke(status);
        }

        #endregion
    }
}