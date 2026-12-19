using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>Bounce pad / mushroom: launches the monkey up when it lands on top.</summary>
public class BouncePlatform : MonoBehaviour
{
    public float bounceForce = 20f;
    public float squashAmount = 0.25f;
    public UnityEvent onBounce;

    private Vector3 baseScale;
    private Coroutine squash;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        MonkeyController monkey = PlatformUtility.GetMonkey(collision.collider);
        if (monkey == null) return;
        if (!PlatformUtility.IsOnTop(collision)) return;
        if (monkey.Body.velocity.y > 1f) return; // already going up

        monkey.Bounce(bounceForce);
        AudioManager.Play("sfx_bounce", 0.85f, 1f, 0.04f);
        onBounce?.Invoke();
        if (squash != null) StopCoroutine(squash);
        squash = StartCoroutine(SquashRoutine());
    }

    private IEnumerator SquashRoutine()
    {
        float t = 0f, duration = 0.25f;
        while (t < duration)
        {
            float k = Mathf.Sin(t / duration * Mathf.PI);
            transform.localScale = new Vector3(baseScale.x * (1f + squashAmount * k),
                                               baseScale.y * (1f - squashAmount * k), baseScale.z);
            t += Time.deltaTime;
            yield return null;
        }
        transform.localScale = baseScale;
    }
}
