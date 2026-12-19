using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Health + lives + damage feedback + invincibility + respawn for the monkey.
/// Hazards call TakeDamage(amount, hitPosition) or Kill().
/// Checkpoints call SetCheckpoint(position).
/// UI / audio / GameManager listen to the events below.
/// </summary>
[DisallowMultipleComponent]
public class HealthSystem : MonoBehaviour
{
    [Header("Health")]
    public int maxHealth = 3;

    [Header("Lives")]
    public int startingLives = 3;

    [Header("Damage feedback")]
    public float invincibilityTime = 1.5f;
    public float flickerInterval = 0.1f;
    public Vector2 knockback = new Vector2(5f, 7f);
    [SerializeField] private SpriteRenderer[] flickerRenderers;

    [Header("Death / respawn")]
    public float respawnDelay = 1.5f;
    [Tooltip("Falling below this height counts as falling into a pit.")]
    public float killY = -20f;
    public float respawnInvincibility = 2f;

    [Header("Inspector events (optional)")]
    public UnityEvent onDamaged;
    public UnityEvent onDeath;
    public UnityEvent onRespawn;
    public UnityEvent onGameOver;

    // C# events (current, max) / lives
    public event Action<int, int> OnHealthChanged;
    public event Action<int> OnLivesChanged;
    public event Action OnDamaged;   // took damage but survived
    public event Action OnDeath;     // lost a life
    public event Action OnRespawn;
    public event Action OnGameOver;  // no lives left

    public int CurrentHealth { get; private set; }
    public int CurrentLives { get; private set; }
    public bool IsDead { get; private set; }
    public bool IsInvincible { get; private set; }

    private MonkeyController controller;
    private Rigidbody2D body;
    private Vector3 respawnPoint;
    private Coroutine invincibilityRoutine;

    private void Awake()
    {
        controller = GetComponent<MonkeyController>();
        body = GetComponent<Rigidbody2D>();
        if (flickerRenderers == null || flickerRenderers.Length == 0)
            flickerRenderers = GetComponentsInChildren<SpriteRenderer>();
        CurrentHealth = maxHealth;
        CurrentLives = startingLives;
        respawnPoint = transform.position;
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        OnLivesChanged?.Invoke(CurrentLives);
    }

    private void Update()
    {
        if (!IsDead && transform.position.y < killY) Kill(true);
    }

    // ------------------------------------------------------------------ damage
    /// <returns>true if the damage was applied.</returns>
    public bool TakeDamage(int amount, Vector2 hitPosition)
    {
        if (IsDead || IsInvincible || amount <= 0) return false;

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth <= 0)
        {
            Die(false);
            return true;
        }

        OnDamaged?.Invoke();
        onDamaged?.Invoke();
        if (controller != null)
        {
            float dir = transform.position.x >= hitPosition.x ? 1f : -1f;
            controller.Knockback(new Vector2(dir * knockback.x, knockback.y));
        }
        StartInvincibility(invincibilityTime);
        return true;
    }

    /// <summary>Instant death (pits, water). Ignores invincibility.</summary>
    public void Kill(bool freezeBody = false)
    {
        if (IsDead) return;
        CurrentHealth = 0;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        Die(freezeBody);
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;
        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    public void AddLife(int amount = 1)
    {
        CurrentLives += amount;
        OnLivesChanged?.Invoke(CurrentLives);
    }

    public void SetCheckpoint(Vector3 position)
    {
        respawnPoint = position;
    }

    // ------------------------------------------------------------------ death & respawn
    private void Die(bool freezeBody)
    {
        IsDead = true;
        CurrentLives = Mathf.Max(0, CurrentLives - 1);
        OnLivesChanged?.Invoke(CurrentLives);

        StopInvincibility();
        if (controller != null) controller.SetControl(false);
        if (freezeBody && body != null)
        {
            body.velocity = Vector2.zero;
            body.simulated = false;
        }

        OnDeath?.Invoke();
        onDeath?.Invoke();
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        yield return new WaitForSeconds(respawnDelay);

        if (CurrentLives > 0)
        {
            Respawn();
        }
        else
        {
            OnGameOver?.Invoke();
            onGameOver?.Invoke();
        }
    }

    private void Respawn()
    {
        transform.position = respawnPoint;
        if (body != null)
        {
            body.simulated = true;
            body.velocity = Vector2.zero;
        }
        CurrentHealth = maxHealth;
        IsDead = false;
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        if (controller != null) controller.SetControl(true);
        OnRespawn?.Invoke();
        onRespawn?.Invoke();
        StartInvincibility(respawnInvincibility);
    }

    /// <summary>Full reset (used when a level restarts).</summary>
    public void ResetAll()
    {
        StopAllCoroutines();
        StopInvincibility();
        CurrentLives = startingLives;
        CurrentHealth = maxHealth;
        IsDead = false;
        if (body != null) body.simulated = true;
        if (controller != null) controller.SetControl(true);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        OnLivesChanged?.Invoke(CurrentLives);
    }

    // ------------------------------------------------------------------ invincibility + flicker
    private void StartInvincibility(float duration)
    {
        StopInvincibility();
        invincibilityRoutine = StartCoroutine(InvincibilityRoutine(duration));
    }

    private void StopInvincibility()
    {
        if (invincibilityRoutine != null) StopCoroutine(invincibilityRoutine);
        invincibilityRoutine = null;
        IsInvincible = false;
        SetAlpha(1f);
    }

    private IEnumerator InvincibilityRoutine(float duration)
    {
        IsInvincible = true;
        float t = 0f;
        bool faded = false;
        while (t < duration)
        {
            faded = !faded;
            SetAlpha(faded ? 0.35f : 1f);
            yield return new WaitForSeconds(flickerInterval);
            t += flickerInterval;
        }
        SetAlpha(1f);
        IsInvincible = false;
        invincibilityRoutine = null;
    }

    private void SetAlpha(float a)
    {
        if (flickerRenderers == null) return;
        foreach (SpriteRenderer sr in flickerRenderers)
        {
            if (sr == null) continue;
            Color c = sr.color;
            c.a = a;
            sr.color = c;
        }
    }
}
