using System.Collections;
using UnityEngine;

/// <summary>
/// Small friendly-looking enemy that walks back and forth. Touching its side hurts the monkey;
/// jumping on its head squashes it (and bounces the monkey up).
/// Needs: Rigidbody2D (Kinematic), a Collider2D and a SpriteRenderer on the same object.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PatrolEnemy : MonoBehaviour
{
    public Vector2 patrolOffset = new Vector2(4f, 0f);
    public float speed = 1.6f;
    public float pauseTime = 0.5f;
    public int damage = 1;
    public float stompBounce = 12f;
    public int points = 50;
    [Tooltip("Sprite faces right. Turn on if your sprite faces left.")]
    public bool spriteFacesLeft = false;

    private Rigidbody2D body;
    private Vector2 pointA, pointB, target;
    private float pauseCounter;
    private bool defeated;
    private Vector3 baseScale;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        pointA = body.position;
        pointB = pointA + patrolOffset;
        target = pointB;
        baseScale = transform.localScale;
    }

    private void FixedUpdate()
    {
        if (defeated) return;
        if (pauseCounter > 0f)
        {
            pauseCounter -= Time.fixedDeltaTime;
            return;
        }

        Vector2 next = Vector2.MoveTowards(body.position, target, speed * Time.fixedDeltaTime);
        float dir = target.x - body.position.x;
        if (Mathf.Abs(dir) > 0.01f)
        {
            float sign = dir > 0f ? 1f : -1f;
            if (spriteFacesLeft) sign = -sign;
            transform.localScale = new Vector3(Mathf.Abs(baseScale.x) * sign, baseScale.y, baseScale.z);
        }
        body.MovePosition(next);

        if (next == target)
        {
            target = target == pointB ? pointA : pointB;
            pauseCounter = pauseTime;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision) { HandleContact(collision); }
    private void OnCollisionStay2D(Collision2D collision) { HandleContact(collision); }

    private void HandleContact(Collision2D collision)
    {
        if (defeated) return;
        MonkeyController monkey = PlatformUtility.GetMonkey(collision.collider);
        if (monkey == null) return;

        bool stomp = PlatformUtility.IsOnTop(collision, 0.35f) && monkey.Body.velocity.y <= 0.5f;
        if (stomp)
        {
            monkey.Bounce(stompBounce);
            Defeat();
        }
        else
        {
            HealthSystem health = monkey.GetComponent<HealthSystem>();
            if (health != null) health.TakeDamage(damage, transform.position);
        }
    }

    private void Defeat()
    {
        defeated = true;
        foreach (Collider2D c in GetComponents<Collider2D>()) c.enabled = false;
        CollectibleManager.Instance.AddPoints(points);
        AudioManager.Play("sfx_enemy_stomp", 0.9f, 1f, 0.04f);
        EffectUtility.Burst(transform.position, new Color(0.7f, 0.5f, 1f, 1f));
        StartCoroutine(SquashAndDestroy());
    }

    private IEnumerator SquashAndDestroy()
    {
        float t = 0f, duration = 0.25f;
        Vector3 start = transform.localScale;
        while (t < duration)
        {
            float k = t / duration;
            transform.localScale = new Vector3(start.x * (1f + 0.4f * k), start.y * (1f - 0.9f * k), start.z);
            t += Time.deltaTime;
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 a = Application.isPlaying ? (Vector3)pointA : transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(a, a + (Vector3)patrolOffset);
    }
}
