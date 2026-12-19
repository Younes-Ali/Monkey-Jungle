using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A stone gate that blocks the way until enough PressureButtons are pressed.
/// When it opens it slides up (or in Open Offset direction) and its blocker collider is disabled.
/// </summary>
public class ButtonGate : MonoBehaviour
{
    [Header("Logic")]
    public PressureButton[] buttons;
    [Tooltip("How many buttons must be pressed. 0 = all of them.")]
    public int requiredCount = 0;

    [Header("Gate")]
    [Tooltip("Child that slides away. Defaults to this object.")]
    public Transform gateVisual;
    public Vector2 openOffset = new Vector2(0f, 3.4f);
    public float speed = 3f;
    [Tooltip("Solid (non trigger) collider that blocks the monkey.")]
    public Collider2D gateCollider;
    public string openMessage = "The gate is open!";

    [Header("Events")]
    public UnityEvent onOpened = new UnityEvent();

    public bool IsOpen { get; private set; }

    private Vector3 closedPosition;
    private Vector3 openPosition;
    private Collider2D[] blockers;

    private void Awake()
    {
        if (gateVisual == null) gateVisual = transform;
        closedPosition = gateVisual.position;
        openPosition = closedPosition + (Vector3)openOffset;
        if (gateCollider == null) gateCollider = GetComponentInChildren<Collider2D>();

        // every solid collider of the gate (including the tall invisible blocker) blocks the way
        blockers = GetComponentsInChildren<Collider2D>(true);
    }

    private void Update()
    {
        if (IsOpen)
        {
            gateVisual.position = Vector3.MoveTowards(gateVisual.position, openPosition, speed * Time.deltaTime);
            return;
        }

        int required = requiredCount > 0 ? requiredCount : (buttons == null ? 0 : buttons.Length);
        if (required <= 0) return;

        int pressed = 0;
        if (buttons != null)
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i] != null && buttons[i].IsPressed) pressed++;

        if (pressed >= required) Open();
    }

    // ------------------------------------------------------------------ public API
    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        SetBlockers(false);
        AudioManager.Play("sfx_gate_open", 0.8f);
        DoorUnlock.PostMessage(openMessage);
        EffectUtility.Burst(transform.position + Vector3.up * 0.8f, new Color(0.85f, 0.85f, 0.9f, 1f), null, 14, 0.2f, 3f, 0.6f);
        onOpened?.Invoke();
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        gateVisual.position = closedPosition;
        SetBlockers(true);
    }

    private void SetBlockers(bool value)
    {
        if (blockers != null)
            for (int i = 0; i < blockers.Length; i++)
                if (blockers[i] != null && !blockers[i].isTrigger) blockers[i].enabled = value;
        if (gateCollider != null) gateCollider.enabled = value;
    }
}
