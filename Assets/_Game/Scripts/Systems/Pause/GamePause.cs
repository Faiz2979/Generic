using UnityEngine;
using UnityEngine.InputSystem;
using Generic.System;
using Generic.UI;
using UnityEngine.SceneManagement;

public class GamePause : MonoBehaviour
{
    private InputSystem_Actions _inputActions;
    private InputAction _pauseAction;

    private void Awake()
    {
        if (PauseFlowController.Instance == null)
        {
            Debug.LogError(
                "PauseFlowController is not available.",
                this
            );
            return;
        }

        _inputActions = new InputSystem_Actions();
    }

    private void OnEnable()
    {
        if (_inputActions == null)
            return;

        _pauseAction = _inputActions.UI.Pause;
        _pauseAction.performed += OnPausePerformed;
        _pauseAction.Enable();
    }

    private void OnDisable()
    {
        if (_pauseAction == null)
            return;

        _pauseAction.performed -= OnPausePerformed;
        _pauseAction.Disable();
    }

    private void OnPausePerformed(InputAction.CallbackContext context)
    {
        OpenPauseMenu();
    }

    public void OpenPauseMenu()
    {
        if (!PauseFlowController.Instance.BeginPauseSession())
            return;

        if (SceneManager.GetSceneByName("SettingsMenu").isLoaded)
        {
            PauseFlowController.Instance.EndPauseSession();

            SceneSystem.Instance.UnloadMenuScene("SettingsMenu");
            return;
        }

        if (SceneManager.GetSceneByName("PauseMenu").isLoaded)
        {
            PauseFlowController.Instance.EndPauseSession();

            SceneSystem.Instance.UnloadMenuScene("PauseMenu");
            return;
        }

        SceneSystem.Instance.LoadMenuScene("PauseMenu");
    }
}