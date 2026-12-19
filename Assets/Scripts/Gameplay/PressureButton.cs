using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A floor button the monkey stands on. It moves down and turns green while pressed.
/// Latch = true (default) keeps it pressed after the monkey walks away, so one monkey can
/// press several buttons in a row - perfect for a ButtonGate.
/// Needs a trigger Collider2D.
/// </summary>
public class PressureButton : MonoBehaviour
{
    [Header("Behaviour")]
    [Tooltip("Stays pressed after the monkey steps off.")]
    public bool latch = true;

    [Header("Look")]
    [Tooltip("Child that moves down when the button is pressed.")]
    public Transform buttonTop;
    public SpriteRenderer buttonRenderer;
    public float pressDepth = 0.1f;
    public Color upColor = new Color(0.92f, 0.38f, 0.28f, 1f);
    public Color downColor = new Color(0.35f, 0.88f, 0.40f, 1f);

    [Header("Events")]
    public UnityEvent onPressed = new UnityEvent();
    public UnityEvent onReleased = new UnityEvent();

    public bool IsPressed { get; private set; }

    private Vector3 topStart;
    private int contacts;

    private void Awake()
    {
        if (buttonTop == null) buttonTop = transform;
        topStart = buttonTop.localPosition;
        ApplyVisual();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (PlatformUtility.GetMonkey(other) == null) return;
        contacts++;
        if (!IsPressed) Press();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (PlatformUtility.GetMonkey(other) == null) return;
        contacts = Mathf.Max(0, contacts - 1);
        if (!latch && contacts == 0) Release();
    }

    // ------------------------------------------------------------------ public API
    public void Press()
    {
        if (IsPressed) return;
        IsPressed = true;
        ApplyVisual();
        AudioManager.Play("sfx_button", 0.65f, 1.02f, 0.03f);
        EffectUtility.Burst(transform.position + Vector3.up * 0.2f, downColor, null, 8, 0.14f, 1.8f, 0.4f);
        onPressed?.Invoke();
    }

    public void Release()
    {
        if (!IsPressed) return;
        IsPressed = false;
        ApplyVisual();
        onReleased?.Invoke();
    }

    public void ResetButton()
    {
        contacts = 0;
        Release();
    }

    private void ApplyVisual()
    {
        if (buttonTop != null)
            buttonTop.localPosition = topStart + new Vector3(0f, IsPressed ? -pressDepth : 0f, 0f);
        if (buttonRenderer != null)
            buttonRenderer.color = IsPressed ? downColor : upColor;
    }
}
