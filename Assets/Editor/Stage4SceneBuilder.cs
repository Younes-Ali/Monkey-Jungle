using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the stage 4 scenes (Level01..Level05 + PuzzleRoom) from the prefabs and sprites.
/// Run it from the menu "Tools / Monkey Jungle / Build Stage 4 Scenes" or from the command line:
///   Unity.exe -batchmode -projectPath "..." -executeMethod Stage4SceneBuilder.BuildAll -quit
/// It writes the scene list into Build Settings.
/// </summary>
public static class Stage4SceneBuilder
{
    private const string SceneFolder = "Assets/Scenes";

    private static readonly List<string> builtScenes = new List<string>();

    private static Sprite whiteSprite;
    private static Sprite doorSprite;
    private static Sprite bananaSprite;
    private static Sprite goldenSprite;
    private static Sprite keySprite;
    private static Sprite treasureSprite;

    private static GameObject monkeyPrefab;
    private static GameObject systemsPrefab;
    private static GameObject bananaPrefab;
    private static GameObject goldenPrefab;
    private static GameObject keyPrefab;
    private static GameObject treasurePrefab;
    private static GameObject doorPrefab;
    private static GameObject branchPrefab;
    private static GameObject woodenPrefab;
    private static GameObject movingPrefab;
    private static GameObject bouncePrefab;
    private static GameObject waterPrefab;
    private static GameObject thornPrefab;
    private static GameObject enemyPrefab;
    private static GameObject checkpointPrefab;

    private static Transform levelRoot;

    // ------------------------------------------------------------------ entry points
    [MenuItem("Tools/Monkey Jungle/Build Stage 4 Scenes")]
    public static void BuildAll()
    {
        LoadAssets();

        BuildLevel01();
        BuildLevel02();
        BuildLevel03();
        BuildLevel04();
        BuildLevel05();
        BuildPuzzleRoom();

        SetBuildSettings();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("STAGE4: built " + builtScenes.Count + " scenes: " + string.Join(", ", builtScenes.ToArray()));
        VerifyAll();
    }

    // ------------------------------------------------------------------ assets
    private static void LoadAssets()
    {
        whiteSprite = LoadSprite("Assets/Art/Platforms/WhiteSquare.png");
        doorSprite = LoadSprite("Assets/Art/Environments/DoorLocked.png");
        bananaSprite = LoadSprite("Assets/Art/Collectibles/Banana.png");
        goldenSprite = LoadSprite("Assets/Art/Collectibles/GoldenBanana.png");
        keySprite = LoadSprite("Assets/Art/Collectibles/Key.png");
        treasureSprite = LoadSprite("Assets/Art/Collectibles/Treasure.png");

        monkeyPrefab = LoadPrefab("Assets/Prefabs/Player/Monkey.prefab");
        systemsPrefab = LoadPrefab("Assets/Prefabs/Managers/LevelSystems.prefab");
        bananaPrefab = LoadPrefab("Assets/Prefabs/Collectibles/Banana.prefab");
        goldenPrefab = LoadPrefab("Assets/Prefabs/Collectibles/GoldenBanana.prefab");
        keyPrefab = LoadPrefab("Assets/Prefabs/Collectibles/Key.prefab");
        treasurePrefab = LoadPrefab("Assets/Prefabs/Collectibles/HiddenTreasure.prefab");
        doorPrefab = LoadPrefab("Assets/Prefabs/Gameplay/JungleDoor.prefab");
        branchPrefab = LoadPrefab("Assets/Prefabs/Platforms/BranchPlatform.prefab");
        woodenPrefab = LoadPrefab("Assets/Prefabs/Platforms/WoodenPlatform.prefab");
        movingPrefab = LoadPrefab("Assets/Prefabs/Platforms/MovingPlatform.prefab");
        bouncePrefab = LoadPrefab("Assets/Prefabs/Platforms/BounceMushroom.prefab");
        waterPrefab = LoadPrefab("Assets/Prefabs/Obstacles/WaterHazard.prefab");
        thornPrefab = LoadPrefab("Assets/Prefabs/Obstacles/ThornBush.prefab");
        enemyPrefab = LoadPrefab("Assets/Prefabs/Obstacles/PatrolEnemy.prefab");
        checkpointPrefab = LoadPrefab("Assets/Prefabs/Gameplay/Checkpoint.prefab");
    }

    private static Sprite LoadSprite(string path)
    {
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null) Debug.LogError("STAGE4: missing sprite " + path);
        return s;
    }

    private static GameObject LoadPrefab(string path)
    {
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null) Debug.LogError("STAGE4: missing prefab " + path);
        return go;
    }

    // ------------------------------------------------------------------ scene skeleton
    private static Scene Begin(string sceneName, string levelName, string nextScene,
                               float leftEdge, float rightEdge, float spawnX)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        levelRoot = new GameObject("Level").transform;

        // camera
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.53f, 0.81f, 0.92f, 1f);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 100f;
        camGo.transform.position = new Vector3(spawnX, 1.8f, -10f);
        camGo.AddComponent<AudioListener>();

        CameraFollow2D follow = camGo.AddComponent<CameraFollow2D>();
        follow.offset = new Vector2(0f, 1.8f);
        follow.useBounds = true;
        follow.minBounds = new Vector2(leftEdge + 1f, -5f);
        follow.maxBounds = new Vector2(rightEdge - 1f, 13f);

        // level systems
        GameObject systems = Spawn(systemsPrefab, Vector3.zero, "LevelSystems");
        LevelManager lm = systems.GetComponent<LevelManager>();
        if (lm != null)
        {
            lm.levelName = levelName;
            lm.nextSceneName = nextScene;
            lm.autoLoadNext = false;
            lm.mainMenuSceneName = "MainMenu";
        }

        // monkey
        GameObject monkey = Spawn(monkeyPrefab, new Vector3(spawnX, 0.15f, 0f), "Monkey");
        Transform visual = monkey.transform.Find("Visual");
        if (visual != null) visual.localPosition = Vector3.zero;

        // temporary stage 3 HUD so counters are visible
        GameObject hud = new GameObject("DebugHUD");
        hud.transform.SetParent(levelRoot, false);
        hud.AddComponent<DebugHUD>();

        // stage 5: hidden pause menu, opened with ESC
        Stage5MenuBuilder.AddMenuToOpenScene(true);

        return scene;
    }

    private static void Finish(Scene scene, string sceneName)
    {
        string path = SceneFolder + "/" + sceneName + ".unity";
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, path);
        builtScenes.Add(path);
        Debug.Log("STAGE4: saved " + path);
    }

    // ------------------------------------------------------------------ small builders
    private static GameObject Spawn(GameObject prefab, Vector3 position, string name)
    {
        GameObject go = PrefabUtility.InstantiatePrefab(prefab, levelRoot) as GameObject;
        if (go == null) return null;
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.identity;
        if (!string.IsNullOrEmpty(name)) go.name = name;
        return go;
    }

    private static GameObject SpriteObject(string name, Sprite sprite, Color color, int order,
                                           Vector3 position, Vector3 scale, Transform parent = null)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : levelRoot, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        return go;
    }

    private static void Ground(float centerX, float width, float topY = 0f)
    {
        GameObject ground = SpriteObject("Ground", whiteSprite, new Color(0.45f, 0.30f, 0.17f), 0,
                                         new Vector3(centerX, topY - 2f, 0f), new Vector3(width, 4f, 1f));
        BoxCollider2D box = ground.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;

        SpriteObject("Grass", whiteSprite, new Color(0.36f, 0.67f, 0.25f), 1,
                     new Vector3(centerX, topY - 0.11f, 0f), new Vector3(width, 0.22f, 1f));
    }

    private static void Wall(float x, float height, float bottomY)
    {
        GameObject wall = SpriteObject("Wall", whiteSprite, new Color(0.50f, 0.50f, 0.55f), 0,
                                       new Vector3(x, bottomY + height * 0.5f, 0f), new Vector3(1f, height, 1f));
        BoxCollider2D box = wall.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;
    }

    private static void Water(float centerX, float width, float topY = 0f)
    {
        GameObject water = Spawn(waterPrefab, new Vector3(centerX, topY - 0.85f, 0f), "Water");
        if (water == null) return;
        water.transform.localScale = new Vector3(width, 1.7f, 1f);
        // water is decorative; keep it below the monkey and below bridges
        SpriteRenderer waterRenderer = water.GetComponentInChildren<SpriteRenderer>();
        if (waterRenderer != null) waterRenderer.sortingOrder = 5;
    }

    private static void Banana(float x, float y)
    {
        Spawn(bananaPrefab, new Vector3(x, y, 0f), "Banana");
    }

    private static void GoldenBanana(float x, float y)
    {
        Spawn(goldenPrefab, new Vector3(x, y, 0f), "GoldenBanana");
    }

    private static void Platform(GameObject prefab, float x, float surfaceY)
    {
        Spawn(prefab, new Vector3(x, surfaceY - 0.11f, 0f), "Platform");
    }

    private static void Checkpoint(float x)
    {
        Spawn(checkpointPrefab, new Vector3(x, 0f, 0f), "Checkpoint");
    }

    private static void Thorn(float x)
    {
        Spawn(thornPrefab, new Vector3(x, 0.25f, 0f), "ThornBush");
    }

    private static void Enemy(float x)
    {
        Spawn(enemyPrefab, new Vector3(x, 0.4f, 0f), "PatrolEnemy");
    }

    private static DoorUnlock Door(float x, int requiredBananas, string keyId, string nextScene)
    {
        GameObject door = Spawn(doorPrefab, new Vector3(x, 0f, 0f), "JungleDoor");
        DoorUnlock du = door.GetComponent<DoorUnlock>();
        if (du != null)
        {
            du.requiredBananas = requiredBananas;
            du.requiredKeyId = keyId;
            du.consumeKey = true;
            du.isLevelExit = true;
            du.loadSceneName = nextScene;
            du.enterDelay = 0.7f;
        }
        return du;
    }

    // ------------------------------------------------------------------ puzzles
    private static PuzzleSwitch Switch(float x, float groundY)
    {
        GameObject root = new GameObject("PuzzleSwitch");
        root.transform.SetParent(levelRoot, false);
        root.transform.localPosition = new Vector3(x, groundY, 0f);

        GameObject basePlate = SpriteObject("Base", whiteSprite, new Color(0.32f, 0.32f, 0.35f), 2,
                                            new Vector3(0f, 0.09f, 0f), new Vector3(0.95f, 0.18f, 1f), root.transform);

        GameObject pivot = new GameObject("LeverPivot");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(0f, 0.16f, 0f);

        SpriteObject("Lever", whiteSprite, new Color(0.78f, 0.34f, 0.20f), 3,
                     new Vector3(0f, 0.42f, 0f), new Vector3(0.14f, 0.84f, 1f), pivot.transform);
        SpriteObject("Knob", whiteSprite, new Color(1f, 0.85f, 0.35f), 3,
                     new Vector3(0f, 0.84f, 0f), new Vector3(0.3f, 0.3f, 1f), pivot.transform);

        BoxCollider2D trigger = root.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(1.4f, 1.7f);
        trigger.offset = new Vector2(0f, 0.85f);

        PuzzleSwitch sw = root.AddComponent<PuzzleSwitch>();
        sw.lever = pivot.transform;
        sw.baseRenderer = basePlate.GetComponent<SpriteRenderer>();
        return sw;
    }

    private static BridgeController Bridge(float fromX, float toX, float surfaceY)
    {
        GameObject root = new GameObject("Bridge");
        root.transform.SetParent(levelRoot, false);
        root.transform.localPosition = Vector3.zero;

        int planks = Mathf.Max(1, Mathf.CeilToInt((toX - fromX) / 2.5f));
        float spacing = (toX - fromX) / planks;
        for (int i = 0; i < planks; i++)
        {
            float x = fromX + spacing * (i + 0.5f);
            GameObject plank = Spawn(branchPrefab, new Vector3(x, surfaceY - 0.11f, 0f), "Plank");
            if (plank != null)
            {
                plank.transform.SetParent(root.transform, true);
                SpriteRenderer plankRenderer = plank.GetComponentInChildren<SpriteRenderer>();
                if (plankRenderer != null) plankRenderer.sortingOrder = 6; // above the water sprite
            }
        }

        BridgeController bridge = root.AddComponent<BridgeController>();
        bridge.bridgeRoot = root.transform;
        bridge.retractedOffset = new Vector2(0f, -4.6f);
        bridge.speed = 3f;
        return bridge;
    }

    private static PressureButton Button(float x, float surfaceY)
    {
        GameObject root = new GameObject("PressureButton");
        root.transform.SetParent(levelRoot, false);
        root.transform.localPosition = new Vector3(x, surfaceY, 0f);

        SpriteObject("Base", whiteSprite, new Color(0.30f, 0.30f, 0.33f), 2,
                     new Vector3(0f, 0.06f, 0f), new Vector3(1.3f, 0.12f, 1f), root.transform);

        GameObject top = new GameObject("Top");
        top.transform.SetParent(root.transform, false);
        top.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        top.transform.localScale = new Vector3(1.05f, 0.62f, 1f);
        SpriteRenderer topSr = top.AddComponent<SpriteRenderer>();
        topSr.sprite = whiteSprite;
        topSr.color = new Color(0.92f, 0.38f, 0.28f, 1f);
        topSr.sortingOrder = 3;

        BoxCollider2D trigger = root.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(1.3f, 0.6f);
        trigger.offset = new Vector2(0f, 0.3f);

        PressureButton button = root.AddComponent<PressureButton>();
        button.buttonTop = top.transform;
        button.buttonRenderer = topSr;
        button.pressDepth = 0.1f;
        return button;
    }

    private static ButtonGate Gate(float x, float groundY, PressureButton[] buttons)
    {
        GameObject root = new GameObject("ButtonGate");
        root.transform.SetParent(levelRoot, false);
        root.transform.localPosition = new Vector3(x, groundY, 0f);
        root.transform.localScale = new Vector3(1.3f, 1.7f, 1f);

        SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
        sr.sprite = doorSprite;
        sr.color = new Color(0.72f, 0.72f, 0.80f, 1f);
        sr.sortingOrder = 2;

        BoxCollider2D box = root.AddComponent<BoxCollider2D>();
        box.size = new Vector2(1.15f, 1.9f);
        box.offset = new Vector2(0f, 0.95f);

        // invisible tall blocker so the monkey cannot double jump over the puzzle gate
        GameObject blocker = new GameObject("Blocker");
        blocker.transform.SetParent(root.transform, false);
        BoxCollider2D blockerBox = blocker.AddComponent<BoxCollider2D>();
        blockerBox.size = new Vector2(1.15f, 8f);
        blockerBox.offset = new Vector2(0f, 4f);

        ButtonGate gate = root.AddComponent<ButtonGate>();
        gate.buttons = buttons;
        gate.requiredCount = 0;
        gate.gateVisual = root.transform;
        gate.gateCollider = box;
        gate.openOffset = new Vector2(0f, 4.6f);
        gate.speed = 2.4f;
        return gate;
    }

    private static OrderedSequence OrderedPuzzle(int count)
    {
        GameObject root = new GameObject("OrderedPuzzle");
        root.transform.SetParent(levelRoot, false);
        OrderedSequence seq = root.AddComponent<OrderedSequence>();
        seq.items = new OrderedCollectible[count];
        return seq;
    }

    private static OrderedCollectible OrderedItem(OrderedSequence seq, int order, float x, float y, Sprite sprite)
    {
        GameObject go = new GameObject("OrderedFruit_" + order);
        go.transform.SetParent(levelRoot, false);
        go.transform.localPosition = new Vector3(x, y, 0f);

        GameObject glow = new GameObject("Glow");
        glow.transform.SetParent(go.transform, false);
        glow.transform.localScale = new Vector3(1.15f, 1.15f, 1f);
        SpriteRenderer glowSr = glow.AddComponent<SpriteRenderer>();
        glowSr.sprite = whiteSprite;
        glowSr.color = new Color(1f, 0.92f, 0.35f, 0.55f);
        glowSr.sortingOrder = 4;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = Color.white;
        sr.sortingOrder = 5;

        CircleCollider2D collider = go.AddComponent<CircleCollider2D>();
        collider.isTrigger = true;
        collider.radius = 0.45f;

        OrderedCollectible item = go.AddComponent<OrderedCollectible>();
        item.orderIndex = order;
        item.sequence = seq;
        item.itemRenderer = sr;
        item.glowRenderer = glowSr;
        return item;
    }

    private static KeyCollectible HiddenKey(float x, float y, string keyId)
    {
        GameObject go = Spawn(keyPrefab, new Vector3(x, y, 0f), "HiddenKey");
        KeyCollectible key = go.GetComponent<KeyCollectible>();
        if (key != null)
        {
            key.keyId = keyId;
            key.startHidden = true;
            key.revealDistance = 0f;
        }
        return key;
    }

    // ------------------------------------------------------------------ levels
    private static void BuildLevel01()
    {
        Scene scene = Begin("Level01", "Level 1", "Level02", -18f, 46f, -14f);

        Ground(-5f, 26f);   // -18 .. 8
        Ground(34f, 24f);   //  22 .. 46
        Wall(-18.5f, 18f, -4f);
        Wall(46.5f, 18f, -4f);
        Water(15f, 14f);

        BridgeController bridge = Bridge(8.4f, 21.6f, 0f);
        PuzzleSwitch sw = Switch(4f, 0f);
        UnityEventTools.AddVoidPersistentListener(sw.onActivated, bridge.Extend);

        Banana(1f, 1.1f);
        Banana(6.5f, 1.1f);
        Banana(24.5f, 1.1f);
        Banana(31f, 1.1f);
        Banana(38f, 1.1f);
        GoldenBanana(30f, 4.6f);

        Platform(branchPrefab, 30f, 3.6f);
        Checkpoint(24.5f);
        Door(43.5f, 3, "", "Level02");

        Finish(scene, "Level01");
    }

    private static void BuildLevel02()
    {
        Scene scene = Begin("Level02", "Level 2", "Level03", -18f, 46f, -14f);

        Ground(-4f, 28f);   // -18 .. 10
        Ground(31f, 30f);   //  16 .. 46
        Wall(-18.5f, 18f, -4f);
        Wall(46.5f, 18f, -4f);
        Water(13f, 6f);

        // simple planks over the small water pit
        Platform(branchPrefab, 11.5f, 0f);
        Platform(branchPrefab, 14.5f, 0f);

        OrderedSequence seq = OrderedPuzzle(3);
        seq.items[0] = OrderedItem(seq, 1, 2f, 1.2f, bananaSprite);
        seq.items[1] = OrderedItem(seq, 2, 24f, 1.2f, goldenSprite);
        seq.items[2] = OrderedItem(seq, 3, 32f, 4.5f, treasureSprite);

        Platform(branchPrefab, 32f, 3.6f);
        Platform(woodenPrefab, 28f, 2.0f);

        ButtonGate gate = Gate(38f, 0f, new PressureButton[0]);
        TutorialGate(gate, 1);                        // opened by the sequence
        UnityEventTools.AddVoidPersistentListener(seq.onCompleted, gate.Open);

        Banana(6f, 1.1f);
        Banana(18f, 1.1f);
        Banana(26f, 1.1f);
        Banana(41.5f, 1.1f);
        GoldenBanana(32f, 6.2f);

        Checkpoint(18f);
        Door(43.5f, 3, "", "Level03");

        Finish(scene, "Level02");
    }

    /// <summary>Gate that is not connected to buttons (used as "puzzle solved" barrier).</summary>
    private static void TutorialGate(ButtonGate gate, int ignored)
    {
        gate.buttons = new PressureButton[0];
        gate.requiredCount = 999;
    }

    private static void BuildLevel03()
    {
        Scene scene = Begin("Level03", "Level 3", "Level04", -18f, 46f, -14f);

        Ground(14f, 60f);   // -18 .. 46
        Wall(-18.5f, 18f, -4f);
        Wall(46.5f, 18f, -4f);

        KeyCollectible key = HiddenKey(20f, 5.6f, "golden");
        PuzzleSwitch sw = Switch(6f, 0f);
        UnityEventTools.AddVoidPersistentListener(sw.onActivated, key.Reveal);

        // stepping stones up to the key
        Platform(branchPrefab, 12f, 1.6f);
        Platform(branchPrefab, 16f, 3.0f);
        Platform(branchPrefab, 20f, 4.4f);

        Banana(2f, 1.1f);
        Banana(9f, 1.1f);
        Banana(25f, 1.1f);
        Banana(33f, 1.1f);
        GoldenBanana(20f, 7.4f);

        Thorn(30f);
        Enemy(36f);
        Checkpoint(10f);
        Door(43.5f, 2, "golden", "Level04");

        Finish(scene, "Level03");
    }

    private static void BuildLevel04()
    {
        Scene scene = Begin("Level04", "Level 4", "Level05", -18f, 52f, -14f);

        Ground(17f, 70f);   // -18 .. 52
        Wall(-18.5f, 18f, -4f);
        Wall(52.5f, 18f, -4f);

        PressureButton b1 = Button(-2f, 0f);
        PressureButton b2 = Button(12f, 0f);

        Platform(branchPrefab, 22f, 2.4f);
        PressureButton b3 = Button(22f, 2.4f);

        ButtonGate gate = Gate(32f, 0f, new[] { b1, b2, b3 });
        gate.openMessage = "All three buttons pressed - the gate opens!";

        Banana(2f, 1.1f);
        Banana(8f, 1.1f);
        Banana(18f, 1.1f);
        Banana(27f, 1.1f);
        Banana(36f, 1.1f);
        GoldenBanana(45f, 4.4f);
        Platform(branchPrefab, 45f, 3.4f);

        Thorn(6f);
        Checkpoint(34f);
        Door(49f, 3, "", "Level05");

        Finish(scene, "Level04");
    }

    private static void BuildLevel05()
    {
        Scene scene = Begin("Level05", "Level 5", "", -20f, 78f, -16f);

        Ground(-8f, 24f);   // -20 .. 4
        Ground(26f, 28f);   //  12 .. 40
        Ground(63f, 30f);   //  48 .. 78
        Wall(-20.5f, 18f, -4f);
        Wall(78.5f, 18f, -4f);
        Water(8f, 8f);
        Water(44f, 8f);

        // 1 - ordered fruits reveal the key
        OrderedSequence seq = OrderedPuzzle(3);
        seq.items[0] = OrderedItem(seq, 1, -16f, 1.2f, bananaSprite);
        seq.items[1] = OrderedItem(seq, 2, -10f, 1.2f, goldenSprite);
        seq.items[2] = OrderedItem(seq, 3, -4f, 1.2f, treasureSprite);

        KeyCollectible key = HiddenKey(-1f, 1.4f, "golden");
        UnityEventTools.AddVoidPersistentListener(seq.onCompleted, key.Reveal);

        // 2 - switch bridge
        BridgeController bridge = Bridge(4.4f, 11.6f, 0f);
        PuzzleSwitch sw = Switch(2f, 0f);
        UnityEventTools.AddVoidPersistentListener(sw.onActivated, bridge.Extend);

        // 3 - three buttons open the stone gate
        PressureButton b1 = Button(14f, 0f);
        PressureButton b2 = Button(22f, 0f);
        Platform(branchPrefab, 30f, 2.2f);
        PressureButton b3 = Button(30f, 2.2f);
        ButtonGate gate = Gate(36f, 0f, new[] { b1, b2, b3 });

        // 4 - planks over the second water pit
        Platform(branchPrefab, 41.5f, 0f);
        Platform(branchPrefab, 44f, 0f);
        Platform(branchPrefab, 46.5f, 0f);

        Banana(-18f, 1.1f);
        Banana(6f, 1.1f);
        Banana(16f, 1.1f);
        Banana(24f, 1.1f);
        Banana(34f, 1.1f);
        Banana(52f, 1.1f);
        Banana(60f, 1.1f);
        Banana(68f, 1.1f);
        GoldenBanana(26f, 5.2f);
        Platform(branchPrefab, 26f, 4.2f);

        Thorn(55f);
        Enemy(24f);
        Checkpoint(13f);
        Checkpoint(49f);
        Door(74f, 3, "golden", "");

        Finish(scene, "Level05");
    }

    private static void BuildPuzzleRoom()
    {
        Scene scene = Begin("PuzzleRoom", "Puzzle Room", "", -28f, 34f, -25f);

        Ground(3f, 62f);   // -28 .. 34
        Wall(-28.5f, 18f, -4f);
        Wall(34.5f, 18f, -4f);

        // station 1: ordered fruits
        OrderedSequence seq = OrderedPuzzle(3);
        seq.items[0] = OrderedItem(seq, 1, -24f, 1.2f, bananaSprite);
        seq.items[1] = OrderedItem(seq, 2, -20f, 1.2f, goldenSprite);
        seq.items[2] = OrderedItem(seq, 3, -16f, 1.2f, treasureSprite);

        // station 2: switch + bridge over water
        Water(-6f, 8f);
        BridgeController bridge = Bridge(-9.6f, -2.4f, 0f);
        PuzzleSwitch sw = Switch(-12f, 0f);
        UnityEventTools.AddVoidPersistentListener(sw.onActivated, bridge.Extend);

        // station 3: hidden key on a high branch
        KeyCollectible key = HiddenKey(8f, 5.5f, "golden");
        PuzzleSwitch keySwitch = Switch(2f, 0f);
        UnityEventTools.AddVoidPersistentListener(keySwitch.onActivated, key.Reveal);
        Platform(branchPrefab, 4f, 2.0f);
        Platform(branchPrefab, 6f, 3.2f);
        Platform(branchPrefab, 8f, 4.4f);

        // station 4: buttons + gate
        PressureButton b1 = Button(14f, 0f);
        PressureButton b2 = Button(18f, 0f);
        PressureButton b3 = Button(22f, 0f);
        Gate(26f, 0f, new[] { b1, b2, b3 });

        Banana(0f, 1.1f);
        Banana(12f, 1.1f);
        Banana(30f, 1.1f);
        GoldenBanana(-20f, 4.6f);
        Platform(branchPrefab, -20f, 3.6f);

        Checkpoint(-14f);
        Checkpoint(12f);

        // the room exits back to the first level once you have 2 bananas
        Door(31f, 2, "", "Level01");

        Finish(scene, "PuzzleRoom");
    }

    // ------------------------------------------------------------------ build settings
    private static void SetBuildSettings()
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        // the main menu always comes first (stage 5)
        string mainMenu = "Assets/Scenes/MainMenu.unity";
        if (System.IO.File.Exists(mainMenu))
            list.Add(new EditorBuildSettingsScene(mainMenu, true));
        foreach (string path in builtScenes)
            list.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("STAGE4: Build Settings now has " + list.Count + " scenes");
    }

    // ------------------------------------------------------------------ verification
    private static void VerifyAll()
    {
        foreach (string path in builtScenes)
        {
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            GameObject monkey = GameObject.FindGameObjectWithTag("Player");
            Camera cam = Camera.main;

            string report = "STAGE4 VERIFY " + path;
            if (monkey == null || cam == null)
            {
                Debug.LogError(report + " FAILED: monkey=" + (monkey != null) + " camera=" + (cam != null));
                continue;
            }

            SpriteRenderer visual = monkey.GetComponentInChildren<SpriteRenderer>();
            Vector3 p = monkey.transform.position;
            float halfH = cam.orthographicSize;
            float halfW = halfH * Mathf.Max(cam.aspect, 1f);
            float dx = p.x - cam.transform.position.x;
            float dy = p.y - cam.transform.position.y;
            bool inView = Mathf.Abs(dx) < halfW && Mathf.Abs(dy) < halfH;
            bool colliderBelow = false;
            foreach (Collider2D c in Object.FindObjectsOfType<Collider2D>())
            {
                Bounds b = c.bounds;
                if (!c.isTrigger && b.min.x <= p.x && b.max.x >= p.x &&
                    b.max.y <= p.y + 0.3f && b.max.y >= p.y - 0.4f) colliderBelow = true;
            }

            int roots = scene.rootCount;
            int doors = Object.FindObjectsOfType<DoorUnlock>().Length;
            int puzzles = Object.FindObjectsOfType<PuzzleSwitch>().Length +
                          Object.FindObjectsOfType<PressureButton>().Length +
                          Object.FindObjectsOfType<OrderedSequence>().Length +
                          Object.FindObjectsOfType<ButtonGate>().Length;

            Debug.Log(report + " roots=" + roots + " monkey=" + p + " sprite=" +
                      (visual == null ? "NULL" : (visual.sprite == null ? "NULL" : visual.sprite.name)) +
                      " spriteBounds=" + (visual == null ? "n/a" : visual.bounds.ToString("F2")) +
                      " inView=" + inView + " groundUnderSpawn=" + colliderBelow +
                      " doors=" + doors + " puzzleParts=" + puzzles);
        }
    }
}
