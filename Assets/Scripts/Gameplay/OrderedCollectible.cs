using System.Collections;
using UnityEngine;

/// <summary>
/// One fruit of an ordered sequence. It does NOT collect itself: it tells the OrderedSequence
/// manager that the monkey touched it, and the manager decides (right order = collected,
/// wrong order = everything resets).
/// The "next" fruit glows and pulses, the others are faded, so the order is readable.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class OrderedCollectible : MonoBehaviour
{
    [Header("Puzzle")]
    [Tooltip("1 = must be collected first, 2 = second, ...")]
    public int orderIndex = 1;
    public OrderedSequence sequence;

    [Header("Look")]
    public SpriteRenderer itemRenderer;
    [Tooltip("A glowing ring behind the fruit (optional).")]
    public SpriteRenderer glowRenderer;
    public float bobHeight = 0.12f;
    public float bobSpeed = 2.2f;
    public Color waitingColor = new Color(1f, 1f, 1f, 0.28f);
    public Color activeColor = Color.white;
    public Color glowColor = new Color(1f, 0.92f, 0.35f, 0.55f);

    public bool Collected { get; private set; }
    public bool IsNext { get; private set; }

    private Vector3 startPosition;
    private Vector3 startScale;
    private Collider2D trigger;

    private void Awake()
    {
        startPosition = transform.position;
        startScale = transform.localScale;
        trigger = GetComponent<Collider2D>();
        if (itemRenderer == null) itemRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (Collected) return;

        float bob = Mathf.Sin(Time.time * bobSpeed + startPosition.x) * bobHeight;
        transform.position = startPosition + new Vector3(0f, bob, 0f);

        if (IsNext)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.09f;
            transform.localScale = startScale * pulse;
        }
        else transform.localScale = startScale;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (Collected || sequence == null) return;
        if (PlatformUtility.GetMonkey(other) == null) return;
        sequence.ItemTouched(this);
    }

    // ------------------------------------------------------------------ called by the manager
    public void SetNext(bool value)
    {
        IsNext = value && !Collected;
        if (itemRenderer != null) itemRenderer.color = IsNext ? activeColor : waitingColor;
        if (glowRenderer != null)
        {
            glowRenderer.enabled = IsNext;
            glowRenderer.color = glowColor;
        }
    }

    public void MarkCollected()
    {
        Collected = true;
        IsNext = false;
        if (trigger != null) trigger.enabled = false;
        if (glowRenderer != null) glowRenderer.enabled = false;
        StartCoroutine(CollectAnimation());
    }

    /// <summary>Put the fruit back (wrong order / restart of the puzzle).</summary>
    public void ResetItem()
    {
        StopAllCoroutines();
        gameObject.SetActive(true);
        Collected = false;
        IsNext = false;
        transform.position = startPosition;
        transform.localScale = startScale;
        if (itemRenderer != null)
        {
            itemRenderer.enabled = true;
            Color c = itemRenderer.color;
            c.a = waitingColor.a;
            itemRenderer.color = c;
        }
        if (glowRenderer != null) glowRenderer.enabled = false;
        if (trigger == null) trigger = GetComponent<Collider2D>();
        if (trigger != null) trigger.enabled = true;
    }

    private IEnumerator CollectAnimation()
    {
        float t = 0f, duration = 0.25f;
        while (t < duration)
        {
            float k = t / duration;
            transform.localScale = startScale * (1f + 0.7f * k);
            transform.position += Vector3.up * Time.deltaTime * 1.6f;
            if (itemRenderer != null)
            {
                Color c = itemRenderer.color;
                c.a = 1f - k;
                itemRenderer.color = c;
            }
            t += Time.deltaTime;
            yield return null;
        }

        EffectUtility.Burst(transform.position, new Color(1f, 0.9f, 0.35f, 1f), null, 12, 0.18f, 3f, 0.6f);
        if (itemRenderer != null) itemRenderer.enabled = false;
        gameObject.SetActive(false);
    }
}
