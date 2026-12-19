using UnityEngine;

/// <summary>
/// Detects whether the monkey is standing on something.
/// Uses a small circle at the feet. Ignores the monkey's own colliders and triggers,
/// and reports "not grounded" while the monkey is still moving UP (so the frame after
/// a jump never counts as ground and the jump count can not be reset by mistake).
/// </summary>
public class GroundChecker : MonoBehaviour
{
    [Tooltip("Point at the monkey's feet. If empty, this object's position is used.")]
    [SerializeField] private Transform checkPoint;
    [SerializeField] private float checkRadius = 0.2f;
    [Tooltip("What counts as ground. Default = everything (own colliders and triggers are ignored anyway).")]
    [SerializeField] private LayerMask groundMask = ~0;
    [Tooltip("If the monkey rises faster than this (relative to the ground) it is not grounded.")]
    [SerializeField] private float riseThreshold = 0.1f;

    public bool IsGrounded { get; private set; }
    public Collider2D GroundCollider { get; private set; }

    private Rigidbody2D body;
    private ContactFilter2D filter;
    private readonly Collider2D[] results = new Collider2D[8];

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        if (checkPoint == null) checkPoint = transform;
        filter = new ContactFilter2D();
        filter.useTriggers = false;
        filter.SetLayerMask(groundMask);
    }

    private void FixedUpdate()
    {
        Check();
    }

    public void Check()
    {
        IsGrounded = false;
        GroundCollider = null;

        int count = Physics2D.OverlapCircle(checkPoint.position, checkRadius, filter, results);
        for (int i = 0; i < count; i++)
        {
            Collider2D c = results[i];
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue; // own collider

            float groundVelocityY = c.attachedRigidbody != null ? c.attachedRigidbody.velocity.y : 0f;
            float relativeY = body != null ? body.velocity.y - groundVelocityY : 0f;
            if (relativeY > riseThreshold) continue; // still going up

            IsGrounded = true;
            GroundCollider = c;
            return;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Transform p = checkPoint != null ? checkPoint : transform;
        Gizmos.color = IsGrounded ? Color.green : Color.red;
        Gizmos.DrawWireSphere(p.position, checkRadius);
    }
}
