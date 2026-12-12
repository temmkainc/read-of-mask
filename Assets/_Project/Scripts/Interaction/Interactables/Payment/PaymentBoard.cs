using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Zenject;

/// <summary>
/// The counter seen from straight above, where a PaymentInteractable's paying is played out with
/// painted sprites: the list goes to the seller, the price note comes back, the money slides out,
/// and a painted hand - open while it hovers, closed while it holds - drags notes and coins onto
/// the tray. It builds its sprites itself from the payment's settings and PaymentArt.
///
/// This object lies on the counter: its X is our right, its Y is away from us (towards the seller),
/// its Z points down into the counter (the camera looks along it). Everything on it is drawn over
/// the scene, so nothing of the kiosk can get in the way of the view.
///
/// The hand: the mouse moves it like a cursor; so do the right and left sticks, the D-pad and
/// WASD. Hold to grab - left mouse button, Space/Enter, gamepad A or right trigger - let go to drop.
/// </summary>
public class PaymentBoard : MonoBehaviour
{
    /// <summary>The part of the counter that's always in view, in metres.</summary>
    public const float Width = 1.6f, Height = 0.9f;

    [SerializeField] private PaymentArt _art;

    [Header("Hand")]
    [Tooltip("Metres a second at full stick.")]
    [SerializeField] private float _stickSpeed = 0.9f;
    [SerializeField] private float _keysSpeed = 0.6f;
    [Tooltip("Where the hand's fingertips rest when the paying starts: metres from the middle of the view, right and up. At the bottom right, like the right hand when walking.")]
    [SerializeField] private Vector2 _handRest = new Vector2(0.64f, -0.27f);
    [Tooltip("How near (metres) the hand has to be to something to pick it up, beyond touching it.")]
    [SerializeField] private float _reach = 0.03f;
    [Tooltip("The tray is there only while we hold a note or a coin: seconds it takes to appear and to go.")]
    [SerializeField] private float _trayFadeTime = 0.3f;
    [Tooltip("Where on a note or coin the hand holds it: 0 its middle, 1 its top edge. Higher = the money hangs further under the hand.")]
    [SerializeField, Range(0f, 1f)] private float _moneyGrip = 0.5f;

    [Header("Hints")]
    [Tooltip("Over a note or coin the hand is on.")]
    [SerializeField] private string _takeHint = "Take";
    [Tooltip("Over one that's on the tray.")]
    [SerializeField] private string _takeBackHint = "Take back";
    [Tooltip("The grab key shown in the hint: on keyboard and mouse, and the button pictures' names on gamepads.")]
    [SerializeField] private string _grabKey = "LMB";
    [SerializeField] private string _grabXboxSprite = "x_a";
    [SerializeField] private string _grabPlaystationSprite = "ps5_cross";
    [Tooltip("The hint's size here, against its size over a door.")]
    [SerializeField] private float _hintScale = 0.22f;

    [Header("Table")]
    [Tooltip("Only what's on the table is drawn. It's measured from what the board lies on (the counter's collider); this size, centred on the board, is used when there's nothing under it.")]
    [SerializeField] private Vector2 _tableSize = new Vector2(2.4f, 1.3f);

    [Inject] private InputManager _input;
    [Inject(Optional = true)] private OverlayHintsSceneContainer _hints;

    private static readonly Vector2 TrayCentre = new Vector2(0f, 0.1f);
    private static readonly Vector2 NoteSpot = new Vector2(0.56f, 0.22f);
    // where our hand waits and where it comes in from: below its resting place, off the counter
    private Vector2 HandHome => _handRest;
    private Vector2 HandAway => new Vector2(_handRest.x, -0.85f);
    private static readonly Vector2 SellerAway = new Vector2(0.15f, 0.95f);

    // over every other sprite in the scene
    private const int CounterOrder = 30000, TrayOrder = 30001, NoteOrder = 30002, MoneyOrder = 30010, ProductOrder = 30300, SellerOrder = 30400, HandOrder = 30500, HintOrder = 32000;
    private static readonly int FadeId = Shader.PropertyToID("_Fade");
    private static readonly int BoardId = Shader.PropertyToID("_PaymentBoard");
    private static readonly int TableId = Shader.PropertyToID("_PaymentTable");

    private class Piece
    {
        public MoneyDenomination Money;
        public Transform T;
        public Renderer Renderer;
        public Vector2 Home;
        public Vector2 Half;
        public float Scale;
        public bool OnTray;
    }

    private readonly List<Piece> _pieces = new List<Piece>();
    // each picture is a flat mesh with a material of its own, holding its texture
    private readonly Dictionary<Sprite, Mesh> _meshes = new Dictionary<Sprite, Mesh>();
    private readonly Dictionary<Texture, Material> _materials = new Dictionary<Texture, Material>();
    private readonly List<Transform> _products = new List<Transform>();

    private PaymentInteractable _owner;
    private Transform _content, _hand, _sellerHand, _note, _list;
    private Renderer _handRenderer;
    private Sprite _handSprite;
    private Vector2 _traySize = new Vector2(0.56f, 0.34f);
    private Vector2 _cursor, _seller, _heldOffset, _heldTarget;
    private Piece _held, _hovered;
    private int _topOrder;
    private float _metresPerPixel = 0.001f;
    private bool _introDone, _acceptInput, _hintShown, _grabWasDown;
    private float _fade, _trayFade;
    private Material _trayMaterial;
    private Vector4 _table;

    /// <summary>The exact sum was put down and taken.</summary>
    public bool Paid { get; private set; }

    private void OnDestroy()
    {
        foreach (var material in _materials.Values)
            Destroy(material);
        foreach (var mesh in _meshes.Values)
            Destroy(mesh);
    }

    // ── opening and closing ─────────────────────────────────────────────────────

    /// <summary>The camera has come to the counter: play it from where it was left.</summary>
    public void Open(PaymentInteractable owner, float metresPerPixel)
    {
        _hintShown = false;
        _metresPerPixel = metresPerPixel;
        Prepare(owner);

        StopAllCoroutines();
        PutBack();
        Shader.SetGlobalMatrix(BoardId, transform.worldToLocalMatrix);
        Shader.SetGlobalVector(TableId, _table);
        _content.gameObject.SetActive(true);
        SetFade(0f);
        StartCoroutine(_introDone ? Resume() : Intro());
    }

    /// <summary>Makes everything ahead of time (at the level's start), so opening is instant.</summary>
    public void Prepare(PaymentInteractable owner)
    {
        if (_owner == owner && _content != null)
            return;
        _owner = owner;
        Build();
        _content.gameObject.SetActive(false);
    }

    /// <summary>The camera is leaving (the player backed out, or it's all done): put everything away.</summary>
    public void Close()
    {
        StopAllCoroutines();
        _acceptInput = false;
        _held = null;
        _hovered = null;
        HideHint();
        if (_content == null || !_content.gameObject.activeSelf)
            return;
        StartCoroutine(PutAway());
    }

    // fades out as the camera leaves, rather than vanishing
    private IEnumerator PutAway()
    {
        yield return Fade(_fade, 0f, 0.25f);
        PutBack();
        _content.gameObject.SetActive(false);
    }

    // the money back where it lies, nothing on the tray
    private void PutBack()
    {
        foreach (var piece in _pieces)
        {
            piece.OnTray = false;
            Place(piece.T, piece.Home);
            piece.T.localScale = Vector3.one * piece.Scale;
        }
    }

    // What the board lies on (the counter), in the board's own space: min x, min y, max x, max y.
    private Vector4 MeasureTable()
    {
        Collider table = null;
        float nearest = float.MaxValue;
        Vector3 from = transform.position - transform.forward * 0.3f;
        foreach (var hit in Physics.RaycastAll(from, transform.forward, 0.8f, ~0, QueryTriggerInteraction.Ignore))
        {
            var t = hit.collider.transform;
            if (t.IsChildOf(transform) || (transform.parent != null && t == transform.parent) || hit.distance >= nearest)
                continue;
            nearest = hit.distance;
            table = hit.collider;
        }
        if (table == null)
            return new Vector4(-_tableSize.x * 0.5f, -_tableSize.y * 0.5f, _tableSize.x * 0.5f, _tableSize.y * 0.5f);

        var b = table.bounds;
        var rect = new Vector4(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 local = transform.InverseTransformPoint(corner);
            rect.x = Mathf.Min(rect.x, local.x);
            rect.y = Mathf.Min(rect.y, local.y);
            rect.z = Mathf.Max(rect.z, local.x);
            rect.w = Mathf.Max(rect.w, local.y);
        }
        return rect;
    }

    // ── building the sprites ────────────────────────────────────────────────────

    private void Build()
    {
        if (_content != null)
            Destroy(_content.gameObject);
        _pieces.Clear();
        _products.Clear();
        _introDone = false;
        Paid = false;
        _table = MeasureTable();

        _content = new GameObject("Content").transform;
        _content.SetParent(transform, false);

        Sprite(_content, "Counter", _art.Counter, _art.CounterWidth, CounterOrder, Vector2.zero);
        var tray = Sprite(_content, "Tray", _art.Tray, _art.TrayWidth, TrayOrder, TrayCentre);
        _trayMaterial = tray.sharedMaterial;
        if (_art.Tray != null)
            _traySize = (Vector2)_art.Tray.bounds.size * tray.transform.localScale.x * 0.94f;

        BuildNote();

        _list = null;
        if (_owner.ShoppingList != null)
            _list = Sprite(_content, "ShoppingList", _owner.ShoppingList, _owner.ShoppingListWidth, MoneyOrder, HandAway).transform;

        BuildMoney();

        for (int i = 0; i < _owner.Products.Count; i++)
        {
            // one group, lying over one another: each a little aside, a little up or down, a little turned
            float x = (i - (_owner.Products.Count - 1) * 0.5f) * _owner.ProductWidth * _owner.ProductSpread;
            float y = (i % 2 == 0 ? 0.02f : -0.025f) * Mathf.Min(1f, _owner.Products.Count - 1);
            var product = Sprite(_content, $"Product_{i}", _owner.Products[i], _owner.ProductWidth, ProductOrder + i, new Vector2(x, 0.95f + y));
            product.transform.localRotation = Quaternion.Euler(0f, 0f, _owner.Products.Count > 1 ? (i % 2 == 0 ? 7f : -6f) : 0f);
            _products.Add(product.transform);
        }

        _sellerHand = Sprite(_content, "SellerHand", _art.SellerHand, _art.SellerHandWidth, SellerOrder, Vector2.zero).transform;
        _handRenderer = Sprite(_content, "Hand", _art.HandOpen, _art.HandWidth, HandOrder, Vector2.zero);
        _handSprite = _art.HandOpen;
        _hand = _handRenderer.transform;
        MoveSeller(SellerAway);
        MoveHand(HandAway);
        _topOrder = MoneyOrder + _pieces.Count;
        SetFade(0f);
    }

    // the seller's note: painted whole, or the blank one with the sum in digit sprites
    private void BuildNote()
    {
        _note = new GameObject("PriceNote").transform;
        _note.SetParent(_content, false);
        _note.localRotation = Quaternion.Euler(0f, 0f, -6f);

        if (_owner.PriceNoteOverride != null)
        {
            Sprite(_note, "Paper", _owner.PriceNoteOverride, _art.PriceNoteWidth, NoteOrder, Vector2.zero);
        }
        else
        {
            Sprite(_note, "Paper", _art.PriceNote, _art.PriceNoteWidth, NoteOrder, Vector2.zero);
            string sum = _owner.Price.ToString();
            float step = Mathf.Min(_art.DigitHeight * 0.72f, _art.PriceNoteWidth * 0.8f / sum.Length);
            for (int i = 0; i < sum.Length; i++)
            {
                int digit = sum[i] - '0';
                var sprite = digit >= 0 && digit < _art.Digits.Length ? _art.Digits[digit] : null;
                var at = new Vector2((i - (sum.Length - 1) * 0.5f) * step, 0f);
                var r = Sprite(_note, $"Digit_{i}", sprite, 1f, NoteOrder + 1, at);
                if (sprite != null)
                    r.transform.localScale = Vector3.one * (Mathf.Min(_art.DigitHeight, step / 0.72f) / sprite.bounds.size.y);
            }
        }
        Place(_note, new Vector2(SellerAway.x, 1.2f));
    }

    // notes in a fanned row on our left, coins in a little group on our right
    private void BuildMoney()
    {
        var notes = new List<MoneyDenomination>();
        var coins = new List<MoneyDenomination>();
        foreach (var entry in _owner.Wallet)
        {
            if (entry == null || entry.Money == null)
                continue;
            for (int i = 0; i < entry.Count; i++)
                (entry.Money.IsCoin ? coins : notes).Add(entry.Money);
        }

        // the money keeps to the left and middle: the bottom right is the hand's
        float left = -0.7f, right = coins.Count > 0 ? -0.02f : 0.36f;
        float step = notes.Count > 1 ? Mathf.Min(0.24f, (right - left) / (notes.Count - 1)) : 0f;
        float start = notes.Count > 1 ? Mathf.Max(left, (left + right) * 0.5f - step * (notes.Count - 1) * 0.5f) : (left + right) * 0.5f;
        for (int i = 0; i < notes.Count; i++)
            AddPiece(notes[i], new Vector2(start + i * step, -0.29f + (i % 2) * 0.012f), (i % 2 == 0 ? -1f : 1f) * 2.5f);

        const int perRow = 5;
        for (int i = 0; i < coins.Count; i++)
        {
            float gap = coins[i].Width + 0.02f;
            AddPiece(coins[i], new Vector2(0.15f + (i % perRow) * gap, -0.25f - (i / perRow) * gap), 0f);
        }
    }

    private void AddPiece(MoneyDenomination money, Vector2 home, float tilt)
    {
        var r = Sprite(_content, $"Money_{money.Value}", money.Sprite, money.Width, MoneyOrder + _pieces.Count, home);
        r.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
        Vector2 size = money.Sprite != null
            ? (Vector2)money.Sprite.bounds.size * r.transform.localScale.x
            : new Vector2(money.Width, money.Width * 0.5f);
        _pieces.Add(new Piece
        {
            Money = money, T = r.transform, Renderer = r, Home = home, Half = size * 0.5f, Scale = r.transform.localScale.x,
        });
    }

    // a picture lying on the counter, `width` metres wide
    private Renderer Sprite(Transform parent, string name, Sprite sprite, float width, int order, Vector2 at)
    {
        var go = new GameObject(name);
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>();
        var r = go.AddComponent<MeshRenderer>();
        r.sortingOrder = order;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        Show(r, sprite);
        if (sprite != null)
            go.transform.localScale = Vector3.one * (width / sprite.bounds.size.x);
        Place(go.transform, at);
        return r;
    }

    private void Show(Renderer r, Sprite sprite)
    {
        r.GetComponent<MeshFilter>().sharedMesh = sprite != null ? MeshOf(sprite) : null;
        r.sharedMaterial = sprite != null ? MaterialOf(sprite.texture) : null;
        r.enabled = sprite != null;
    }

    // the sprite's rectangle, the size and place the sprite itself would have
    private Mesh MeshOf(Sprite sprite)
    {
        if (_meshes.TryGetValue(sprite, out var mesh) && mesh != null)
            return mesh;

        Bounds b = sprite.bounds;
        Rect rect = sprite.textureRect;
        float w = sprite.texture.width, h = sprite.texture.height;
        mesh = new Mesh { name = sprite.name, hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(new[]
        {
            new Vector3(b.min.x, b.min.y), new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.max.y), new Vector3(b.max.x, b.min.y),
        });
        mesh.SetUVs(0, new[]
        {
            new Vector2(rect.xMin / w, rect.yMin / h), new Vector2(rect.xMin / w, rect.yMax / h),
            new Vector2(rect.xMax / w, rect.yMax / h), new Vector2(rect.xMax / w, rect.yMin / h),
        });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();
        _meshes[sprite] = mesh;
        return mesh;
    }

    // drawn over the scene, whatever stands between the camera and the counter
    private Material MaterialOf(Texture texture)
    {
        if (_materials.TryGetValue(texture, out var material) && material != null)
            return material;

        var shader = Resources.Load<Shader>("PaymentSprite");
        if (shader == null)
        {
            Debug.LogError("[Payment] Shaders/Resources/PaymentSprite.shader is missing.", this);
            shader = Shader.Find("Sprites/Default");
        }
        material = new Material(shader) { name = texture.name, mainTexture = texture, hideFlags = HideFlags.HideAndDontSave };
        material.SetFloat(FadeId, _fade);
        _materials[texture] = material;
        return material;
    }

    // ── where things are ────────────────────────────────────────────────────────

    private static Vector2 At(Transform t) => t.localPosition;

    private static void Place(Transform t, Vector2 at) => t.localPosition = new Vector3(at.x, at.y, 0f);

    // our hand, by its fingertips
    private void MoveHand(Vector2 to)
    {
        _cursor = to;
        Place(_hand, to - HotSpotOffset(_handSprite, _art.HandHotSpot, _hand.localScale.x));
    }

    private void MoveSeller(Vector2 to)
    {
        _seller = to;
        Place(_sellerHand, to - HotSpotOffset(_art.SellerHand, _art.SellerHandHotSpot, _sellerHand.localScale.x));
    }

    private static Vector2 HotSpotOffset(Sprite sprite, Vector2 hotSpot, float scale)
    {
        if (sprite == null)
            return Vector2.zero;
        Vector2 size = (Vector2)sprite.bounds.size * scale;
        return new Vector2((hotSpot.x - 0.5f) * size.x, (hotSpot.y - 0.5f) * size.y);
    }

    private void SetHolding(bool holding)
    {
        var sprite = holding && _art.HandGrab != null ? _art.HandGrab : _art.HandOpen;
        if (_handSprite == sprite)
            return;
        _handSprite = sprite;
        Show(_handRenderer, sprite);
        MoveHand(_cursor);
    }

    private void SetFade(float alpha)
    {
        _fade = alpha;
        foreach (var material in _materials.Values)
            if (material != null)
                material.SetFloat(FadeId, alpha);
        FadeTray();
    }

    // the tray has its own say on top: it's there only while we hold something to put on it
    private void FadeTray()
    {
        if (_trayMaterial != null)
            _trayMaterial.SetFloat(FadeId, _fade * _trayFade);
    }

    // ── the hand, while paying ──────────────────────────────────────────────────

    private void Update()
    {
        if (!_acceptInput || _input == null || _input.CurrentMap != InputManager.ActionMapType.LookCloser)
            return;

        // the mouse moves it like a cursor; sticks, D-pad and keys push it along
        Vector2 move = Vector2.zero;
        var look = _input.LookCloserLookAction;
        Vector2 looked = look.ReadValue<Vector2>();
        move += look.activeControl?.device is Gamepad
            ? looked * _stickSpeed * Time.deltaTime
            : looked * _metresPerPixel;
        if (Gamepad.current != null)
            move += Gamepad.current.leftStick.ReadValue() * _stickSpeed * Time.deltaTime;
        move += _input.LookCloserDirectionAction.ReadValue<Vector2>() * _keysSpeed * Time.deltaTime;

        Vector2 to = _cursor + move;
        to.x = Mathf.Clamp(to.x, -Width * 0.5f + 0.02f, Width * 0.5f - 0.02f);
        to.y = Mathf.Clamp(to.y, -Height * 0.5f + 0.02f, Height * 0.5f - 0.02f);
        MoveHand(to);

        bool grab = _input.LookCloserActionAction.IsPressed()
                 || (Mouse.current != null && Mouse.current.leftButton.isPressed)
                 || (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed);
        bool pressed = grab && !_grabWasDown;
        _grabWasDown = grab;

        if (_held != null)
        {
            // it slips under the closed fingers, wherever on it we took it
            _heldOffset = Vector2.Lerp(_heldOffset, _heldTarget, 1f - Mathf.Exp(-25f * Time.deltaTime));
            Place(_held.T, _cursor + _heldOffset);
            if (!grab)
                Drop();
            return;
        }

        // the hand closes on every press, whether or not there's something under it to take;
        // a hand already closed doesn't pick up what it's dragged over
        Hover(PieceUnderHand());
        if (pressed && _hovered != null)
            Grab(_hovered);
        else
            SetHolding(grab);
    }

    // The game's own hint label, as over a door: on the note or coin the hand can take, with the
    // grab key for the device in use.
    private void LateUpdate()
    {
        float tray = _acceptInput && _held != null ? 1f : 0f;
        if (!Mathf.Approximately(_trayFade, tray))
        {
            _trayFade = Mathf.MoveTowards(_trayFade, tray, Time.deltaTime / Mathf.Max(_trayFadeTime, 0.01f));
            FadeTray();
        }

        var label = _hints != null ? _hints.InteractWorldHint : null;
        if (label == null)
            return;

        var piece = _acceptInput && _held == null ? _hovered : null;
        if (piece == null)
        {
            HideHint();
            return;
        }

        string text = piece.OnTray ? _takeBackHint : _takeHint;
        if (_hintShown && label.IsShowing(piece.T, text))
            return;
        // just above it on the screen
        Vector3 offset = transform.up * (piece.Half.y + 0.045f);
        label.Show(piece.T, text, offset, _grabKey, _grabXboxSprite, _grabPlaystationSprite, _hintScale, HintOrder);
        _hintShown = true;
    }

    private void HideHint()
    {
        if (!_hintShown)
            return;
        _hintShown = false;
        if (_hints != null && _hints.InteractWorldHint != null)
            _hints.InteractWorldHint.Hide();
    }

    // from the fingertips to where the closed hand holds things
    private Vector2 HoldSpot()
    {
        var sprite = _art.HandGrab != null ? _art.HandGrab : _art.HandOpen;
        float scale = _hand.localScale.x;
        return HotSpotOffset(sprite, _art.HandHoldSpot, scale) - HotSpotOffset(sprite, _art.HandHotSpot, scale);
    }

    // the topmost note or coin the fingertips are on (or within reach of); failing that, the one
    // lying under the fingers, where a piece just put down is
    private Piece PieceUnderHand() => PieceAt(_cursor) ?? PieceAt(_cursor + HoldSpot());

    private Piece PieceAt(Vector2 point)
    {
        Piece best = null;
        foreach (var piece in _pieces)
        {
            Vector2 d = point - At(piece.T);
            if (Mathf.Abs(d.x) > piece.Half.x + _reach || Mathf.Abs(d.y) > piece.Half.y + _reach)
                continue;
            if (best == null || piece.Renderer.sortingOrder > best.Renderer.sortingOrder)
                best = piece;
        }
        return best;
    }

    private void Hover(Piece piece)
    {
        if (_hovered == piece)
            return;
        if (_hovered != null)
            _hovered.T.localScale = Vector3.one * _hovered.Scale;
        _hovered = piece;
        if (_hovered != null)
            _hovered.T.localScale = Vector3.one * (_hovered.Scale * 1.07f);
    }

    private void Grab(Piece piece)
    {
        _held = piece;
        _heldOffset = At(piece.T) - _cursor;
        // held by its upper part, under the fingers; sideways it stays as taken, but not so far
        // out that the hand isn't on it
        Vector2 hold = HoldSpot();
        float aside = Mathf.Clamp(_heldOffset.x - hold.x, -piece.Half.x * 0.6f, piece.Half.x * 0.6f);
        _heldTarget = new Vector2(hold.x + aside, hold.y - piece.Half.y * _moneyGrip);
        if (_topOrder >= ProductOrder - 1)
            Restack();
        piece.Renderer.sortingOrder = ++_topOrder;
        SetHolding(true);
    }

    // after a lot of picking up: pack the money's drawing order back down, keeping who's over whom
    private void Restack()
    {
        var byOrder = new List<Piece>(_pieces);
        byOrder.Sort((a, b) => a.Renderer.sortingOrder.CompareTo(b.Renderer.sortingOrder));
        for (int i = 0; i < byOrder.Count; i++)
            byOrder[i].Renderer.sortingOrder = MoneyOrder + i;
        _topOrder = MoneyOrder + byOrder.Count;
    }

    private void Drop()
    {
        var piece = _held;
        _held = null;
        SetHolding(false);

        Vector2 at = At(piece.T);
        Vector2 fromTray = at - TrayCentre;
        piece.OnTray = Mathf.Abs(fromTray.x) <= _traySize.x * 0.5f && Mathf.Abs(fromTray.y) <= _traySize.y * 0.5f;
        if (piece.OnTray)
        {
            // wholly on the tray
            float roomX = Mathf.Max(0f, _traySize.x * 0.5f - piece.Half.x), roomY = Mathf.Max(0f, _traySize.y * 0.5f - piece.Half.y);
            Place(piece.T, TrayCentre + new Vector2(Mathf.Clamp(fromTray.x, -roomX, roomX), Mathf.Clamp(fromTray.y, -roomY, roomY)));
        }

        int total = 0;
        foreach (var p in _pieces)
            if (p.OnTray)
                total += p.Money.Value;

        if (total == _owner.Price)
            StartCoroutine(TakePayment());
        else if (total > _owner.Price)
            StartCoroutine(PushBack());
    }

    // ── the scenes ──────────────────────────────────────────────────────────────

    // We hand the list over, the note with the sum comes back, our money slides out.
    private IEnumerator Intro()
    {
        _acceptInput = false;
        foreach (var piece in _pieces)
            Place(piece.T, piece.Home + Vector2.down * 0.7f);
        Place(_note, new Vector2(SellerAway.x, 1.2f));
        MoveSeller(SellerAway);
        SetHolding(false);
        MoveHand(HandAway);
        // the hands wait for the camera to arrive (the tray comes only once we pick money up)
        StartCoroutine(Fade(0f, 1f, 0.5f));
        yield return CameraArrives();

        if (_list != null)
        {
            SetHolding(true);
            Place(_list, _cursor + Vector2.up * 0.03f);
            yield return HandTo(new Vector2(0f, -0.02f), 0.55f, _list);
            yield return new WaitForSeconds(0.2f);
            yield return SellerTo(new Vector2(0.01f, 0.12f), 0.45f);
            SetHolding(false);
            StartCoroutine(HandTo(HandHome, 0.45f));
            yield return SellerTo(SellerAway, 0.5f, _list);
            yield return new WaitForSeconds(0.45f);
        }
        else
        {
            yield return HandTo(HandHome, 0.45f);
        }

        Place(_note, SellerAway + Vector2.down * 0.03f);
        yield return SellerTo(NoteSpot + Vector2.up * 0.03f, 0.55f, _note);
        yield return new WaitForSeconds(0.15f);
        yield return SellerTo(SellerAway, 0.45f);

        for (int i = 0; i < _pieces.Count; i++)
            StartCoroutine(Slide(_pieces[i].T, _pieces[i].Home, 0.35f, i * 0.05f));
        yield return new WaitForSeconds(0.35f + _pieces.Count * 0.05f);

        _introDone = true;
        _acceptInput = true;
    }

    // the camera is still on its way from the player's eyes: wait until it hangs over the counter
    private static IEnumerator CameraArrives()
    {
        yield return null;
        yield return null;
        var brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
        for (float t = 0f; brain != null && brain.IsBlending && t < 4f; t += Time.deltaTime)
            yield return null;
    }

    // back at the counter after leaving it: everything as it was, nothing on the tray
    private IEnumerator Resume()
    {
        Place(_note, NoteSpot);
        MoveSeller(SellerAway);
        SetHolding(false);
        MoveHand(HandHome);
        yield return Fade(0f, 1f, 0.35f);
        _acceptInput = true;
    }

    // too much on the tray: the seller wags a hand over it and the money goes back to us
    private IEnumerator PushBack()
    {
        _acceptInput = false;
        Hover(null);
        _owner.WrongSum();
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(SfxClips.NotAllowed, volumeScale: 1f);

        Vector2 over = TrayCentre + Vector2.up * 0.16f;
        yield return SellerTo(over, 0.3f);
        for (int i = 0; i < 3; i++)
        {
            yield return SellerTo(over + Vector2.right * 0.06f, 0.09f);
            yield return SellerTo(over + Vector2.left * 0.06f, 0.09f);
        }
        foreach (var piece in _pieces)
            if (piece.OnTray)
            {
                piece.OnTray = false;
                StartCoroutine(Slide(piece.T, piece.Home, 0.35f, 0f));
            }
        yield return SellerTo(SellerAway, 0.4f);
        _acceptInput = true;
    }

    // the exact sum: the seller takes it, pushes the goods over, and we take them
    private IEnumerator TakePayment()
    {
        _acceptInput = false;
        Hover(null);
        Paid = true;

        yield return new WaitForSeconds(0.25f);
        yield return SellerTo(TrayCentre + Vector2.up * 0.1f, 0.4f);
        foreach (var piece in _pieces)
            if (piece.OnTray)
                StartCoroutine(Slide(piece.T, At(piece.T) + Vector2.up * 1.1f, 0.5f, 0f));
        yield return SellerTo(SellerAway, 0.5f);
        yield return new WaitForSeconds(0.4f);

        if (_products.Count > 0)
        {
            MoveSeller(new Vector2(0f, 1.1f));
            foreach (var product in _products)
                StartCoroutine(Slide(product, At(product) + Vector2.down * 0.85f, 0.55f, 0f));
            yield return SellerTo(new Vector2(0f, 0.24f), 0.55f);
            yield return SellerTo(SellerAway, 0.45f);
            yield return new WaitForSeconds(0.3f);

            yield return HandTo(new Vector2(0f, 0.04f), 0.35f);
            SetHolding(true);
            yield return new WaitForSeconds(0.15f);
            foreach (var product in _products)
                StartCoroutine(Slide(product, At(product) + Vector2.down * 1.1f, 0.55f, 0f));
            yield return HandTo(new Vector2(0f, -1.05f), 0.55f);
        }

        yield return Fade(1f, 0f, 0.3f);
        _owner.HandoverDone();
    }

    // ── small movers ────────────────────────────────────────────────────────────

    private static float Ease(float t) => t * t * (3f - 2f * t);

    private IEnumerator Fade(float from, float to, float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            SetFade(Mathf.Lerp(from, to, t / seconds));
            yield return null;
        }
        SetFade(to);
    }

    private IEnumerator Slide(Transform item, Vector2 to, float seconds, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);
        Vector2 from = At(item);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Place(item, Vector2.Lerp(from, to, Ease(t / seconds)));
            yield return null;
        }
        Place(item, to);
    }

    private IEnumerator HandTo(Vector2 to, float seconds, Transform carried = null) =>
        Travel(() => _cursor, MoveHand, to, seconds, carried);

    private IEnumerator SellerTo(Vector2 to, float seconds, Transform carried = null) =>
        Travel(() => _seller, MoveSeller, to, seconds, carried);

    // moves a hand, taking along whatever it carries
    private IEnumerator Travel(Func<Vector2> where, Action<Vector2> move, Vector2 to, float seconds, Transform carried)
    {
        Vector2 from = where();
        Vector2 carryOffset = carried != null ? At(carried) - from : Vector2.zero;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Vector2 at = Vector2.Lerp(from, to, Ease(t / seconds));
            move(at);
            if (carried != null)
                Place(carried, at + carryOffset);
            yield return null;
        }
        move(to);
        if (carried != null)
            Place(carried, to + carryOffset);
    }
}
