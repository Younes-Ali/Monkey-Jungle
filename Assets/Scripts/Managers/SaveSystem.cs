using UnityEngine;

/// <summary>
/// Tiny save file for the "Resume" button: remembers the last level the player
/// reached, plus the run score. Stored in PlayerPrefs so it survives restarting
/// the game. Stage 5 keeps it deliberately small; more data can be added later.
/// </summary>
public static class SaveSystem
{
    private const string LevelKey = "mj.progress.level";
    private const string ScoreKey = "mj.progress.score";
    private const string BananasKey = "mj.progress.bananas";

    /// <summary>Scene name of the last level the player was in ("" when there is no save).</summary>
    public static string SavedLevel => PlayerPrefs.GetString(LevelKey, string.Empty);

    public static int SavedScore => PlayerPrefs.GetInt(ScoreKey, 0);
    public static int SavedBananas => PlayerPrefs.GetInt(BananasKey, 0);

    /// <summary>True when a saved level exists and can actually be loaded.</summary>
    public static bool HasProgress
    {
        get
        {
            string level = SavedLevel;
            return !string.IsNullOrEmpty(level) && Application.CanStreamedLevelBeLoaded(level);
        }
    }

    /// <summary>True for the gameplay scenes (Level01..Level05, PuzzleRoom).</summary>
    public static bool IsLevelScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        return sceneName.StartsWith("Level") || sceneName == "PuzzleRoom";
    }

    /// <summary>Called by LevelManager when a gameplay scene starts.</summary>
    public static void SaveLevel(string sceneName)
    {
        if (!IsLevelScene(sceneName)) return;

        GameManager gm = GameManager.Instance;
        PlayerPrefs.SetString(LevelKey, sceneName);
        PlayerPrefs.SetInt(ScoreKey, gm != null ? gm.TotalScore : 0);
        PlayerPrefs.SetInt(BananasKey, gm != null ? gm.TotalBananas : 0);
        PlayerPrefs.Save();
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(LevelKey);
        PlayerPrefs.DeleteKey(ScoreKey);
        PlayerPrefs.DeleteKey(BananasKey);
        PlayerPrefs.Save();
    }

    /// <summary>"Level03" -> "Level 3", "PuzzleRoom" -> "Puzzle Room".</summary>
    public static string LevelLabel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return "the jungle";

        if (sceneName.StartsWith("Level"))
        {
            string digits = sceneName.Substring(5);
            int number;
            if (int.TryParse(digits, out number)) return "Level " + number;
        }

        if (sceneName == "PuzzleRoom") return "the Puzzle Room";
        return sceneName;
    }
}
