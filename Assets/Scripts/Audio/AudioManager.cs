using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Global sound system for Monkey Jungle. Boots itself at runtime, so no scene or prefab wiring is needed.
///   * loads every generated clip from Assets/Resources/Audio (music_menu, music_levels, sfx_*)
///   * plays looping music: menu track in MainMenu, jungle track in every level (crossfades, keeps playing across levels)
///   * pools one-shot SFX voices and offers a simple static Play(name, volume, pitch, jitter) helper
///   * hooks the monkey and level events so jump / land / hurt / death / respawn / fanfares play automatically
/// </summary>
[DefaultExecutionOrder(-900)]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Base gain (equals 100% in the Settings menu)")]
    [Range(0f, 1f)] public float musicBaseGain = 0.55f;
    [Range(0f, 1f)] public float sfxBaseGain = 0.85f;
    [Tooltip("Seconds for the crossfade between two music tracks.")]
    public float musicFadeTime = 0.8f;
    [Tooltip("Music volume multiplier while the pause menu is open.")]
    [Range(0f, 1f)] public float pauseDuck = 0.45f;
    [Tooltip("Music volume multiplier while GAME OVER / LEVEL COMPLETE / CONGRATULATIONS is showing.")]
    [Range(0f, 1f)] public float eventDuck = 0.35f;
    public int sfxVoices = 10;

    private const string ResourceRoot = "Audio/";
    private const string MenuSceneName = "MainMenu";
    private const string MenuTrack = "music_menu";
    private const string LevelTrack = "music_levels";
    public const string MusicPrefKey = "mj_music_volume";
    public const string SfxPrefKey = "mj_sfx_volume";

    // player settings (0..1), saved in PlayerPrefs
    private float musicSetting = 1f;
    private float sfxSetting = 1f;

    private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
    private readonly HashSet<string> missingWarned = new HashSet<string>();

    // music crossfade
    private AudioSource musicA;
    private AudioSource musicB;
    private float volA, volB;
    private float targetA, targetB;
    private bool activeIsA = true;
    private string currentMusic = "";

    // sfx voice pool
    private AudioSource[] voices;
    private int nextVoice;

    // ducking
    private float duck = 1f;
    private float eventDuckTarget = 1f;
    private float pauseDuckTarget = 1f;

    // scene hooks
    private LevelManager hookedLevel;
    private HealthSystem hookedHealth;
    private MonkeyController hookedMonkey;
    private float hookScanTimer;

    // ------------------------------------------------------------------ public static API
    /// <summary>Play a one-shot sound from Resources/Audio by name (e.g. "sfx_banana"). Safe to call anywhere.</summary>
    public static void Play(string clipName, float volume = 1f, float pitch = 1f, float pitchJitter = 0f)
    {
        AudioManager manager = Ensure();
        if (manager != null) manager.PlaySfx(clipName, volume, pitch, pitchJitter);
    }

    /// <summary>Standard UI button click.</summary>
    public static void PlayClick(float volume = 0.75f)
    {
        Play("sfx_ui_click", volume);
    }

    /// <summary>Lower the music while the pause menu is open.</summary>
    public static void SetPaused(bool paused)
    {
        if (Instance == null) return;
        Instance.pauseDuckTarget = paused ? Instance.pauseDuck : 1f;
    }

    public static bool IsMusicPlaying
    {
        get { return Instance != null && ((Instance.musicA != null && Instance.musicA.isPlaying) || (Instance.musicB != null && Instance.musicB.isPlaying)); }
    }

    public static string CurrentMusicName
    {
        get { return Instance != null ? Instance.currentMusic : ""; }
    }

    /// <summary>Player sound-effects volume 0..1 (saved in PlayerPrefs). 1 = 100%.</summary>
    public static float SfxSetting
    {
        get { return Instance != null ? Instance.sfxSetting : Mathf.Clamp01(PlayerPrefs.GetFloat(SfxPrefKey, 1f)); }
    }

    /// <summary>Player music volume 0..1 (saved in PlayerPrefs). 1 = 100%.</summary>
    public static float MusicSetting
    {
        get { return Instance != null ? Instance.musicSetting : Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefKey, 1f)); }
    }

    /// <summary>Change the sound-effects volume (0..1) and remember it for the next session.</summary>
    public static void SetSfxSetting(float value)
    {
        value = Mathf.Clamp01(value);
        if (Instance != null) Instance.sfxSetting = value;
        PlayerPrefs.SetFloat(SfxPrefKey, value);
        PlayerPrefs.Save();
    }

    /// <summary>Change the music volume (0..1) and remember it for the next session.</summary>
    public static void SetMusicSetting(float value)
    {
        value = Mathf.Clamp01(value);
        if (Instance != null) Instance.musicSetting = value;
        PlayerPrefs.SetFloat(MusicPrefKey, value);
        PlayerPrefs.Save();
    }

    public static float MusicSourceVolume
    {
        get
        {
            if (Instance == null) return 0f;
            return Mathf.Max(Instance.musicA != null ? Instance.musicA.volume : 0f, Instance.musicB != null ? Instance.musicB.volume : 0f);
        }
    }

    // ------------------------------------------------------------------ bootstrap
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        Ensure();
    }

    private static AudioManager Ensure()
    {
        if (Instance != null) return Instance;
        if (!Application.isPlaying) return null;
        GameObject go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        return go.AddComponent<AudioManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        musicSetting = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPrefKey, 1f));
        sfxSetting = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxPrefKey, 1f));
        BuildSources();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        ApplySceneMusic(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ReleaseHooks();
        Instance = null;
    }

    private void BuildSources()
    {
        GameObject musicRoot = new GameObject("Music");
        musicRoot.transform.SetParent(transform, false);
        musicA = CreateSource(musicRoot.transform, "MusicA", true);
        musicB = CreateSource(musicRoot.transform, "MusicB", true);

        int count = Mathf.Clamp(sfxVoices, 4, 24);
        voices = new AudioSource[count];
        GameObject sfxRoot = new GameObject("Sfx");
        sfxRoot.transform.SetParent(transform, false);
        for (int i = 0; i < count; i++)
            voices[i] = CreateSource(sfxRoot.transform, "Voice" + i, false);
    }

    private static AudioSource CreateSource(Transform parent, string name, bool loop)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.volume = 0f;
        source.priority = loop ? 0 : 128;
        source.reverbZoneMix = 0f;
        return source;
    }

    private AudioClip LoadClip(string clipName)
    {
        if (string.IsNullOrEmpty(clipName)) return null;
        AudioClip clip;
        if (clipCache.TryGetValue(clipName, out clip)) return clip;

        clip = Resources.Load<AudioClip>(ResourceRoot + clipName);
        clipCache[clipName] = clip;
        if (clip == null && missingWarned.Add(clipName))
            Debug.LogWarning("[AudioManager] Missing sound in Resources/Audio: " + clipName);
        return clip;
    }

    // ------------------------------------------------------------------ scene / music flow
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ReleaseHooks();
        eventDuckTarget = 1f;
        pauseDuckTarget = 1f;
        hookScanTimer = 0f;
        ApplySceneMusic(scene.name);
    }

    private void ApplySceneMusic(string sceneName)
    {
        PlayMusic(sceneName == MenuSceneName ? MenuTrack : LevelTrack);
    }

    /// <summary>Crossfade to a looping track. Asking for the track that is already playing keeps it seamless.</summary>
    public void PlayMusic(string trackName)
    {
        if (string.IsNullOrEmpty(trackName)) return;
        if (currentMusic == trackName && (musicA.isPlaying || musicB.isPlaying)) return;

        AudioClip clip = LoadClip(trackName);
        if (clip == null) return;
        currentMusic = trackName;

        AudioSource next = activeIsA ? musicB : musicA;
        next.clip = clip;
        next.loop = true;
        next.volume = 0f;
        next.time = 0f;
        if (activeIsA)
        {
            targetB = 1f;
            volB = 0f;
            targetA = 0f;
        }
        else
        {
            targetA = 1f;
            volA = 0f;
            targetB = 0f;
        }
        activeIsA = !activeIsA;
        next.Play();
    }

    // ------------------------------------------------------------------ update
    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float fade = Mathf.Max(0.05f, musicFadeTime);

        targetA = Mathf.Clamp01(targetA);
        targetB = Mathf.Clamp01(targetB);
        volA = Mathf.MoveTowards(volA, targetA, dt / fade);
        volB = Mathf.MoveTowards(volB, targetB, dt / fade);
        duck = Mathf.MoveTowards(duck, eventDuckTarget * pauseDuckTarget, dt * 3f);

        if (musicA != null)
        {
            musicA.volume = volA * duck * musicBaseGain * musicSetting;
            if (targetA <= 0f && volA <= 0.0005f && musicA.isPlaying) musicA.Stop();
        }
        if (musicB != null)
        {
            musicB.volume = volB * duck * musicBaseGain * musicSetting;
            if (targetB <= 0f && volB <= 0.0005f && musicB.isPlaying) musicB.Stop();
        }

        EnsureHooks(dt);
    }

    private void EnsureHooks(float dt)
    {
        if (hookedLevel == null)
        {
            LevelManager level = LevelManager.Instance;
            if (level != null)
            {
                hookedLevel = level;
                hookedLevel.OnLevelCompleted += HandleLevelCompleted;
            }
        }

        hookScanTimer -= dt;
        if (hookScanTimer > 0f || (hookedHealth != null && hookedMonkey != null)) return;
        hookScanTimer = 0.15f;

        if (hookedHealth == null)
        {
            HealthSystem health = FindObjectOfType<HealthSystem>();
            if (health != null)
            {
                hookedHealth = health;
                hookedHealth.OnDamaged += HandleDamaged;
                hookedHealth.OnDeath += HandleDeath;
                hookedHealth.OnRespawn += HandleRespawn;
                hookedHealth.OnGameOver += HandleGameOver;
            }
        }

        if (hookedMonkey == null)
        {
            MonkeyController monkey = FindObjectOfType<MonkeyController>();
            if (monkey != null)
            {
                hookedMonkey = monkey;
                hookedMonkey.OnJump += HandleJump;
                hookedMonkey.OnDoubleJump += HandleDoubleJump;
                hookedMonkey.OnLand += HandleLand;
            }
        }
    }

    private void ReleaseHooks()
    {
        if (hookedLevel != null) hookedLevel.OnLevelCompleted -= HandleLevelCompleted;
        if (hookedHealth != null)
        {
            hookedHealth.OnDamaged -= HandleDamaged;
            hookedHealth.OnDeath -= HandleDeath;
            hookedHealth.OnRespawn -= HandleRespawn;
            hookedHealth.OnGameOver -= HandleGameOver;
        }
        if (hookedMonkey != null)
        {
            hookedMonkey.OnJump -= HandleJump;
            hookedMonkey.OnDoubleJump -= HandleDoubleJump;
            hookedMonkey.OnLand -= HandleLand;
        }
        hookedLevel = null;
        hookedHealth = null;
        hookedMonkey = null;
    }

    // ------------------------------------------------------------------ event handlers
    private void HandleJump() { PlaySfx("sfx_jump", 0.8f, 1f, 0.03f); }
    private void HandleDoubleJump() { PlaySfx("sfx_double_jump", 0.8f, 1f, 0.03f); }
    private void HandleLand() { PlaySfx("sfx_land", 0.42f, 1f, 0.06f); }
    private void HandleDamaged() { PlaySfx("sfx_hurt", 0.9f, 1f, 0.03f); }
    private void HandleDeath() { PlaySfx("sfx_death", 0.9f); }
    private void HandleRespawn() { PlaySfx("sfx_respawn", 0.8f); }

    private void HandleGameOver()
    {
        eventDuckTarget = eventDuck;
        PlaySfx("sfx_game_over", 0.95f);
    }

    private void HandleLevelCompleted(int stars)
    {
        eventDuckTarget = eventDuck;
        bool lastLevel = hookedLevel == null || string.IsNullOrEmpty(hookedLevel.nextSceneName);
        if (lastLevel) PlaySfx("sfx_congratulations", 0.95f);
        else PlaySfx("sfx_level_complete", 0.9f);
    }

    // ------------------------------------------------------------------ sfx playback
    private void PlaySfx(string clipName, float volume = 1f, float pitch = 1f, float pitchJitter = 0f)
    {
        if (sfxSetting <= 0.0001f) return;
        AudioClip clip = LoadClip(clipName);
        if (clip == null || voices == null || voices.Length == 0) return;

        AudioSource voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        if (voice == null) return;

        float p = pitch;
        if (pitchJitter > 0f) p += Random.Range(-pitchJitter, pitchJitter);
        voice.Stop();
        voice.clip = clip;
        voice.pitch = Mathf.Clamp(p, 0.5f, 2.5f);
        voice.volume = Mathf.Clamp01(volume) * sfxBaseGain * sfxSetting;
        voice.Play();
    }
}
