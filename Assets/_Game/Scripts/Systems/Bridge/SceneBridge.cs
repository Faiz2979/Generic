
using UnityEngine;
using Generic.System;

namespace Generic.Bridge
{
    /// <summary>
    /// Adapter antara Unity dan SceneSystem.
    /// Bukan bagian dari SystemRegistry.
    /// </summary>
    public class SceneBridge : MonoBehaviour
    {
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
