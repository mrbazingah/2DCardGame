using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

public class GameManager : MonoBehaviour
{
    #region Variables
    [SerializeField] int playerCount = 1;
    [SerializeField] int turn = 1;
    [SerializeField] TextMeshProUGUI winText;
    [FormerlySerializedAs("scoreText")]
    [SerializeField] TextMeshProUGUI winStreakText;
    [SerializeField] GameObject pauseMenu, winMenu;

    bool gameHasStarted;
    bool winner;
    bool isOpen;

    PlayerHand playerHand;
    AIHand aiHand;
    PlayerInput playerInput;
    InputAction pauseAction;
    #endregion

    void Awake()
    {
        aiHand = FindFirstObjectByType<AIHand>();
        playerHand = FindFirstObjectByType<PlayerHand>();
        playerInput = GetComponent<PlayerInput>();
    }

    void Start()
    {
        winMenu.gameObject.SetActive(false);
        pauseMenu.gameObject.SetActive(false);
    }

    void Update()
    {
        if (playerInput == null || pauseAction == null)
        {
            playerInput = InputManager.Instance.GetPlayerInput();
            pauseAction = playerInput.actions.FindAction("Return");
        }

        ProcessPauseMenu();
    }

    #region Game Start
    public void StartGame(GameObject button)
    {
        AsignStartPlayer();
        button.SetActive(false);
        Destroy(button);
        gameHasStarted = true;
    }

    public void AsignStartPlayer()
    {
        List<GameObject> playerCards = playerHand.GetCurrentCards();
        int playerLowest = 20;

        for (int i = 0; i < playerCards.Count; i++)
        {
            int value = playerCards[i].GetComponent<Card>().GetValue();
            if (value < playerLowest && value != 2 && value != 10)
            {
                playerLowest = value;
            }
        }

        List<GameObject> aiCards = aiHand.GetCurrentCards();
        int aiLowest = 20;

        for (int i = 0; i < aiCards.Count; i++)
        {
            int value = aiCards[i].GetComponent<Card>().GetValue();
            if (value < aiLowest && value != 2 && value != 10)
            {
                aiLowest = value;
            }
        }

        if (playerLowest > aiLowest)
        {
            aiHand.SetTurnNumber(1);
            playerHand.SetTurnNumber(2);
        }
        else
        {
            playerHand.SetTurnNumber(1);
            aiHand.SetTurnNumber(2);
        }
    }
    #endregion

    #region PauseMenu
    void ProcessPauseMenu()
    {
        if (pauseAction.WasPressedThisFrame())
        {
            if (!isOpen)
            {
                OpenMenu();
            }
            else
            {
                CloseMenu();
            }
        }

        pauseMenu.SetActive(isOpen);
    }

    public void OpenMenu()
    {
        Time.timeScale = 0f;
        isOpen = true;
    }

    public void CloseMenu()
    {
        Time.timeScale = 1f;
        isOpen = false;
    }
    #endregion

    #region Turn and Win
    public void NextTurn(GameObject lastPlayed)
    {
        if (lastPlayed != null)
        {
            int value = lastPlayed.GetComponent<Card>().GetValue();
            if (value != 10 || value != 2)
            {
                turn++;
                if (turn > 2)
                {
                    turn = 1;
                }
            }
        }
        else
        {
            turn++;
            if (turn > 2)
            {
                turn = 1;
            }
        }
    }

    public IEnumerator ProcessWin(string playerName, bool canWin)
    {
        yield return new WaitForSeconds(0.001f);

        if (!winner && playerHand != null)
        {
            if (canWin && playerHand.GetCurrentCards().Count == 0)
            {
                ShowResult(true);
            }
            else if (canWin && aiHand.GetCurrentCards().Count == 0)
            {
                ShowResult(false);
            }

            if (winner)
            {
                winText.text = playerName + " Wins!";
            }
        }
    }

    void ShowResult(bool playerWon)
    {
        winner = true;
        winMenu.gameObject.SetActive(true);

        Statistics.SaveResult(Statistics.Singleplayer, playerWon);
        winStreakText.text = "Win Streak: " + Statistics.GetWinStreak(Statistics.Singleplayer);
    }

    public void RestartGame()
    {
        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        SceneManager.LoadScene(sceneIndex);
    }
    #endregion

    #region Gets
    public int GetPlayerCount()
    {
        return playerCount;
    }

    public int GetTurn()
    {
        return turn;
    }

    public bool GetWinner()
    {
        return winner;
    }

    public bool GetGameHasStarted()
    {
        return gameHasStarted;
    }
    #endregion
}
