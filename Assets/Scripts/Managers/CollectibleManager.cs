using System;
using System.Collections.Generic;
using UnityEngine;

public enum CollectibleType { Banana, GoldenBanana, Treasure, Bonus }

/// <summary>
/// Per-level counters for everything the monkey can pick up, plus the key inventory.
/// One lives in every level scene (it is created automatically if you forget to add it).
/// Collectibles register themselves in Start(), so the totals are always correct.
/// </summary>
public class CollectibleManager : MonoBehaviour
{
    private static CollectibleManager instance;
    public static CollectibleManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<CollectibleManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("CollectibleManager");
                    instance = go.AddComponent<CollectibleManager>();
                }
            }
            return instance;
        }
    }

    public int Bananas { get; private set; }
    public int TotalBananas { get; private set; }
    public int GoldenBananas { get; private set; }
    public int TotalGoldenBananas { get; private set; }
    public int Treasures { get; private set; }
    public int TotalTreasures { get; private set; }
    public int BonusItems { get; private set; }
    public int LevelScore { get; private set; }

    /// <summary>(type, collected, total)</summary>
    public event Action<CollectibleType, int, int> OnCollectibleChanged;
    public event Action<string> OnKeyCollected;
    public event Action<string> OnKeyUsed;
    public event Action<int> OnLevelScoreChanged;

    private readonly HashSet<string> keys = new HashSet<string>();

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    // ------------------------------------------------------------------ collectibles
    public void Register(CollectibleType type)
    {
        switch (type)
        {
            case CollectibleType.Banana: TotalBananas++; break;
            case CollectibleType.GoldenBanana: TotalGoldenBananas++; break;
            case CollectibleType.Treasure: TotalTreasures++; break;
        }
        Notify(type);
    }

    public void Collect(CollectibleType type, int points)
    {
        switch (type)
        {
            case CollectibleType.Banana:
                Bananas++;
                GameManager.Instance.AddBananas(1);
                break;
            case CollectibleType.GoldenBanana:
                GoldenBananas++;
                GameManager.Instance.AddBananas(1);
                break;
            case CollectibleType.Treasure: Treasures++; break;
            case CollectibleType.Bonus: BonusItems++; break;
        }
        AddPoints(points);
        Notify(type);
    }

    public void AddPoints(int points)
    {
        LevelScore += points;
        GameManager.Instance.AddScore(points);
        OnLevelScoreChanged?.Invoke(LevelScore);
    }

    /// <summary>Bananas + golden bananas (golden ones count as bananas for doors).</summary>
    public int BananaCountForDoors => Bananas + GoldenBananas;

    /// <summary>0..1 share of all bananas and golden bananas collected in this level.</summary>
    public float BananaPercent
    {
        get
        {
            int total = TotalBananas + TotalGoldenBananas;
            return total <= 0 ? 1f : (float)(Bananas + GoldenBananas) / total;
        }
    }

    private void Notify(CollectibleType type)
    {
        int c = 0, t = 0;
        switch (type)
        {
            case CollectibleType.Banana: c = Bananas; t = TotalBananas; break;
            case CollectibleType.GoldenBanana: c = GoldenBananas; t = TotalGoldenBananas; break;
            case CollectibleType.Treasure: c = Treasures; t = TotalTreasures; break;
            case CollectibleType.Bonus: c = BonusItems; t = BonusItems; break;
        }
        OnCollectibleChanged?.Invoke(type, c, t);
    }

    // ------------------------------------------------------------------ keys
    public void AddKey(string keyId)
    {
        keys.Add(keyId);
        OnKeyCollected?.Invoke(keyId);
    }

    public bool HasKey(string keyId)
    {
        return string.IsNullOrEmpty(keyId) || keys.Contains(keyId);
    }

    public void UseKey(string keyId)
    {
        if (string.IsNullOrEmpty(keyId)) return;
        if (keys.Remove(keyId)) OnKeyUsed?.Invoke(keyId);
    }

    public int KeyCount => keys.Count;
}
