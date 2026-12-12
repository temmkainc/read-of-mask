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

    private void Awake()
    {
        _camera = Camera.main;

        if (_deviceAdaptiveHint == null)
            _deviceAdaptiveHint = GetComponentInChildren<DeviceAdaptiveHint>();

        DrawEverythingOnTop();
        Hide();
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
        if (dir != Vector3.zero)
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
        _target  = target;
        _offset  = new Vector3(xOffset, yOffset, zOffset);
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
