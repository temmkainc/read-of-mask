using UnityEngine;

/// <summary>One kind of note or coin for the paying interaction: what it's worth and how it looks.</summary>
[CreateAssetMenu(menuName = "Read of Mask/Payment/Money", fileName = "Money_")]
public class MoneyDenomination : ScriptableObject
{
    [SerializeField, Min(1)] private int _value = 1;
    [SerializeField] private Sprite _sprite;
    [Tooltip("How wide it lies on the counter, in metres (the picture keeps its own proportions).")]
    [SerializeField, Min(0.01f)] private float _width = 0.2f;
    [Tooltip("Coins are laid out in their own little group beside the notes.")]
    [SerializeField] private bool _isCoin;

    public int Value => _value;
    public Sprite Sprite => _sprite;
    public float Width => _width;
    public bool IsCoin => _isCoin;
}
