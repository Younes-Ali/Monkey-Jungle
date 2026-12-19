using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Puzzle 2: collect things in a fixed order. Every rune stone belongs to a group (groupId) and has an orderIndex
/// (0 = first). Touch them in the right order and the group signal turns ON when the last one is lit.
/// A wrong touch dims every stone of the group and you start again (no damage).
/// Needs a trigger Collider2D and a SpriteRenderer.
/// </summary>
public class OrderedItem : MonoBehaviour
{
    public string groupId = "runes1";
    [Tooltip("0 = first, 1 = second ...")]
    public int orderIndex = 0;
    public int points = 15;

    [Header("Look")]
    public SpriteRenderer iconRenderer;
    public Color litColor = Color.white;
    [Range(0.1f, 1f)] public float dimBrightness = 0.55f;
    public Sprite sparkleSprite;

    [Header("Events (play a sound here)")]
    public UnityEvent onCorrect;
    public UnityEvent onWrong;
    public UnityEvent onSolved;

    private static readonly Dictionary<string, List<OrderedItem>> groups = new Dictionary<string, List<OrderedItem>>();
    private static readonly Dictionary<string, int> progress = new Dictionary<string, int>();

    private bool lit;
    private Vector3 startPos;

    private void Awake()
    {
        if (iconRenderer == null) iconRenderer = GetComponentInChildren<SpriteRenderer>();
        startPos = transform.position;
        List<OrderedItem> list;
        if (!groups.TryGetValue(groupId, out list))
        {
            list = new List<OrderedItem>();
            groups[groupId] = list;
            progress[groupId] = 0;
        }
        list.Add(this);
        ApplyLook();
    }

    private void OnDestroy()
    {
        List<OrderedItem> list;
        if (!groups.TryGetValue(groupId, out list)) return;
        list.Remove(this);
        if (list.Count == 0)
        {
            groups.Remove(groupId);
            progress.Remove(groupId);
        }
    }

    private void Update()
    {
        // gentle float so the stones look alive
        float y = Mathf.Sin(Time.time * 2f + startPos.x) * 0.08f;
        transform.position = startPos + new Vector3(0f, y, 0f);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (lit) return;
        if (PlatformUtility.GetMonkey(other) == null) return;
        if (PuzzleHub.IsOn(groupId)) return;

        int next = progress.ContainsKey(groupId) ? progress[groupId] : 0;
        if (orderIndex == next) Correct();
        else Wrong();
    }

    private void Correct()
    {
        lit = true;
        progress[groupId] = orderIndex + 1;
        ApplyLook();
        CollectibleManager.Instance.AddPoints(points);
        EffectUtility.Burst(transform.position, litColor, sparkleSprite, 12, 0.18f, 3f, 0.6f);
        onCorrect?.Invoke();

        List<OrderedItem> list = groups[groupId];
        if (progress[groupId] >= list.Count)
        {
            PuzzleHub.Message("Puzzle solved!");
            onSolved?.Invoke();
            PuzzleHub.Signal(groupId, true);
        }
    }

    private void Wrong()
    {
        PuzzleHub.Message("Wrong order! Look at the board and try again.");
        EffectUtility.Burst(transform.position, new Color(1f, 0.3f, 0.3f, 1f), sparkleSprite, 8, 0.15f, 2f, 0.4f);
        onWrong?.Invoke();
        progress[groupId] = 0;
        foreach (OrderedItem item in groups[groupId])
        {
            item.lit = false;
            item.ApplyLook();
        }
    }

    private void ApplyLook()
    {
        if (iconRenderer == null) return;
        Color c = litColor;
        if (!lit)
        {
            c = new Color(litColor.r * dimBrightness, litColor.g * dimBrightness, litColor.b * dimBrightness, 1f);
        }
        iconRenderer.color = c;
    }
}
