using UnityEngine;

/// <summary>
/// Banana, Golden Banana, Hidden Treasure or Bonus item (choose the Type).
/// Updates the counters in CollectibleManager and gives points.
/// </summary>
public class BananaCollectible : Collectible
{
    [Header("Item")]
    public CollectibleType type = CollectibleType.Banana;
    public int points = 10;

    protected override void Register()
    {
        CollectibleManager.Instance.Register(type);
    }

    protected override void ApplyCollect(GameObject monkey)
    {
        CollectibleManager.Instance.Collect(type, points);

        switch (type)
        {
            case CollectibleType.GoldenBanana:
                AudioManager.Play("sfx_golden", 0.9f, 1f, 0.03f);
                break;
            case CollectibleType.Treasure:
                AudioManager.Play("sfx_treasure", 0.85f, 1f, 0.03f);
                break;
            case CollectibleType.Bonus:
                AudioManager.Play("sfx_bonus", 0.8f, 1f, 0.04f);
                break;
            default:
                AudioManager.Play("sfx_banana", 0.85f, 1f, 0.05f);
                break;
        }
    }
}
