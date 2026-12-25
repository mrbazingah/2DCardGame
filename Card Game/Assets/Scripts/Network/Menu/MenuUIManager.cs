using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class MenuUIManager : MonoBehaviour
{
    [SerializeField] GameObject codePanel;
    [SerializeField] TMP_InputField codeInputField;

    void Start()
    {
        codeInputField.onValidateInput += ValidateCodeCharacter;
        OnExitClicked();
    }

    // Runs for every typed or pasted character. Replaces the field's own validation,
    // so it also has to keep out anything that isn't a letter or number.
    char ValidateCodeCharacter(string text, int charIndex, char addedChar)
    {
        char upper = char.ToUpperInvariant(addedChar);
        bool isValid = (upper >= 'A' && upper <= 'Z') || (upper >= '0' && upper <= '9');

        return isValid ? upper : '\0';
    }

    public void OnHostButtonClicked()
    {
        ConnectionManager.Instance.HostGame();
    }

    public void OnJoinButtonClicked()
    {
        codePanel.SetActive(true);
    }

    public void OnEnter(InputValue value)
    {
        OnCodeSubmitButtonClicked();
    }

    public void OnCodeSubmitButtonClicked()
    {
        string code = codeInputField.text;
        if (!string.IsNullOrEmpty(code))
        {
            ConnectionManager.Instance.JoinGame(code);
        }
        else
        {
            Debug.LogWarning("Room code is empty. Please enter a valid code.");
        }
    }

    public void OnExitClicked()
    {
        codePanel.SetActive(false);
    }
}
