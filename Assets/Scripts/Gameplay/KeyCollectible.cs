using UnityEngine;

/// <summary>A key. Doors with the same Key Id can be opened with it.</summary>
public class KeyCollectible : Collectible
{
    [Header("Key")]
    public string keyId = "golden";
    public int points = 25;

    protected override void Register() { }

    protected override void ApplyCollect(GameObject monkey)
    {
        CollectibleManager.Instance.AddKey(keyId);
        CollectibleManager.Instance.AddPoints(points);
        AudioManager.Play("sfx_key", 0.9f);
    }
}
