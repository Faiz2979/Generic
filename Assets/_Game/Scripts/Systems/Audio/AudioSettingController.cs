using UnityEngine;
using Generic.System;

namespace Generic.UI
{
    public class AudioSettingsController : MonoBehaviour
    {
        public void SetMasterVolume(float value)
        {
            AudioSystem.Instance.SetMasterVolume(value);
        }

        public void SetMusicVolume(float value)
        {
            AudioSystem.Instance.SetMusicVolume(value);
        }

        public void SetSFXVolume(float value)
        {
            AudioSystem.Instance.SetSFXVolume(value);
        }

        public void SetUIVolume(float value)
        {
            AudioSystem.Instance.SetUIVolume(value);
        }
    }
}