using System.Collections;
using UnityEngine;

/// <summary>
/// Platform that shakes when the monkey lands on it, then falls. Optionally comes back later.
/// Needs a Collider2D and a Rigidbody2D (Kinematic - the script switches it to Dynamic when it falls).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class FallingPlatform : MonoBehaviour
{
    public float fallDelay = 0.6f;
    public float shakeAmount = 0.05f;
    public float fallGravity = 2.5f;
    [Tooltip("Seconds until it returns to its place. 0 = it is gone for good.")]
    public float respawnTime = 3f;

    private Rigidbody2D body;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool triggered;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (triggered) return;
        if (PlatformUtility.GetMonkey(collision.collider) == null) return;
        if (!PlatformUtility.IsOnTop(collision)) return;
        triggered = true;
        StartCoroutine(FallRoutine());
    }

    private IEnumerator FallRoutine()
    {
        float t = 0f;
        while (t < fallDelay)
        {
            Vector3 offset = new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0f) * shakeAmount;
            transform.position = startPosition + offset;
            t += Time.deltaTime;
            yield return null;
        }
        transform.position = startPosition;

        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = fallGravity;
        body.freezeRotation = true;
        AudioManager.Play("sfx_platform_fall", 0.75f, 1f, 0.04f);

        if (respawnTime <= 0f)
        {
            Destroy(gameObject, 4f);
            yield break;
        }

        yield return new WaitForSeconds(respawnTime);
        body.bodyType = RigidbodyType2D.Kinematic;
        body.velocity = Vector2.zero;
        transform.position = startPosition;
        transform.rotation = startRotation;
        triggered = false;
    }
}
