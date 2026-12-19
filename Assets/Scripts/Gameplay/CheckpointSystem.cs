using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Checkpoint flag. When the monkey touches it, that spot becomes the respawn point.
/// Needs a trigger Collider2D and a SpriteRenderer.
/// </summary>
public class CheckpointSystem : MonoBehaviour
{
    public SpriteRenderer flagRenderer;
    public Sprite inactiveSprite;
    public Sprite activeSprite;
    [Tooltip("Where the monkey reappears, relative to the flag.")]
    public Vector2 respawnOffset = new Vector2(0f, 0.1f);
    public int healOnActivate = 1;
    public Sprite sparkleSprite;
    public UnityEvent onActivated;

    public bool IsActive { get; private set; }

    private void Awake()
    {
        if (flagRenderer == null) flagRenderer = GetComponentInChildren<SpriteRenderer>();
        if (flagRenderer != null && inactiveSprite != null) flagRenderer.sprite = inactiveSprite;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsActive) return;
        HealthSystem health = other.GetComponentInParent<HealthSystem>();
        if (health == null) return;

        IsActive = true;
        health.SetCheckpoint(transform.position + (Vector3)respawnOffset);
        if (healOnActivate > 0) health.Heal(healOnActivate);
        if (flagRenderer != null && activeSprite != null) flagRenderer.sprite = activeSprite;
        EffectUtility.Burst(transform.position + Vector3.up * 1.2f, new Color(0.5f, 1f, 0.5f, 1f), sparkleSprite);
        AudioManager.Play("sfx_checkpoint", 0.8f);
        onActivated?.Invoke();
    }
}
