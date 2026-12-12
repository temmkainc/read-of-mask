using UnityEngine;

/// <summary>
/// The pictures every paying interaction shares: the tray the money goes on, our hand (open while it hovers, closed while it holds something), the seller's hand,
/// the price note and the digits written on it. Swap a sprite here to repaint it everywhere.
/// Sizes are in metres on the counter; each picture keeps its own proportions.
/// </summary>
[CreateAssetMenu(menuName = "Read of Mask/Payment/Art", fileName = "PaymentArt")]
public class PaymentArt : ScriptableObject
{
    [Header("Counter")]
    [Tooltip("Leave empty to pay on the real counter, as it is in the scene. A picture here covers the whole view instead (make it wider than the view, so it fills any screen).")]
    public Sprite Counter;
    public float CounterWidth = 3.2f;
    [Tooltip("Where the money is put to pay.")]
    public Sprite Tray;
    public float TrayWidth = 0.6f;

    [Header("Our Hand")]
    [Tooltip("Hovering: open, nothing held.")]
    public Sprite HandOpen;
    [Tooltip("Holding a note, a coin or the list. Same picture size as the open hand, so it doesn't jump.")]
    public Sprite HandGrab;
    public float HandWidth = 0.3f;
    [Tooltip("The point of the picture that does the picking, from its bottom left (0..1): the fingertips.")]
    public Vector2 HandHotSpot = new Vector2(0.5f, 0.93f);
    [Tooltip("Where the closed hand holds what it took, from the picture's bottom left (0..1): just under its curled fingertips. Lower it and held money sits further under the hand.")]
    public Vector2 HandHoldSpot = new Vector2(0.5f, 0.875f);

    [Header("Seller's Hand")]
    public Sprite SellerHand;
    public float SellerHandWidth = 0.3f;
    public Vector2 SellerHandHotSpot = new Vector2(0.5f, 0.08f);

    [Header("Price Note")]
    [Tooltip("The blank note the sum is written on.")]
    public Sprite PriceNote;
    public float PriceNoteWidth = 0.26f;
    [Tooltip("Digits 0 to 9, in order, for the sum on the note.")]
    public Sprite[] Digits = new Sprite[10];
    [Tooltip("Height of a digit on the note.")]
    public float DigitHeight = 0.075f;
}
