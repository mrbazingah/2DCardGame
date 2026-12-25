using System;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public struct LobbyPlayer : INetworkSerializable, IEquatable<LobbyPlayer>
{
    public ulong clientId;
    public FixedString64Bytes playerName;
    public bool isReady;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref clientId);
        serializer.SerializeValue(ref playerName);
        serializer.SerializeValue(ref isReady);
    }

    public bool Equals(LobbyPlayer other)
    {
        return clientId == other.clientId && playerName.Equals(other.playerName) && isReady == other.isReady;
    }
}

public class LobbyManager : NetworkBehaviour
{
    [Header("Room")]
    [SerializeField] TextMeshProUGUI codeDisplayText;
    [SerializeField] TextMeshProUGUI playerCountText;
    [SerializeField] string gameSceneName;
    [SerializeField] int minPlayers = 2;
    [Header("Settings")]
    [SerializeField] TMP_InputField cardsPerPlayerField;
    [SerializeField] Toggle canChanceToggle;
    [SerializeField] int defaultCardsPerPlayer = 3;
    [SerializeField] int maxCardsPerPlayer = 20;
    [SerializeField] bool defaultCanChance = true;
    [Header("Buttons")]
    [SerializeField] Button startButton;
    [SerializeField] TextMeshProUGUI readyButtonText;
    [Header("Player List")]
    [SerializeField] Transform playerListContainer;
    [SerializeField] TextMeshProUGUI playerEntryPrefab;
    [SerializeField] Color readyColor = Color.green;
    [SerializeField] Color notReadyColor = Color.white;

    const int maxNameLength = 20;

    NetworkList<LobbyPlayer> players;
    NetworkVariable<int> cardsPerPlayer = new NetworkVariable<int>();
    NetworkVariable<bool> canChance = new NetworkVariable<bool>();

    readonly List<TextMeshProUGUI> playerEntries = new List<TextMeshProUGUI>();

    void Awake()
    {
        // NetworkList has to be created before the object spawns
        players = new NetworkList<LobbyPlayer>();
    }

    void Start()
    {
        RelayManager relayManager = FindFirstObjectByType<RelayManager>();
        if (relayManager != null)
        {
            codeDisplayText.text = relayManager.JoinCode;
        }
    }

    public override void OnNetworkSpawn()
    {
        players.OnListChanged += OnPlayersChanged;
        cardsPerPlayer.OnValueChanged += OnCardsPerPlayerChanged;
        canChance.OnValueChanged += OnCanChanceChanged;

        if (IsServer)
        {
            cardsPerPlayer.Value = defaultCardsPerPlayer;
            canChance.Value = defaultCanChance;

            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
        }

        // Only the host can change settings
        cardsPerPlayerField.interactable = IsServer;
        canChanceToggle.interactable = IsServer;
        startButton.gameObject.SetActive(IsServer);

        OnCardsPerPlayerChanged(0, cardsPerPlayer.Value);
        OnCanChanceChanged(false, canChance.Value);
        RefreshPlayerList();

        JoinLobbyServerRpc(PlayerPrefs.GetString("DisplayName"));
    }

    public override void OnNetworkDespawn()
    {
        players.OnListChanged -= OnPlayersChanged;
        cardsPerPlayer.OnValueChanged -= OnCardsPerPlayerChanged;
        canChance.OnValueChanged -= OnCanChanceChanged;

        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    #region Players
    [Rpc(SendTo.Server)]
    void JoinLobbyServerRpc(string playerName, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;
        if (GetPlayerIndex(senderId) != -1) { return; }

        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = "Player " + (players.Count + 1);
        }
        else if (playerName.Length > maxNameLength)
        {
            playerName = playerName.Substring(0, maxNameLength);
        }

        players.Add(new LobbyPlayer { clientId = senderId, playerName = playerName, isReady = false });

        // The player object follows the player into the game scene, so the name does too
        NetworkObject playerObject = NetworkManager.ConnectedClients[senderId].PlayerObject;
        if (playerObject != null && playerObject.TryGetComponent(out NetworkPlayer networkPlayer))
        {
            networkPlayer.SetPlayerName(playerName);
        }
    }

    void OnClientDisconnected(ulong clientId)
    {
        if (NetworkManager.ShutdownInProgress) { return; }

        int index = GetPlayerIndex(clientId);
        if (index != -1)
        {
            players.RemoveAt(index);
        }
    }

    int GetPlayerIndex(ulong clientId)
    {
        for (int i = 0; i < players.Count; i++)
        {
            if (players[i].clientId == clientId) { return i; }
        }

        return -1;
    }

    void OnPlayersChanged(NetworkListEvent<LobbyPlayer> changeEvent)
    {
        RefreshPlayerList();
    }

    void RefreshPlayerList()
    {
        foreach (TextMeshProUGUI entry in playerEntries)
        {
            Destroy(entry.gameObject);
        }
        playerEntries.Clear();

        int readyCount = 0;
        bool localIsReady = false;

        for (int i = 0; i < players.Count; i++)
        {
            LobbyPlayer player = players[i];

            TextMeshProUGUI entry = Instantiate(playerEntryPrefab, playerListContainer);
            entry.text = player.playerName.ToString();
            entry.color = player.isReady ? readyColor : notReadyColor;
            playerEntries.Add(entry);

            if (player.isReady) { readyCount++; }
            if (player.clientId == NetworkManager.LocalClientId) { localIsReady = player.isReady; }
        }

        playerCountText.text = readyCount + "/" + players.Count + " ready";
        readyButtonText.text = localIsReady ? "Unready" : "Ready";
        startButton.interactable = CanStartGame();
    }
    #endregion

    #region Ready
    public void OnReadyClicked()
    {
        ToggleReadyServerRpc();
    }

    [Rpc(SendTo.Server)]
    void ToggleReadyServerRpc(RpcParams rpcParams = default)
    {
        int index = GetPlayerIndex(rpcParams.Receive.SenderClientId);
        if (index == -1) { return; }

        LobbyPlayer player = players[index];
        player.isReady = !player.isReady;
        players[index] = player;
    }

    void UnreadyAll()
    {
        for (int i = 0; i < players.Count; i++)
        {
            if (!players[i].isReady) { continue; }

            LobbyPlayer player = players[i];
            player.isReady = false;
            players[i] = player;
        }
    }

    bool CanStartGame()
    {
        if (players.Count < minPlayers) { return false; }

        for (int i = 0; i < players.Count; i++)
        {
            if (!players[i].isReady) { return false; }
        }

        return true;
    }
    #endregion

    #region Settings
    // Hook to the input field's On End Edit event
    public void OnCardsPerPlayerEdited(string text)
    {
        if (!IsServer) { return; }

        int.TryParse(text, out int number);
        number = number <= 0 ? defaultCardsPerPlayer : Mathf.Min(number, maxCardsPerPlayer);

        // Always rewrite the field, the value may have been clamped
        cardsPerPlayerField.SetTextWithoutNotify(number.ToString());

        if (number == cardsPerPlayer.Value) { return; }

        cardsPerPlayer.Value = number;
        UnreadyAll();
    }

    // Hook to the toggle's On Value Changed event
    public void OnCanChanceToggled(bool isOn)
    {
        if (!IsServer || isOn == canChance.Value) { return; }

        canChance.Value = isOn;
        UnreadyAll();
    }

    void OnCardsPerPlayerChanged(int previous, int current)
    {
        cardsPerPlayerField.SetTextWithoutNotify(current.ToString());
    }

    void OnCanChanceChanged(bool previous, bool current)
    {
        canChanceToggle.SetIsOnWithoutNotify(current);
    }
    #endregion

    #region Start and Leave
    public void OnStartClicked()
    {
        if (!IsServer || !CanStartGame()) { return; }

        // Only the host runs the rules, so only the host needs the settings in the game scene
        MatchSettings.CardsPerPlayer = cardsPerPlayer.Value;
        MatchSettings.CanChance = canChance.Value;

        NetworkManager.SceneManager.LoadScene(gameSceneName, LoadSceneMode.Single);
    }

    public void OnLeaveClicked()
    {
        ConnectionManager.Instance.LeaveGame(ConnectionManager.Instance.mainMenuSceneName);
    }
    #endregion
}
