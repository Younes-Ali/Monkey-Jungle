using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the stage 5 menu UI:
///   * Assets/Prefabs/UI/MenuCanvas.prefab - the reusable menu window
///   * Assets/Scenes/MainMenu.unity        - New Game / Resume / Instructions / Settings / Exit
///   * a hidden pause overlay (same window) inside every gameplay scene, opened with ESC
/// and puts MainMenu first in Build Settings. Re-running it is safe.
/// </summary>
public static class Stage5MenuBuilder
{
    private const string MenuPrefabPath = "Assets/Prefabs/UI/MenuCanvas.prefab";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";

    private static readonly string[] LevelScenes =
    {
        "Assets/Scenes/Level01.unity",
        "Assets/Scenes/Level02.unity",
        "Assets/Scenes/Level03.unity",
        "Assets/Scenes/Level04.unity",
        "Assets/Scenes/Level05.unity",
        "Assets/Scenes/PuzzleRoom.unity"
    };

    private const string InstructionsText =
        "MOVE       A / D   or   Left / Right arrows\n" +
        "JUMP       SPACE   (press again in the air = double jump)\n" +
        "PAUSE      ESC\n" +
        "\n" +
        "GOAL\n" +
        "Collect bananas and reach the jungle door at the end of the level.\n" +
        "Doors need a number of bananas, and sometimes a golden key.\n" +
        "\n" +
        "PUZZLES\n" +
        "Switch      step on it to extend a bridge over the water\n" +
        "Fruit order pick the glowing fruit, in the right order\n" +
        "Hidden key  a switch reveals a golden key high up\n" +
        "Buttons     press every button to open the stone gate\n" +
        "\n" +
        "Water and thorn bushes hurt. Checkpoints save your respawn spot.";

    private static Font font;
    private static Sprite whiteSprite;
    private static Sprite monkeySprite;
    private static Sprite haloSprite;
    private static readonly Dictionary<string, Sprite> envSprites = new Dictionary<string, Sprite>();

    [MenuItem("Tools/Monkey Jungle/Build Stage 5 Menus")]
    public static void BuildAll()
    {
        LoadAssets();
        if (font == null)
        {
            Debug.LogError("STAGE5: no font available, aborting");
            return;
        }

        BuildMainMenuScene();
        AddMenusToLevels();
        ConfigureBuildSettings();
        Verify();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("STAGE5: menus done (MainMenu + pause overlay in " + LevelScenes.Length + " scenes)");
    }

    // ------------------------------------------------------------------ assets
    private static void LoadAssets()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Platforms/WhiteSquare.png");
        monkeySprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Characters/Monkey/Idle/Idle_00.png");
        haloSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/UI/ui_halo.png");
        envSprites.Clear();
        foreach (string n in new[] { "bg_sky_jungle", "bg_jungle_mid", "ground_tile", "grass_fringe",
                                     "tree_broad_1", "tree_broad_2", "tree_broad_3", "tree_palm_1", "tree_palm_2",
                                     "bush_1", "bush_2", "fern_1" })
            envSprites[n] = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Environment/" + n + ".png");
        if (whiteSprite == null) Debug.LogError("STAGE5: WhiteSquare.png missing");
    }

    private static Sprite Env(string name)
    {
        Sprite s;
        return envSprites.TryGetValue(name, out s) ? s : null;
    }

    // ------------------------------------------------------------------ prefab + scene
    private static void BuildMainMenuScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- background camera (the canvas draws on top of it)
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 5.4f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.24f, 0.46f, 0.56f, 1f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        camGo.transform.position = new Vector3(0f, 2.6f, -10f);
        camGo.AddComponent<AudioListener>();

        // ---- the reusable window, saved as a prefab
        string uiDir = Path.GetDirectoryName(MenuPrefabPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(uiDir))
        {
            Directory.CreateDirectory(uiDir);
            AssetDatabase.Refresh();
        }
        GameObject canvasGo = BuildMenuCanvas();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(canvasGo, MenuPrefabPath);
        Object.DestroyImmediate(canvasGo);
        AssetDatabase.SaveAssets();

        if (prefab == null)
        {
            Debug.LogError("STAGE5: failed to save " + MenuPrefabPath);
            return;
        }

        // ---- instance it in the menu scene + jungle decoration behind it
        EnsureEventSystem();

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = "MenuCanvas";
        BuildMenuBackdrop(camGo.transform);
        DimImage(instance.transform, 0.42f);

        MenuController menu = instance.GetComponent<MenuController>();
        if (menu != null)
        {
            menu.pauseMode = false;
            Transform panel = instance.transform.Find("MenuPanel");
            if (panel != null) panel.gameObject.SetActive(true);
            ApplyMainMenuTexts(menu);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, MenuScenePath);
        Debug.Log("STAGE5: saved " + MenuScenePath);
    }

    private static void AddMenusToLevels()
    {
        foreach (string path in LevelScenes)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("STAGE5: missing scene " + path);
                continue;
            }

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (!AddMenuToOpenScene(true)) return;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("STAGE5: pause menu added to " + path);
        }
    }

    /// <summary>Adds (or replaces) the menu canvas in the currently open scene.</summary>
    public static bool AddMenuToOpenScene(bool pauseMode)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MenuPrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("STAGE5: " + MenuPrefabPath + " does not exist yet");
            return false;
        }

        Scene scene = EditorSceneManager.GetActiveScene();
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.GetComponentInChildren<MenuController>(true) != null)
                Object.DestroyImmediate(go);
        }

        EnsureEventSystem();

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = "MenuCanvas";

        MenuController menu = instance.GetComponent<MenuController>();
        if (menu != null)
        {
            menu.pauseMode = pauseMode;
            if (pauseMode) ApplyPauseTexts(menu);
            else ApplyMainMenuTexts(menu);
        }

        Transform panel = instance.transform.Find("MenuPanel");
        if (panel != null) panel.gameObject.SetActive(!pauseMode);

        return true;
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindObjectOfType<EventSystem>() != null) return;

        GameObject go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<StandaloneInputModule>();
    }

    // ------------------------------------------------------------------ window hierarchy
    private static GameObject BuildMenuCanvas()
    {
        GameObject root = new GameObject("MenuCanvas");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();
        MenuController menu = root.AddComponent<MenuController>();

        // ---------------- MenuPanel (the toggle target)
        RectTransform panel = MakeRect("MenuPanel", root.transform);
        Stretch(panel);

        Image dimmer = MakeImage("Dimmer", panel, new Color(0f, 0f, 0f, 0.62f));
        Stretch(dimmer.rectTransform);
        dimmer.raycastTarget = true;

        // frame behind the window
        Image frame = MakeImage("Frame", panel, new Color(0.84f, 0.66f, 0.22f, 0.95f));
        frame.rectTransform.sizeDelta = new Vector2(1108f, 788f);
        frame.rectTransform.anchoredPosition = Vector2.zero;

        Image window = MakeImage("Window", panel, new Color(0.055f, 0.11f, 0.085f, 0.985f));
        window.rectTransform.sizeDelta = new Vector2(1080f, 760f);
        window.rectTransform.anchoredPosition = Vector2.zero;
        window.raycastTarget = true;

        // gold strip at the top of the window
        RectTransform strip = MakeRect("TopStrip", window.transform);
        strip.anchorMin = new Vector2(0f, 1f);
        strip.anchorMax = new Vector2(1f, 1f);
        strip.pivot = new Vector2(0.5f, 1f);
        strip.sizeDelta = new Vector2(0f, 12f);
        strip.anchoredPosition = new Vector2(0f, -10f);
        Image stripImage = strip.gameObject.AddComponent<Image>();
        stripImage.sprite = whiteSprite;
        stripImage.color = new Color(0.84f, 0.66f, 0.22f, 1f);
        stripImage.raycastTarget = false;

        // ---------------- titles
        Text title = MakeText("Title", window.transform, "MONKEY JUNGLE", 78, FontStyle.Bold,
                              new Color(1f, 0.87f, 0.38f), TextAnchor.MiddleCenter,
                              new Vector2(960f, 100f), new Vector2(0f, 288f));
        AddShadow(title, 3f);

        Text subtitle = MakeText("Subtitle", window.transform, "Swing into a brand new adventure", 30,
                                 FontStyle.Normal, new Color(0.86f, 0.95f, 0.86f), TextAnchor.MiddleCenter,
                                 new Vector2(960f, 46f), new Vector2(0f, 208f));

        // ---------------- monkey portrait
        if (monkeySprite != null)
        {
            RectTransform portrait = MakeRect("Monkey", window.transform);
            portrait.sizeDelta = new Vector2(330f, 330f);
            portrait.anchoredPosition = new Vector2(-336f, -78f);
            Image image = portrait.gameObject.AddComponent<Image>();
            image.sprite = monkeySprite;
            image.preserveAspect = true;
            image.raycastTarget = false;

            // soft glowing disc behind the monkey
            Image halo = MakeImage("Halo", window.transform, Color.white);
            halo.sprite = haloSprite != null ? haloSprite : whiteSprite;
            halo.rectTransform.sizeDelta = new Vector2(430f, 430f);
            halo.rectTransform.anchoredPosition = new Vector2(-336f, -78f);
            halo.transform.SetSiblingIndex(portrait.GetSiblingIndex() - 1);
        }

        // ---------------- buttons
        Text newGameLabel, resumeLabel, instructionsLabel, settingsLabel, exitLabel;
        Button newGame = MakeButton("NewGameButton", window.transform, "NEW GAME", new Vector2(470f, 74f),
                                    new Vector2(190f, 130f), out newGameLabel);
        Button resume = MakeButton("ResumeButton", window.transform, "RESUME", new Vector2(470f, 74f),
                                   new Vector2(190f, 46f), out resumeLabel);
        Button instructions = MakeButton("InstructionsButton", window.transform, "INSTRUCTIONS", new Vector2(470f, 74f),
                                         new Vector2(190f, -38f), out instructionsLabel);
        Button settings = MakeButton("SettingsButton", window.transform, "SETTINGS", new Vector2(470f, 74f),
                                     new Vector2(190f, -122f), out settingsLabel);
        Button exit = MakeButton("ExitButton", window.transform, "EXIT", new Vector2(470f, 74f),
                                 new Vector2(190f, -206f), out exitLabel);

        Text footer = MakeText("Footer", window.transform, "ESC opens this menu during a level", 22,
                               FontStyle.Normal, new Color(0.62f, 0.76f, 0.66f), TextAnchor.MiddleCenter,
                               new Vector2(980f, 36f), new Vector2(0f, -330f));

        // ---------------- instructions page
        Image instructionsPanel = MakeImage("InstructionsPanel", window.transform, new Color(0.04f, 0.08f, 0.065f, 0.995f));
        Stretch(instructionsPanel.rectTransform, 14f, 14f, 14f, 14f);
        instructionsPanel.raycastTarget = true;
        instructionsPanel.gameObject.SetActive(false);

        Text instructionsTitle = MakeText("InstructionsTitle", instructionsPanel.transform, "HOW TO PLAY", 56,
                                          FontStyle.Bold, new Color(1f, 0.87f, 0.38f), TextAnchor.MiddleCenter,
                                          new Vector2(900f, 70f), new Vector2(0f, 296f));
        AddShadow(instructionsTitle, 2f);

        Text instructionsBody = MakeText("InstructionsBody", instructionsPanel.transform, InstructionsText, 23,
                                         FontStyle.Normal, new Color(0.92f, 0.96f, 0.92f), TextAnchor.UpperLeft,
                                         new Vector2(940f, 512f), new Vector2(0f, 4f));
        instructionsBody.lineSpacing = 1.22f;

        Text backLabel;
        Button back = MakeButton("BackButton", instructionsPanel.transform, "BACK", new Vector2(300f, 66f),
                                 new Vector2(0f, -318f), out backLabel);

        // ---------------- settings page (sound effects + music volume)
        Image settingsPanel = MakeImage("SettingsPanel", window.transform, new Color(0.04f, 0.08f, 0.065f, 0.995f));
        Stretch(settingsPanel.rectTransform, 14f, 14f, 14f, 14f);
        settingsPanel.raycastTarget = true;
        settingsPanel.gameObject.SetActive(false);

        Text settingsTitle = MakeText("SettingsTitle", settingsPanel.transform, "SETTINGS", 56,
                                      FontStyle.Bold, new Color(1f, 0.87f, 0.38f), TextAnchor.MiddleCenter,
                                      new Vector2(900f, 70f), new Vector2(0f, 296f));
        AddShadow(settingsTitle, 2f);

        Text sfxLabel = MakeText("SfxLabel", settingsPanel.transform, "SOUND EFFECTS", 32, FontStyle.Bold,
                                 new Color(0.86f, 0.95f, 0.86f), TextAnchor.MiddleLeft,
                                 new Vector2(330f, 56f), new Vector2(-325f, 156f));
        Slider sfxSlider = MakeSlider("SfxSlider", settingsPanel.transform, new Vector2(400f, 48f), new Vector2(60f, 156f));
        Text sfxValue = MakeText("SfxValue", settingsPanel.transform, "100%", 34, FontStyle.Bold,
                                 new Color(1f, 0.87f, 0.38f), TextAnchor.MiddleRight,
                                 new Vector2(130f, 56f), new Vector2(365f, 156f));

        Text musicLabel = MakeText("MusicLabel", settingsPanel.transform, "MUSIC", 32, FontStyle.Bold,
                                   new Color(0.86f, 0.95f, 0.86f), TextAnchor.MiddleLeft,
                                   new Vector2(330f, 56f), new Vector2(-325f, 26f));
        Slider musicSlider = MakeSlider("MusicSlider", settingsPanel.transform, new Vector2(400f, 48f), new Vector2(60f, 26f));
        Text musicValue = MakeText("MusicValue", settingsPanel.transform, "100%", 34, FontStyle.Bold,
                                   new Color(1f, 0.87f, 0.38f), TextAnchor.MiddleRight,
                                   new Vector2(130f, 56f), new Vector2(365f, 26f));

        Image rowSeparator = MakeImage("RowSeparator", settingsPanel.transform, new Color(0.84f, 0.66f, 0.22f, 0.22f));
        rowSeparator.rectTransform.sizeDelta = new Vector2(900f, 2f);
        rowSeparator.rectTransform.anchoredPosition = new Vector2(0f, -55f);

        Text settingsHint = MakeText("SettingsHint", settingsPanel.transform,
                                     "Drag the bars to balance the sound effects and the music.\nYour settings are saved automatically.",
                                     22, FontStyle.Normal, new Color(0.62f, 0.76f, 0.66f), TextAnchor.MiddleCenter,
                                     new Vector2(900f, 96f), new Vector2(0f, -146f));
        settingsHint.lineSpacing = 1.25f;

        Text settingsBackLabel;
        Button settingsBack = MakeButton("SettingsBackButton", settingsPanel.transform, "BACK", new Vector2(300f, 66f),
                                         new Vector2(0f, -318f), out settingsBackLabel);

        // ---------------- wire the controller
        menu.menuPanel = panel.gameObject;
        menu.titleText = title;
        menu.subtitleText = subtitle;
        menu.footerText = footer;
        menu.newGameButton = newGame;
        menu.resumeButton = resume;
        menu.instructionsButton = instructions;
        menu.exitButton = exit;
        menu.resumeButtonLabel = resumeLabel;
        menu.instructionsPanel = instructionsPanel.gameObject;
        menu.instructionsBackButton = back;
        menu.settingsButton = settings;
        menu.settingsPanel = settingsPanel.gameObject;
        menu.settingsBackButton = settingsBack;
        menu.sfxSlider = sfxSlider;
        menu.musicSlider = musicSlider;
        menu.sfxValueText = sfxValue;
        menu.musicValueText = musicValue;

        return root;
    }

    private static void ApplyMainMenuTexts(MenuController menu)
    {
        if (menu.titleText != null) menu.titleText.text = "MONKEY JUNGLE";
        if (menu.footerText != null) menu.footerText.text = "ESC opens this menu during a level";
        if (menu.resumeButtonLabel != null) menu.resumeButtonLabel.text = "RESUME";
        if (menu.subtitleText != null && !SaveSystem.HasProgress)
            menu.subtitleText.text = "Swing into a brand new adventure";
    }

    private static void ApplyPauseTexts(MenuController menu)
    {
        if (menu.titleText != null) menu.titleText.text = "PAUSED";
        if (menu.subtitleText != null) menu.subtitleText.text = "The jungle waits for you";
        if (menu.footerText != null) menu.footerText.text = "ESC resumes the level";
        if (menu.resumeButtonLabel != null) menu.resumeButtonLabel.text = "RESUME";
    }

    // ------------------------------------------------------------------ menu scene decoration
    private static void DimImage(Transform canvasRoot, float alpha)
    {
        Transform dimmer = canvasRoot.Find("MenuPanel/Dimmer");
        if (dimmer == null) return;
        Image img = dimmer.GetComponent<Image>();
        if (img != null) img.color = new Color(0f, 0f, 0f, alpha);
    }

    /// <summary>World-space jungle behind the main menu (same art as the levels, rendered by the camera).</summary>
    private static void BuildMenuBackdrop(Transform cam)
    {
        Sprite sky = Env("bg_sky_jungle");
        Sprite mid = Env("bg_jungle_mid");
        Sprite ground = Env("ground_tile");
        Sprite grass = Env("grass_fringe");
        if (sky == null || mid == null || ground == null || grass == null)
        {
            Debug.LogWarning("STAGE5: environment art not found, keeping flat menu background");
            return;
        }

        // sky fixed to the camera, exactly like in the gameplay scenes
        GameObject skyGo = new GameObject("ArtSky");
        skyGo.transform.SetParent(cam, false);
        skyGo.transform.localPosition = new Vector3(0f, 7.15f, 10f);
        skyGo.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
        SpriteRenderer skySr = skyGo.AddComponent<SpriteRenderer>();
        skySr.sprite = sky;
        skySr.sortingOrder = -100;

        // misty treeline
        GameObject midGo = new GameObject("ArtParallaxMid");
        midGo.transform.position = new Vector3(0f, -0.8f, 0f);
        SpriteRenderer midSr = midGo.AddComponent<SpriteRenderer>();
        midSr.sprite = mid;
        midSr.drawMode = SpriteDrawMode.Tiled;
        midSr.tileMode = SpriteTileMode.Continuous;
        midSr.size = new Vector2(140f, mid.bounds.size.y);
        midSr.sortingOrder = -60;

        // ground + grass
        GameObject groundGo = new GameObject("ArtGround");
        SpriteRenderer groundSr = groundGo.AddComponent<SpriteRenderer>();
        groundSr.sprite = ground;
        groundSr.drawMode = SpriteDrawMode.Tiled;
        groundSr.tileMode = SpriteTileMode.Continuous;
        groundSr.size = new Vector2(48f, 4f);
        groundSr.sortingOrder = 0;
        groundGo.transform.position = new Vector3(0f, -2f, 0f);

        GameObject grassGo = new GameObject("ArtGrass");
        SpriteRenderer grassSr = grassGo.AddComponent<SpriteRenderer>();
        grassSr.sprite = grass;
        grassSr.drawMode = SpriteDrawMode.Tiled;
        grassSr.tileMode = SpriteTileMode.Continuous;
        grassSr.size = new Vector2(48f, grass.bounds.size.y);
        grassSr.sortingOrder = 1;
        grassGo.transform.position = new Vector3(0f, -0.05f, 0f);

        // trees: keep the middle open for the menu window, frame the sides
        var treePlan = new (float x, string sprite, float height, bool flip)[]
        {
            (-15.2f, "tree_broad_2", 15.5f, false),
            (-10.6f, "tree_palm_1", 16.5f, false),
            (-7.2f, "tree_broad_1", 12.0f, true),
            (7.4f, "tree_broad_3", 13.0f, false),
            (11.0f, "tree_palm_2", 16.0f, true),
            (15.4f, "tree_broad_1", 15.0f, true),
        };
        int ti = 0;
        foreach (var tp in treePlan)
        {
            Sprite spr = Env(tp.sprite);
            if (spr == null) continue;
            GameObject t = new GameObject("ArtTree_" + (ti++).ToString("00"));
            t.transform.position = new Vector3(tp.x, 0f, 0f);
            float s = tp.height / spr.bounds.size.y;
            t.transform.localScale = new Vector3(s, s, 1f);
            SpriteRenderer sr = t.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingOrder = -6;
            sr.flipX = tp.flip;
        }

        // bushes and ferns along the edges
        var bushPlan = new (float x, string sprite, float scale, bool flip)[]
        {
            (-13.4f, "bush_1", 1.05f, false), (-11.8f, "fern_1", 0.95f, true),
            (-8.9f, "bush_2", 0.9f, true), (-6.3f, "bush_1", 0.8f, false),
            (-4.6f, "fern_1", 0.85f, false), (4.9f, "bush_2", 0.85f, true),
            (6.6f, "bush_1", 0.95f, false), (8.8f, "fern_1", 0.9f, true),
            (11.9f, "bush_2", 1.0f, false), (13.6f, "fern_1", 0.95f, false),
            (15.0f, "bush_1", 0.85f, true),
        };
        int bi = 0;
        foreach (var bp in bushPlan)
        {
            Sprite spr = Env(bp.sprite);
            if (spr == null) continue;
            GameObject b = new GameObject("ArtFoliage_" + (bi++).ToString("00"));
            b.transform.position = new Vector3(bp.x, 0.02f, 0f);
            b.transform.localScale = new Vector3(bp.scale, bp.scale, 1f);
            SpriteRenderer sr = b.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingOrder = 2;
            sr.flipX = bp.flip;
            float shade = 0.82f + 0.08f * (bi % 3);
            sr.color = new Color(shade * 0.94f, shade, shade * 0.92f, 1f);
        }
    }

    // ------------------------------------------------------------------ build settings
    private static void ConfigureBuildSettings()
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        if (File.Exists(MenuScenePath)) list.Add(new EditorBuildSettingsScene(MenuScenePath, true));
        foreach (string path in LevelScenes)
            if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));

        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("STAGE5: Build Settings now has " + list.Count + " scenes, first = " +
                  (list.Count > 0 ? list[0].path : "none"));
    }

    // ------------------------------------------------------------------ verification
    private static void Verify()
    {
        string[] scenes = new string[LevelScenes.Length + 1];
        scenes[0] = MenuScenePath;
        for (int i = 0; i < LevelScenes.Length; i++) scenes[i + 1] = LevelScenes[i];

        foreach (string path in scenes)
        {
            if (!File.Exists(path)) continue;
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            MenuController menu = Object.FindObjectOfType<MenuController>();
            Canvas canvas = Object.FindObjectOfType<Canvas>();
            EventSystem events = Object.FindObjectOfType<EventSystem>();

            if (menu == null || canvas == null)
            {
                Debug.LogError("STAGE5 VERIFY " + path + " FAILED: menu=" + (menu != null) + " canvas=" + (canvas != null));
                continue;
            }

            int buttons = menu.GetComponentsInChildren<Button>(true).Length;
            bool panelActive = menu.menuPanel != null && menu.menuPanel.activeSelf;
            string expected = path == MenuScenePath ? "open" : "closed";
            string actual = panelActive ? "open" : "closed";

            string report = "STAGE5 VERIFY " + path +
                            " pauseMode=" + menu.pauseMode +
                            " panel=" + actual +
                            " buttons=" + buttons +
                            " instructions=" + (menu.instructionsPanel != null) +
                            " settings=" + (menu.settingsPanel != null) +
                            " sliders=" + ((menu.sfxSlider != null ? 1 : 0) + (menu.musicSlider != null ? 1 : 0)) +
                            " eventSystem=" + (events != null) +
                            " canvas=" + (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay);

            if (actual != expected) Debug.LogError(report + " FAILED (expected panel " + expected + ")");
            else if (menu.settingsPanel == null || menu.sfxSlider == null || menu.musicSlider == null || menu.settingsButton == null)
                Debug.LogError(report + " FAILED (settings not wired)");
            else Debug.Log(report);
        }

        // build settings order
        string order = "";
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) order += s.path + " | ";
        Debug.Log("STAGE5 VERIFY BuildSettings: " + order);
    }

    // ------------------------------------------------------------------ tiny UI helpers
    private static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        return rt;
    }

    private static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        RectTransform rt = MakeRect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = whiteSprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text MakeText(string name, Transform parent, string content, int fontSize, FontStyle style,
                                 Color color, TextAnchor alignment, Vector2 size, Vector2 position)
    {
        RectTransform rt = MakeRect(name, parent);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;

        Text text = rt.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, string label, Vector2 size, Vector2 position,
                                     out Text labelText)
    {
        RectTransform rt = MakeRect(name, parent);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;

        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = whiteSprite;
        image.color = Color.white;

        Button button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.20f, 0.50f, 0.27f, 1f);
        colors.highlightedColor = new Color(0.31f, 0.68f, 0.35f, 1f);
        colors.pressedColor = new Color(0.14f, 0.36f, 0.20f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.28f, 0.32f, 0.30f, 0.95f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        labelText = MakeText(name + "Label", rt, label, 38, FontStyle.Bold, Color.white,
                             TextAnchor.MiddleCenter, size, Vector2.zero);
        AddShadow(labelText, 2f);

        return button;
    }

    private static Slider MakeSlider(string name, Transform parent, Vector2 size, Vector2 position)
    {
        RectTransform root = MakeRect(name, parent);
        root.sizeDelta = size;
        root.anchoredPosition = position;

        Image background = MakeImage("Background", root, new Color(0.02f, 0.04f, 0.035f, 1f));
        RectTransform bg = background.rectTransform;
        bg.anchorMin = new Vector2(0f, 0.5f);
        bg.anchorMax = new Vector2(1f, 0.5f);
        bg.pivot = new Vector2(0.5f, 0.5f);
        bg.sizeDelta = new Vector2(0f, 20f);
        bg.anchoredPosition = Vector2.zero;
        background.raycastTarget = true;

        RectTransform fillArea = MakeRect("FillArea", root);
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.pivot = new Vector2(0.5f, 0.5f);
        fillArea.sizeDelta = new Vector2(-28f, 20f);
        fillArea.anchoredPosition = Vector2.zero;

        Image fill = MakeImage("Fill", fillArea, new Color(0.84f, 0.66f, 0.22f, 1f));
        RectTransform fillRt = fill.rectTransform;
        fillRt.anchorMin = Vector2.zero;
        fillRt.anchorMax = Vector2.one;
        fillRt.pivot = new Vector2(0.5f, 0.5f);
        fillRt.offsetMin = Vector2.zero;
        fillRt.offsetMax = Vector2.zero;
        fill.raycastTarget = false;

        RectTransform handleArea = MakeRect("HandleSlideArea", root);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.pivot = new Vector2(0.5f, 0.5f);
        handleArea.offsetMin = new Vector2(14f, 7f);
        handleArea.offsetMax = new Vector2(-14f, -7f);

        Image handle = MakeImage("Handle", handleArea, new Color(1f, 0.93f, 0.72f, 1f));
        RectTransform handleRt = handle.rectTransform;
        handleRt.anchorMin = new Vector2(0f, 0f);
        handleRt.anchorMax = new Vector2(0f, 1f);
        handleRt.pivot = new Vector2(0.5f, 0.5f);
        handleRt.sizeDelta = new Vector2(28f, 0f);
        handleRt.anchoredPosition = Vector2.zero;
        handle.raycastTarget = true;

        Slider slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = 1f;

        ColorBlock colors = slider.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.96f, 0.82f, 1f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.72f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        slider.colors = colors;

        return slider;
    }

    private static void AddShadow(Text text, float distance)
    {
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.5f);
        shadow.effectDistance = new Vector2(distance, -distance);
        shadow.useGraphicAlpha = true;
    }
}
