using System;
using System.Collections.Generic;

// The real state of one match. Only the host creates one, since it knows every hidden card.
// Cards are ids from 0 to 51, the same order as cardSprites in CardGenerator.
// Players are 0 and 1.
public class SkitGubbeGame
{
    #region Variables
    const int PlayerCount = 2;
    const int DeckSize = 52;
    const int SideCardCount = 3;

    List<int> deck = new List<int>();
    List<int> pile = new List<int>(); // The last card is the top
    List<int> lastPile = new List<int>();
    List<int>[] hands = new List<int>[PlayerCount];
    List<int>[] overSideCards = new List<int>[PlayerCount];
    List<int>[] underSideCards = new List<int>[PlayerCount];

    Random random;
    int cardsPerPlayer;
    bool canChance;
    bool hasStarted;
    bool[] isReady = new bool[PlayerCount];
    int currentPlayer = -1; // -1 before the start and after the game is won
    int winner = -1; // -1 until someone has won
    int valueToFollow; // Set while the player may only play more of this value or end the turn, otherwise 0
    #endregion

    public SkitGubbeGame(int cardsPerPlayer, bool canChance, Random random)
    {
        this.cardsPerPlayer = cardsPerPlayer;
        this.canChance = canChance;
        this.random = random;

        for (int card = 0; card < DeckSize; card++)
        {
            deck.Add(card);
        }

        for (int player = 0; player < PlayerCount; player++)
        {
            hands[player] = DrawCards(cardsPerPlayer);
            underSideCards[player] = DrawCards(SideCardCount);
            overSideCards[player] = DrawCards(SideCardCount);
        }
    }

    #region Deck
    // The deck is never shuffled. Taking a random card each time gives the same result.
    List<int> DrawCards(int amount)
    {
        List<int> cards = new List<int>();

        for (int i = 0; i < amount; i++)
        {
            int index = random.Next(deck.Count);
            cards.Add(deck[index]);
            deck.RemoveAt(index);
        }

        return cards;
    }

    public static int GetCardValue(int card)
    {
        int value = card % 13 + 1;
        return value == 1 ? 14 : value;
    }
    #endregion

    #region Game Start
    // Before the start, until the player is ready
    public bool CanSwap(int player)
    {
        return !hasStarted && player >= 0 && player < PlayerCount && !isReady[player];
    }

    public bool SwapCards(int player, int handCard, int overSideCard)
    {
        if (!CanSwap(player)) { return false; }

        int handIndex = hands[player].IndexOf(handCard);
        int overSideIndex = overSideCards[player].IndexOf(overSideCard);
        if (handIndex == -1 || overSideIndex == -1) { return false; }

        hands[player][handIndex] = overSideCard;
        overSideCards[player][overSideIndex] = handCard;
        return true;
    }

    // The game starts when everyone is ready
    public bool SetReady(int player)
    {
        if (!CanSwap(player)) { return false; }

        isReady[player] = true;
        if (Array.TrueForAll(isReady, ready => ready)) { StartGame(); }
        return true;
    }

    // Separate from the deal, because swapping side cards in between can change who begins
    public void StartGame()
    {
        hasStarted = true;

        // The first player begins on a tie, like in singleplayer
        currentPlayer = GetLowestValue(hands[0]) <= GetLowestValue(hands[1]) ? 0 : 1;
    }

    int GetLowestValue(List<int> cards)
    {
        int lowest = int.MaxValue;

        foreach (int card in cards)
        {
            int value = GetCardValue(card);
            if (value == 2 || value == 10) { continue; }
            lowest = Math.Min(lowest, value);
        }

        return lowest;
    }
    #endregion

    #region Play
    // Returns false and changes nothing if the move isn't allowed
    public bool PlayCard(int player, int card)
    {
        if (!IsPlayersTurn(player)) { return false; }

        List<int> cards = GetCardsToPlay(player);
        if (!cards.Contains(card) || !CanPlayOnPile(card)) { return false; }

        cards.Remove(card);
        PutOnPile(player, card);
        return true;
    }

    // The hand, or the over side cards once the hand is empty. The under side cards are never included,
    // since a player could find out which ones they have by trying different ids.
    List<int> GetCardsToPlay(int player)
    {
        return hands[player].Count > 0 ? hands[player] : overSideCards[player];
    }

    // What happens after a card is played, no matter where it came from
    void PutOnPile(int player, int card)
    {
        int value = GetCardValue(card);
        AddToPile(card);

        if (!HasCardsLeft(player))
        {
            PlayedLastCard(player, value);
            return;
        }

        bool discarded = ShouldDiscard();
        if (discarded) { pile.Clear(); }

        // Checked before the refill, so drawing the same value does not give another play
        bool playsAgain = discarded || value == 2;
        bool hasSameValue = hands[player].Exists(other => GetCardValue(other) == value);

        RefillHand(player);

        valueToFollow = !playsAgain && hasSameValue ? value : 0;
        if (!playsAgain && !hasSameValue) { PassTurn(); }
    }

    bool HasCardsLeft(int player)
    {
        return hands[player].Count > 0 || overSideCards[player].Count > 0 || underSideCards[player].Count > 0;
    }

    // You can not win on a 2, 10 or ace, and take the pile instead
    void PlayedLastCard(int player, int value)
    {
        if (value == 2 || value == 10 || value == 14)
        {
            TakePile(player);
            return;
        }

        winner = player;
        currentPlayer = -1;
    }

    // Only possible after playing a card, when the hand has more of the same value
    public bool CanEndTurn(int player)
    {
        return IsPlayersTurn(player) && valueToFollow != 0;
    }

    public bool EndTurn(int player)
    {
        if (!CanEndTurn(player)) { return false; }

        PassTurn();
        return true;
    }

    // Only possible when none of the cards can be played. The chosen card is taken along with the pile,
    // which matters for over side cards since it moves to the hand.
    public bool PickUpPile(int player, int card)
    {
        if (!IsPlayersTurn(player)) { return false; }

        List<int> cards = GetCardsToPlay(player);
        if (!cards.Contains(card) || cards.Exists(CanPlayOnPile)) { return false; }

        cards.Remove(card);
        AddToPile(card);
        TakePile(player);
        return true;
    }

    void AddToPile(int card)
    {
        pile.Add(card);
        lastPile = new List<int>(pile);
    }

    void TakePile(int player)
    {
        hands[player].AddRange(pile);
        pile.Clear();
        PassTurn();
    }

    // Only possible when nothing in the hand can be played
    public bool CanChance(int player)
    {
        return canChance && IsPlayersTurn(player) && deck.Count > 0 && !hands[player].Exists(CanPlayOnPile);
    }

    // Plays a random card from the deck,
    // or takes it together with the pile if it does not fit.
    public bool PlayChanceCard(int player)
    {
        if (!CanChance(player)) { return false; }

        PlayBlind(player, DrawCards(1)[0]);
        return true;
    }

    // Uses the position instead of the id, because the player does not know which card it is
    public bool PlayUnderSideCard(int player, int index)
    {
        if (!IsPlayersTurn(player) || GetCardsToPlay(player).Count > 0) { return false; }

        List<int> cards = underSideCards[player];
        if (index < 0 || index >= cards.Count) { return false; }

        int card = cards[index];
        cards.RemoveAt(index);
        PlayBlind(player, card);
        return true;
    }

    void PlayBlind(int player, int card)
    {
        if (CanPlayOnPile(card))
        {
            PutOnPile(player, card);
        }
        else
        {
            AddToPile(card);
            TakePile(player);
        }
    }

    // Nobody has the turn before the start or after a win, not even a player sent in as -1
    bool IsPlayersTurn(int player)
    {
        return currentPlayer != -1 && player == currentPlayer;
    }

    void PassTurn()
    {
        valueToFollow = 0;
        currentPlayer = 1 - currentPlayer;
    }

    bool CanPlayOnPile(int card)
    {
        return CanPlay(card, pile, valueToFollow != 0);
    }

    // Static, so clients can use it to show which of their own cards fit.
    // Following is when the player just played the top card, and may only add more of the same value.
    public static bool CanPlay(int card, List<int> pile, bool isFollowing)
    {
        if (pile.Count == 0) { return true; }

        int value = GetCardValue(card);
        int topValue = GetCardValue(pile[pile.Count - 1]);
        if (isFollowing) { return value == topValue; }

        return value == 2 || value == 10 || value >= topValue;
    }

    // True if the top card is a 10, or the top four cards have the same value
    bool ShouldDiscard()
    {
        int topValue = GetCardValue(pile[pile.Count - 1]);
        if (topValue == 10) { return true; }
        if (pile.Count < 4) { return false; }

        for (int i = pile.Count - 4; i < pile.Count; i++)
        {
            if (GetCardValue(pile[i]) != topValue) { return false; }
        }

        return true;
    }

    // Always refills while the deck has cards, also after a 2, a 10 or four of a kind
    void RefillHand(int player)
    {
        int missing = cardsPerPlayer - hands[player].Count;
        hands[player].AddRange(DrawCards(Math.Min(missing, deck.Count)));
    }
    #endregion

    #region Gets
    public int GetCurrentPlayer()
    {
        return currentPlayer;
    }

    // The pile as it was right after the last card, before it was discarded or taken
    public List<int> GetLastPile()
    {
        return lastPile;
    }

    public int GetWinner()
    {
        return winner;
    }

    public List<int> GetDeck()
    {
        return deck;
    }

    public List<int> GetPile()
    {
        return pile;
    }

    public List<int> GetHand(int player)
    {
        return hands[player];
    }

    public List<int> GetOverSideCards(int player)
    {
        return overSideCards[player];
    }

    public List<int> GetUnderSideCards(int player)
    {
        return underSideCards[player];
    }
    #endregion
}
