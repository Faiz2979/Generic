

using Generic.System;
using UnityEngine;

public class AudioTest : MonoBehaviour {
    public void PlaySound()
    {
        AudioSystem.Instance.PlaySFX("bullet-parry");
    }
}