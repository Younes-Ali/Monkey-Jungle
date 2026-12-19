using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A lever / switch that the monkey touches (walk into it).
/// It swaps its look and raises On Activated / On Deactivated so anything can be wired to it
/// (bridge, hidden key reveal, gate...). Needs a trigger Collider2D.
/// </summary>
public class PuzzleSwitch : MonoBehaviour
{
    [Header("Behaviour")]
    [Tooltip("A one-shot switch cannot be turned off again.")]
    public bool oneShot = true;
    public bool startsOn = false;

    [Header("Look")]
    [Tooltip("Rotated child that looks like the lever handle.")]
    public Transform lever;
    public float offAngle = 34f;
    public float onAngle = -34f;
    public SpriteRenderer baseRenderer;
    public Color offColor = new Color(0.78f, 0.34f, 0.20f, 1f);
    public Color onColor = new Color(0.32f, 0.80f, 0.36f, 1f);

    [Header("Events")]
    public UnityEvent onActivated = new UnityEvent();
    public UnityEvent onDeactivated = new UnityEvent();

    public bool IsOn { get; private set; }

    private void Awake()
    {
        IsOn = startsOn;
        ApplyVisual();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (PlatformUtility.GetMonkey(other) == null) return;
        if (oneShot)
        {
            if (!IsOn) SetOn(true);
        }
        else SetOn(!IsOn);
    }

    // ------------------------------------------------------------------ public API
    public void Activate() { SetOn(true); }

    public void Deactivate()
    {
        if (!oneShot) SetOn(false);
    }

    public void Toggle()
    {
        SetOn(!IsOn);
    }

    public void SetOn(bool value)
    {
        if (value == IsOn) return;
        if (oneShot && !value) return;

        IsOn = value;
        ApplyVisual();
        AudioManager.Play("sfx_switch", 0.8f, value ? 1f : 0.85f, 0.02f);
        EffectUtility.Burst(transform.position + Vector3.up * 0.7f, value ? onColor : offColor,
                            null, 9, 0.16f, 2.2f, 0.45f);

        if (value) onActivated?.Invoke();
        else onDeactivated?.Invoke();
    }

    private void ApplyVisual()
    {
        if (lever != null)
            lever.localEulerAngles = new Vector3(0f, 0f, IsOn ? onAngle : offAngle);
        if (baseRenderer != null)
            baseRenderer.color = IsOn ? onColor : offColor;
    }
}
