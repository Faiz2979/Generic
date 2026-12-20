using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Generic.System
{
    /// <summary>
    /// Singleton audio system that manages
    /// dual-source crossfaded music, a pooled SFX/UI <see cref="AudioSource"/> set, and
    /// linear-to-decibel <see cref="AudioMixer"/> volume controls.
    /// </summary>
    public class AudioSystem : SystemBehaviour<AudioSystem>
    {
        [Header("Audio Library")]
        [SerializeField]
        private AudioLibrary audioLibrary;

        [Header("Audio Mixer")]
        [SerializeField]
        private AudioMixer audioMixer;

        [SerializeField]
        private AudioMixerGroup musicGroup;

        [SerializeField]
        private AudioMixerGroup sfxGroup;

        [SerializeField]
        private AudioMixerGroup uiGroup;

        [Header("Mixer Parameters")]
        [SerializeField]
        private string masterVolumeParameter = "MasterVolume";

        [SerializeField]
        private string musicVolumeParameter = "MusicVolume";

        [SerializeField]
        private string sfxVolumeParameter = "SFXVolume";

        [SerializeField]
        private string uiVolumeParameter = "UIVolume";

        [Header("Music")]
        [SerializeField, Min(0f)]
        private float defaultCrossfadeDuration = 1.5f;

        [Header("Audio Pool")]
        [SerializeField, Min(1)]
        private int initialPoolSize = 10;

        [SerializeField]
        private Transform poolRoot;

        private readonly List<AudioSource> _sourcePool = new();

        private readonly AudioSource[] _musicSources =
            new AudioSource[2];

        private int _activeMusicIndex;

        private Coroutine _musicFadeRoutine;

        private bool _initialized;

        // -------------------------
        // INITIALIZATION
        // -------------------------

        private void EnsureInitialized()
        {
            if (_initialized)
                return;

            if (poolRoot == null)
                poolRoot = transform;

            CreateMusicSources();

            for (int i = 0; i < initialPoolSize; i++)
            {
                CreatePooledSource();
            }

            _initialized = true;
        }

        private AudioSource CreateAudioSource(string objectName)
        {
            GameObject sourceObject = new GameObject(objectName);

            sourceObject.transform.SetParent(poolRoot);
            sourceObject.transform.localPosition = Vector3.zero;

            AudioSource source =
                sourceObject.AddComponent<AudioSource>();

            source.playOnAwake = false;
            source.loop = false;

            return source;
        }

        private void CreateMusicSources()
        {
            for (int i = 0; i < _musicSources.Length; i++)
            {
                AudioSource source =
                    CreateAudioSource($"Music Source {i}");

                source.outputAudioMixerGroup = musicGroup;
                source.spatialBlend = 0f;
                source.loop = true;

                _musicSources[i] = source;
            }
        }

        private AudioSource CreatePooledSource()
        {
            AudioSource source =
                CreateAudioSource("Pooled Audio Source");

            source.playOnAwake = false;
            source.outputAudioMixerGroup = sfxGroup;

            _sourcePool.Add(source);

            return source;
        }

        // -------------------------
        // AUDIO LOOKUP
        // -------------------------

        private bool TryGetEntry(
            string id,
            out AudioEntry entry
        )
        {
            entry = null;

            if (audioLibrary == null)
            {
                Debug.LogError(
                    "AudioLibrary is not assigned.",
                    this
                );

                return false;
            }

            return audioLibrary.TryGet(id, out entry);
        }

        // -------------------------
        // MUSIC
        // -------------------------

        /// <summary>
        /// Plays a music entry by ID, crossfading from the currently loudest active music source.
        /// </summary>
        /// <param name="id">Identifier of the music entry in <see cref="AudioLibrary"/>.</param>
        /// <param name="fadeDuration">Override crossfade duration in seconds, or <c>null</c> to use the default.</param>
        public void PlayMusic(
            string id,
            float? fadeDuration = null
        )
        {
            EnsureInitialized();

            if (!TryGetEntry(id, out AudioEntry entry))
                return;

            if (entry.channel != AudioChannel.Music)
            {
                Debug.LogWarning(
                    $"Audio '{id}' is not a Music entry.",
                    this
                );

                return;
            }

            // Do not restart the same music.
            foreach (AudioSource source in _musicSources)
            {
                if (source != null &&
                    source.isPlaying &&
                    source.clip == entry.clip)
                {
                    return;
                }
            }

            if (_musicFadeRoutine != null)
            {
                StopCoroutine(_musicFadeRoutine);
                _musicFadeRoutine = null;
            }

            // Select the currently loudest playing source.
            int fromIndex = -1;

            for (int i = 0; i < _musicSources.Length; i++)
            {
                if (!_musicSources[i].isPlaying)
                    continue;

                if (fromIndex == -1 ||
                    _musicSources[i].volume >
                    _musicSources[fromIndex].volume)
                {
                    fromIndex = i;
                }
            }

            int toIndex = fromIndex == 0 ? 1 : 0;

            if (fromIndex == -1)
                toIndex = _activeMusicIndex;

            AudioSource target = _musicSources[toIndex];

            target.Stop();
            target.clip = entry.clip;
            target.loop = entry.loop;
            target.pitch = entry.pitch;
            target.volume = 0f;

            target.Play();

            float duration = Mathf.Max(
                0f,
                fadeDuration ?? defaultCrossfadeDuration
            );

            if (duration <= 0f)
            {
                if (fromIndex != -1)
                {
                    _musicSources[fromIndex].Stop();
                    _musicSources[fromIndex].volume = 0f;
                }

                target.volume = entry.volume;
                _activeMusicIndex = toIndex;

                return;
            }

            _musicFadeRoutine = StartCoroutine(
                CrossfadeMusic(
                    fromIndex,
                    toIndex,
                    entry.volume,
                    duration
                )
            );
        }

        private IEnumerator CrossfadeMusic(
            int fromIndex,
            int toIndex,
            float targetVolume,
            float duration
        )
        {
            AudioSource from = fromIndex >= 0
                ? _musicSources[fromIndex]
                : null;

            AudioSource to = _musicSources[toIndex];

            float startVolume = from != null
                ? from.volume
                : 0f;

            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float t = Mathf.Clamp01(elapsed / duration);

                // Smooth interpolation.
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                if (from != null)
                {
                    from.volume = Mathf.Lerp(
                        startVolume,
                        0f,
                        smoothT
                    );
                }

                to.volume = Mathf.Lerp(
                    0f,
                    targetVolume,
                    smoothT
                );

                yield return null;
            }

            if (from != null)
            {
                from.Stop();
                from.clip = null;
                from.volume = 0f;
            }

            to.volume = targetVolume;

            _activeMusicIndex = toIndex;
            _musicFadeRoutine = null;
        }

        /// <summary>
        /// Fades out and stops all active music sources.
        /// </summary>
        /// <param name="fadeDuration">Fade-out duration in seconds; <c>0</c> stops immediately.</param>
        public void StopMusic(float fadeDuration = 1f)
        {
            EnsureInitialized();

            if (_musicFadeRoutine != null)
            {
                StopCoroutine(_musicFadeRoutine);
                _musicFadeRoutine = null;
            }

            if (fadeDuration <= 0f)
            {
                StopAllMusicSources();
                return;
            }

            _musicFadeRoutine = StartCoroutine(
                FadeOutMusic(fadeDuration)
            );
        }

        private IEnumerator FadeOutMusic(float duration)
        {
            float[] startVolumes = new float[2];

            for (int i = 0; i < 2; i++)
            {
                startVolumes[i] = _musicSources[i].volume;
            }

            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;

                float t = Mathf.Clamp01(elapsed / duration);

                for (int i = 0; i < 2; i++)
                {
                    _musicSources[i].volume =
                        Mathf.Lerp(startVolumes[i], 0f, t);
                }

                yield return null;
            }

            StopAllMusicSources();

            _musicFadeRoutine = null;
        }

        private void StopAllMusicSources()
        {
            foreach (AudioSource source in _musicSources)
            {
                source.Stop();
                source.clip = null;
                source.volume = 0f;
            }
        }

        /// <summary>
        /// Pauses playback on both music deck sources.
        /// </summary>
        public void PauseMusic()
        {
            EnsureInitialized();

            foreach (AudioSource source in _musicSources)
                source.Pause();
        }

        /// <summary>
        /// Resumes playback on both music deck sources.
        /// </summary>
        public void ResumeMusic()
        {
            EnsureInitialized();

            foreach (AudioSource source in _musicSources)
                source.UnPause();
        }

        // -------------------------
        // SFX / UI
        // -------------------------

        /// <summary>
        /// Plays a non-spatial SFX clip once from the audio source pool.
        /// </summary>
        /// <param name="id">Identifier of the SFX entry in <see cref="AudioLibrary"/>.</param>
        public void PlaySFX(string id)
        {
            PlayOneShot(id, AudioChannel.SFX, Vector3.zero, false);
        }

        /// <summary>
        /// Plays a non-spatial UI clip once from the audio source pool.
        /// </summary>
        /// <param name="id">Identifier of the UI entry in <see cref="AudioLibrary"/>.</param>
        public void PlayUI(string id)
        {
            PlayOneShot(id, AudioChannel.UI, Vector3.zero, false);
        }

        /// <summary>
        /// Plays a spatialized SFX clip once at the specified world <paramref name="position"/>.
        /// </summary>
        /// <param name="id">Identifier of the SFX entry in <see cref="AudioLibrary"/>.</param>
        /// <param name="position">World coordinates where the pooled source is placed.</param>
        public void PlaySFXAtPosition(
            string id,
            Vector3 position
        )
        {
            PlayOneShot(id, AudioChannel.SFX, position, true);
        }

        private void PlayOneShot(
            string id,
            AudioChannel expectedChannel,
            Vector3 position,
            bool spatial
        )
        {
            EnsureInitialized();

            if (!TryGetEntry(id, out AudioEntry entry))
                return;

            if (entry.channel != expectedChannel)
            {
                Debug.LogWarning(
                    $"Audio '{id}' does not belong to {expectedChannel}.",
                    this
                );

                return;
            }

            AudioSource source = GetAvailableSource();

            source.Stop();
            source.clip = null;

            source.transform.position = position;

            source.outputAudioMixerGroup =
                expectedChannel == AudioChannel.UI
                    ? uiGroup
                    : sfxGroup;

            source.spatialBlend = spatial
                ? entry.spatialBlend
                : 0f;

            source.minDistance = entry.minDistance;
            source.maxDistance = entry.maxDistance;

            source.pitch = entry.pitch;
            source.volume = entry.volume;

            source.PlayOneShot(entry.clip);
        }

        private AudioSource GetAvailableSource()
        {
            foreach (AudioSource source in _sourcePool)
            {
                if (source != null && !source.isPlaying)
                    return source;
            }

            return CreatePooledSource();
        }

        // -------------------------
        // MIXER VOLUME
        // -------------------------

        /// <summary>
        /// Sets the master mixer bus volume from a normalized <c>[0, 1]</c> linear value.
        /// </summary>
        public void SetMasterVolume(float value)
        {
            SetMixerVolume(masterVolumeParameter, value);
        }

        /// <summary>
        /// Sets the music mixer bus volume from a normalized <c>[0, 1]</c> linear value.
        /// </summary>
        public void SetMusicVolume(float value)
        {
            SetMixerVolume(musicVolumeParameter, value);
        }

        /// <summary>
        /// Sets the SFX mixer bus volume from a normalized <c>[0, 1]</c> linear value.
        /// </summary>
        public void SetSFXVolume(float value)
        {
            SetMixerVolume(sfxVolumeParameter, value);
        }

        /// <summary>
        /// Sets the UI mixer bus volume from a normalized <c>[0, 1]</c> linear value.
        /// </summary>
        public void SetUIVolume(float value)
        {
            SetMixerVolume(uiVolumeParameter, value);
        }

        private void SetMixerVolume(
            string parameter,
            float value
        )
        {
            if (audioMixer == null)
            {
                Debug.LogError(
                    "AudioMixer is not assigned.",
                    this
                );

                return;
            }

            value = Mathf.Clamp01(value);

            // Convert linear volume to decibels.
            float decibels = value <= 0.0001f
                ? -80f
                : Mathf.Log10(value) * 20f;

            if (!audioMixer.SetFloat(parameter, decibels))
            {
                Debug.LogWarning(
                    $"AudioMixer parameter '{parameter}' was not found.",
                    this
                );
            }
        }

        private void OnDestroy()
        {
            if (_musicFadeRoutine != null)
            {
                StopCoroutine(_musicFadeRoutine);
                _musicFadeRoutine = null;
            }
        }
    }
}