using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

// Draws what both players share: the pile and the deck
public class TableDisplay : MonoBehaviour
{
    [Header("Pile")]
    [SerializeField] CardDisplay cardPrefab;
    [SerializeField] Transform pileTransform;
    [SerializeField] float maxRotation;
    [Header("Deck")]
    [SerializeField] GameObject deckObject;
    [SerializeField] TextMeshProUGUI deckCountText;

    List<CardDisplay> pileCards = new List<CardDisplay>();

    // New cards slide in from the player, or from the deck if that is null.
    // Returns the cards that are no longer in the pile, since only the caller knows where they went.
    public List<CardDisplay> ShowTable(List<int> pile, int deckCount, PlayerDisplay playedBy)
    {
        List<CardDisplay> removedCards = pileCards.Where(display => !pile.Contains(display.GetCard())).ToList();
        List<CardDisplay> newPileCards = new List<CardDisplay>();

        for (int i = 0; i < pile.Count; i++)
        {
            CardDisplay display = pileCards.Find(pileCard => pileCard.GetCard() == pile[i]);

            if (display == null)
            {
                if (playedBy != null) { display = playedBy.TakeCard(pile[i]); }
                if (display == null) { display = Instantiate(cardPrefab, GetDeckPosition(), Quaternion.identity); }

                display.SetHighlight(false);
                display.MoveTo(pileTransform, Vector2.zero);

                // Only for looks, so it does not matter that the rotation differs between the players
                display.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(-maxRotation, maxRotation));
            }

            display.Show(pile[i], i);
            newPileCards.Add(display);
        }

        pileCards = newPileCards;
        ShowDeck(deckCount);

        return removedCards;
    }

    public void ShowDeck(int deckCount)
    {
        deckObject.SetActive(deckCount > 0);
        deckCountText.text = deckCount.ToString();
    }

    public int GetTopCard()
    {
        return pileCards.Count == 0 ? CardDisplay.Hidden : pileCards[pileCards.Count - 1].GetCard();
    }

    public Vector2 GetDeckPosition()
    {
        return deckObject.transform.position;
    }
}
