using UnityEngine;

/// <summary>Small helpers shared by platforms, enemies and hazards.</summary>
public static class PlatformUtility
{
    /// <summary>True when the collider that hit us is standing ON TOP of our collider (feet above our top edge).</summary>
    public static bool IsOnTop(Collision2D collision, float tolerance = 0.2f)
    {
        return collision.collider.bounds.min.y >= collision.otherCollider.bounds.max.y - tolerance;
    }

    public static MonkeyController GetMonkey(Collider2D collider)
    {
        return collider != null ? collider.GetComponentInParent<MonkeyController>() : null;
    }
}
