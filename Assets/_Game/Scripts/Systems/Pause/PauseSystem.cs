using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Generic.Core.Interface;

namespace Generic.System
{
    /// <summary>
    /// Singleton system managing per-scene pause scopes via reference-counted <see cref="PauseToken"/>
    /// requests. Automatically syncs newly registered <see cref="IPausable"/> members to their scene's
    /// current pause state and cleans up scopes on scene unload.
    /// </summary>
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

        /// <summary>
        /// Acquires a pause request for <paramref name="scene"/>, pausing all registered members
        /// on the first active request. Dispose the returned token to release it.
        /// </summary>
        /// <param name="scene">Valid, loaded scene to pause.</param>
        /// <returns>A <see cref="PauseToken"/> that releases this request, or <c>null</c> if the scene is invalid.</returns>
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

            // Resume only once the last active pause request is released.
            if (scope.Requests.Count == 0 && scope.IsPaused)
                SetPaused(scope, false);
        }

        #endregion

        #region Registration

        /// <summary>
        /// Registers <paramref name="target"/> under <paramref name="scene"/>'s pause scope,
        /// immediately invoking <see cref="IPausable.OnPause"/> if that scene is already paused.
        /// </summary> 6imjysssss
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

            // Newly registered members immediately match the scope's current state.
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

        /// <summary>
        /// Returns the number of active pause requests held for <paramref name="scene"/>.
        /// </summary>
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

            // Snapshot so callbacks modifying the scope cannot invalidate iteration.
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

            // Handle Unity's fake-null semantics for destroyed MonoBehaviour implementations.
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
            // Discard the scope once its scene is unloaded.
            _scopes.Remove(scene.handle);
        }

        #endregion
    }
}