using UnityEngine;
using Generic.System;

public class SettingsMenuController : MonoBehaviour
{
    public void BackToPauseMenu()
    {
        SceneSystem.Instance.SwitchMenuScene(
            "SettingsMenu",
            "PauseMenu"
        );
    }
}