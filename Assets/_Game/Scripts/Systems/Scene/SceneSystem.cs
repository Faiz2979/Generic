
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Generic.System
{
    /// <summary>
    /// Mengelola lifecycle Gameplay Scene dan Menu Scene.
    ///
    /// Gameplay:
    /// - Hanya satu Gameplay Scene aktif.
    /// - Transisi mengganti Gameplay Scene sebelumnya.
    /// - Menunggu LoadingSystem menyelesaikan inisialisasi.
    ///
    /// Menu:
    /// - Dikelola secara additive.
    /// - Tidak mengubah CurrentScene.
    /// - Dapat berpindah antar Menu Scene tanpa meng-unload Gameplay Scene.
    /// </summary>
    public class SceneSystem : SystemBehaviour<SceneSystem>
    {
        [Header("Gameplay Scene Settings")]
        [SerializeField] private string initialScene;
        [SerializeField] private bool unloadUnusedAssets = true;

        private Scene _currentScene;

        public Scene CurrentScene => _currentScene;

        private bool _isTransitioning;

        public bool IsTransitioning => _isTransitioning;

        public string CurrentSceneName =>
            _currentScene.IsValid()
                ? _currentScene.name
                : string.Empty;

        // Menyimpan handle Menu Scene yang dikelola SceneSystem.
        private readonly HashSet<int> _menuSceneHandles = new();

        #region Gameplay Events

        public event Action<string> TransitionStarted;
        public event Action<float> ProgressChanged;
        public event Action<string> StatusChanged;
        public event Action<string> TransitionCompleted;
        public event Action<string> TransitionFailed;

        #endregion

        #region Menu Events

        public event Action<string> MenuSceneLoadStarted;
        public event Action<string> MenuSceneLoadCompleted;
        public event Action<string> MenuSceneLoadFailed;

        public event Action<string, string> MenuSceneSwitchStarted;
        public event Action<string, string> MenuSceneSwitchCompleted;
        public event Action<string, string> MenuSceneSwitchFailed;

        #endregion

        public override void PostInitialize()
        {
            if (!string.IsNullOrEmpty(initialScene))
                LoadScene(initialScene);
        }

        #region Gameplay Scene Management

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

            // Unload Gameplay Scene sebelumnya.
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

            // Load Gameplay Scene baru.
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
        /// Memuat Menu Scene secara additive.
        /// Tidak mengganti Gameplay Scene.
        /// </summary>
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

            // Tunggu inisialisasi system dari Menu Scene jika ada.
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
        /// Meng-unload Menu Scene yang dikelola SceneSystem.
        /// </summary>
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
            // Kembalikan Active Scene ke Gameplay jika memungkinkan.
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
        /// Memuat Menu Scene tujuan terlebih dahulu,
        /// kemudian meng-unload Menu Scene sebelumnya.
        /// </summary>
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

            // Load target terlebih dahulu.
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

            // Pastikan system target selesai diinisialisasi.
            var loading = LoadingSystem.Instance;

            if (loading != null)
            {
                while (loading.IsBusy)
                    yield return null;
            }

            // Baru unload source setelah target berhasil dimuat.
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
