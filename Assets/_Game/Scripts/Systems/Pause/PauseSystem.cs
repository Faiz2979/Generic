
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Generic.Core.Interface;

namespace Generic.System
{
    public class PauseSystem : SystemBehaviour<PauseSystem>
    {
        private class PauseScope
        {
            public bool IsPaused;

            public readonly HashSet<IPausable> Members = new();
            public readonly HashSet<long> Requests = new();
        }

        private readonly Dictionary<int, PauseScope> _scopes = new();

        private long _nextRequestId;

        public override void OnAwake()
        {
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        public override void OnSystemDestroy()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            _scopes.Clear();
        }

        #region Pause Requests

        public PauseToken RequestPause(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogWarning("Cannot pause an invalid or unloaded scene.");
                return null;
            }

            int sceneHandle = scene.handle;

            if (!_scopes.TryGetValue(sceneHandle, out var scope))
            {
                scope = new PauseScope();
                _scopes.Add(sceneHandle, scope);
            }

            long requestId = ++_nextRequestId;

            bool shouldPause = !scope.IsPaused;

            scope.Requests.Add(requestId);

            if (shouldPause)
                SetPaused(scope, true);

            return new PauseToken(this, sceneHandle, requestId);
        }

        internal void Release(int sceneHandle, long requestId)
        {
            if (!_scopes.TryGetValue(sceneHandle, out var scope))
                return;

            if (!scope.Requests.Remove(requestId))
                return;

            // Resume hanya jika request terakhir sudah dilepas.
            if (scope.Requests.Count == 0 && scope.IsPaused)
                SetPaused(scope, false);
        }

        #endregion

        #region Registration

        public void Register(Scene scene, IPausable target)
        {
            if (!scene.IsValid() || target == null)
                return;

            int sceneHandle = scene.handle;

            if (!_scopes.TryGetValue(sceneHandle, out var scope))
            {
                scope = new PauseScope();
                _scopes.Add(sceneHandle, scope);
            }

            if (!scope.Members.Add(target))
                return;

            // Anggota baru langsung mengikuti status scope.
            if (scope.IsPaused)
                InvokePause(target);
        }

        public void Unregister(Scene scene, IPausable target)
        {
            if (target == null || !scene.IsValid())
                return;

            if (_scopes.TryGetValue(scene.handle, out var scope))
                scope.Members.Remove(target);
        }

        #endregion

        #region State

        public bool IsPaused(Scene scene)
        {
            return scene.IsValid()
                && _scopes.TryGetValue(scene.handle, out var scope)
                && scope.IsPaused;
        }

        public int GetRequestCount(Scene scene)
        {
            if (!scene.IsValid())
                return 0;

            return _scopes.TryGetValue(scene.handle, out var scope)
                ? scope.Requests.Count
                : 0;
        }

        #endregion

        #region Internal

        private void SetPaused(PauseScope scope, bool paused)
        {
            scope.IsPaused = paused;

            // Snapshot agar aman jika collection berubah saat callback.
            var members = new List<IPausable>(scope.Members);

            foreach (var member in members)
            {
                if (!IsAlive(member))
                    continue;

                if (paused)
                    InvokePause(member);
                else
                    InvokeResume(member);
            }
        }

        private static bool IsAlive(IPausable target)
        {
            if (target == null)
                return false;

            // Mendukung implementasi yang berasal dari MonoBehaviour.
            return !(target is UnityEngine.Object unityObject)
                   || unityObject != null;
        }

        private static void InvokePause(IPausable target)
        {
            try
            {
                target.OnPause();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private static void InvokeResume(IPausable target)
        {
            try
            {
                target.OnResume();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void HandleSceneUnloaded(Scene scene)
        {
            // Scene sudah tidak ada, jadi scope tidak perlu dipertahankan.
            _scopes.Remove(scene.handle);
        }

        #endregion
    }
}
