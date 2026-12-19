using UnityEngine;

/// <summary>
/// Feeds the Animator (Monkey_Animator controller) with the monkey's state.
/// Parameters: Speed, VelocityY, IsGrounded, IsDead, IsVictory (bool/float)
///             DoubleJump, Hurt, Collect (triggers)
/// </summary>
public class MonkeyAnimationController : MonoBehaviour
{
    [SerializeField] private Animator animator;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int VelocityYHash = Animator.StringToHash("VelocityY");
    private static readonly int GroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int DeadHash = Animator.StringToHash("IsDead");
    private static readonly int VictoryHash = Animator.StringToHash("IsVictory");
    private static readonly int DoubleJumpHash = Animator.StringToHash("DoubleJump");
    private static readonly int HurtHash = Animator.StringToHash("Hurt");
    private static readonly int CollectHash = Animator.StringToHash("Collect");

    private MonkeyController controller;
    private GroundChecker ground;
    private HealthSystem health;
    private Rigidbody2D body;

    private void Awake()
    {
        controller = GetComponent<MonkeyController>();
        ground = GetComponent<GroundChecker>();
        health = GetComponent<HealthSystem>();
        body = GetComponent<Rigidbody2D>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable()
    {
        if (controller != null) controller.OnDoubleJump += HandleDoubleJump;
        if (health != null)
        {
            health.OnDamaged += HandleDamaged;
            health.OnDeath += HandleDeath;
            health.OnRespawn += HandleRespawn;
        }
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnDoubleJump -= HandleDoubleJump;
        if (health != null)
        {
            health.OnDamaged -= HandleDamaged;
            health.OnDeath -= HandleDeath;
            health.OnRespawn -= HandleRespawn;
        }
    }

    private void Update()
    {
        if (animator == null) return;
        animator.SetFloat(SpeedHash, Mathf.Abs(body.velocity.x));
        animator.SetFloat(VelocityYHash, body.velocity.y);
        animator.SetBool(GroundedHash, ground.IsGrounded);
    }

    // ------------------------------------------------------------------ event handlers
    private void HandleDoubleJump()
    {
        if (animator != null) animator.SetTrigger(DoubleJumpHash);
    }

    private void HandleDamaged()
    {
        if (animator != null) animator.SetTrigger(HurtHash);
    }

    private void HandleDeath()
    {
        if (animator == null) return;
        animator.ResetTrigger(HurtHash);
        animator.ResetTrigger(DoubleJumpHash);
        animator.ResetTrigger(CollectHash);
        animator.SetBool(DeadHash, true);
    }

    private void HandleRespawn()
    {
        if (animator != null) animator.SetBool(DeadHash, false);
    }

    // ------------------------------------------------------------------ public API
    /// <summary>Call when a banana / item is picked up. Plays the short collect pose on the ground.</summary>
    public void PlayCollect()
    {
        if (animator == null) return;
        if (health != null && health.IsDead) return;
        if (ground != null && ground.IsGrounded) animator.SetTrigger(CollectHash);
    }

    /// <summary>Level finished: lock controls and celebrate.</summary>
    public void PlayVictory()
    {
        if (controller != null)
        {
            controller.SetControl(false);
            controller.StopMoving();
        }
        if (animator != null) animator.SetBool(VictoryHash, true);
    }

    public void StopVictory()
    {
        if (animator != null) animator.SetBool(VictoryHash, false);
        if (controller != null) controller.SetControl(true);
    }
}
