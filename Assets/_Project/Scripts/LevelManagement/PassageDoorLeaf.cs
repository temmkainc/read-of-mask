using System;
using UnityEngine;

/// <summary>
/// One leaf of a PassageDoor: what the player looks at and interacts with (it sits on the leaf's
/// collider). It hands everything to the door.
/// </summary>
public class PassageDoorLeaf : MonoBehaviour, IInteractable, IHighlightable, IDynamicHintLabel
{
    [SerializeField] private PassageDoor _door;
    [Header("Hint")]
    [SerializeField] private float _hintXOffset;
    [SerializeField] private float _hintYOffset = 0.3f;
    [SerializeField] private float _hintZOffset;

    public event Action OnHintChanged;

    public string HintLabel => _door != null ? _door.HintLabel : "";
    public float HintXOffset => _hintXOffset;
    public float HintYOffset => _hintYOffset;
    public float HintZOffset => _hintZOffset;

    private void Awake()
    {
        if (_door == null)
            _door = GetComponentInParent<PassageDoor>();
        if (_door != null)
            _door.OnHintChanged += Relay;
    }

    private void OnDestroy()
    {
        if (_door != null)
            _door.OnHintChanged -= Relay;
    }

    private void Relay() => OnHintChanged?.Invoke();

    public bool CanHighlight(PlayerGrabbing grabbing) => !grabbing.IsHolding && _door != null && !_door.IsOpen;

    public void Interact(Player player)
    {
        if (player.Grabbing.IsHolding || _door == null)
            return;
        _door.TryOpen(player);
    }
}
