using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A place where the player pays for something: a kiosk hatch, a ticket window, a shop counter.
/// Interacting takes the camera to a view straight down onto the counter (PaymentBoard), where we
/// hand over the shopping list, get a note with the sum, and count that sum out of the money we
/// have onto the tray - dragging notes and coins with a painted hand, on mouse or gamepad. Only
/// the exact sum is taken; too much and the seller pushes it back. Then the goods are handed over.
///
/// Everything is set here per place, for the story: the price, exactly which notes and coins we
/// have, and what we get. Nothing carries over to the next place.
///
/// Once paid, the seller's window shuts (Shutter). Paying can also unlock things: list them under On Paid (e.g. PassageDoor.Unlock), point Complete
/// Step at an obligatory step, or add a PaymentPaidCondition to end the level. All fire once the
/// goods are in our hands and the view has let go.
/// </summary>
public class PaymentInteractable : LookCloserInteractableBase
{
    [Serializable]
    public class WalletEntry
    {
        public MoneyDenomination Money;
        [Min(1)] public int Count = 1;
    }

    [Header("Payment")]
    [SerializeField] private PaymentBoard _board;
    [Tooltip("The sum on the seller's note. The money put on the tray has to add up to exactly this.")]
    [SerializeField, Min(1)] private int _price = 37;
    [Tooltip("The notes and coins we have here. They must be able to make the price exactly.")]
    [SerializeField] private List<WalletEntry> _wallet = new();

    [Header("Pictures")]
    [Tooltip("What we hand the seller first. Leave empty to skip that and get the price note straight away.")]
    [SerializeField] private Sprite _shoppingList;
    [SerializeField, Min(0.01f)] private float _shoppingListWidth = 0.2f;
    [Tooltip("A price note painted with its sum, used as it is. Leave empty to have the sum written in digits on the blank note.")]
    [SerializeField] private Sprite _priceNoteOverride;
    [Tooltip("What the seller hands over once we've paid.")]
    [SerializeField] private Sprite[] _products = Array.Empty<Sprite>();
    [Tooltip("How wide each product's picture lies on the counter, in metres (a note is 0.2).")]
    [SerializeField, Min(0.01f)] private float _productSize = 0.42f;
    [Tooltip("How far apart the goods lie: 0 = one pile, all on the same spot; 1 = side by side, just touching.")]
    [SerializeField, Range(0f, 1.3f)] private float _productSpread = 0.3f;

    [Header("When Paid")]
    [Tooltip("Rolls down over the seller's window once we've paid and have the goods. Leave empty to keep the window open.")]
    [SerializeField] private HatchShutter _shutter;
    [SerializeField] private UnityEvent _onPaid;
    [Tooltip("An obligatory step that paying completes.")]
    [SerializeField] private ObligatoryStep _completeStep;
    [Tooltip("Each time the seller pushes back a wrong sum (for a voice line, a sound).")]
    [SerializeField] private UnityEvent _onWrongSum;

    /// <summary>Paid, the goods handed over, the view let go.</summary>
    public event Action OnPaid;
    public bool IsPaid { get; private set; }

    public int Price => _price;
    public IReadOnlyList<WalletEntry> Wallet => _wallet;
    public Sprite ShoppingList => _shoppingList;
    public float ShoppingListWidth => _shoppingListWidth;
    public Sprite PriceNoteOverride => _priceNoteOverride;
    public IReadOnlyList<Sprite> Products => _products;
    public float ProductWidth => _productSize;
    public float ProductSpread => _productSpread;

    private void Start()
    {
        // everything's made now, so the first time at the counter doesn't hitch
        if (_board != null)
            _board.Prepare(this);
    }

    public override void Interact(Player player = null)
    {
        if (IsPaid || _board == null)
            return;
        base.Interact(player);
    }

    protected override void On_PlayerStateChanged(PlayerStateType type)
    {
        var previous = _previousPlayerStateType;
        base.On_PlayerStateChanged(type);

        if (type == PlayerStateType.LookCloser)
        {
            // straight above the counter, just high enough for the whole board to fill the view
            var lens = _interactionCamera.CinemachineCamera.Lens;
            float tan = Mathf.Tan(lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            float height = Mathf.Max(PaymentBoard.Height * 0.5f / tan, PaymentBoard.Width * 0.5f / (tan * aspect));
            var board = _board.transform;
            Vector3 above = board.position - board.forward * height;
            CameraSnapPoint.transform.position = above;
            CameraSnapPoint.SetExternalPosition(above);

            float metresPerPixel = 2f * height * tan / Mathf.Max(Screen.height, 1);
            _board.Open(this, metresPerPixel);
        }
        else if (previous == PlayerStateType.LookCloser)
        {
            _board.Close();
            if (_board.Paid && !IsPaid)
                Finish();
        }
    }

    /// <summary>The board: the goods are in our hands - let the view go.</summary>
    public void HandoverDone() => _commandBus.GoToPreviousPlayerState();

    /// <summary>The board: the seller pushed a wrong sum back.</summary>
    public void WrongSum() => _onWrongSum?.Invoke();

    private void Finish()
    {
        IsPaid = true;
        IsEnabled = false;
        if (_shutter != null)
            _shutter.Close();
        if (_completeStep != null)
            _completeStep.Complete();
        _onPaid?.Invoke();
        OnPaid?.Invoke();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // can the money we have make the price exactly?
        var reachable = new HashSet<int> { 0 };
        foreach (var entry in _wallet)
        {
            if (entry == null || entry.Money == null)
                continue;
            for (int i = 0; i < entry.Count; i++)
            {
                var more = new List<int>();
                foreach (int sum in reachable)
                    if (sum + entry.Money.Value <= _price)
                        more.Add(sum + entry.Money.Value);
                reachable.UnionWith(more);
            }
        }
        if (_wallet.Count > 0 && !reachable.Contains(_price))
            Debug.LogWarning($"[Payment] '{name}': the money in the wallet can't make {_price} exactly - it can't be paid.", this);
    }
#endif
}
