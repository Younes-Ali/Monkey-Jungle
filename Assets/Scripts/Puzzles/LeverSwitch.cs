using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Puzzle 1 (part A): a lever. Walk into it to pull it. Raises the signal "puzzleId" (bridges / gates listen to it).
/// Needs a trigger Collider2D and a SpriteRenderer.
/// </summary>
public class LeverSwitch : MonoBehaviour
{
    [Header("Puzzle")]
    public string puzzleId = "lever1";
    [Tooltip("ON = the lever stays pulled. OFF = each touch toggles it.")]
    public bool oneShot = true;
    public bool startOn = false;
    public string pulledMessage = "";

    [Header("Look")]
    public SpriteRenderer leverRenderer;
    public Sprite offSprite;
    public Sprite onSprite;
    public Sprite sparkleSprite;

    [Header("Events (play a sound here)")]
    public UnityEvent onPulled;

    public bool IsOn { get; private set; }
    private float nextAllowed;

    private void Awake()
    {
        if (leverRenderer == null) leverRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        if (startOn) Apply(true, false);
        else Refresh();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (Time.time < nextAllowed) return;
        if (PlatformUtility.GetMonkey(other) == null) return;
        if (oneShot && IsOn) return;
        nextAllowed = Time.time + 0.6f;
        Apply(!IsOn, true);
    }

    private void Apply(bool on, bool feedback)
    {
        IsOn = on;
        Refresh();
        PuzzleHub.Signal(puzzleId, on);
        if (!feedback) return;
        AudioManager.Play("sfx_switch", 0.85f, on ? 1f : 0.85f, 0.02f);
        EffectUtility.Burst(transform.position + Vector3.up * 0.6f, new Color(0.4f, 0.9f, 1f, 1f), sparkleSprite, 10, 0.18f, 2.5f, 0.5f);
        if (on) PuzzleHub.Message(pulledMessage);
        onPulled?.Invoke();
    }

    private void Refresh()
    {
        if (leverRenderer == null) return;
        Sprite s = IsOn ? onSprite : offSprite;
        if (s != null) leverRenderer.sprite = s;
    }
}
