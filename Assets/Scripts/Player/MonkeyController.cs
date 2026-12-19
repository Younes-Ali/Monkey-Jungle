using System;
using UnityEngine;

/// <summary>
/// Side-view platformer movement for the monkey.
/// - smooth horizontal movement (acceleration / deceleration)
/// - gravity-based jump, variable jump height (release Space early = shorter jump)
/// - double jump (configurable), coyote time and jump buffering
/// - flips smoothly to face the direction of movement
/// Needs: Rigidbody2D + GroundChecker on the same object. Animation is handled by MonkeyAnimationController.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(GroundChecker))]
public class MonkeyController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 7f;
    public float acceleration = 70f;
    public float deceleration = 90f;
    [Range(0f, 1f)] public float airControl = 0.85f;

    [Header("Jump")]
    public float jumpForce = 14f;
    public bool doubleJumpEnabled = true;
    [Tooltip("Total jumps before landing (2 = jump + one double jump).")]
    public int maxJumps = 2;
    public float doubleJumpForce = 12f;
    [Tooltip("You can still jump this long after walking off a ledge.")]
    public float coyoteTime = 0.1f;
    [Tooltip("A jump pressed this long before landing still counts.")]
    public float jumpBufferTime = 0.12f;

    [Header("Gravity")]
    public float gravityScale = 3.2f;
    public float fallGravityMultiplier = 1.6f;
    [Tooltip("Extra gravity while rising and Space is NOT held (short hop).")]
    public float lowJumpMultiplier = 2.2f;
    public float maxFallSpeed = 22f;

    [Header("Facing")]
    [Tooltip("Child object that holds the sprite. It is flipped, not the root, so colliders stay put.")]
    [SerializeField] private Transform visual;
    public bool startFacingRight = true;
    public float flipSpeed = 24f;

    public event Action OnJump;
    public event Action OnDoubleJump;
    public event Action OnLand;

    public bool CanControl { get; private set; } = true;
    public bool IsGrounded => ground != null && ground.IsGrounded;
    public bool FacingRight { get; private set; }
    public float HorizontalInput { get; private set; }
    public int JumpsUsed => jumpsUsed;
    public Rigidbody2D Body => body;

    private Rigidbody2D body;
    private GroundChecker ground;

    private bool jumpPressedFlag;
    private bool jumpHeld;
    private float jumpBufferCounter;
    private float coyoteCounter;
    private float knockbackTimer;
    private int jumpsUsed;
    private bool wasGrounded;
    private bool bouncing; // after Bounce(): no short-hop gravity, so bounce pads always give full height
    private float visualBaseScaleX = 1f;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        ground = GetComponent<GroundChecker>();
        body.freezeRotation = true;
        body.gravityScale = gravityScale;
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        if (visual != null) visualBaseScaleX = Mathf.Abs(visual.localScale.x);
        FacingRight = startFacingRight;
        ApplyFacingInstant();
    }

    private void Update()
    {
        if (CanControl)
        {
            HorizontalInput = GameInput.Horizontal();
            jumpHeld = GameInput.JumpHeld();
            if (GameInput.JumpPressed())
            {
                jumpPressedFlag = true;
                jumpBufferCounter = jumpBufferTime;
            }
        }
        else
        {
            HorizontalInput = 0f;
            jumpHeld = false;
            jumpPressedFlag = false;
        }

        if (Mathf.Abs(HorizontalInput) > 0.01f && knockbackTimer <= 0f)
            FacingRight = HorizontalInput > 0f;

        UpdateFacing();
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        bool grounded = ground.IsGrounded;

        // ---- ground / coyote / jump counter ----
        if (grounded)
        {
            if (!wasGrounded) OnLand?.Invoke();
            jumpsUsed = 0;
            bouncing = false;
            coyoteCounter = coyoteTime;
        }
        else
        {
            coyoteCounter -= dt;
            // walked off a ledge without jumping: the first jump is gone, a double jump may remain
            if (coyoteCounter <= 0f && jumpsUsed == 0) jumpsUsed = 1;
        }
        wasGrounded = grounded;
        jumpBufferCounter -= dt;
        knockbackTimer -= dt;

        // ---- jump ----
        Vector2 v = body.velocity;
        if (jumpBufferCounter > 0f && coyoteCounter > 0f && jumpsUsed == 0)
        {
            v.y = jumpForce;
            jumpsUsed = 1;
            coyoteCounter = 0f;
            jumpBufferCounter = 0f;
            OnJump?.Invoke();
        }
        else if (jumpPressedFlag && !grounded && doubleJumpEnabled && jumpsUsed >= 1 && jumpsUsed < maxJumps)
        {
            v.y = doubleJumpForce;
            jumpsUsed++;
            jumpBufferCounter = 0f;
            OnDoubleJump?.Invoke();
        }
        jumpPressedFlag = false;

        // ---- horizontal ----
        if (knockbackTimer <= 0f)
        {
            float target = HorizontalInput * moveSpeed;
            float rate = Mathf.Abs(target) > 0.01f ? acceleration : deceleration;
            if (!grounded) rate *= airControl;
            v.x = Mathf.MoveTowards(v.x, target, rate * dt);
        }

        // ---- gravity ----
        float g = gravityScale;
        if (v.y < -0.01f) g *= fallGravityMultiplier;
        else if (v.y > 0.01f && !jumpHeld && !bouncing) g *= lowJumpMultiplier;
        if (v.y <= 0.01f) bouncing = false;
        body.gravityScale = g;
        if (v.y < -maxFallSpeed) v.y = -maxFallSpeed;

        body.velocity = v;
    }

    // ------------------------------------------------------------------ facing
    private void UpdateFacing()
    {
        if (visual == null) return;
        Vector3 s = visual.localScale;
        float targetX = (FacingRight ? 1f : -1f) * visualBaseScaleX;
        s.x = Mathf.MoveTowards(s.x, targetX, flipSpeed * Time.deltaTime);
        visual.localScale = s;
    }

    private void ApplyFacingInstant()
    {
        if (visual == null) return;
        Vector3 s = visual.localScale;
        s.x = (FacingRight ? 1f : -1f) * visualBaseScaleX;
        visual.localScale = s;
    }

    // ------------------------------------------------------------------ public API (other scripts use these)
    /// <summary>Turn input on/off (cutscenes, death, level complete).</summary>
    public void SetControl(bool enabled)
    {
        CanControl = enabled;
        if (!enabled)
        {
            HorizontalInput = 0f;
            jumpPressedFlag = false;
            jumpBufferCounter = 0f;
        }
    }

    /// <summary>Launch the monkey upward (bounce platforms, enemies). One air jump stays available.</summary>
    public void Bounce(float force)
    {
        Vector2 v = body.velocity;
        v.y = force;
        body.velocity = v;
        bouncing = true;
        jumpsUsed = 1;
        coyoteCounter = 0f;
    }

    /// <summary>Push the monkey away (damage). Horizontal control is locked briefly.</summary>
    public void Knockback(Vector2 velocity, float lockTime = 0.25f)
    {
        body.velocity = velocity;
        knockbackTimer = lockTime;
        jumpsUsed = Mathf.Max(jumpsUsed, 1);
        coyoteCounter = 0f;
    }

    public void StopMoving()
    {
        body.velocity = Vector2.zero;
    }

    public void Face(bool right)
    {
        FacingRight = right;
        ApplyFacingInstant();
    }
}
