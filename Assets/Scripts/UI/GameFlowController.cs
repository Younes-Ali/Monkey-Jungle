using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Global game-flow overlays (no scene setup needed - it boots itself):
///   * out of lives        -> "GAME OVER" overlay, then the run resets and the game returns to Level01
///   * level finished      -> "LEVEL COMPLETE!" overlay (stars + score) while the next level loads
///   * last level finished -> "CONGRATULATIONS!" overlay, then the run resets and the game returns to Level01
/// The overlay is drawn with OnGUI (unscaled time), so it works in every scene without any prefab wiring.
/// </summary>
[DefaultExecutionOrder(1000)]
public class GameFlowController : MonoBehaviour
{
    private const string DefaultFirstLevel = "Level01";

    [Header("Timings (real time seconds)")]
    public float gameOverDelay = 3.2f;
    public float congratulationsDelay = 5f;

    public static GameFlowController Instance { get; private set; }

    /// <summary>True while a GAME OVER / LEVEL COMPLETE / CONGRATULATIONS card is on screen.</summary>
    public bool IsOverlayVisible { get { return overlayVisible; } }
    public string OverlayTitle { get { return overlayTitle; } }

    private LevelManager hookedLevel;
    private HealthSystem hookedHealth;
    private bool healthHookPending = true;

    // overlay state
    private bool overlayVisible;
    private string overlayTitle = "";
    private string overlayBody = "";
    private Color overlayTitleColor = Color.white;
    private float overlayShownAt;
    private Coroutine transitionRoutine;

    private static Texture2D whiteTex;
    private static GUIStyle titleStyle;
    private static GUIStyle bodyStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("GameFlow");
        DontDestroyOnLoad(go);
        go.AddComponent<GameFlowController>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
        if (hookedLevel != null) hookedLevel.OnLevelCompleted -= HandleLevelCompleted;
        if (hookedHealth != null) hookedHealth.OnGameOver -= HandleGameOver;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        overlayVisible = false;
        transitionRoutine = null;
        healthHookPending = true;
    }

    private void Update()
    {
        // (re)hook the level manager of the current scene
        LevelManager level = LevelManager.Instance;
        if (level != hookedLevel)
        {
            if (hookedLevel != null) hookedLevel.OnLevelCompleted -= HandleLevelCompleted;
            hookedLevel = level;
            if (hookedLevel != null) hookedLevel.OnLevelCompleted += HandleLevelCompleted;
        }

        // hook the monkey's health once the scene has spawned it
        if (healthHookPending || hookedHealth == null)
        {
            HealthSystem health = FindObjectOfType<HealthSystem>();
            if (health != null && health != hookedHealth)
            {
                if (hookedHealth != null) hookedHealth.OnGameOver -= HandleGameOver;
                hookedHealth = health;
                hookedHealth.OnGameOver += HandleGameOver;
                healthHookPending = false;
            }
        }
    }

    // ------------------------------------------------------------------ events
    private void HandleGameOver()
    {
        if (overlayVisible || transitionRoutine != null) return;

        ShowOverlay("GAME OVER",
                    "You ran out of lives!\nReturning to the jungle entrance...",
                    new Color(1f, 0.45f, 0.38f, 1f));
        transitionRoutine = StartCoroutine(AfterDelay(gameOverDelay, RestartRun));
    }

    private void HandleLevelCompleted(int stars)
    {
        if (overlayVisible || transitionRoutine != null) return;

        LevelManager level = hookedLevel;
        string next = level != null ? level.nextSceneName : "";
        int score = GameManager.Instance != null ? GameManager.Instance.TotalScore : 0;
        MonkeyController controller = FindObjectOfType<MonkeyController>();
        if (controller != null) controller.SetControl(false);

        if (string.IsNullOrEmpty(next))
        {
            // last level cleared -> whole game finished
            ShowOverlay("CONGRATULATIONS!",
                        "You cleared every level of Monkey Jungle!\nFinal score: " + score + "\nReturning to the start...",
                        new Color(1f, 0.87f, 0.36f, 1f));
            transitionRoutine = StartCoroutine(AfterDelay(congratulationsDelay, RestartRun));
            return;
        }

        // regular level: LevelManager (autoLoadNext) loads the next scene; if it doesn't, we do it here
        float delay = level.autoLoadNext ? Mathf.Max(0.5f, level.completionDelay) : 2.2f;
        ShowOverlay("LEVEL COMPLETE!",
                    "Next stop: " + SaveSystem.LevelLabel(next) + "\nStars: " + stars + " / 3    Score: " + score,
                    new Color(1f, 0.87f, 0.36f, 1f));

        if (!level.autoLoadNext)
        {
            transitionRoutine = StartCoroutine(AfterDelay(delay, () =>
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(next);
            }));
        }
    }

    // ------------------------------------------------------------------ flow
    private IEnumerator AfterDelay(float seconds, System.Action action)
    {
        yield return new WaitForSecondsRealtime(seconds);
        transitionRoutine = null;
        action();
    }

    /// <summary>Wipes the run (score, save) and sends the monkey back to the very first level.</summary>
    private void RestartRun()
    {
        Time.timeScale = 1f;
        SaveSystem.Clear();
        if (GameManager.Instance != null) GameManager.Instance.ResetRun();

        string target = DefaultFirstLevel;
        if (hookedLevel != null && !string.IsNullOrEmpty(hookedLevel.firstLevelSceneName))
            target = hookedLevel.firstLevelSceneName;
        SceneManager.LoadScene(target);
    }

    private void ShowOverlay(string title, string body, Color titleColor)
    {
        overlayTitle = title;
        overlayBody = body;
        overlayTitleColor = titleColor;
        overlayShownAt = Time.unscaledTime;
        overlayVisible = true;
    }

    // ------------------------------------------------------------------ drawing
    private void OnGUI()
    {
        if (!overlayVisible) return;

        if (whiteTex == null)
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();
            whiteTex.hideFlags = HideFlags.HideAndDontSave;
        }

        float w = Screen.width;
        float h = Screen.height;
        float fade = Mathf.Clamp01((Time.unscaledTime - overlayShownAt) / 0.35f);

        // dark backdrop
        Color prevColor = GUI.color;
        GUI.color = new Color(0.02f, 0.05f, 0.035f, 0.78f * fade);
        GUI.DrawTexture(new Rect(0f, 0f, w, h), whiteTex);
        GUI.color = prevColor;

        // title
        int titleSize = Mathf.RoundToInt(Mathf.Min(h * 0.125f, w * 0.9f / (0.68f * Mathf.Max(1, overlayTitle.Length))));
        if (titleStyle == null) titleStyle = new GUIStyle();
        titleStyle.fontSize = titleSize;
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.alignment = TextAnchor.MiddleCenter;
        titleStyle.wordWrap = false;
        titleStyle.clipping = TextClipping.Overflow;
        titleStyle.normal.textColor = overlayTitleColor;
        Rect titleRect = new Rect(0f, h * 0.26f, w, h * 0.2f);
        DrawShadowed(titleRect, overlayTitle, titleStyle, new Color(0f, 0f, 0f, 0.65f * fade), Mathf.Max(2f, titleSize * 0.04f), fade);

        // gold divider under the title
        float lineW = Mathf.Min(w * 0.42f, titleSize * 6.5f);
        float lineH = Mathf.Max(3f, h * 0.004f);
        GUI.color = new Color(1f, 0.84f, 0.36f, 0.95f * fade);
        GUI.DrawTexture(new Rect((w - lineW) * 0.5f, h * 0.475f, lineW, lineH), whiteTex);
        GUI.color = prevColor;

        // body text
        int bodySize = Mathf.RoundToInt(Mathf.Min(h * 0.038f, w * 0.03f));
        if (bodyStyle == null) bodyStyle = new GUIStyle();
        bodyStyle.fontSize = bodySize;
        bodyStyle.fontStyle = FontStyle.Normal;
        bodyStyle.alignment = TextAnchor.UpperCenter;
        bodyStyle.wordWrap = true;
        bodyStyle.clipping = TextClipping.Overflow;
        bodyStyle.normal.textColor = new Color(0.94f, 0.96f, 0.9f, fade);
        Rect bodyRect = new Rect(w * 0.1f, h * 0.51f, w * 0.8f, h * 0.3f);
        DrawShadowed(bodyRect, overlayBody, bodyStyle, new Color(0f, 0f, 0f, 0.6f * fade), Mathf.Max(1.5f, bodySize * 0.05f), fade);
    }

    private static void DrawShadowed(Rect rect, string text, GUIStyle style, Color shadowColor, float offset, float fade)
    {
        Color textColor = style.normal.textColor;
        style.normal.textColor = shadowColor;
        GUI.Label(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), text, style);
        style.normal.textColor = new Color(textColor.r, textColor.g, textColor.b, textColor.a * fade);
        GUI.Label(rect, text, style);
        style.normal.textColor = textColor;
    }
}
