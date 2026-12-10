
using UnityEngine;
using System;

namespace Generic.System
{
    [Serializable]
    public class AudioEntry
    {
        [Header("Identity")]
        public string id;

        [Header("Category")]
        public AudioChannel channel;
        [Header("Audio")]
        public AudioClip clip;

        [Header("Playback Settings")]
        [Range(0f, 1f)]
        public float volume = 1f;

        [Range(0.1f, 3f)]
        public float pitch = 1f;

        public bool loop;

        [Header("Spatial Settings")]
        [Range(0f, 1f)]
        public float spatialBlend;

        [Min(0f)]
        public float minDistance = 1f;

        [Min(0f)]
        public float maxDistance = 20f;
    }
}
