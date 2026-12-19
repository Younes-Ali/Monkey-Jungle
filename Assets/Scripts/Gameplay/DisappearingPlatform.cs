using System.Collections;
using UnityEngine;

/// <summary>
/// Platform that blinks and vanishes, then comes back.
/// Mode 1 (default): runs by itself in a loop (visible -> warning blink -> hidden -> visible).
/// Mode 2 (Trigger On Step): waits until the monkey stands on it, then blinks and vanishes.
/// </summary>
public class DisappearingPlatform : MonoBehaviour
{
    public bool triggerOnStep = false;
    public float visibleTime = 2.5f;
    public float warningTime = 0.8f;
    public float hiddenTime = 2f;
    [Tooltip("Shift the loop so several platforms do not blink together.")]
    public float startOffset = 0f;

    private Collider2D[] colliders;
    private SpriteRenderer[] renderers;
    private bool running;

    private void Awake()
    {
        colliders = GetComponentsInChildren<Collider2D>();
        renderers = GetComponentsInChildren<SpriteRenderer>();
    }

    private void Start()
    {
        if (!triggerOnStep) StartCoroutine(Loop());
    }

    private IEnumerator Loop()
    {
        if (startOffset > 0f) yield return new WaitForSeconds(startOffset);
        while (true)
        {
            yield return new WaitForSeconds(visibleTime);
            yield return Warn();
            SetSolid(false);
            yield return new WaitForSeconds(hiddenTime);
            SetSolid(true);
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!triggerOnStep || running) return;
        if (PlatformUtility.GetMonkey(collision.collider) == null) return;
        if (!PlatformUtility.IsOnTop(collision)) return;
        StartCoroutine(OnceRoutine());
    }

    private IEnumerator OnceRoutine()
    {
        running = true;
        yield return Warn();
        SetSolid(false);
        yield return new WaitForSeconds(hiddenTime);
        SetSolid(true);
        running = false;
    }

    private IEnumerator Warn()
    {
        float t = 0f;
        bool faded = false;
        while (t < warningTime)
        {
            faded = !faded;
            SetAlpha(faded ? 0.35f : 1f);
            yield return new WaitForSeconds(0.1f);
            t += 0.1f;
        }
    }

    private void SetSolid(bool solid)
    {
        if (!solid) AudioManager.Play("sfx_platform_fall", 0.35f, 1.35f, 0.05f);
        foreach (Collider2D c in colliders) c.enabled = solid;
        SetAlpha(solid ? 1f : 0f);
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
