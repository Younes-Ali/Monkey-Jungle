using UnityEngine;

/// <summary>
/// Puzzle 3: a hidden key. Put this next to a KeyCollectible that has Start Hidden = ON.
/// Two ways to find it:
///  * signalId EMPTY  -> it reveals itself when the monkey comes close (KeyCollectible.revealDistance) and twinkles as a hint.
///  * signalId = "runes1" etc. -> it stays hidden until that puzzle signal turns on.
/// </summary>
[RequireComponent(typeof(Collectible))]
public class HiddenKeyReveal : MonoBehaviour
{
    [Tooltip("Leave empty to reveal by walking close. Otherwise reveal when this puzzle signal is ON.")]
    public string signalId = "";
    [Tooltip("Seconds between little sparkles that hint where the key is.")]
    public float twinkleInterval = 2.2f;
    public Sprite sparkleSprite;
    public Color twinkleColor = new Color(1f, 0.95f, 0.5f, 1f);

    private Collectible key;
    private float nextTwinkle;

    private void Awake() { key = GetComponent<Collectible>(); }
    private void OnEnable() { PuzzleHub.OnSignal += HandleSignal; }
    private void OnDisable() { PuzzleHub.OnSignal -= HandleSignal; }

    private void Start()
    {
        nextTwinkle = Time.time + 1f;
        if (!string.IsNullOrEmpty(signalId) && PuzzleHub.IsOn(signalId)) key.Reveal();
    }

    private void HandleSignal(string id, bool on)
    {
        if (on && id == signalId && key != null)
        {
            key.Reveal();
            PuzzleHub.Message("A key appeared!");
        }
    }

    private void Update()
    {
        if (key == null || !key.IsHidden || Time.time < nextTwinkle) return;
        nextTwinkle = Time.time + twinkleInterval;
        // only hint when the key is waiting for proximity (a signal key should stay a surprise)
        if (string.IsNullOrEmpty(signalId))
            EffectUtility.Burst(transform.position, twinkleColor, sparkleSprite, 3, 0.1f, 0.8f, 0.9f);
    }
}
