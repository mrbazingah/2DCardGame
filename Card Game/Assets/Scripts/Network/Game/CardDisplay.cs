using System.Collections.Generic;
using UnityEngine;

// One card on screen. Not networked, and a hidden card does not know which card it is.
// The same object follows the card between the hand, side cards and pile, so it can slide there.
public class CardDisplay : MonoBehaviour
{
    public const int Hidden = -1;

    [Header("Sprites")]
    [SerializeField] SpriteRenderer spriteRenderer;
    [SerializeField] List<Sprite> cardSprites; // The index is the card's id
    [SerializeField] Sprite backSprite;
    [SerializeField] SpriteRenderer highlight;
    [SerializeField] Color darkColor = new Color(0.6f, 0.6f, 0.6f);
    [Header("Movement")]
    [SerializeField] float lerpSpeed = 15f;
    [SerializeField] Vector2 discardPosition = new Vector2(-10f, 0f); // Outside the screen
    [SerializeField] float popUpHeight = 0.5f;

    int card = Hidden;
    Vector2 targetPosition;
    Vector2 velocity;
    bool isDiscarded;
    bool isHovered;

    // Unscaled, because the other player keeps playing while this one has the pause menu open
    void Update()
    {
        Vector2 position = isHovered ? targetPosition + Vector2.up * popUpHeight : targetPosition;
        transform.localPosition = Vector2.SmoothDamp(transform.localPosition, position, ref velocity, 1f / lerpSpeed, Mathf.Infinity, Time.unscaledDeltaTime);

        if (isDiscarded && Vector2.Distance(transform.localPosition, targetPosition) < 0.1f) { Destroy(gameObject); }
    }

    public void Show(int newCard, int sortingOrder)
    {
        card = newCard;
        spriteRenderer.sprite = card == Hidden ? backSprite : cardSprites[card];
        spriteRenderer.sortingOrder = sortingOrder;
        SetDark(false);
        highlight.sortingOrder = sortingOrder - 1;
    }

    // Slides there from wherever the card is now
    public void MoveTo(Transform parent, Vector2 localPosition)
    {
        if (transform.parent != parent)
        {
            transform.SetParent(parent);
            transform.localRotation = Quaternion.identity;
            velocity = Vector2.zero;
            isHovered = false;
        }

        targetPosition = localPosition;
    }

    // Slides out of the screen and disappears
    public void Discard()
    {
        SetHighlight(false);
        MoveTo(null, discardPosition);
        isDiscarded = true;
    }

    public void SetHighlight(bool isHighlighted)
    {
        highlight.gameObject.SetActive(isHighlighted);
    }

    public void SetDark(bool isDark)
    {
        spriteRenderer.color = isDark ? darkColor : Color.white;
    }

    public void SetHovered(bool newIsHovered)
    {
        isHovered = newIsHovered;
    }

    public int GetCard()
    {
        return card;
    }

    public Vector2 GetTargetPosition()
    {
        return targetPosition;
    }

    // Uses the place the card rests at. If the area moved up with the card,
    // hovering its bottom edge would make it jump up and down.
    public bool IsAt(Vector2 position)
    {
        Vector2 center = transform.parent.TransformPoint(targetPosition);
        return new Bounds(center, spriteRenderer.bounds.size).Contains(position);
    }
}
