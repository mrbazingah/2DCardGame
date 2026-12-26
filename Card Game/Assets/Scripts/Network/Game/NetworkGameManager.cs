using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Connects the rules to the network. Holds no rules itself: the host asks SkitGubbeGame
// what happens, then sends each player only what they are allowed to know.
public class NetworkGameManager : NetworkBehaviour
{
    #region Variables
    [Header("Displays")]
    [SerializeField] PlayerDisplay localDisplay;
    [SerializeField] PlayerDisplay opponentDisplay;
    [SerializeField] TableDisplay tableDisplay;
    [SerializeField] float lastPileShowTime = 0.6f;
    [Header("UI")]
    [SerializeField] Button readyButton;
    [SerializeField] TextMeshProUGUI readyButtonText;
    [SerializeField] GameObject endTurnButton;
    [SerializeField] GameObject chanceNotice;
    [SerializeField] GameObject winMenu;
    [SerializeField] TextMeshProUGUI winText;
    [SerializeField] Button rematchButton;
    [SerializeField] TextMeshProUGUI rematchButtonText;

    const int PlayerCount = 2;
    const ulong Nobody = ulong.MaxValue;

    // Everyone may know these
    NetworkVariable<ulong> currentClientId = new NetworkVariable<ulong>(Nobody);
    NetworkVariable<ulong> winnerClientId = new NetworkVariable<ulong>(Nobody);
    NetworkVariable<int> deckCount = new NetworkVariable<int>();
    NetworkVariable<int> rematchCount = new NetworkVariable<int>();
    NetworkList<int> pileCards;

    // Only set on the host, since it knows every hidden card
    SkitGubbeGame game;

    // The rules use player 0 and 1, NGO uses client ids. The index here is the rules' number.
    List<ulong> clientIds;
    HashSet<ulong> rematchClientIds = new HashSet<ulong>();

    List<NetworkPlayer> networkPlayers = new List<NetworkPlayer>();
    bool needsUpdate;
    bool hasNewState;
    float showLastPileUntil;

    // The latest move, so its card can slide from the right place
    ulong lastClientId = Nobody;
    bool lastCardIsFromDeck;
    bool lastPileIsTaken;

    // Shown on the pile before the host has answered, or Hidden if there is none
    int predictedCard = CardDisplay.Hidden;
    bool isWaitingForMove; // An end turn or chance card is on its way, so the next card can't be predicted

    int selectedCard = CardDisplay.Hidden; // The first of the two cards to swap
    bool wantsRematch;

    AudioManager audioManager;
    int shownUnderSideCount;
    #endregion

    void Awake()
    {
        // NetworkList has to be created before the object spawns
        pileCards = new NetworkList<int>();
        audioManager = FindFirstObjectByType<AudioManager>();
    }

    public override void OnNetworkSpawn()
    {
        // The player objects were spawned in the lobby and followed the players here
        networkPlayers.AddRange(FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None));

        foreach (NetworkPlayer player in networkPlayers)
        {
            player.OnPlayerChanged += OnStateChanged;
        }

        currentClientId.OnValueChanged += OnClientIdChanged;
        winnerClientId.OnValueChanged += OnWinnerChanged;
        deckCount.OnValueChanged += OnCountChanged;
        rematchCount.OnValueChanged += OnCountChanged;
        pileCards.OnListChanged += OnPileChanged;

        OnStateChanged();

        if (!IsServer) { return; }
        NetworkManager.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
        NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    public override void OnNetworkDespawn()
    {
        // This player may have the pause menu open when the other one goes back to the lobby
        Time.timeScale = 1f;

        foreach (NetworkPlayer player in networkPlayers)
        {
            if (player != null) { player.OnPlayerChanged -= OnStateChanged; }
        }

        currentClientId.OnValueChanged -= OnClientIdChanged;
        winnerClientId.OnValueChanged -= OnWinnerChanged;
        deckCount.OnValueChanged -= OnCountChanged;
        rematchCount.OnValueChanged -= OnCountChanged;
        pileCards.OnListChanged -= OnPileChanged;

        networkPlayers.Clear();

        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        if (IsServer && NetworkManager != null && NetworkManager.SceneManager != null)
        {
            NetworkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
        }
    }

    #region Input
    void Update()
    {
        if (!IsSpawned || Time.timeScale == 0f) { return; }

        Vector2 mousePosition = Camera.main.ScreenToWorldPoint(Mouse.current.position.ReadValue());
        localDisplay.HoverCardAt(mousePosition); // Only local, the opponent does not see it

        if (!InputManager.Instance.GetPlayerInput().actions["Interact"].WasPressedThisFrame()) { return; }

        int card = localDisplay.GetCardAt(mousePosition);

        if (IsSwapPhase())
        {
            SelectCard(card);
            return;
        }

        // Only saves pointless requests. The host checks whose turn it is anyway.
        if (currentClientId.Value != NetworkManager.LocalClientId || predictedCard != CardDisplay.Hidden) { return; }

        int underSideIndex = localDisplay.GetUnderSideIndexAt(mousePosition);

        if (card != CardDisplay.Hidden) { PlayCard(card); }
        else if (underSideIndex != -1) { PlayUnderSideCardServerRpc(underSideIndex, GetLocalPlayer().GetUnderSideCount()); }
    }

    void PlayCard(int card)
    {
        if (CanPredict(card)) { ShowPredictedCard(card); }
        PlayCardServerRpc(card);
    }

    // The host gets its answer right away, so only the other player has to guess
    bool CanPredict(int card)
    {
        if (IsServer || isWaitingForMove) { return false; }

        NetworkPlayer player = GetLocalPlayer();
        List<int> playableCards = GetPlayableCards(player);

        // If nothing can be played, the card goes on the pile before the pile is picked up
        return GetCardsToPlay(player).Contains(card) && (playableCards.Count == 0 || playableCards.Contains(card));
    }

    // Moves the card before the host has answered, so the player does not feel the delay.
    // Only for looks. The host still decides, and answers with ShowMoveRpc or RefuseCardRpc.
    void ShowPredictedCard(int card)
    {
        FinishShowingLastPile();

        predictedCard = card;
        lastClientId = NetworkManager.LocalClientId;
        lastCardIsFromDeck = false;
        lastPileIsTaken = false;

        List<int> pile = ToList(pileCards);
        pile.Add(card);
        ShowPile(pile);
    }

    NetworkPlayer GetLocalPlayer()
    {
        return networkPlayers.Find(player => player.IsOwner);
    }

    // Selecting is only local. The host hears about it when there are two cards to swap.
    void SelectCard(int card)
    {
        NetworkPlayer player = GetLocalPlayer();
        if (card == CardDisplay.Hidden || !player.GetCanSwap()) { return; }

        List<int> overSideCards = ToList(player.GetOverSideCards());
        bool isOverSide = overSideCards.Contains(card);

        // Two cards from the same place can't be swapped, so the new one is selected instead
        if (selectedCard == CardDisplay.Hidden || overSideCards.Contains(selectedCard) == isOverSide)
        {
            selectedCard = card;
        }
        else
        {
            SwapCardsServerRpc(isOverSide ? selectedCard : card, isOverSide ? card : selectedCard);
            selectedCard = CardDisplay.Hidden;
            audioManager.PlayCardSFX(); // Only for the one swapping, like in singleplayer
        }

        needsUpdate = true;
    }

    public void OnReadyClicked()
    {
        selectedCard = CardDisplay.Hidden;
        ReadyServerRpc();
    }

    public void OnRematchClicked()
    {
        wantsRematch = true;
        needsUpdate = true;
        RematchServerRpc();
    }

    public void OnLobbyClicked()
    {
        ReturnToLobbyServerRpc();
    }

    public void OnEndTurnClicked()
    {
        isWaitingForMove = true;
        EndTurnServerRpc();
    }

    public void OnDeckClicked()
    {
        isWaitingForMove = GetLocalPlayer().GetCanChance();
        PlayChanceCardServerRpc();
    }
    #endregion

    #region Server
    // Runs when every player has loaded the scene, so nobody misses the start
    void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> completed, List<ulong> timedOut)
    {
        if (game != null) { return; }

        clientIds = NetworkManager.ConnectedClientsIds.ToList();
        if (clientIds.Count != PlayerCount)
        {
            OnOpponentLeft(); // Someone left while the scene was loading
            return;
        }

        StartMatch();
    }

    // A rematch only needs a new game. The new state replaces the old one on every screen.
    void StartMatch()
    {
        rematchClientIds.Clear();
        rematchCount.Value = 0;

        // Player 0 begins on a tie, so the host should not always be player 0
        if (Random.Range(0, 2) == 0) { clientIds.Reverse(); }

        game = new SkitGubbeGame(MatchSettings.CardsPerPlayer, MatchSettings.CanChance, new System.Random());
        SendState();
    }

    void OnClientDisconnected(ulong clientId)
    {
        // Everyone disconnects when the host itself leaves. Before the deal, OnLoadEventCompleted checks it.
        if (NetworkManager.ShutdownInProgress || game == null || !clientIds.Contains(clientId)) { return; }
        OnOpponentLeft();
    }

    // Clients already get the same treatment from ConnectionManager when the host leaves
    void OnOpponentLeft()
    {
        game = null; // No more moves, there is nobody to send them to
        ConnectionManager.Instance.Abort("The other player left or the connection was lost.");
    }

    void SendState()
    {
        currentClientId.Value = GetClientId(game.GetCurrentPlayer());
        winnerClientId.Value = GetClientId(game.GetWinner());
        deckCount.Value = game.GetDeck().Count;
        NetworkPlayer.SyncList(pileCards, game.GetPile());

        for (int i = 0; i < clientIds.Count; i++)
        {
            NetworkPlayer player = NetworkManager.ConnectedClients[clientIds[i]].PlayerObject.GetComponent<NetworkPlayer>();
            player.SetCards(game.GetHand(i), game.GetOverSideCards(i), game.GetUnderSideCards(i).Count);
            player.SetOptions(game.CanEndTurn(i), game.CanChance(i), game.CanSwap(i));
        }
    }

    ulong GetClientId(int player)
    {
        return player == -1 ? Nobody : clientIds[player];
    }
    #endregion

    #region Requests
    // Clients only ask. The rules decide, and return false if the move isn't allowed.

    [Rpc(SendTo.Server)]
    void SwapCardsServerRpc(int handCard, int overSideCard, RpcParams rpcParams = default)
    {
        if (game == null || !game.SwapCards(GetPlayer(rpcParams), handCard, overSideCard)) { return; }
        SendState();
    }

    [Rpc(SendTo.Server)]
    void ReadyServerRpc(RpcParams rpcParams = default)
    {
        if (game == null || !game.SetReady(GetPlayer(rpcParams))) { return; }
        SendState();
    }

    [Rpc(SendTo.Server)]
    void PlayCardServerRpc(int card, RpcParams rpcParams = default)
    {
        if (game == null) { return; }

        // Like in singleplayer, clicking a card picks up the pile if nothing can be played
        int player = GetPlayer(rpcParams);
        bool wasAllowed = game.PlayCard(player, card) || game.PickUpPile(player, card);
        if (!wasAllowed) { RefuseCardRpc(card, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp)); }

        FinishMove(wasAllowed, rpcParams);
    }

    [Rpc(SendTo.Server)]
    void PlayUnderSideCardServerRpc(int index, int seenCount, RpcParams rpcParams = default)
    {
        if (game == null) { return; }

        int player = GetPlayer(rpcParams);
        if (player == -1) { return; }

        // The second click of a double click was made before the player saw that the first card was gone.
        // Without this it would play whichever card has that index now.
        if (seenCount != game.GetUnderSideCards(player).Count) { return; }

        FinishMove(game.PlayUnderSideCard(player, index), rpcParams);
    }

    [Rpc(SendTo.Server)]
    void PlayChanceCardServerRpc(RpcParams rpcParams = default)
    {
        if (game == null) { return; }
        FinishMove(game.PlayChanceCard(GetPlayer(rpcParams)), rpcParams, true);
    }

    [Rpc(SendTo.Server)]
    void EndTurnServerRpc(RpcParams rpcParams = default)
    {
        if (game == null) { return; }
        FinishMove(game.EndTurn(GetPlayer(rpcParams)), rpcParams);
    }

    [Rpc(SendTo.Server)]
    void RematchServerRpc(RpcParams rpcParams = default)
    {
        if (game == null || game.GetWinner() == -1 || GetPlayer(rpcParams) == -1) { return; }

        // A set, so one player clicking twice does not count as two
        rematchClientIds.Add(rpcParams.Receive.SenderClientId);
        rematchCount.Value = rematchClientIds.Count;

        if (rematchClientIds.Count == PlayerCount) { StartMatch(); }
    }

    // One player is enough, since a rematch needs both anyway
    [Rpc(SendTo.Server)]
    void ReturnToLobbyServerRpc(RpcParams rpcParams = default)
    {
        if (game == null || game.GetWinner() == -1 || GetPlayer(rpcParams) == -1) { return; }

        game = null; // No more moves, and a second click does nothing

        // The player objects follow along, so the next match would otherwise start by showing the old cards
        foreach (NetworkPlayer player in networkPlayers)
        {
            player.SetCards(new List<int>(), new List<int>(), 0);
            player.SetOptions(false, false, false);
        }

        // The scene that hosting starts in is the lobby
        NetworkManager.SceneManager.LoadScene(ConnectionManager.Instance.gameSceneName, LoadSceneMode.Single);
    }

    // Never trust the client to say who it is. An unknown sender becomes -1, which the rules refuse.
    int GetPlayer(RpcParams rpcParams)
    {
        return clientIds.IndexOf(rpcParams.Receive.SenderClientId);
    }

    void FinishMove(bool wasAllowed, RpcParams rpcParams, bool isFromDeck = false)
    {
        if (!wasAllowed) { return; }

        // Discarded or taken, so the new state would never show the last card
        int[] lastPile = game.GetPile().Count == 0 ? game.GetLastPile().ToArray() : new int[0];
        bool isTaken = lastPile.Length > 0 && game.GetHand(GetPlayer(rpcParams)).Contains(lastPile[lastPile.Length - 1]);

        ShowMoveRpc(rpcParams.Receive.SenderClientId, isFromDeck, isTaken, lastPile);
        SendState();
    }
    #endregion

    #region Change Events
    void OnStateChanged()
    {
        needsUpdate = true;
        hasNewState = true;
    }

    void OnClientIdChanged(ulong previous, ulong current)
    {
        OnStateChanged();
    }

    // Each player saves their own result. A match that someone leaves has no winner, so it does not count.
    void OnWinnerChanged(ulong previous, ulong current)
    {
        OnStateChanged();
        if (current != Nobody) { Statistics.SaveResult(Statistics.Multiplayer, current == NetworkManager.LocalClientId); }
    }

    void OnCountChanged(int previous, int current)
    {
        OnStateChanged();
    }

    void OnPileChanged(NetworkListEvent<int> changeEvent)
    {
        OnStateChanged();
    }
    #endregion

    #region Showing the State
    // Tells everyone what happened, so the cards can slide from the right place. The sliding itself is only local.
    // Only the host may send this, otherwise a client could show made up cards.
    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    void ShowMoveRpc(ulong clientId, bool isFromDeck, bool isTaken, int[] lastPile)
    {
        FinishShowingLastPile(); // The next move may come early

        // The predicted card already lies on the pile. The state after this move arrives later than this message.
        if (predictedCard != CardDisplay.Hidden) { needsUpdate = false; }
        predictedCard = CardDisplay.Hidden;
        isWaitingForMove = false;

        lastClientId = clientId;
        lastCardIsFromDeck = isFromDeck;
        lastPileIsTaken = isTaken;

        if (lastPile.Length == 0) { return; }

        ShowPile(lastPile.ToList()).ForEach(card => card.Discard());
        showLastPileUntil = Time.unscaledTime + lastPileShowTime;
        needsUpdate = true;
        hasNewState = false; // The state after this move arrives later than this message
    }

    // Only to the player who tried. Without a prediction there is nothing to take back.
    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    void RefuseCardRpc(int card, RpcParams rpcParams)
    {
        if (card != predictedCard) { return; }

        // The real state never changed, so showing it again puts the card back in the hand
        predictedCard = CardDisplay.Hidden;
        lastPileIsTaken = true; // Makes it slide from the pile
        needsUpdate = true;
    }

    void FinishShowingLastPile()
    {
        if (!IsShowingLastPile()) { return; }

        showLastPileUntil = 0f;
        ShowCards();
    }

    bool IsShowingLastPile()
    {
        return Time.unscaledTime < showLastPileUntil;
    }

    // One move changes many values, so wait and update the screen once
    void LateUpdate()
    {
        // The state does not have the predicted card yet, and would put it back in the hand
        if (!needsUpdate || predictedCard != CardDisplay.Hidden) { return; }

        // The pile stays where it is until it has been shown long enough
        needsUpdate = IsShowingLastPile();
        if (!needsUpdate) { ShowCards(); }
        else if (hasNewState && !lastPileIsTaken)
        {
            // A discarded pile has nothing to do with the hands, so new cards are drawn right away
            ShowPlayers(new List<CardDisplay>());
            tableDisplay.ShowDeck(deckCount.Value);
        }

        hasNewState = false;
        UpdateUI();
    }

    // Returns the cards that left the pile
    List<CardDisplay> ShowPile(List<int> pile)
    {
        PlayerDisplay playedBy = lastClientId == NetworkManager.LocalClientId ? localDisplay : opponentDisplay;
        int previousTopCard = tableDisplay.GetTopCard();
        List<CardDisplay> removedCards = tableDisplay.ShowTable(pile, deckCount.Value, lastCardIsFromDeck ? null : playedBy);

        PlaySounds(pile, previousTopCard, removedCards.Count > 0);
        return removedCards;
    }

    // Each client plays its own sounds from what changed on its screen, so nothing extra is sent
    void PlaySounds(List<int> pile, int previousTopCard, bool pileWasRemoved)
    {
        // Players only get under side cards when the cards are dealt. The deck can't tell, it is empty with 20 cards each.
        int underSideCount = networkPlayers.Where(player => player != null).Sum(player => player.GetUnderSideCount());
        bool wasDealt = underSideCount > shownUnderSideCount;
        shownUnderSideCount = underSideCount;
        if (wasDealt || pileWasRemoved) { audioManager.PlayShufflingSFX(); }

        if (pile.Count == 0 || pile[pile.Count - 1] == previousTopCard) { return; }

        // Like in singleplayer, a card that did not fit only makes the sound of picking up the pile
        List<int> pileBefore = pile.GetRange(0, pile.Count - 1);
        if (lastCardIsFromDeck || SkitGubbeGame.CanPlay(pile[pile.Count - 1], pileBefore, false)) { audioManager.PlayCardSFX(); }
    }

    void ShowCards()
    {
        ShowPlayers(ShowPile(ToList(pileCards)));
    }

    // The removed cards are the ones that just left the pile
    void ShowPlayers(List<CardDisplay> removedCards)
    {
        foreach (NetworkPlayer player in networkPlayers)
        {
            if (player == null) { continue; }

            PlayerDisplay display = player.IsOwner ? localDisplay : opponentDisplay;
            bool isTurn = IsSwapPhase() || currentClientId.Value == player.OwnerClientId;
            bool tookPile = lastPileIsTaken && lastClientId == player.OwnerClientId;

            List<CardDisplay> freeCards = tookPile ? removedCards : new List<CardDisplay>();
            display.ShowCards(GetVisibleHand(player), ToList(player.GetOverSideCards()), player.GetUnderSideCount(), isTurn, freeCards, tableDisplay.GetDeckPosition());

            if (!tookPile) { freeCards.ForEach(card => card.Discard()); }
        }

        // Nobody took these
        removedCards.ForEach(card => card.Discard());
    }

    void UpdateUI()
    {
        foreach (NetworkPlayer player in networkPlayers)
        {
            if (player == null) { continue; }

            (player.IsOwner ? localDisplay : opponentDisplay).ShowName(player.GetPlayerName());

            if (player.IsOwner)
            {
                endTurnButton.SetActive(player.GetCanEndTurn());
                chanceNotice.SetActive(player.GetCanChance());

                localDisplay.HighlightCard(selectedCard);
                localDisplay.DarkenHand(GetPlayableCards(player));
                readyButton.gameObject.SetActive(IsSwapPhase());
                readyButton.interactable = player.GetCanSwap();
                readyButtonText.text = player.GetCanSwap() ? "Ready" : "Waiting";
            }
        }

        UpdateWinMenu();
    }

    void UpdateWinMenu()
    {
        bool hasWinner = winnerClientId.Value != Nobody;
        if (!hasWinner) { wantsRematch = false; }

        winMenu.SetActive(hasWinner);
        winText.text = winnerClientId.Value == NetworkManager.LocalClientId ? "You Win!" : "You Lose!";
        rematchButton.interactable = !wantsRematch;
        rematchButtonText.text = rematchCount.Value == 0 ? "Rematch" : "Rematch " + rematchCount.Value + "/" + PlayerCount;
    }

    // Nobody has the turn before the start or after a win
    bool IsSwapPhase()
    {
        return currentClientId.Value == Nobody && winnerClientId.Value == Nobody;
    }

    // Only for looks, the host checks every card anyway. Before the start they are all bright.
    List<int> GetPlayableCards(NetworkPlayer player)
    {
        List<int> cards = GetCardsToPlay(player);
        if (IsSwapPhase()) { return cards; }
        if (currentClientId.Value != player.OwnerClientId) { return new List<int>(); }

        List<int> pile = ToList(pileCards);
        return cards.Where(card => SkitGubbeGame.CanPlay(card, pile, player.GetCanEndTurn())).ToList();
    }

    // The over side cards are used when the hand is empty, like in the rules
    List<int> GetCardsToPlay(NetworkPlayer player)
    {
        return ToList(player.GetHandCards().Count > 0 ? player.GetHandCards() : player.GetOverSideCards());
    }

    // The host can read every hand, so check the owner and not if the cards are there
    List<int> GetVisibleHand(NetworkPlayer player)
    {
        if (!player.IsOwner) { return Enumerable.Repeat(CardDisplay.Hidden, player.GetHandCount()).ToList(); }

        return ToList(player.GetHandCards()).OrderBy(SkitGubbeGame.GetCardValue).ToList();
    }

    List<int> ToList(NetworkList<int> networkList)
    {
        List<int> list = new List<int>();
        foreach (int card in networkList) { list.Add(card); }
        return list;
    }
    #endregion
}
