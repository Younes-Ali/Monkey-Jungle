using UnityEngine;

/// <summary>
/// Pendulum obstacle. Put this on the pivot object (top of the vine). Children: the rope sprite and a
/// coconut that has DamageOnTouch + a trigger collider + a Kinematic Rigidbody2D.
/// </summary>
public class SwingingVine : MonoBehaviour
{
    public float maxAngle = 55f;
    public float swingSpeed = 1.6f;
    [Tooltip("Shift the swing so several vines do not move together (0-6).")]
    public float phase = 0f;

    private void Update()
    {
        float angle = maxAngle * Mathf.Sin(Time.time * swingSpeed + phase);
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }
}
