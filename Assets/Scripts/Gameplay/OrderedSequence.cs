using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Puzzle 2: collect the fruits in the right order. The next fruit glows, the others are faded.
/// Touch one out of order and the whole sequence resets (configurable).
/// When the sequence is complete, On Completed fires (reveal the hidden key, open a door...).
/// </summary>
public class OrderedSequence : MonoBehaviour
{
    [Header("Puzzle")]
    public OrderedCollectible[] items;
    public bool resetOnWrongOrder = true;

    [Header("HUD messages")]
    public string wrongOrderMessage = "Wrong order! Start again with the glowing fruit.";
    public bool showProgressMessages = true;

    [Header("Events")]
    public UnityEvent onCompleted = new UnityEvent();
    public UnityEvent onWrongOrder = new UnityEvent();
    public UnityEvent onReset = new UnityEvent();

    public int NextOrder { get; private set; }
    public int Progress { get { return NextOrder - 1; } }
    public int Count { get { return items == null ? 0 : items.Length; } }
    public bool Completed { get; private set; }

    private int highestOrder = 1;

    private void Start()
    {
        NextOrder = 1;
        Completed = false;
        highestOrder = 1;
        if (items != null)
            for (int i = 0; i < items.Length; i++)
                if (items[i] != null && items[i].orderIndex > highestOrder) highestOrder = items[i].orderIndex;
        Refresh();
    }

    // ------------------------------------------------------------------ called by the fruits
    public void ItemTouched(OrderedCollectible item)
    {
        if (Completed || item == null || item.Collected) return;

        if (item.orderIndex == NextOrder)
        {
            item.MarkCollected();
            NextOrder++;

            if (NextOrder > highestOrder)
            {
                Complete();
                return;
            }

            Refresh();
            AudioManager.Play("sfx_banana", 0.8f, 1f + 0.04f * (NextOrder - 2));
            if (showProgressMessages)
                DoorUnlock.PostMessage("Good! " + (NextOrder - 1) + " / " + highestOrder);
        }
        else
        {
            AudioManager.Play("sfx_puzzle_wrong", 0.85f);
            onWrongOrder?.Invoke();
            if (resetOnWrongOrder) ResetAll();
            else DoorUnlock.PostMessage(wrongOrderMessage);
        }
    }

    // ------------------------------------------------------------------ public API
    public void Complete()
    {
        if (Completed) return;
        Completed = true;
        AudioManager.Play("sfx_puzzle_correct", 0.9f);
        DoorUnlock.PostMessage("The order is complete!");
        onCompleted?.Invoke();
    }

    public void ResetAll()
    {
        if (Completed) return;
        if (items != null)
            for (int i = 0; i < items.Length; i++)
                if (items[i] != null) items[i].ResetItem();

        NextOrder = 1;
        DoorUnlock.PostMessage(wrongOrderMessage);
        onReset?.Invoke();
        Refresh();
    }

    public void Refresh()
    {
        if (items == null) return;
        for (int i = 0; i < items.Length; i++)
            if (items[i] != null) items[i].SetNext(items[i].orderIndex == NextOrder);
    }
}
