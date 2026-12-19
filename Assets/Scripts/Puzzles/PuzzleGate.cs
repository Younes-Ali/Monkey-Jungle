using UnityEngine;

/// <summary>
/// Puzzle 4 (part B): a gate that slides open when ALL ids in "requiredIds" (comma separated) are on.
/// Works with pressure plates, levers and the rune puzzle. Needs a SpriteRenderer and a solid BoxCollider2D.
/// </summary>
public class PuzzleGate : MonoBehaviour
{
    [Tooltip("Comma separated ids, e.g. \"plateA,plateB\".")]
    public string requiredIds = "plateA,plateB";
    [Tooltip("How far the gate moves when open (world units).")]
    public Vector2 openOffset = new Vector2(0f, 3.5f);
    public float openTime = 0.8f;
    [Tooltip("ON = closes again when a plate is released.")]
    public bool canClose = true;
    public string openedMessage = "The gate is open!";
    public Sprite sparkleSprite;

    private Vector3 closedPos;
    private Vector3 openPos;
    private float amount;
    private bool wantOpen;
    private bool announced;

    private void Awake()
    {
        closedPos = transform.position;
        openPos = closedPos + (Vector3)openOffset;
    }

    private void OnEnable() { PuzzleHub.OnSignal += HandleSignal; }
    private void OnDisable() { PuzzleHub.OnSignal -= HandleSignal; }

    private void Start() { Evaluate(false); }

    private void HandleSignal(string id, bool on) { Evaluate(true); }

    private void Evaluate(bool announce)
    {
        bool all = PuzzleHub.AllOn(requiredIds);
        if (all)
        {
            if (!wantOpen && announce && !announced)
            {
                announced = true;
                AudioManager.Play("sfx_gate_open", 0.8f);
                PuzzleHub.Message(openedMessage);
                EffectUtility.Burst(transform.position, new Color(0.6f, 1f, 0.6f, 1f), sparkleSprite, 14, 0.2f, 3f, 0.6f);
            }
            wantOpen = true;
        }
        else if (canClose) wantOpen = false;
    }

    private void Update()
    {
        float target = wantOpen ? 1f : 0f;
        if (Mathf.Approximately(amount, target)) return;
        amount = Mathf.MoveTowards(amount, target, Time.deltaTime / Mathf.Max(0.05f, openTime));
        transform.position = Vector3.Lerp(closedPos, openPos, amount);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 a = Application.isPlaying ? closedPos : transform.position;
        Gizmos.color = Color.green;
        Gizmos.DrawLine(a, a + (Vector3)openOffset);
    }
}
