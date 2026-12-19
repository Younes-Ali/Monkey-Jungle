using System;
using UnityEngine;

/// <summary>
/// Run-wide data that survives between levels (total score, total bananas).
/// Created automatically the first time something asks for GameManager.Instance.
/// </summary>
public class GameManager : MonoBehaviour
{
    private static GameManager instance;
    public static GameManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindObjectOfType<GameManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("GameManager");
                    instance = go.AddComponent<GameManager>();
                }
            }
            return instance;
        }
    }

    public int TotalScore { get; private set; }
    public int TotalBananas { get; private set; }

    public event Action<int> OnScoreChanged;
    public event Action<int> OnTotalBananasChanged;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void AddScore(int points)
    {
        if (points == 0) return;
        TotalScore = Mathf.Max(0, TotalScore + points);
        OnScoreChanged?.Invoke(TotalScore);
    }

    public void AddBananas(int amount)
    {
        TotalBananas += amount;
        OnTotalBananasChanged?.Invoke(TotalBananas);
    }

    /// <summary>Start a brand new run (New Game).</summary>
    public void ResetRun()
    {
        TotalScore = 0;
        TotalBananas = 0;
        OnScoreChanged?.Invoke(TotalScore);
        OnTotalBananasChanged?.Invoke(TotalBananas);
    }
}
