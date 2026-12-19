using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Door with a lock. Opens when the monkey touches it AND has collected enough bananas AND (optionally) the key.
/// Needs a trigger Collider2D and a SpriteRenderer. Requirements are configurable per door / level.
/// </summary>
public class DoorUnlock : MonoBehaviour
{
    [Header("Requirements")]
    public int requiredBananas = 5;
    [Tooltip("Leave empty if no key is needed.")]
    public string requiredKeyId = "golden";
    public bool consumeKey = true;

    [Header("When opened")]
    [Tooltip("Finish the level (LevelManager) when the monkey walks in.")]
    public bool isLevelExit = true;
    [Tooltip("Optional: load this scene instead / as well (must be in Build Settings).")]
    public string loadSceneName = "";
    public float enterDelay = 1.2f;

    [Header("Look")]
    public SpriteRenderer doorRenderer;
    public Sprite lockedSprite;
    public Sprite unlockedSprite;
    public Sprite openSprite;
    public Sprite sparkleSprite;

    [Header("Events (play sounds here)")]
    public UnityEvent onUnlocked;
    public UnityEvent onStillLocked;
    public UnityEvent onEntered;

    /// <summary>Text hint for the UI, e.g. "Collect 3 more bananas".</summary>
    public static event Action<string> OnDoorMessage;

    /// <summary>Show a short hint in the HUD (doors and the stage 4 puzzles both use this).</summary>
    public static void PostMessage(string message)
    {
        OnDoorMessage?.Invoke(message);
    }

    public bool IsUnlocked { get; private set; }
    private bool entering;

    private void Awake()
    {
        if (doorRenderer == null) doorRenderer = GetComponentInChildren<SpriteRenderer>();
        if (doorRenderer != null && lockedSprite != null) doorRenderer.sprite = lockedSprite;
    }

    private void OnTriggerEnter2D(Collider2D other) { TryUse(other); }
    private void OnTriggerStay2D(Collider2D other) { TryUse(other); }

    private void TryUse(Collider2D other)
    {
        if (entering) return;
        MonkeyController monkey = PlatformUtility.GetMonkey(other);
        if (monkey == null) return;

        CollectibleManager items = CollectibleManager.Instance;

        if (!IsUnlocked)
        {
            int missingBananas = requiredBananas - items.BananaCountForDoors;
            bool hasKey = items.HasKey(requiredKeyId);

            if (missingBananas > 0 || !hasKey)
            {
                ShowMessage(missingBananas, hasKey);
                return;
            }
            Unlock(items);
        }

        StartCoroutine(EnterRoutine(monkey.gameObject));
    }

    private float nextMessageTime;
    private void ShowMessage(int missingBananas, bool hasKey)
    {
        if (Time.time < nextMessageTime) return;
        nextMessageTime = Time.time + 1.5f;

        string msg;
        if (missingBananas > 0 && !hasKey) msg = "Collect " + missingBananas + " more bananas and find the key!";
        else if (missingBananas > 0) msg = "Collect " + missingBananas + " more bananas!";
        else msg = "You need the key!";

        OnDoorMessage?.Invoke(msg);
        AudioManager.Play("sfx_door_locked", 0.8f);
        onStillLocked?.Invoke();
        StartCoroutine(ShakeDoor());
    }

    private void Unlock(CollectibleManager items)
    {
        IsUnlocked = true;
        if (consumeKey) items.UseKey(requiredKeyId);
        if (doorRenderer != null && unlockedSprite != null) doorRenderer.sprite = unlockedSprite;
        EffectUtility.Burst(transform.position + Vector3.up, new Color(1f, 0.9f, 0.3f, 1f), sparkleSprite, 20, 0.25f, 4f, 0.8f);
        AudioManager.Play("sfx_door_unlock", 0.9f);
        onUnlocked?.Invoke();
    }

    private IEnumerator EnterRoutine(GameObject monkey)
    {
        entering = true;
        yield return new WaitForSeconds(0.4f);
        if (doorRenderer != null && openSprite != null) doorRenderer.sprite = openSprite;
        AudioManager.Play("sfx_door_open", 0.85f);
        onEntered?.Invoke();

        if (isLevelExit && LevelManager.Instance != null)
        {
            LevelManager.Instance.CompleteLevel();
        }
        else
        {
            MonkeyAnimationController anim = monkey.GetComponent<MonkeyAnimationController>();
            if (anim != null) anim.PlayVictory();
        }

        if (!string.IsNullOrEmpty(loadSceneName))
        {
            yield return new WaitForSeconds(enterDelay);
            Time.timeScale = 1f;
            SceneManager.LoadScene(loadSceneName);
        }
    }

    private IEnumerator ShakeDoor()
    {
        Vector3 start = transform.position;
        float t = 0f;
        while (t < 0.25f)
        {
            transform.position = start + new Vector3(Mathf.Sin(t * 70f) * 0.06f, 0f, 0f);
            t += Time.deltaTime;
            yield return null;
        }
        transform.position = start;
    }
}
