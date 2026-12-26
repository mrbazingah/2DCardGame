using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ConnectionManager : MonoBehaviour
{
    public static ConnectionManager Instance { get; private set; }

    [Header("Connection")]
    [field: SerializeField] public string gameSceneName { get; private set; }
    [field: SerializeField] public string mainMenuSceneName { get; private set; }
    [SerializeField] int maxConnections;

    [Header("Error UI")]
    [SerializeField] GameObject errorMessageObject;
    [SerializeField] TextMeshProUGUI errorMessageText;

    [Header("Loading Screen UI")]
    [SerializeField] GameObject loadingScreenObject;
    [SerializeField] TextMeshProUGUI loadingScreenText;
    [SerializeField] float textDelay;

    bool isConnecting;
    bool isLeaving;
    bool loadingScreenOpen;
    bool isHosting;

    RelayManager relayManager;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    void Start()
    {
        relayManager = GetComponent<RelayManager>();

        TryInitializeRelay();

        if (NetworkManager.Singleton)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }

        errorMessageObject.SetActive(false);
        loadingScreenObject.SetActive(false);
    }

    async void TryInitializeRelay()
    {
        try
        {
            await relayManager.InitializeAsync();
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to initialize relay: " + e);
        }
    }

    public void HostGame()
    {
        if (isConnecting || !NetworkManager.Singleton) { return; }

        isHosting = true;
        isConnecting = true;

        SetLoadingScreenActive(true);
        TryHostGame();
    }

    async void TryHostGame()
    {
        try
        {
            await HostGameAsync();
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to host game: " + e);
            Abort("Unable to start the room. Please try again.");
        }
    }

    async Task HostGameAsync()
    {
        await relayManager.InitializeAsync();

        string code = await relayManager.CreateRelayAsync(maxConnections);
        Debug.Log("Join code: " + code);

        await LoadSceneWithScreenAsync(gameSceneName);

        if (!NetworkManager.Singleton.StartHost())
        {
            Debug.LogError("Failed to start host.");
            isHosting = false;

            Abort("Unable to start the room. Please try again.");
        }
    }

    public void JoinGame(string roomCode)
    {
        if (isConnecting || !NetworkManager.Singleton) { return; }

        isHosting = false;
        isConnecting = true;

        SetLoadingScreenActive(true);
        TryJoinGame(roomCode);
    }

    async void TryJoinGame(string roomCode)
    {
        try
        {
            await JoinGameAsync(roomCode);
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to join game: " + e);
            Abort("Room doesn't exist or is already filled. Unable to join.");
        }
    }

    async Task JoinGameAsync(string roomCode)
    {
        await relayManager.InitializeAsync();
        await relayManager.JoinRelayAsync(roomCode);

        if (!NetworkManager.Singleton.StartClient())
        {
            Debug.LogError("Failed to start client.");
            Abort("Unable to join the room. Please try again.");
        }
    }

    // Shows why, and goes back to the main menu
    public void Abort(string message)
    {
        ShowErrorMessage(message);

        isConnecting = false;
        LeaveGame(mainMenuSceneName);
    }

    public async void LeaveGame(string sceneName = null)
    {
        if (isLeaving) { return; }

        isLeaving = true;

        // The game may have been paused, which would freeze the menu too
        Time.timeScale = 1f;

        try
        {
            // If Network Manager still exists, shut it down and wait for it to finish before loading the scene
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.Shutdown();

                while (NetworkManager.Singleton != null && NetworkManager.Singleton.ShutdownInProgress)
                {
                    await Task.Yield();
                }
            }

            if (sceneName != null && SceneManager.GetActiveScene().name != sceneName)
            {
                await LoadSceneWithScreenAsync(sceneName);
            }
            else
            {
                // If no scene is specified, just hide the loading screen after shutdown
                SetLoadingScreenActive(false);
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to leave game: " + e);
        }
        finally
        {
            isLeaving = false;
        }
    }

    void ShowErrorMessage(string message)
    {
        errorMessageText.text = message;
        errorMessageObject.SetActive(true);
    }

    public void CloseErrorMessage()
    {
        errorMessageObject.SetActive(false);
    }

    async Task LoadSceneWithScreenAsync(string sceneName)
    {
        SetLoadingScreenActive(true);

        try
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName);

            if (load == null)
            {
                throw new Exception("Failed to load scene: " + sceneName);
            }

            while (!load.isDone)
            {
                await Task.Yield();
            }
        }
        finally
        {
            SetLoadingScreenActive(false);
        }
    }

    void SetLoadingScreenActive(bool isOpen)
    {
        loadingScreenObject.SetActive(isOpen);   

        if (!loadingScreenOpen && isOpen)
        {
            loadingScreenOpen = isOpen;
            StartCoroutine(LoadingScreenRoutine());
        }

        loadingScreenOpen = isOpen;
    }

    IEnumerator LoadingScreenRoutine()
    {
        while (loadingScreenOpen)
        {
            string[] dots = { "", ".", "..", "..." };
            foreach (string dot in dots)
            {
                string message;
                if (!isConnecting)
                {
                    message = "Loading";
                }
                else
                {
                    message = isHosting ? "Starting host" : "Connecting";
                }

                loadingScreenText.text = message + dot;
                yield return new WaitForSeconds(textDelay);
            }
        }
    }

    void OnClientConnected(ulong clientId)
    {
        if (clientId != NetworkManager.Singleton.LocalClientId) { return; }

        isConnecting = false;
        SetLoadingScreenActive(false);
    }

    void OnClientDisconnected(ulong clientId)
    {
        if (isLeaving) { return; }

        if (NetworkManager.Singleton.IsServer) { return; }

        Abort(isConnecting ? "Unable to join the room. Please try again." : "The host left or the connection was lost.");
    }

    // Relay doesn't count the host as a connection
    public int GetMaxPlayers()
    {
        return maxConnections + 1;
    }

    void OnDestroy()
    {
        if (!NetworkManager.Singleton) { return; }

        NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
    }
}