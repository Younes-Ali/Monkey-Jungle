using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Platform that slides back and forth. Carries the monkey (and anything standing on it).
/// Put it on an object with a Collider2D and a Rigidbody2D set to Kinematic.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
    [Tooltip("How far it travels from its starting position (world units).")]
    public Vector2 moveOffset = new Vector2(4f, 0f);
    public float speed = 2f;
    public float pauseTime = 0.4f;
    public float startDelay = 0f;

    private Rigidbody2D body;
    private Vector2 pointA, pointB, target;
    private float pauseCounter;
    private readonly HashSet<Rigidbody2D> riders = new HashSet<Rigidbody2D>();

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        pointA = body.position;
        pointB = pointA + moveOffset;
        target = pointB;
        pauseCounter = startDelay;
    }

    private void FixedUpdate()
    {
        if (pauseCounter > 0f)
        {
            pauseCounter -= Time.fixedDeltaTime;
            return;
        }

        Vector2 current = body.position;
        Vector2 next = Vector2.MoveTowards(current, target, speed * Time.fixedDeltaTime);
        Vector2 delta = next - current;
        body.MovePosition(next);

        // carry everything standing on top
        foreach (Rigidbody2D rider in riders)
            if (rider != null) rider.position += delta;

        if (next == target)
        {
            target = target == pointB ? pointA : pointB;
            pauseCounter = pauseTime;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision) { TryAddRider(collision); }
    private void OnCollisionStay2D(Collision2D collision) { TryAddRider(collision); }

    private void OnCollisionExit2D(Collision2D collision)
    {
        if (collision.rigidbody != null) riders.Remove(collision.rigidbody);
    }

    private void TryAddRider(Collision2D collision)
    {
        Rigidbody2D rb = collision.rigidbody;
        if (rb == null || rb.bodyType != RigidbodyType2D.Dynamic) return;
        if (PlatformUtility.IsOnTop(collision)) riders.Add(rb);
        else riders.Remove(rb);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 a = Application.isPlaying ? (Vector3)pointA : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(a, a + (Vector3)moveOffset);
        Gizmos.DrawWireSphere(a + (Vector3)moveOffset, 0.2f);
    }
}
