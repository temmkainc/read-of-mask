using System;
using UnityEngine;
using Zenject;

/// <summary>
/// A double door between two places: the player opens it by interacting with either leaf, walks
/// through, and it shuts behind them. Opening it ends Open During's level (see
/// PassageDoorOpenedCondition), so the next place is already there behind the leaves. The level
/// left behind is destroyed only once the door has shut (LevelManager waits for OnPassed).
///
/// Interaction opens it only while Open During's level is being played; after that it stays
/// shut. A trigger can open it again later: call Open() (or Unlock() to let the player open it),
/// or list conditions in Reopen When, e.g. a WordPassCompleteCondition. Reopened, it switches
/// Show When Reopened back on (the place behind it a level hid) and stays free to use both ways
/// until Lock().
///
/// The leaves always swing away from the player who opens it, so they never come at them.
///
/// Without Open During it's an ordinary door (the school's double doors): the player opens and closes
/// it by hand, as often as they like, and it never shuts by itself. Only a door that ends a level
/// shuts behind the player.
///
/// Setup: each leaf hangs on a hinge pivot (a child at the hinge, Y up); the leaves are the
/// pivots' children, with their colliders and a PassageDoorLeaf. Through points from the side
/// the leaves are mounted on (the swing side) to the far side.
/// </summary>
public class PassageDoor : MonoBehaviour, ILevelPassage
{
    /// <summary>The door opened (by the player or by Open()). The next level can switch on now.</summary>
    public event Action OnOpened;
    /// <summary>The player is through and the door has shut behind them.</summary>
    public event Action OnPassed;

    [Serializable]
    private class Leaf
    {
        [Tooltip("The hinge pivot the leaf turns on (rotated about its Y).")]
        public Transform Hinge;
        [Tooltip("+1 or -1: which way about the hinge's Y the leaf turns to open toward the swing side (the side it's mounted on).")]
        public float Direction = 1f;
        [NonSerialized] public Quaternion Closed;
    }

    [Header("Leaves")]
    [SerializeField] private Leaf[] _leaves = Array.Empty<Leaf>();
    [Tooltip("Degrees each leaf turns to open toward the swing side.")]
    [SerializeField] private float _openAngle = 95f;
    [Tooltip("Degrees each leaf turns to open toward the far side, through the doorway (no more than 90, " +
        "or the leaves turn into the wall beside the doorway).")]
    [SerializeField] private float _openAngleThrough = 90f;
    [Tooltip("Seconds to open, like a single door (DoorInteractable).")]
    [SerializeField] private float _openDuration = 0.5f;
    [Tooltip("Seconds to shut, like a single door.")]
    [SerializeField] private float _closeDuration = 0.5f;

    [Header("Passing Through")]
    [Tooltip("Direction (in this object's space) from the swing side, where the leaves open, to the far side.")]
    [SerializeField] private Vector3 _through = Vector3.forward;
    [Tooltip("How far past the doorway the player has to be before the door shuts behind them.")]
    [SerializeField] private float _closeBehindDistance = 1.6f;

    [Header("When It Opens")]
    [Tooltip("The player can open it only while this level is being played. Leave empty to ignore levels.")]
    [SerializeField] private LevelBase _openDuring;
    [Tooltip("Open the door again when any of these conditions is met (e.g. a word passed). Each must be an ILevelCompleteCondition.")]
    [SerializeField] private MonoBehaviour[] _reopenWhen = Array.Empty<MonoBehaviour>();
    [Tooltip("On: Reopen When opens the door by itself. Off: it only unlocks it, for the player to open.")]
    [SerializeField] private bool _openWhenReopened = true;
    [Tooltip("Switched back on when the door is opened or unlocked by a trigger: the place behind it that a level hid " +
        "(see LevelBase's Objects To Hide On Enter).")]
    [SerializeField] private GameObject[] _showWhenReopened = Array.Empty<GameObject>();

    [Header("Outline")]
    [Tooltip("The door's one outline, on this object so it goes round both leaves. Only what's seen is outlined " +
        "(see ScreenOutlines), so the leaves' edges inside the wall leave it the doorway's shape. Lit while the player looks at either leaf.")]
    [SerializeField] private Outline _outline;

    [Header("Hints and Sound")]
    [SerializeField] private string _openHint = "Open door";
    [SerializeField] private string _closeHint = "Close door";
    [SerializeField] private string _lockedHint = "Try to open";
    [SerializeField] private bool _withSfx = true;
    [SerializeField][Range(0f, 1f)] private float _sfxVolume = 0.6f;

    [Inject(Optional = true)] private PlayerFirstPersonHandsController _handsController;

    private PlayerController _player;
    private float _open;            // 0 shut, 1 open
    private bool _wantOpen;
    private bool _passing;          // opened, waiting for the player to go through
    private bool _unlocked;         // opened up by a trigger, regardless of Open During
    private bool _locked;           // locked by hand (Lock())
    private bool _usedUp;           // the player went through; stays shut until unlocked again
    private bool _hasOpenDuring;
    private float _startSide = -1f;     // which side of the doorway the player opened it from (-1: the swing side)
    private float _swing = 1f;          // +1: leaves open toward the swing side, -1: through to the far side
    private float _leafReach;           // how far a leaf reaches from its hinge
    private Collider[] _leafColliders = Array.Empty<Collider>();

    // only a door that ends a level holds the level manager up while the player goes through
    public bool IsTransitioning => _passing && _hasOpenDuring;
    public bool IsOpen => _wantOpen;
    public Outline Outline => _outline;
    /// <summary>Where the door's one hint hangs: the middle of the shut leaves, wherever they swing.</summary>
    public Transform HintAnchor { get; private set; }
    /// <summary>Whether the player can open it right now.</summary>
    public bool CanOpen => !_locked && (_unlocked || (!_usedUp && IsLevelOpen));
    /// <summary>Whether the player can shut it again by hand (an ordinary door, or one a trigger unlocked).</summary>
    public bool CanClose => _wantOpen && !_locked && (!_hasOpenDuring || _unlocked);
    public string HintLabel => CanClose ? _closeHint : CanOpen ? _openHint : _lockedHint;
    /// <summary>The hint text changed (open/locked).</summary>
    public event Action OnHintChanged;

    // once Open During's level is destroyed it's over for good
    private bool IsLevelOpen => !_hasOpenDuring || (_openDuring != null && _openDuring.IsRunning);

    private void Awake()
    {
        _hasOpenDuring = _openDuring != null;
        foreach (var leaf in _leaves)
        {
            if (leaf.Hinge == null)
                continue;
            leaf.Closed = leaf.Hinge.localRotation;
            foreach (var r in leaf.Hinge.GetComponentsInChildren<Renderer>(true))
            {
                Vector3 offset = r.bounds.center - leaf.Hinge.position;
                offset.y = 0f;
                _leafReach = Mathf.Max(_leafReach, offset.magnitude + Mathf.Max(r.bounds.extents.x, r.bounds.extents.z));
            }
        }

        // the leaves move, and occlusion culling mustn't take them for part of the baked walls
        foreach (var part in GetComponentsInChildren<Renderer>(true))
            part.allowOcclusionWhenDynamic = false;
        _leafColliders = GetComponentsInChildren<Collider>(true);

        // one hint for both leaves, in the middle of the doorway (the leaves still shut)
        var middle = Vector3.zero;
        int count = 0;
        foreach (var c in _leafColliders)
            if (c.enabled && c.gameObject.activeInHierarchy)
            {
                middle += c.bounds.center;
                count++;
            }
        HintAnchor = new GameObject("HintPoint").transform;
        HintAnchor.SetParent(transform, false);
        HintAnchor.position = count > 0 ? middle / count : transform.position;

        foreach (var condition in _reopenWhen)
            if (condition is ILevelCompleteCondition c)
                c.OnConditionMet += On_ReopenConditionMet;
    }

    private void OnDestroy()
    {
        foreach (var condition in _reopenWhen)
            if (condition is ILevelCompleteCondition c)
                c.OnConditionMet -= On_ReopenConditionMet;
    }

    private void OnDisable()
    {
        // destroyed with the place it belongs to while someone waits on it - let them go on
        if (_passing)
        {
            _passing = false;
            OnPassed?.Invoke();
        }
    }

    /// <summary>The player tried a leaf.</summary>
    public void TryOpen(Player player)
    {
        if (_wantOpen)
        {
            if (CanClose)
                Close();
            return;
        }

        if (!CanOpen)
        {
            _handsController?.PlayNotAllowedAnimation();
            return;
        }

        OpenDoor();
    }

    /// <summary>
    /// Opens the door from a trigger: shows what's behind it again and leaves it free to use both
    /// ways until Lock(). Safe to call from UnityEvents.
    /// </summary>
    public void Open()
    {
        _locked = false;
        _unlocked = true;
        ShowWhatsBehind();
        OpenDoor();
    }

    private void OpenDoor()
    {
        if (_wantOpen)
            return;

        _usedUp = false;
        _wantOpen = true;
        _passing = _hasOpenDuring;     // only a level's door waits for the player to go through and shuts behind them
        // the side they're on now is the side they'll leave behind (the swing side if unknown)
        float side = SideOfPlayer();
        _startSide = float.IsNaN(side) || side < 0f ? -1f : 1f;
        // away from them: from the swing side the leaves go through to the far side, and back
        _swing = _startSide < 0f ? -1f : 1f;
        if (_withSfx && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(SfxClips.DoorOpen, volumeScale: _sfxVolume);
        OnHintChanged?.Invoke();
        OnOpened?.Invoke();
    }

    /// <summary>Lets the player open it by hand again, both ways, even after its level is over, until Lock().</summary>
    public void Unlock()
    {
        _locked = false;
        _unlocked = true;
        _usedUp = false;
        ShowWhatsBehind();
        OnHintChanged?.Invoke();
    }

    private void ShowWhatsBehind()
    {
        foreach (var obj in _showWhenReopened)
            if (obj != null)
                obj.SetActive(true);
    }

    /// <summary>Keeps it shut until Unlock() or Open().</summary>
    public void Lock()
    {
        _locked = true;
        _unlocked = false;
        OnHintChanged?.Invoke();
    }

    /// <summary>Shuts it now, whoever's where (the leaves swing through, they don't push).</summary>
    public void Close()
    {
        if (!_wantOpen)
            return;

        _wantOpen = false;
        if (_withSfx && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(SfxClips.DoorClose, volumeScale: _sfxVolume);
        OnHintChanged?.Invoke();
    }

    private void On_ReopenConditionMet()
    {
        if (_openWhenReopened)
            Open();
        else
            Unlock();
    }

    private void Update()
    {
        if (_passing && _wantOpen)
            WatchPlayerGoThrough();

        float target = _wantOpen ? 1f : 0f;
        if (!Mathf.Approximately(_open, target))
        {
            float duration = _wantOpen ? _openDuration : _closeDuration;
            _open = Mathf.MoveTowards(_open, target, Time.deltaTime / Mathf.Max(duration, 0.01f));
            ApplyLeaves();
            SetCollidersSolid(false);   // swinging leaves never shove the player

            if (Mathf.Approximately(_open, target))
            {
                SetCollidersSolid(true);
                if (!_wantOpen && _passing)
                    FinishPassing();
            }
        }
    }

    // Once the player is well past the doorway on the other side from where they opened it, the
    // door shuts behind them. The leaves opened away from them, onto that side, so the player has to
    // be clear of their sweep first.
    private void WatchPlayerGoThrough()
    {
        float side = SideOfPlayer();
        if (float.IsNaN(side))
            return;

        float needed = Mathf.Max(_closeBehindDistance, _leafReach + 0.6f);
        if (side * -_startSide > needed)
            Close();
    }

    // How far the player is along Through from the doorway (NaN if there's no player).
    private float SideOfPlayer()
    {
        if (_player == null)
            _player = FindAnyObjectByType<PlayerController>();
        if (_player == null)
            return float.NaN;

        Vector3 local = transform.InverseTransformPoint(_player.transform.position);
        return Vector3.Dot(local, _through.normalized);
    }

    private void FinishPassing()
    {
        _passing = false;
        _usedUp = _hasOpenDuring;     // a level's door stays shut for good, unless a trigger unlocked it
        OnHintChanged?.Invoke();
        OnPassed?.Invoke();
    }

    private void ApplyLeaves()
    {
        // ease in and out, the way a single door swings (InOutQuad)
        float k = _open < 0.5f ? 2f * _open * _open : 1f - (2f - 2f * _open) * (2f - 2f * _open) * 0.5f;
        float angle = (_swing > 0f ? _openAngle : Mathf.Min(_openAngleThrough, 90f)) * _swing;
        foreach (var leaf in _leaves)
            if (leaf.Hinge != null)
                leaf.Hinge.localRotation = leaf.Closed * Quaternion.AngleAxis(leaf.Direction * angle * k, Vector3.up);
    }

    private void SetCollidersSolid(bool solid)
    {
        foreach (var c in _leafColliders)
            if (c != null)
                c.enabled = solid;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = Color.white;
        Vector3 through = _through.normalized;
        Gizmos.DrawLine(-through * 1.5f + Vector3.up * 0.05f, through * _closeBehindDistance + Vector3.up * 0.05f);
        Gizmos.DrawWireSphere(through * _closeBehindDistance + Vector3.up * 0.05f, 0.15f);
    }
}
