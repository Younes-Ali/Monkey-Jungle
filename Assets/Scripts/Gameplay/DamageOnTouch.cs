using UnityEngine;

/// <summary>
/// Hurts the monkey when touched (thorns, spike balls, coconuts, rocks) or kills instantly (water, pits).
/// Use "Use Triggers" for objects with a trigger collider, "Use Collisions" for solid ones.
/// </summary>
public class DamageOnTouch : MonoBehaviour
{
    public int damage = 1;
    public bool killInstantly = false;
    [Tooltip("When killing, also freeze the body (good for water / pits).")]
    public bool freezeOnKill = false;
    public bool useTriggers = true;
    public bool useCollisions = true;

    private void OnTriggerEnter2D(Collider2D other) { if (useTriggers) TryHit(other); }
    private void OnTriggerStay2D(Collider2D other) { if (useTriggers) TryHit(other); }
    private void OnCollisionEnter2D(Collision2D collision) { if (useCollisions) TryHit(collision.collider); }
    private void OnCollisionStay2D(Collision2D collision) { if (useCollisions) TryHit(collision.collider); }

    private void TryHit(Collider2D other)
    {
        HealthSystem health = other.GetComponentInParent<HealthSystem>();
        if (health == null) return;

        if (killInstantly) health.Kill(freezeOnKill);
        else health.TakeDamage(damage, transform.position);
    }
}
