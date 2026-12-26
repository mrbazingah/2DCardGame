using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneLoader : MonoBehaviour
{
    [SerializeField] Button returnButton;

    PlayerInput playerInput;
    InputAction returnAction;

    public void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;

        // Leaving a multiplayer game has to close the connection too
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            ConnectionManager.Instance.LeaveGame(sceneName);
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    void Update()
    {
        if ((playerInput == null || returnAction == null) && InputManager.Instance != null)
        {
            playerInput = InputManager.Instance.GetPlayerInput();
            returnAction = playerInput.actions.FindAction("Return");
        }

        ReturnWithESC();
    }

    void ReturnWithESC()
    {
        if (returnAction != null && returnAction.WasPressedThisFrame() && returnButton != null)
        {
            returnButton.onClick.Invoke();
        }
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}
