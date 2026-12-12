using System;
using UnityEngine;

/// <summary>
/// One leaf of a PassageDoor: what the player looks at and interacts with (it sits on the leaf's
/// collider). It hands everything to the door.
///
/// It also keeps the door drawings on it (child sprites named Drawing...) fitted to its faces:
/// covering the face, upright, read the right way round from their side, the handle (drawn on the
/// left) at the free edge - whichever way round the leaf's box lies and whatever size it is. In the
/// editor too, so a resized or turned leaf is right straight away.
/// </summary>
[ExecuteAlways]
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
    // one outline and one hint for the whole door, both leaves
    public Outline HighlightOutline => _door != null ? _door.Outline : null;
    public Transform HintAnchor => _door != null ? _door.HintAnchor : null;

    private void Awake()
    {
        FitDrawings();
        if (!Application.isPlaying)
            return;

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

#if UNITY_EDITOR
    private void Update()
    {
        if (!Application.isPlaying)
            FitDrawings();
    }
#endif

    private const float DrawingWidthStretch = 1.06f;

    private void FitDrawings()
    {
        var hinge = transform.parent;
        if (hinge == null || !TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
            return;

        // the leaf's own axes, as they lie in the hinge's space: through it (the thinnest), up it, across it
        var b = filter.sharedMesh.bounds;
        Vector3 scale = transform.localScale;
        int thick = 0, up = 0;
        float thinnest = float.MaxValue, upright = -1f;
        for (int i = 0; i < 3; i++)
        {
            float size = Mathf.Abs(b.size[i] * scale[i]);
            if (size < thinnest) { thinnest = size; thick = i; }
        }
        for (int i = 0; i < 3; i++)
        {
            float y = Mathf.Abs((transform.localRotation * Axis(i)).y);
            if (i != thick && y > upright) { upright = y; up = i; }
        }
        int across = 3 - thick - up;
        Vector3 upLocal = Axis(up) * Mathf.Sign((transform.localRotation * Axis(up)).y);
        float hingeSide = transform.InverseTransformPoint(hinge.position)[across] - b.center[across];

        foreach (Transform child in transform)
        {
            if (!child.name.StartsWith("Drawing") || !child.TryGetComponent<SpriteRenderer>(out var drawing) || drawing.sprite == null)
                continue;

            // stays on the face it's on
            float side = Mathf.Sign(child.localPosition[thick] - b.center[thick]);
            if (side == 0f)
                side = child.name.Contains("Back") ? -1f : 1f;
            Vector3 outward = Axis(thick) * side;

            // seen from outside, looking along its forward: not mirrored
            var rotation = Quaternion.LookRotation(-outward, upLocal);
            bool flip = Mathf.Sign((rotation * Vector3.left)[across]) == Mathf.Sign(hingeSide);

            // the whole picture over the face, a little wider than it so the drawings' empty side
            // margins leave less of a gap between the two leaves
            Vector2 native = drawing.sprite.bounds.size;
            var size2 = new Vector3(b.size[across] / native.x * DrawingWidthStretch, b.size[up] / native.y, 1f);
            var position = b.center + outward * (b.extents[thick] + 0.003f / Mathf.Max(Mathf.Abs(scale[thick]), 1e-4f));

            if (Quaternion.Angle(child.localRotation, rotation) > 0.01f)
                child.localRotation = rotation;
            if ((child.localPosition - position).sqrMagnitude > 1e-12f)
                child.localPosition = position;
            if ((child.localScale - size2).sqrMagnitude > 1e-12f)
                child.localScale = size2;
            if (drawing.flipX != flip)
                drawing.flipX = flip;
        }
    }

    private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

    public bool CanHighlight(PlayerGrabbing grabbing) => !grabbing.IsHolding && _door != null && (!_door.IsOpen || _door.CanClose);

    public void Interact(Player player)
    {
        if (player.Grabbing.IsHolding || _door == null)
            return;
        _door.TryOpen(player);
    }
}
