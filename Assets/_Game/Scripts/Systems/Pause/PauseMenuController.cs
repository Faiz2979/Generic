using UnityEngine;
using Generic.System;
using Generic.UI;

public class PauseMenuController : MonoBehaviour
{
    public void ResumeGame()
    {
        PauseFlowController.Instance.EndPauseSession();

        SceneSystem.Instance.UnloadMenuScene("PauseMenu");
    }

    public void OpenSettings()
    {
        SceneSystem.Instance.SwitchMenuScene(
            "PauseMenu",
            "SettingsMenu"
        );
    }
}