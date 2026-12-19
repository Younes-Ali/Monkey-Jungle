using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Puzzle 4 (part A): a floor button. The signal "puzzleId" is ON while the monkey stands on it.
/// Latched = stays pressed forever. Release Delay = stays pressed this many seconds after the monkey leaves
/// (gives time to run to the gate). Needs a trigger Collider2D covering the plate and a SpriteRenderer.
/// </summary>
public class PressurePlate : MonoBehaviour
{
    public string puzzleId = "plateA";
    public bool latched = false;
    [Tooltip("Seconds the plate stays down after the monkey steps off (ignored when latched).")]
    public float releaseDelay = 0f;

    [Header("Look")]
    public SpriteRenderer plateRenderer;
    public Sprite upSprite;
    public Sprite downSprite;
    public Sprite sparkleSprite;

    [Header("Events (play a sound here)")]
    public UnityEvent onPressed;
    public UnityEvent onReleased;

    public bool IsPressed { get; private set; }
    private readonly HashSet<Collider2D> occupants = new HashSet<Collider2D>();
    private float releaseAt = -1f;

    private void Awake()
    {
        if (plateRenderer == null) plateRenderer = GetComponentInChildren<SpriteRenderer>();
        Refresh();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (PlatformUtility.GetMonkey(other) == null) return;
        occupants.Add(other);
        releaseAt = -1f;
        if (!IsPressed) SetPressed(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!occupants.Remove(other)) return;
        if (occupants.Count > 0 || latched) return;
        releaseAt = Time.time + Mathf.Max(0f, releaseDelay);
    }

    private void Update()
    {
        if (IsPressed && !latched && occupants.Count == 0 && releaseAt >= 0f && Time.time >= releaseAt)
        {
            releaseAt = -1f;
            SetPressed(false);
        }
    }

    private void SetPressed(bool pressed)
    {
        IsPressed = pressed;
        Refresh();
        PuzzleHub.Signal(puzzleId, pressed);
        if (pressed)
        {
            AudioManager.Play("sfx_button", 0.55f, 0.9f, 0.02f);
            EffectUtility.Burst(transform.position + Vector3.up * 0.2f, new Color(1f, 0.85f, 0.3f, 1f), sparkleSprite, 8, 0.15f, 2f, 0.4f);
            onPressed?.Invoke();
        }
        else onReleased?.Invoke();
    }

    private void Refresh()
    {
        if (plateRenderer == null) return;
        Sprite s = IsPressed ? downSprite : upSprite;
        if (s != null) plateRenderer.sprite = s;
    }
}
