
using System.Collections.Generic;
using UnityEngine;

namespace Generic.System
{
    [CreateAssetMenu(
        fileName = "AudioLibrary",
        menuName = "Generic/Audio/Audio Library"
    )]
    public class AudioLibrary : ScriptableObject
    {
        [SerializeField]
        private List<AudioEntry> entries = new();

        private Dictionary<string, AudioEntry> _lookup;

        private void OnEnable()
        {
            BuildLookup();
        }

        private void BuildLookup()
        {
            _lookup = new Dictionary<string, AudioEntry>();

            foreach (AudioEntry entry in entries)
            {
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.id))
                {
                    Debug.LogWarning(
                        "AudioLibrary contains an entry with an empty ID.",
                        this
                    );

                    continue;
                }

                if (entry.clip == null)
                {
                    Debug.LogWarning(
                        $"Audio entry '{entry.id}' has no AudioClip.",
                        this
                    );

                    continue;
                }

                if (_lookup.ContainsKey(entry.id))
                {
                    Debug.LogWarning(
                        $"Duplicate audio ID: '{entry.id}'.",
                        this
                    );

                    continue;
                }

                _lookup.Add(entry.id, entry);
            }
        }

        public bool TryGet(
            string id,
            out AudioEntry entry
        )
        {
            if (_lookup == null)
                BuildLookup();

            return _lookup.TryGetValue(id, out entry);
        }

        public AudioEntry Get(string id)
        {
            if (TryGet(id, out AudioEntry entry))
                return entry;

            Debug.LogWarning(
                $"Audio ID '{id}' was not found in AudioLibrary.",
                this
            );

            return null;
        }

        public bool Contains(string id)
        {
            if (_lookup == null)
                BuildLookup();

            return _lookup.ContainsKey(id);
        }
    }
}
