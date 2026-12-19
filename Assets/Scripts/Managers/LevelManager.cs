using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One per level scene. Knows the level name / next scene, finishes the level (stars + bonus score),
/// and loads scenes. The Level Complete screen (stage 4) listens to OnLevelCompleted.
/// </summary>
public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    [Header("Level")]
    public string levelName = "Level 1";
    [Tooltip("Scene to load after the level is finished (must be in Build Settings). Leave empty to stay.")]
    public string nextSceneName = "";
    public string mainMenuSceneName = "MainMenu";
    [Tooltip("Scene the game returns to after a Game Over or after clearing the last level.")]
    public string firstLevelSceneName = "Level01";

    [Header("Finish")]
    public bool autoLoadNext = false;
    public float completionDelay = 2.5f;
    public int bonusPointsPerStar = 100;
    [Range(0f, 1f)] public float twoStarPercent = 0.6f;
    [Range(0f, 1f)] public float threeStarPercent = 1f;

    /// <summary>stars (1-3)</summary>
    public event Action<int> OnLevelCompleted;

    public bool LevelFinished { get; private set; }
    public int Stars { get; private set; }
    public float TimeSpent => Time.timeSinceLevelLoad;

    private void Awake()
    {
        Instance = this;
        PuzzleHub.Reset();
        SaveSystem.SaveLevel(gameObject.scene.name);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void CompleteLevel()
    {
        if (LevelFinished) return;
        LevelFinished = true;

        float percent = CollectibleManager.Instance.BananaPercent;
        Stars = percent >= threeStarPercent ? 3 : (percent >= twoStarPercent ? 2 : 1);
        CollectibleManager.Instance.AddPoints(Stars * bonusPointsPerStar);

        MonkeyAnimationController monkey = FindObjectOfType<MonkeyAnimationController>();
        if (monkey != null) monkey.PlayVictory();

        OnLevelCompleted?.Invoke(Stars);
        if (autoLoadNext && !string.IsNullOrEmpty(nextSceneName))
            StartCoroutine(LoadAfterDelay(nextSceneName));
    }

    private IEnumerator LoadAfterDelay(string sceneName)
    {
        yield return new WaitForSeconds(completionDelay);
        LoadScene(sceneName);
    }

    public void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void LoadNextLevel()
    {
        if (!string.IsNullOrEmpty(nextSceneName)) LoadScene(nextSceneName);
    }

    public void RestartLevel()
    {
        LoadScene(SceneManager.GetActiveScene().name);
    }

    public void LoadMainMenu()
    {
        LoadScene(mainMenuSceneName);
    }
}
