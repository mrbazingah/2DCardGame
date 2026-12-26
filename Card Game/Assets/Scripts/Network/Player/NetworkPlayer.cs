using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;

// What each client is allowed to know about one player.
// Holds no rules: the host decides what happens and pushes the result with SetCards.
// Cards are ids from 0 to 51, the same order as cardSprites in CardGenerator.
public class NetworkPlayer : NetworkBehaviour
{
    // Raised when anything below changes. One move can raise it several times.
    public event Action OnPlayerChanged;

    NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>();

    // Everyone sees how many hand cards a player has, but only the owner receives which ones
    NetworkVariable<int> handCount = new NetworkVariable<int>();
    NetworkList<int> handCards;

    NetworkList<int> overSideCards;

    // The under side cards are unknown to everyone, even their owner, so only the count is sent
    NetworkVariable<int> underSideCount = new NetworkVariable<int>();

    // Only for the owner. The opponent could otherwise see that this player has nothing to play.
    NetworkVariable<bool> canEndTurn = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Owner);
    NetworkVariable<bool> canChance = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Owner);
    NetworkVariable<bool> canSwap = new NetworkVariable<bool>(false, NetworkVariableReadPermission.Owner);

    void Awake()
    {
        handCards = new NetworkList<int>(null, NetworkVariableReadPermission.Owner);
        overSideCards = new NetworkList<int>();
    }

    public override void OnNetworkSpawn()
    {
        playerName.OnValueChanged += OnNameChanged;
        handCount.OnValueChanged += OnCountChanged;
        underSideCount.OnValueChanged += OnCountChanged;
        canEndTurn.OnValueChanged += OnOptionChanged;
        canChance.OnValueChanged += OnOptionChanged;
        canSwap.OnValueChanged += OnOptionChanged;
        handCards.OnListChanged += OnCardsChanged;
        overSideCards.OnListChanged += OnCardsChanged;

        OnPlayerChanged?.Invoke();
    }

    public override void OnNetworkDespawn()
    {
        playerName.OnValueChanged -= OnNameChanged;
        handCount.OnValueChanged -= OnCountChanged;
        underSideCount.OnValueChanged -= OnCountChanged;
        canEndTurn.OnValueChanged -= OnOptionChanged;
        canChance.OnValueChanged -= OnOptionChanged;
        canSwap.OnValueChanged -= OnOptionChanged;
        handCards.OnListChanged -= OnCardsChanged;
        overSideCards.OnListChanged -= OnCardsChanged;
    }

    #region Server
    public void SetPlayerName(string newName)
    {
        if (!IsServer) { return; }
        playerName.Value = newName;
    }

    public void SetCards(List<int> newHand, List<int> newOverSide, int newUnderSideCount)
    {
        if (!IsServer) { return; }

        SyncList(handCards, newHand);
        SyncList(overSideCards, newOverSide);
        handCount.Value = newHand.Count;
        underSideCount.Value = newUnderSideCount;
    }

    public void SetOptions(bool newCanEndTurn, bool newCanChance, bool newCanSwap)
    {
        if (!IsServer) { return; }

        canEndTurn.Value = newCanEndTurn;
        canChance.Value = newCanChance;
        canSwap.Value = newCanSwap;
    }

    // Only sends the cards that were added or removed, instead of the whole list every time
    public static void SyncList(NetworkList<int> list, List<int> cards)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (!cards.Contains(list[i])) { list.RemoveAt(i); }
        }

        for (int i = 0; i < cards.Count; i++)
        {
            if (!list.Contains(cards[i])) { list.Insert(i, cards[i]); }
        }
    }
    #endregion

    #region Change Events
    void OnNameChanged(FixedString64Bytes previous, FixedString64Bytes current)
    {
        OnPlayerChanged?.Invoke();
    }

    void OnCountChanged(int previous, int current)
    {
        OnPlayerChanged?.Invoke();
    }

    void OnOptionChanged(bool previous, bool current)
    {
        OnPlayerChanged?.Invoke();
    }

    void OnCardsChanged(NetworkListEvent<int> changeEvent)
    {
        OnPlayerChanged?.Invoke();
    }
    #endregion

    #region Gets
    public string GetPlayerName()
    {
        return playerName.Value.ToString();
    }

    public int GetHandCount()
    {
        return handCount.Value;
    }

    // Empty on other players' clients. The host can read every hand, so only show it if IsOwner.
    public NetworkList<int> GetHandCards()
    {
        return handCards;
    }

    public NetworkList<int> GetOverSideCards()
    {
        return overSideCards;
    }

    public int GetUnderSideCount()
    {
        return underSideCount.Value;
    }

    // Only right for the owner and the host
    public bool GetCanEndTurn()
    {
        return canEndTurn.Value;
    }

    public bool GetCanChance()
    {
        return canChance.Value;
    }

    public bool GetCanSwap()
    {
        return canSwap.Value;
    }
    #endregion
}
