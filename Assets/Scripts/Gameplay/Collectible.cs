using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Base class for everything the monkey picks up by touching it (bananas, keys, treasure...).
/// Handles: floating animation, trigger detection, pick-up animation + particles, optional hidden mode.
/// Needs a trigger Collider2D. Child classes decide WHAT is collected (see ApplyCollect).
/// </summary>
public abstract class Collectible : MonoBehaviour
{
    [Header("Look")]
    public float bobHeight = 0.12f;
    public float bobSpeed = 2.2f;
    public Color effectColor = new Color(1f, 0.87f, 0.25f, 1f);
    public Sprite sparkleSprite;

    [Header("Hidden items")]
    [Tooltip("Invisible and not collectible until revealed.")]
    public bool startHidden = false;
    [Tooltip("If > 0 the item reveals itself when the monkey gets this close.")]
    public float revealDistance = 0f;

    [Header("Events (play a sound here)")]
    public UnityEvent onCollected;

    protected bool collected;
    private bool hidden;

    /// <summary>True while a hidden item has not been revealed yet.</summary>
    public bool IsHidden => hidden;
    private Vector3 startPosition;
    private Collider2D[] colliders;
    private SpriteRenderer[] renderers;
    private Transform player;

    protected virtual void Awake()
    {
        colliders = GetComponentsInChildren<Collider2D>();
        renderers = GetComponentsInChildren<SpriteRenderer>();
        startPosition = transform.position;
        if (startHidden) SetHidden(true);
    }

    protected virtual void Start()
    {
        Register();
    }

    /// <summary>Called once at Start so totals are known (e.g. "3 / 10 bananas").</summary>
    protected abstract void Register();

    /// <summary>Called when the monkey touches the item.</summary>
    protected abstract void ApplyCollect(GameObject monkey);

    protected virtual void Update()
    {
        if (collected) return;

        if (hidden)
        {
            if (revealDistance > 0f)
            {
                if (player == null)
                {
                    GameObject p = GameObject.FindGameObjectWithTag("Player");
                    if (p != null) player = p.transform;
                }
                if (player != null &&
                    Vector2.Distance(player.position, transform.position) <= revealDistance) Reveal();
            }
            return;
        }

        float y = Mathf.Sin(Time.time * bobSpeed + startPosition.x) * bobHeight;
        transform.position = startPosition + new Vector3(0f, y, 0f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (collected || hidden) return;
        MonkeyController monkey = PlatformUtility.GetMonkey(other);
        if (monkey == null) return;
        Collect(monkey.gameObject);
    }

    private void Collect(GameObject monkey)
    {
        collected = true;
        foreach (Collider2D c in colliders) c.enabled = false;

        ApplyCollect(monkey);

        MonkeyAnimationController anim = monkey.GetComponent<MonkeyAnimationController>();
        if (anim != null) anim.PlayCollect();

        EffectUtility.Burst(transform.position, effectColor, sparkleSprite);
        onCollected?.Invoke();
        StartCoroutine(PickupAnimation());
    }

    private IEnumerator PickupAnimation()
    {
        float t = 0f, duration = 0.25f;
        Vector3 startScale = transform.localScale;
        while (t < duration)
        {
            float k = t / duration;
            transform.localScale = startScale * (1f + 0.8f * k);
            transform.position += Vector3.up * Time.deltaTime * 2f;
            SetAlpha(1f - k);
            t += Time.deltaTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    // ------------------------------------------------------------------ hidden items
    public void Reveal()
    {
        if (!hidden) return;
        SetHidden(false);
        AudioManager.Play("sfx_reveal", 0.8f);
        EffectUtility.Burst(transform.position, effectColor, sparkleSprite, 10, 0.18f, 2.5f, 0.5f);
    }

    private void SetHidden(bool value)
    {
        hidden = value;
        foreach (SpriteRenderer r in renderers) r.enabled = !value;
        foreach (Collider2D c in colliders) c.enabled = !value;
    }

    private void SetAlpha(float a)
    {
        foreach (SpriteRenderer r in renderers)
        {
            Color c = r.color;
            c.a = a;
            r.color = c;
        }
    }
}
