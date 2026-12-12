using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public class WorldHintLabel : MonoBehaviour
{
    [SerializeField] private DeviceAdaptiveHint _deviceAdaptiveHint;

    private Transform _target;
    private Vector3   _offset;
    private Camera    _camera;
    private int       _framesToCheck;   // TMP adds its icon sub-meshes a frame or two after the text changes

    // as set up in the scene, to go back to after something borrowed the label (see the long Show)
    private Canvas  _canvas;
    private Vector3 _baseScale;
    private int     _baseOrder;
    private bool    _baseKnown;
    private bool    _flatToScreen;   // borrowed by a close-up view: lie flat on the screen, as the camera sees it

    private void Awake()
    {
        _camera = Camera.main;

        if (_deviceAdaptiveHint == null)
            _deviceAdaptiveHint = GetComponentInChildren<DeviceAdaptiveHint>();

        RememberBase();
        DrawEverythingOnTop();
        Hide();
    }

    private void RememberBase()
    {
        if (_baseKnown) return;
        _baseKnown = true;
        _canvas = GetComponent<Canvas>();
        _baseScale = transform.localScale;
        _baseOrder = _canvas.sortingOrder;
    }

    private void LateUpdate()
    {
        if (_target == null) return;
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;

        // TMP adds sub-meshes for icons (gamepad buttons) as children when the text needs them
        if (_framesToCheck > 0)
        {
            _framesToCheck--;
            DrawEverythingOnTop();
        }

        transform.position = _target.position + _offset;

        Vector3 dir = transform.position - _camera.transform.position;
        if (_flatToScreen)
            transform.rotation = _camera.transform.rotation;
        else if (dir != Vector3.zero)
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
    }

    // The label hangs in the world but is drawn over it (see DrawOnTop): whatever stands between it
    // and the camera - the door it's on, the cabinet its target sits in, a wall beside it - can't
    // hide it or cut through it, and it keeps its size.
    private void DrawEverythingOnTop()
    {
        foreach (var graphic in GetComponentsInChildren<Graphic>(true))
            if (!graphic.TryGetComponent<DrawOnTop>(out _))
                graphic.gameObject.AddComponent<DrawOnTop>();
    }

    public void Show(Transform target, string hintLabel, float xOffset, float yOffset, float zOffset)
    {
        RememberBase();
        transform.localScale = _baseScale;
        _canvas.sortingOrder = _baseOrder;
        _flatToScreen = false;
        _deviceAdaptiveHint.ClearKeys();
        Display(target, hintLabel, new Vector3(xOffset, yOffset, zOffset));
    }

    /// <summary>
    /// For an interaction with controls of its own (the paying counter): the same label, with that
    /// interaction's keys, `scale` times its usual size (the camera may be much nearer than a
    /// player stands), flat on the screen whichever way the camera looks, and drawn at
    /// `sortingOrder` (over that interaction's own sprites). The next
    /// ordinary Show puts all of it back.
    /// </summary>
    public void Show(Transform target, string hintLabel, Vector3 offset,
                     string keyboardKey, string xboxSpriteName, string playstationSpriteName, float scale, int sortingOrder)
    {
        RememberBase();
        transform.localScale = _baseScale * scale;
        _canvas.sortingOrder = sortingOrder;
        _flatToScreen = true;
        _deviceAdaptiveHint.SetKeys(keyboardKey, xboxSpriteName, playstationSpriteName);
        Display(target, hintLabel, offset);
    }

    /// <summary>True while it's up on this target with this text.</summary>
    public bool IsShowing(Transform target, string hintLabel) =>
        _target == target && gameObject.activeSelf && _deviceAdaptiveHint.Label == hintLabel;

    private void Display(Transform target, string hintLabel, Vector3 offset)
    {
        _target  = target;
        _offset  = offset;
        _deviceAdaptiveHint.Label = hintLabel;
        _deviceAdaptiveHint.Refresh();
        gameObject.SetActive(true);
        DrawEverythingOnTop();
        _framesToCheck = 3;
    }

    public void Hide()
    {
        _target = null;
        gameObject.SetActive(false);
    }
}
