using UnityEngine;

/// <summary>
/// Puzzle 1 (part B): a bridge that grows across a gap when the signal "listenId" is on.
/// Put it on an object with a SpriteRenderer and a (non trigger) BoxCollider2D.
/// Place the object at the CENTER of the finished bridge and scale X to the bridge length.
/// </summary>
public class PuzzleBridge : MonoBehaviour
{
    public string listenId = "lever1";
    public float extendTime = 1.2f;
    [Tooltip("ON = the bridge grows from its left end. OFF = from the right end.")]
    public bool growFromLeft = true;
    public Sprite sparkleSprite;

    private SpriteRenderer sprite;
    private Collider2D col;
    private float fullLength;
    private float centerX;
    private float amount;      // 0..1
    private bool wantOpen;

    private void Awake()
    {
        sprite = GetComponentInChildren<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        fullLength = Mathf.Max(0.1f, transform.localScale.x);
        centerX = transform.position.x;
        Apply();
    }

    private void OnEnable() { PuzzleHub.OnSignal += HandleSignal; }
    private void OnDisable() { PuzzleHub.OnSignal -= HandleSignal; }

    private void Start()
    {
        if (PuzzleHub.IsOn(listenId)) { wantOpen = true; amount = 1f; Apply(); }
    }

    private void HandleSignal(string id, bool on)
    {
        if (id != listenId) return;
        wantOpen = on;
        if (on)
        {
            AudioManager.Play("sfx_bridge", 0.75f, 1f, 0.03f);
            EffectUtility.Burst(transform.position, new Color(0.9f, 0.75f, 0.4f, 1f), sparkleSprite, 12, 0.2f, 3f, 0.6f);
        }
    }

    private void Update()
    {
        float target = wantOpen ? 1f : 0f;
        if (Mathf.Approximately(amount, target)) return;
        amount = Mathf.MoveTowards(amount, target, Time.deltaTime / Mathf.Max(0.05f, extendTime));
        Apply();
    }

    private void Apply()
    {
        float len = Mathf.Max(0.001f, fullLength * amount);
        float left = centerX - fullLength * 0.5f;
        float right = centerX + fullLength * 0.5f;
        float cx = growFromLeft ? left + len * 0.5f : right - len * 0.5f;

        Vector3 s = transform.localScale;
        s.x = len;
        transform.localScale = s;
        Vector3 p = transform.position;
        p.x = cx;
        transform.position = p;

        if (sprite != null) sprite.enabled = amount > 0.01f;
        if (col != null) col.enabled = amount > 0.05f;
    }
}
