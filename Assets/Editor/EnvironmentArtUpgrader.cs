using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Upgrades the flat-colour placeholder environment (brown/green rectangles) to the
/// procedural jungle art in Assets/Art/Environment. Keeps all gameplay colliders intact.
/// Menu: Tools > Monkey Jungle > Upgrade Environment Art
/// Batch: -executeMethod EnvironmentArtUpgrader.ApplyAll
/// </summary>
public static class EnvironmentArtUpgrader
{
    private const string EnvDir = "Assets/Art/Environment/";
    private const string WaterPrefabPath = "Assets/Prefabs/Obstacles/WaterHazard.prefab";

    private static readonly string[] SceneNames =
    {
        "Level01", "Level02", "Level03", "Level04", "Level05", "PuzzleRoom", "Stage3_Playground"
    };
    private static readonly string[] BroadNames = { "tree_broad_1", "tree_broad_2", "tree_broad_3" };
    private static readonly string[] PalmNames = { "tree_palm_1", "tree_palm_2" };
    private static readonly string[] BushNames = { "bush_1", "bush_2" };

    private struct Seg
    {
        public float cx, cy, w, h, top, left, right;
    }

    [MenuItem("Tools/Monkey Jungle/Upgrade Environment Art")]
    public static void ApplyAll()
    {
        AssetDatabase.Refresh();
        int ok = 0;
        foreach (string sn in SceneNames)
        {
            string path = "Assets/Scenes/" + sn + ".unity";
            if (!File.Exists(path)) { Debug.LogWarning("[EnvArt] missing scene " + path); continue; }
            try
            {
                UpgradeScene(path);
                ok++;
            }
            catch (Exception e)
            {
                Debug.LogError("[EnvArt] FAILED " + sn + ": " + e);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[EnvArt] Done. Upgraded " + ok + " scenes.");
    }

    private static Sprite LoadSprite(string name)
    {
        string p = EnvDir + name + ".png";
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
        if (s == null) Debug.LogError("[EnvArt] missing sprite " + p);
        return s;
    }

    private static int StableHash(string s)
    {
        unchecked
        {
            int h = 23;
            foreach (char c in s) h = h * 31 + c;
            return h & 0x7fffffff;
        }
    }

    private static void Tiled(SpriteRenderer sr, Sprite sprite, Vector2 size, int order, Color color)
    {
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = size;
        sr.color = color;
        sr.sortingOrder = order;
        sr.flipX = false;
        sr.flipY = false;
        sr.enabled = true;
    }

    private static void UpgradeScene(string path)
    {
        Sprite sky = LoadSprite("bg_sky_jungle");
        Sprite mid = LoadSprite("bg_jungle_mid");
        Sprite ground = LoadSprite("ground_tile");
        Sprite grass = LoadSprite("grass_fringe");
        Sprite cliff = LoadSprite("cliff_tile");
        Sprite water = LoadSprite("water_tile");
        Sprite fern = LoadSprite("fern_1");
        if (sky == null || mid == null || ground == null || grass == null || cliff == null || water == null || fern == null) return;
        Sprite[] broad = BroadNames.Select(LoadSprite).ToArray();
        Sprite[] palms = PalmNames.Select(LoadSprite).ToArray();
        Sprite[] bushes = BushNames.Select(LoadSprite).ToArray();

        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var rng = new System.Random(StableHash(Path.GetFileNameWithoutExtension(path)));
        var roots = new List<GameObject>();
        scene.GetRootGameObjects(roots);

        // ------------------------------------------------------------ camera + sky + parallax
        Transform cam = null;
        foreach (var r in roots)
        {
            var c = r.GetComponentInChildren<Camera>();
            if (c != null) { cam = c.transform; break; }
        }
        if (cam == null) Debug.LogWarning("[EnvArt] no camera in " + path);

        if (cam != null)
        {
            var camComp = cam.GetComponent<Camera>();
            if (camComp != null) camComp.backgroundColor = new Color(0.24f, 0.46f, 0.56f, 1f);

            for (int i = cam.childCount - 1; i >= 0; i--)
            {
                Transform ch = cam.GetChild(i);
                if (ch.name == "ArtSky") UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }
            var skyGo = new GameObject("ArtSky");
            skyGo.transform.SetParent(cam, false);
            skyGo.transform.localPosition = new Vector3(0f, 7.15f, 10f);
            skyGo.transform.localRotation = Quaternion.identity;
            skyGo.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            var skySr = skyGo.AddComponent<SpriteRenderer>();
            skySr.sprite = sky;
            skySr.drawMode = SpriteDrawMode.Simple;
            skySr.sortingOrder = -100;
            skySr.color = Color.white;

            foreach (var r in roots)
                if (r.name == "ArtParallaxMid") UnityEngine.Object.DestroyImmediate(r);

            var midGo = new GameObject("ArtParallaxMid");
            midGo.transform.position = new Vector3(cam.position.x, -0.8f, 0f);
            var msr = midGo.AddComponent<SpriteRenderer>();
            msr.sprite = mid;
            msr.drawMode = SpriteDrawMode.Tiled;
            msr.tileMode = SpriteTileMode.Continuous;
            msr.size = new Vector2(140f, mid.bounds.size.y);
            msr.sortingOrder = -60;
            msr.color = Color.white;
            var pl = midGo.AddComponent<ParallaxLayer>();
            pl.followX = 0.62f;
            pl.followY = 0.35f;
            pl.cam = cam;
        }

        // ------------------------------------------------------------ remove previously generated scatter
        foreach (var r in roots)
        {
            if (r == null) continue;
            if (r.name.StartsWith("ArtFoliage_") || r.name.StartsWith("ArtTree_Auto_"))
                UnityEngine.Object.DestroyImmediate(r);
        }
        roots.Clear();
        scene.GetRootGameObjects(roots);

        // ------------------------------------------------------------ ground / grass / walls
        var segs = new List<Seg>();
        int nGround = 0, nGrass = 0, nWall = 0;

        foreach (var go in roots)
        {
            if (go == null) continue;
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            Vector3 pos = go.transform.position;
            Vector3 sc = go.transform.localScale;
            string nm = go.name;

            if (nm.StartsWith("Ground"))
            {
                var bc = go.GetComponent<BoxCollider2D>();
                if (bc == null) continue;
                bool prev = sr.drawMode == SpriteDrawMode.Tiled && sr.sprite == ground;
                float w = prev ? sr.size.x : Mathf.Abs(sc.x), h = prev ? sr.size.y : Mathf.Abs(sc.y);
                segs.Add(new Seg
                {
                    cx = pos.x, cy = pos.y, w = w, h = h, top = pos.y + h * 0.5f,
                    left = pos.x - w * 0.5f, right = pos.x + w * 0.5f
                });
                Tiled(sr, ground, new Vector2(w, h), 0, Color.white);
                go.transform.localScale = new Vector3(1f, 1f, 1f);
                go.transform.position = new Vector3(pos.x, pos.y, pos.z);
                bc.size = new Vector2(w, h);
                bc.offset = Vector2.zero;
                EditorUtility.SetDirty(go); EditorUtility.SetDirty(sr); EditorUtility.SetDirty(bc);
                nGround++;
            }
            else if (nm.StartsWith("Grass"))
            {
                bool prev = sr.drawMode == SpriteDrawMode.Tiled && sr.sprite == grass;
                float w = prev ? sr.size.x : Mathf.Abs(sc.x);
                float oldTop = prev ? pos.y + 0.05f : pos.y + sc.y * 0.5f;
                int order = sr.sortingOrder;
                Tiled(sr, grass, new Vector2(w, grass.bounds.size.y), Mathf.Max(1, order), Color.white);
                go.transform.localScale = new Vector3(1f, 1f, 1f);
                go.transform.position = new Vector3(pos.x, oldTop - 0.05f, pos.z);
                EditorUtility.SetDirty(go); EditorUtility.SetDirty(sr);
                nGrass++;
            }
            else if (nm.StartsWith("Wall"))
            {
                var bc = go.GetComponent<BoxCollider2D>();
                bool prev = sr.drawMode == SpriteDrawMode.Tiled && sr.sprite == cliff;
                float w = prev ? sr.size.x : Mathf.Abs(sc.x), h = prev ? sr.size.y : Mathf.Abs(sc.y);
                int order = sr.sortingOrder;
                Tiled(sr, cliff, new Vector2(w, h), order, new Color(0.86f, 0.90f, 0.90f, 1f));
                go.transform.localScale = new Vector3(1f, 1f, 1f);
                go.transform.position = new Vector3(pos.x, pos.y, pos.z);
                if (bc != null)
                {
                    bc.size = new Vector2(w, h);
                    bc.offset = Vector2.zero;
                    EditorUtility.SetDirty(bc);
                }
                EditorUtility.SetDirty(go); EditorUtility.SetDirty(sr);
                nWall++;
            }
        }

        // ------------------------------------------------------------ water hazard visuals (prefab instances)
        int nWater = 0;
        foreach (var go in roots)
        {
            if (go == null) continue;
            var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
            string prefabPath = src != null ? AssetDatabase.GetAssetPath(src) : "";
            if (prefabPath != WaterPrefabPath) continue;

            var rootSr = go.GetComponent<SpriteRenderer>();
            if (rootSr != null)
            {
                rootSr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(rootSr);
            }
            float sx = Mathf.Abs(go.transform.localScale.x);
            float sy = Mathf.Abs(go.transform.localScale.y);
            if (sx < 0.001f) sx = 1f;
            if (sy < 0.001f) sy = 1f;

            Transform existing = go.transform.Find("WaterVisual");
            GameObject wv = existing != null ? existing.gameObject : new GameObject("WaterVisual");
            if (existing == null) wv.transform.SetParent(go.transform, false);
            wv.layer = go.layer;
            // water_tile.png is 512x512 @128 PPU = a 4x4 unit tile: anchor its top edge to the
            // top of the hazard and let it fill 4 units down (covers the whole pit down to the ground base)
            float waterH = water.bounds.size.y; // 4 units - exactly one tile, so no vertical repeating
            wv.transform.localPosition = new Vector3(0f, (sy * 0.5f - waterH * 0.5f) / sy, 0f);
            wv.transform.localRotation = Quaternion.identity;
            wv.transform.localScale = new Vector3(1f / sx, 1f / sy, 1f);
            var wsr = wv.GetComponent<SpriteRenderer>();
            if (wsr == null) wsr = wv.AddComponent<SpriteRenderer>();
            Tiled(wsr, water, new Vector2(sx + 0.04f, waterH), rootSr != null ? rootSr.sortingOrder : 12, Color.white);
            EditorUtility.SetDirty(go); EditorUtility.SetDirty(wv); EditorUtility.SetDirty(wsr);
            nWater++;
        }

        // ------------------------------------------------------------ trees (Trunk + Canopy pairs)
        var trunks = new List<GameObject>();
        var canopies = new List<GameObject>();
        int existingArtTrees = 0;
        foreach (var go in roots)
        {
            if (go == null) continue;
            if (go.name == "Trunk" || go.name.StartsWith("Trunk_") || go.name.StartsWith("Trunk ")) trunks.Add(go);
            else if ((go.name == "Canopy" || go.name.StartsWith("Canopy")) && go.activeSelf) canopies.Add(go);
            else if (go.name.StartsWith("ArtTree_")) existingArtTrees++;
        }

        int nTrees = 0;
        if (trunks.Count > 0)
        {
            trunks = trunks.OrderBy(t => t.transform.position.x).ToList();
            var usedCanopy = new HashSet<GameObject>();
            int idx = 0;
            foreach (var t in trunks)
            {
                if (t == null) continue;
                Vector3 tp = t.transform.position;
                Vector3 ts = t.transform.localScale;
                GameObject best = null;
                float bestD = 3.0f;
                foreach (var c in canopies)
                {
                    if (usedCanopy.Contains(c)) continue;
                    Vector3 cp = c.transform.position;
                    if (cp.y <= tp.y) continue;
                    float d = Mathf.Abs(cp.x - tp.x);
                    if (d < bestD) { bestD = d; best = c; }
                }
                float baseY = tp.y - ts.y * 0.5f;
                float topY;
                if (best != null)
                {
                    usedCanopy.Add(best);
                    Vector3 cp = best.transform.position;
                    Vector3 cs = best.transform.localScale;
                    topY = cp.y + cs.y * 0.5f;
                }
                else
                {
                    topY = tp.y + ts.y * 0.5f + 2.5f;
                }
                float height = Mathf.Clamp(topY - baseY, 7f, 20f);
                bool palm = (idx % 5 == 2);
                Sprite spr = palm ? palms[rng.Next(palms.Length)] : broad[rng.Next(broad.Length)];
                float heightUnits = spr.bounds.size.y; // 10.24
                float s = height / heightUnits;

                var tsr = t.GetComponent<SpriteRenderer>();
                if (tsr != null)
                {
                    tsr.sprite = spr;
                    tsr.drawMode = SpriteDrawMode.Simple;
                    tsr.color = Color.white;
                    tsr.sortingOrder = -6;
                    tsr.flipX = rng.Next(2) == 0;
                    tsr.enabled = true;
                    EditorUtility.SetDirty(tsr);
                }
                t.transform.position = new Vector3(tp.x, baseY, 0f);
                t.transform.localScale = new Vector3(s, s, 1f);
                t.name = "ArtTree_" + idx.ToString("00");
                EditorUtility.SetDirty(t);

                if (best != null)
                {
                    best.SetActive(false);
                    EditorUtility.SetDirty(best);
                }
                idx++;
                nTrees++;
            }
            // leftover canopies: hide the flat green rectangles
            foreach (var c in canopies)
            {
                if (c != null && !usedCanopy.Contains(c))
                {
                    c.SetActive(false);
                    EditorUtility.SetDirty(c);
                }
            }
        }
        else if (existingArtTrees == 0)
        {
            // no hand placed trees in this scene (Stage3_Playground): decorate behind the ground
            int auto = 0;
            foreach (var seg in segs)
            {
                float usable = seg.w - 4f;
                if (usable < 4f) continue;
                int n = Mathf.Max(1, Mathf.FloorToInt(usable / 8.5f));
                for (int k = 0; k < n; k++)
                {
                    float x = seg.left + 2f + usable * (k + 0.5f) / n + ((float)rng.NextDouble() - 0.5f) * 2.0f;
                    float height = Mathf.Lerp(10.5f, 15.5f, (float)rng.NextDouble());
                    bool palm = rng.NextDouble() < 0.24;
                    Sprite spr = palm ? palms[rng.Next(palms.Length)] : broad[rng.Next(broad.Length)];
                    float s = height / spr.bounds.size.y;
                    var go = new GameObject("ArtTree_Auto_" + auto.ToString("00"));
                    go.transform.position = new Vector3(x, seg.top, 0f);
                    go.transform.localScale = new Vector3(s, s, 1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = spr;
                    sr.sortingOrder = -6;
                    sr.flipX = rng.Next(2) == 0;
                    auto++;
                    nTrees++;
                }
            }
        }

        // ------------------------------------------------------------ scattered bushes and ferns
        int nFoliage = 0;
        foreach (var seg in segs)
        {
            float x = seg.left + 1.0f + (float)rng.NextDouble() * 1.5f;
            while (x < seg.right - 1.0f)
            {
                double roll = rng.NextDouble();
                Sprite spr;
                float baseScale;
                if (roll < 0.42)
                {
                    spr = bushes[rng.Next(bushes.Length)];
                    baseScale = 0.70f + (float)rng.NextDouble() * 0.32f;
                }
                else if (roll < 0.74)
                {
                    spr = fern;
                    baseScale = 0.62f + (float)rng.NextDouble() * 0.28f;
                }
                else
                {
                    x += 1.4f + (float)rng.NextDouble() * 2.2f;
                    continue;
                }
                float shade = 0.78f + (float)rng.NextDouble() * 0.22f;
                var col = new Color(shade * 0.94f, shade, shade * 0.92f, 1f);
                var go = new GameObject("ArtFoliage_" + nFoliage.ToString("00"));
                go.transform.position = new Vector3(x, seg.top + 0.02f, 0f);
                go.transform.localScale = new Vector3(baseScale, baseScale, 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = spr;
                sr.sortingOrder = 2;
                sr.color = col;
                sr.flipX = rng.Next(2) == 0;
                nFoliage++;
                x += 1.6f + (float)rng.NextDouble() * 2.6f;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[EnvArt] " + Path.GetFileNameWithoutExtension(path) +
                  ": ground=" + nGround + " grass=" + nGrass + " walls=" + nWall +
                  " water=" + nWater + " trees=" + nTrees + " foliage=" + nFoliage);
    }

    // ===================================================================================== previews
    [MenuItem("Tools/Monkey Jungle/Render Art Previews")]
    public static void RenderPreviews()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "art_gen", "preview"));
        Directory.CreateDirectory(outDir);
        var jobs = new (string scene, float[] xs)[]
        {
            ("Level01", new[] { 2f, 34f, 74f, 100f }),
            ("Level02", new[] { 2f, 45f, 92f, 128f }),
            ("Level03", new[] { 2f, 30f, 60f, 100f }),
            ("Stage3_Playground", new[] { 0f, 26f, 60f, 120f }),
        };
        foreach (var job in jobs)
        {
            string path = "Assets/Scenes/" + job.scene + ".unity";
            if (!File.Exists(path)) continue;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            Camera cam = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                cam = r.GetComponentInChildren<Camera>();
                if (cam != null) break;
            }
            if (cam == null) continue;

            Vector3 camSaved = cam.transform.position;
            GameObject parallax = null;
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == "ArtParallaxMid") { parallax = r; break; }
            Vector3 pStart = parallax != null ? parallax.transform.position : Vector3.zero;
            var pl = parallax != null ? parallax.GetComponent<ParallaxLayer>() : null;
            float fx = pl != null ? pl.followX : 0.62f;
            float fy = pl != null ? pl.followY : 0.35f;

            foreach (float x in job.xs)
            {
                Vector3 newCam = new Vector3(x, 2.3f, camSaved.z);
                cam.transform.position = newCam;
                if (parallax != null)
                {
                    Vector3 d = newCam - camSaved;
                    parallax.transform.position = new Vector3(pStart.x + d.x * fx, pStart.y + d.y * fy, pStart.z);
                }
                string file = Path.Combine(outDir, "scene_" + job.scene + "_" + Mathf.RoundToInt(x) + ".png");
                RenderCamera(cam, 1280, 720, file);
                Debug.Log("[EnvArt] preview " + file);
            }
            // do not save; scene is reloaded for the next job
        }
    }

    private static void RenderCamera(Camera cam, int w, int h, string file)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prevActive;
        cam.targetTexture = prevTarget;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
    }

    // ===================================================================================== menu previews
    [MenuItem("Tools/Monkey Jungle/Render Menu Previews")]
    public static void RenderMenuPreviews()
    {
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "art_gen", "preview"));
        Directory.CreateDirectory(outDir);

        // main menu
        if (File.Exists("Assets/Scenes/MainMenu.unity"))
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            RenderUiScene(scene, null, Path.Combine(outDir, "menu_main.png"));
        }
        // pause overlay in Level01
        if (File.Exists("Assets/Scenes/Level01.unity"))
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Level01.unity", OpenSceneMode.Single);
            RenderUiScene(scene, "pause", Path.Combine(outDir, "menu_pause.png"));
        }
        // instructions page
        if (File.Exists("Assets/Scenes/MainMenu.unity"))
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            RenderUiScene(scene, "instructions", Path.Combine(outDir, "menu_instructions.png"));
        }
        // settings page
        if (File.Exists("Assets/Scenes/MainMenu.unity"))
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);
            RenderUiScene(scene, "settings", Path.Combine(outDir, "menu_settings.png"));
        }
    }

    private static void RenderUiScene(UnityEngine.SceneManagement.Scene scene, string mode, string file)
    {
        Camera cam = null;
        foreach (var r in scene.GetRootGameObjects())
        {
            cam = r.GetComponentInChildren<Camera>();
            if (cam != null) break;
        }
        var menu = UnityEngine.Object.FindObjectOfType<MenuController>();
        if (cam == null || menu == null) { Debug.LogWarning("[EnvArt] menu preview skipped: " + file); return; }
        var canvas = menu.GetComponent<Canvas>();
        if (canvas == null) return;

        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 5f;
        canvas.sortingOrder = 100;

        if (mode == "pause")
        {
            menu.pauseMode = true;
            if (menu.menuPanel != null) menu.menuPanel.SetActive(true);
            if (menu.titleText != null) menu.titleText.text = "PAUSED";
            if (menu.subtitleText != null) menu.subtitleText.text = "The jungle waits for you";
            if (menu.footerText != null) menu.footerText.text = "ESC resumes the level";
            if (menu.resumeButtonLabel != null) menu.resumeButtonLabel.text = "RESUME";
            // hide the gameplay HUD so the pause window is clearly visible
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == "DebugHUD") r.SetActive(false);
        }
        if (mode == "instructions" || mode == "instructions_pause")
        {
            if (menu.instructionsPanel != null) menu.instructionsPanel.SetActive(true);
        }
        if (mode == "settings" || mode == "settings_pause")
        {
            if (menu.settingsPanel != null) menu.settingsPanel.SetActive(true);
        }

        RenderCamera(cam, 1920, 1080, file);
        Debug.Log("[EnvArt] menu preview " + file);
    }

    // ===================================================================================== validation
    [MenuItem("Tools/Monkey Jungle/Validate Project")]
    public static void ValidateAll()
    {
        int problems = 0;

        // 1) every prefab + every scene: no missing scripts, no missing sprite refs, no missing prefab sources
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
                     .Select(g => AssetDatabase.GUIDToAssetPath(g)))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            problems += CheckObject(path, go);
        }
        foreach (string path in SceneNames.Select(n => "Assets/Scenes/" + n + ".unity")
                     .Concat(new[] { "Assets/Scenes/MainMenu.unity" }))
        {
            if (!File.Exists(path)) continue;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            int before = problems;
            int n = 0;
            foreach (var r in scene.GetRootGameObjects())
            {
                n++;
                problems += CheckObject(path, r);
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("Art") && t.name != "MenuCanvas") continue;
                    problems += CheckObject(path, t.gameObject);
                }
            }
            Debug.Log("[Validate] " + Path.GetFileName(path) + ": roots=" + n + " newProblems=" + (problems - before));
        }

        Debug.Log("[Validate] DONE. problems=" + problems);
    }

    private static int CheckObject(string path, GameObject root)
    {
        int problems = 0;
        if (root == null) { Debug.LogError("[Validate] missing object in " + path); return 1; }
        foreach (var c in root.GetComponentsInChildren<Component>(true))
        {
            if (c == null)
            {
                Debug.LogError("[Validate] NULL component on '" + root.name + "' in " + path);
                problems++;
                continue;
            }
            var sr = c as SpriteRenderer;
            if (sr != null && sr.sprite == null && sr.enabled)
            {
                Debug.LogWarning("[Validate] SpriteRenderer with null sprite on '" + root.name + "' in " + path);
                problems++;
            }
        }
        return problems;
    }
}
