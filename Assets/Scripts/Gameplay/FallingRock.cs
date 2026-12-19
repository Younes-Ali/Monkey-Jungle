using System.Collections;
using UnityEngine;

/// <summary>
/// Rock that hangs in place and drops when the monkey walks under it.
/// Needs on the SAME object: Rigidbody2D (Kinematic), a solid Collider2D and DamageOnTouch (Use Triggers off).
/// Add a child object with a trigger Collider2D below the rock = the detection zone.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class FallingRock : MonoBehaviour
{
    public float warningTime = 0.5f;
    public float shakeAmount = 0.05f;
    public float fallGravity = 3f;
    [Tooltip("Seconds until the rock is back up. 0 = it only falls once.")]
    public float respawnTime = 5f;

    private Rigidbody2D body;
    private DamageOnTouch damageOnTouch;
    private Vector3 startPosition;
    private bool falling;
    private bool triggered;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        damageOnTouch = GetComponent<DamageOnTouch>();
        body.bodyType = RigidbodyType2D.Kinematic;
        startPosition = transform.position;
        if (damageOnTouch != null) damageOnTouch.enabled = false;
    }

    // trigger zone (child collider) reports here because it belongs to this Rigidbody2D
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered) return;
        if (PlatformUtility.GetMonkey(other) == null) return;
        triggered = true;
        StartCoroutine(DropRoutine());
    }

    private IEnumerator DropRoutine()
    {
        float t = 0f;
        while (t < warningTime)
        {
            transform.position = startPosition + new Vector3(Random.Range(-1f, 1f), 0f, 0f) * shakeAmount;
            t += Time.deltaTime;
            yield return null;
        }
        transform.position = startPosition;

        falling = true;
        if (damageOnTouch != null) damageOnTouch.enabled = true;
        body.bodyType = RigidbodyType2D.Dynamic;
        body.gravityScale = fallGravity;
        AudioManager.Play("sfx_platform_fall", 0.7f, 0.85f, 0.04f);

        if (respawnTime <= 0f) yield break;
        yield return new WaitForSeconds(respawnTime);

        body.bodyType = RigidbodyType2D.Kinematic;
        body.velocity = Vector2.zero;
        transform.position = startPosition;
        if (damageOnTouch != null) damageOnTouch.enabled = false;
        falling = false;
        triggered = false;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!falling) return;
        // after the first hit the rock is harmless rubble
        if (damageOnTouch != null && PlatformUtility.GetMonkey(collision.collider) == null)
            damageOnTouch.enabled = false;
        falling = false;

        CameraFollow2D cam = FindObjectOfType<CameraFollow2D>();
        if (cam != null) cam.Shake(0.2f, 0.12f);
    }
}
