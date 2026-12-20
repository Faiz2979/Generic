using UnityEngine;
using Generic.System;

namespace Generic.Bridge
{
    /// <summary>
    /// Unity-facing adapter (e.g., UI events) that forwards scene load requests to
    /// <see cref="SceneSystem"/> without registering in <see cref="SystemRegistry"/>.
    /// </summary>
    public class SceneBridge : MonoBehaviour
    {
        /// <summary>
        /// Validates <paramref name="sceneName"/> and requests a gameplay scene transition from
        /// <see cref="SceneSystem.Instance"/>.
        /// </summary>
        /// <param name="sceneName">Build-enabled name of the gameplay scene to load.</param>
        public void LoadScene(string sceneName)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                Debug.LogWarning("Scene name cannot be empty.", this);
                return;
            }

            SceneSystem sceneSystem = SceneSystem.Instance;

            if (sceneSystem == null)
            {
                Debug.LogError("SceneSystem is not available.", this);
                return;
            }

            bool accepted = sceneSystem.LoadScene(sceneName);

            if (!accepted)
            {
                Debug.LogWarning(
                    $"Scene transition to '{sceneName}' was rejected.",
                    this
                );
            }
        }
    }
}