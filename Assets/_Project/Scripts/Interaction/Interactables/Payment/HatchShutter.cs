using System.Collections;
using UnityEngine;

/// <summary>
/// A shutter over a serving hatch (the kiosk's window): rolled up out of sight until it's told to
/// close, then it rolls down from the top and covers the opening - the seller is done with us.
/// Place it as it is when shut, filling the opening; it hides itself when the game starts.
/// A PaymentInteractable closes its shutter once it's paid; Close and Open can also be called
/// from any event.
/// </summary>
public class HatchShutter : MonoBehaviour
{
    [Tooltip("Seconds to roll all the way down (or up).")]
    [SerializeField, Min(0.01f)] private float _duration = 0.9f;
    [Tooltip("Seconds before it starts moving, once told to.")]
    [SerializeField, Min(0f)] private float _delay = 0.3f;
    [Tooltip("Shut from the start, to be opened later.")]
    [SerializeField] private bool _startsShut;

    private Vector3 _shutPosition, _shutScale;
    private Renderer[] _renderers;
    private Collider[] _colliders;
    private Coroutine _rolling;
    private float _shut;        // 0 rolled up .. 1 all the way down

    public bool IsShut => _shut >= 1f;

    private void Awake()
    {
        _shutPosition = transform.localPosition;
        _shutScale = transform.localScale;
        _renderers = GetComponentsInChildren<Renderer>(true);
        _colliders = GetComponentsInChildren<Collider>(true);
        Apply(_startsShut ? 1f : 0f);
    }

    public void Close() => RollTo(1f);
    public void Open() => RollTo(0f);

    private void RollTo(float target)
    {
        if (!isActiveAndEnabled)
        {
            Apply(target);
            return;
        }
        if (_rolling != null)
            StopCoroutine(_rolling);
        _rolling = StartCoroutine(Roll(target));
    }

    private IEnumerator Roll(float target)
    {
        if (_delay > 0f)
            yield return new WaitForSeconds(_delay);
        float from = _shut;
        float seconds = _duration * Mathf.Abs(target - from);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            Apply(Mathf.Lerp(from, target, k * k * (3f - 2f * k)));
            yield return null;
        }
        Apply(target);
        _rolling = null;
    }

    // its top edge stays where it is; the rest comes down from it
    private void Apply(float shut)
    {
        _shut = shut;
        bool there = shut > 0.001f;
        foreach (var r in _renderers)
            r.enabled = there;
        foreach (var c in _colliders)
            c.enabled = there;
        var scale = _shutScale;
        scale.y *= Mathf.Max(shut, 0.001f);
        transform.localScale = scale;
        transform.localPosition = _shutPosition + transform.localRotation * Vector3.up * (_shutScale.y * (1f - shut) * 0.5f);
    }
}
