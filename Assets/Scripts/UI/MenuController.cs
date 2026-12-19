using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The game menu. One script drives both places it is used:
///   * the MainMenu scene (pauseMode = false): New Game / Resume / Instructions / Exit
///   * a hidden overlay in every level (pauseMode = true): ESC opens it and the game pauses
/// The buttons are wired by Stage5MenuBuilder; the scene only needs this component.
/// </summary>
public class MenuController : MonoBehaviour
{
    [Header("Mode")]
    [Tooltip("Off = MainMenu scene. On = in-game overlay opened with ESC.")]
    public bool pauseMode = false;
    public string firstLevelScene = "Level01";

    [Header("Panel")]
    [Tooltip("Whole overlay: dimmer + window. Hidden at start in pause mode.")]
    public GameObject menuPanel;
    public Text titleText;
    public Text subtitleText;
    public Text footerText;

    [Header("Buttons")]
    public Button newGameButton;
    public Button resumeButton;
    public Button instructionsButton;
    public Button exitButton;
    public Text resumeButtonLabel;

    [Header("Instructions")]
    public GameObject instructionsPanel;
    public Button instructionsBackButton;

    [Header("Settings")]
    public Button settingsButton;
    public GameObject settingsPanel;
    public Button settingsBackButton;
    public Slider sfxSlider;
    public Slider musicSlider;
    public Text sfxValueText;
    public Text musicValueText;

    /// <summary>True while the menu window is visible.</summary>
    public bool IsOpen { get; private set; }

    private MonkeyController monkey;
    private float lastSfxPreviewTime = -10f;

    private void Awake()
    {
        // MainMenu is always open, the in-game overlay starts closed.
        SetPanelVisible(!pauseMode);
        if (instructionsPanel != null) instructionsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        if (titleText != null)
        {
            titleText.text = pauseMode ? "PAUSED" : "MONKEY JUNGLE";
        }

        WireButtons();
        RefreshResumeState();
        RefreshSettingsUI();
    }

    private void Start()
    {
        if (!pauseMode) SelectFirstButton();
    }

    private void Update()
    {
        if (!pauseMode) return;
        if (!GameInput.PausePressed()) return;

        // ESC first closes the settings / instructions page, then toggles the menu.
        if (settingsPanel != null && settingsPanel.activeSelf)
        {
            HideSettings();
            return;
        }
        if (instructionsPanel != null && instructionsPanel.activeSelf)
        {
            HideInstructions();
            return;
        }

        if (IsOpen) Close();
        else Open();
    }

    private void OnDestroy()
    {
        // never leave the next scene frozen if this object disappears while paused
        if (pauseMode)
        {
            Time.timeScale = 1f;
            AudioManager.SetPaused(false);
        }
    }

    // ------------------------------------------------------------------ buttons
    private void WireButtons()
    {
        if (newGameButton != null) newGameButton.onClick.AddListener(NewGame);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (instructionsButton != null) instructionsButton.onClick.AddListener(ShowInstructions);
        if (exitButton != null) exitButton.onClick.AddListener(ExitGame);
        if (instructionsBackButton != null) instructionsBackButton.onClick.AddListener(HideInstructions);
        if (settingsButton != null) settingsButton.onClick.AddListener(ShowSettings);
        if (settingsBackButton != null) settingsBackButton.onClick.AddListener(HideSettings);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxSliderChanged);
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicSliderChanged);
    }

    public void NewGame()
    {
        AudioManager.PlayClick();
        SaveSystem.Clear();
        GameManager.Instance.ResetRun();
        LoadScene(firstLevelScene);
    }

    public void Resume()
    {
        if (pauseMode)
        {
            Close();
            return;
        }

        AudioManager.PlayClick();
        LoadScene(SaveSystem.HasProgress ? SaveSystem.SavedLevel : firstLevelScene);
    }

    public void ShowInstructions()
    {
        AudioManager.PlayClick();
        if (instructionsPanel == null) return;
        if (settingsPanel != null) settingsPanel.SetActive(false);
        instructionsPanel.SetActive(true);
        if (EventSystem.current != null && instructionsBackButton != null)
            EventSystem.current.SetSelectedGameObject(instructionsBackButton.gameObject);
    }

    public void HideInstructions()
    {
        AudioManager.PlayClick();
        if (instructionsPanel != null) instructionsPanel.SetActive(false);
        SelectFirstButton();
    }

    // ------------------------------------------------------------------ settings (sound + music)
    public void ShowSettings()
    {
        AudioManager.PlayClick();
        if (settingsPanel == null) return;
        if (instructionsPanel != null) instructionsPanel.SetActive(false);
        RefreshSettingsUI();
        settingsPanel.SetActive(true);
        if (EventSystem.current != null && settingsBackButton != null)
            EventSystem.current.SetSelectedGameObject(settingsBackButton.gameObject);
    }

    public void HideSettings()
    {
        AudioManager.PlayClick();
        if (settingsPanel != null) settingsPanel.SetActive(false);
        PlayerPrefs.Save();
        SelectFirstButton();
    }

    private void OnSfxSliderChanged(float value)
    {
        AudioManager.SetSfxSetting(value);
        UpdateSettingsLabels();
        // little preview tick so the player hears the new level while dragging (throttled)
        if (Time.unscaledTime - lastSfxPreviewTime > 0.09f && value > 0.001f)
        {
            lastSfxPreviewTime = Time.unscaledTime;
            AudioManager.Play("sfx_banana", 0.8f, 1f + (value - 0.5f) * 0.1f);
        }
    }

    private void OnMusicSliderChanged(float value)
    {
        AudioManager.SetMusicSetting(value);
        UpdateSettingsLabels();
    }

    private void RefreshSettingsUI()
    {
        float sfx = AudioManager.SfxSetting;
        float music = AudioManager.MusicSetting;
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(music);
        UpdateSettingsLabels();
    }

    private void UpdateSettingsLabels()
    {
        if (sfxValueText != null)
        {
            float sfx = sfxSlider != null ? sfxSlider.value : AudioManager.SfxSetting;
            sfxValueText.text = Mathf.RoundToInt(sfx * 100f) + "%";
        }
        if (musicValueText != null)
        {
            float music = musicSlider != null ? musicSlider.value : AudioManager.MusicSetting;
            musicValueText.text = Mathf.RoundToInt(music * 100f) + "%";
        }
    }

    public void ExitGame()
    {
        AudioManager.PlayClick();
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------ open / close
    public void Open()
    {
        if (!pauseMode) return;
        AudioManager.PlayClick(0.55f);
        AudioManager.SetPaused(true);
        IsOpen = true;
        SetPanelVisible(true);
        if (instructionsPanel != null) instructionsPanel.SetActive(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);

        Time.timeScale = 0f;
        SetMonkeyControl(false);
        RefreshResumeState();
        SelectFirstButton();
    }

    public void Close()
    {
        if (!pauseMode) return;
        AudioManager.PlayClick(0.55f);
        AudioManager.SetPaused(false);
        IsOpen = false;
        SetPanelVisible(false);
        if (settingsPanel != null) settingsPanel.SetActive(false);
        Time.timeScale = 1f;
        SetMonkeyControl(true);
    }

    private void SetPanelVisible(bool visible)
    {
        IsOpen = visible;
        if (menuPanel != null) menuPanel.SetActive(visible);
    }

    private void SetMonkeyControl(bool enabled)
    {
        if (monkey == null) monkey = FindObjectOfType<MonkeyController>();
        if (monkey != null) monkey.SetControl(enabled);
    }

    private void SelectFirstButton()
    {
        if (EventSystem.current == null) return;
        Button target = resumeButton != null && resumeButton.interactable ? resumeButton : newGameButton;
        if (target != null) EventSystem.current.SetSelectedGameObject(target.gameObject);
    }

    // ------------------------------------------------------------------ state
    private void RefreshResumeState()
    {
        bool hasSave = SaveSystem.HasProgress;

        if (resumeButton != null)
            resumeButton.interactable = pauseMode || hasSave;

        if (resumeButtonLabel != null)
            resumeButtonLabel.text = pauseMode ? "RESUME" : (hasSave ? "RESUME" : "RESUME (NO SAVE)");

        if (subtitleText != null && !pauseMode)
        {
            subtitleText.text = hasSave
                ? "Continue from " + SaveSystem.LevelLabel(SaveSystem.SavedLevel)
                : "Swing into a brand new adventure";
        }
    }

    private void LoadScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}
