using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// Draws one player's cards. Only gets what may be shown, so it has no network code or secrets.
public class PlayerDisplay : MonoBehaviour
{
    [Header("Cards")]
    [SerializeField] CardDisplay cardPrefab;
    [SerializeField] Transform handTransform, underSideTransform, overSideTransform;
    [Header("Spacing")]
    [SerializeField] float cardSpacing;
    [SerializeField] float maxHandWidth, sideCardSpacing, overSideOffset;
    [Header("Turn")]
    [SerializeField] Vector2 isTurnPos;
    [SerializeField] Vector2 isNotTurnPos;
    [SerializeField] float lerpSpeed = 15f;
    [Header("Name")]
    [SerializeField] TextMeshProUGUI nameText;
    [Header("Card Amount")]
    [SerializeField] TextMeshProUGUI cardAmountText;
    [SerializeField] Vector2 cardAmountTextOffset;

    // Drawn on top of the under side cards
    const int overSideSortingOrder = 5;

    // Side cards are placed as if there were always this many, so the over side cards stay on top of the under side cards
    const int sideCardSlots = 3;

    List<CardDisplay> handCards = new List<CardDisplay>();
    List<CardDisplay> overSideCards = new List<CardDisplay>();
    List<CardDisplay> underSideCards = new List<CardDisplay>();

    CardDisplay clickedUnderSideCard;
    Vector2 handPosition;
    Vector2 handVelocity;

    void Awake()
    {
        handPosition = handTransform.position;
    }

    void Update()
    {
        handTransform.position = Vector2.SmoothDamp(handTransform.position, handPosition, ref handVelocity, 1f / lerpSpeed, Mathf.Infinity, Time.unscaledDeltaTime);
        UpdateCardAmountText();
    }

    public void ShowName(string playerName)
    {
        nameText.text = playerName;
    }

    // Hidden hand cards are CardDisplay.Hidden. Free cards are ones this player may have taken from the pile.
    // The ones that were not needed are still in the list afterwards.
    public void ShowCards(List<int> hand, List<int> overSide, int underSideCount, bool isTurn, List<CardDisplay> freeCards, Vector2 deckPosition)
    {
        handPosition = isTurn ? isTurnPos : isNotTurnPos;

        List<int> underSide = Enumerable.Repeat(CardDisplay.Hidden, underSideCount).ToList();

        // Free everything first, so swapped cards can take each other's place
        FreeCards(handCards, hand, freeCards);
        FreeCards(underSideCards, underSide, freeCards);
        FreeCards(overSideCards, overSide, freeCards);

        // The over side cards go before the hand, because the opponent's swapped card comes from their hidden hand
        overSideCards = UpdateCards(overSideCards, overSide, freeCards, deckPosition, overSideTransform, sideCardSlots, sideCardSpacing, overSideOffset, overSideSortingOrder);
        underSideCards = UpdateCards(underSideCards, underSide, freeCards, deckPosition, underSideTransform, sideCardSlots, sideCardSpacing);
        handCards = UpdateCards(handCards, hand, freeCards, deckPosition, handTransform, hand.Count, Mathf.Min(cardSpacing, maxHandWidth / Mathf.Max(1, hand.Count)));
    }

    // Gives away the card that was played, or null if this player does not have it.
    // A hidden card can't be recognized, so any of them will do.
    public CardDisplay TakeCard(int card)
    {
        CardDisplay display = handCards.Concat(overSideCards).FirstOrDefault(ownCard => ownCard.GetCard() == card);
        if (display == null) { display = handCards.Find(ownCard => ownCard.GetCard() == CardDisplay.Hidden); }

        if (display == null && handCards.Count == 0 && overSideCards.Count == 0)
        {
            display = underSideCards.Contains(clickedUnderSideCard) ? clickedUnderSideCard : underSideCards.LastOrDefault();
        }

        handCards.Remove(display);
        overSideCards.Remove(display);
        underSideCards.Remove(display);
        return display;
    }

    // Highlights this card and no other. Use Hidden for none.
    public void HighlightCard(int card)
    {
        foreach (CardDisplay display in handCards.Concat(overSideCards))
        {
            display.SetHighlight(card != CardDisplay.Hidden && display.GetCard() == card);
        }
    }

    // Darkens the hand cards that are not in the list
    public void DarkenHand(List<int> playableCards)
    {
        handCards.ForEach(display => display.SetDark(!playableCards.Contains(display.GetCard())));
    }

    // Pops up the card at this position and no other
    public void HoverCardAt(Vector2 position)
    {
        CardDisplay hoveredCard = GetFaceUpDisplayAt(position);

        // The under side cards can't be used before the others are gone
        if (handCards.Count == 0 && overSideCards.Count == 0) { hoveredCard = underSideCards.Find(card => card.IsAt(position)); }

        foreach (CardDisplay display in handCards.Concat(overSideCards).Concat(underSideCards))
        {
            display.SetHovered(display == hoveredCard);
        }
    }

    // The face up card at this position, or Hidden if there is none
    public int GetCardAt(Vector2 position)
    {
        CardDisplay display = GetFaceUpDisplayAt(position);
        return display == null ? CardDisplay.Hidden : display.GetCard();
    }

    CardDisplay GetFaceUpDisplayAt(Vector2 position)
    {
        // Later cards lie on top of earlier ones, so take the last
        return handCards.Concat(overSideCards).LastOrDefault(card => card.IsAt(position));
    }

    // Which under side card is at this position, or -1 if there is none
    public int GetUnderSideIndexAt(Vector2 position)
    {
        int index = underSideCards.FindIndex(card => card.IsAt(position));
        clickedUnderSideCard = index == -1 ? null : underSideCards[index];
        return index;
    }

    void FreeCards(List<CardDisplay> displays, List<int> cards, List<CardDisplay> freeCards)
    {
        for (int i = displays.Count - 1; i >= 0; i--)
        {
            // Hidden cards all look the same, so for them only the amount matters
            if (cards.Contains(displays[i].GetCard()) && displays.Count <= cards.Count) { continue; }

            freeCards.Add(displays[i]);
            displays.RemoveAt(i);
        }
    }

    // Reuses the card's own object if it is on screen, otherwise it comes from the deck
    List<CardDisplay> UpdateCards(List<CardDisplay> displays, List<int> cards, List<CardDisplay> freeCards, Vector2 deckPosition, Transform parent, int slots, float spacing, float offset = 0, int sortingOrder = 0)
    {
        List<CardDisplay> newDisplays = new List<CardDisplay>();

        for (int i = 0; i < cards.Count; i++)
        {
            CardDisplay display = displays.Find(ownCard => ownCard.GetCard() == cards[i]);
            if (display == null) { display = freeCards.Find(freeCard => freeCard.GetCard() == cards[i]); }

            // Any card can become hidden, and any hidden card can turn out to be this one
            if (display == null && cards[i] == CardDisplay.Hidden) { display = freeCards.FirstOrDefault(); }
            if (display == null && cards[i] != CardDisplay.Hidden) { display = handCards.Find(ownCard => ownCard.GetCard() == CardDisplay.Hidden); }
            if (display == null) { display = Instantiate(cardPrefab, deckPosition, Quaternion.identity); }

            // Side cards stay where they are when another one is played, like in singleplayer.
            // Otherwise a double click would also hit the card that takes its place.
            bool keepsPlace = cards.Count < slots && displays.Contains(display);

            displays.Remove(display);
            freeCards.Remove(display);
            handCards.Remove(display);

            display.SetHighlight(false);
            display.Show(cards[i], sortingOrder + i);
            if (!keepsPlace) { display.MoveTo(parent, new Vector2(spacing * (i - (slots - 1) / 2f) + offset, offset)); }
            newDisplays.Add(display);
        }

        return newDisplays;
    }

    void UpdateCardAmountText()
    {
        cardAmountText.gameObject.SetActive(handCards.Count > 0);
        if (handCards.Count == 0) { return; }

        // Next to the first card if the text is to the left of the hand, otherwise the last one
        CardDisplay outerCard = cardAmountTextOffset.x < 0 ? handCards[0] : handCards[handCards.Count - 1];
        cardAmountText.text = handCards.Count.ToString();
        cardAmountText.transform.position = (Vector2)handTransform.TransformPoint(outerCard.GetTargetPosition()) + cardAmountTextOffset;
    }
}
