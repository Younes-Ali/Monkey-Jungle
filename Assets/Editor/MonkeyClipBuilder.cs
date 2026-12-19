using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebuilds the monkey sprite-swap animation clips from the PNG frames so the
/// sprite references are guaranteed to resolve. Clips keep their asset GUID,
/// so the Animator controller keeps pointing at them.
/// </summary>
public static class MonkeyClipBuilder
{
    private const string AnimFolder = "Assets/Animations/Monkey";
    private const string ArtFolder = "Assets/Art/Characters/Monkey";

    private sealed class ClipDef
    {
        public string Clip;      // clip file name without extension
        public string Frames;    // folder name with frames
        public float SampleRate;
        public bool Loop;
    }

    private static readonly ClipDef[] Defs =
    {
        new ClipDef { Clip = "Monkey_Idle",       Frames = "Idle",       SampleRate = 8f,  Loop = true  },
        new ClipDef { Clip = "Monkey_Run",        Frames = "Run",        SampleRate = 12f, Loop = true  },
        new ClipDef { Clip = "Monkey_Jump",       Frames = "Jump",       SampleRate = 8f,  Loop = false },
        new ClipDef { Clip = "Monkey_Fall",       Frames = "Fall",       SampleRate = 8f,  Loop = true  },
        new ClipDef { Clip = "Monkey_DoubleJump", Frames = "DoubleJump", SampleRate = 14f, Loop = false },
        new ClipDef { Clip = "Monkey_Landing",    Frames = "Landing",    SampleRate = 12f, Loop = false },
        new ClipDef { Clip = "Monkey_Collect",    Frames = "Collect",    SampleRate = 10f, Loop = false },
        new ClipDef { Clip = "Monkey_Hurt",       Frames = "Hurt",       SampleRate = 8f,  Loop = false },
        new ClipDef { Clip = "Monkey_Death",      Frames = "Death",      SampleRate = 8f,  Loop = false },
        new ClipDef { Clip = "Monkey_Victory",    Frames = "Victory",    SampleRate = 10f, Loop = true  }
    };

    [MenuItem("Tools/Monkey Jungle/Rebuild Monkey Animations")]
    public static void Rebuild()
    {
        int built = 0;
        foreach (ClipDef def in Defs)
        {
            string folder = ArtFolder + "/" + def.Frames;
            List<Sprite> sprites = AssetDatabase.FindAssets("t:Sprite", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, System.StringComparer.OrdinalIgnoreCase)
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>)
                .Where(s => s != null)
                .ToList();

            if (sprites.Count == 0)
            {
                Debug.LogError("MONKEYCLIPS: no sprites found in " + folder);
                continue;
            }

            float duration = sprites.Count / def.SampleRate;
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[sprites.Count];
            for (int i = 0; i < sprites.Count; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / def.SampleRate,
                    value = sprites[i]
                };
            }

            string path = AnimFolder + "/" + def.Clip + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.ClearCurves();
            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(
                string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            // frame rate / looping live in the clip settings serialized block
            SerializedObject so = new SerializedObject(clip);
            SerializedProperty settings = so.FindProperty("m_AnimationClipSettings");
            settings.FindPropertyRelative("m_LoopTime").boolValue = def.Loop;
            settings.FindPropertyRelative("m_StartTime").floatValue = 0f;
            settings.FindPropertyRelative("m_StopTime").floatValue = duration;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(clip);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            built++;

            // confirm the references survived the import
            AnimationClip reloaded = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            EditorCurveBinding[] found = AnimationUtility.GetObjectReferenceCurveBindings(reloaded);
            int ok = 0;
            int nulls = 0;
            foreach (EditorCurveBinding b in found)
            {
                ObjectReferenceKeyframe[] k = AnimationUtility.GetObjectReferenceCurve(reloaded, b);
                foreach (ObjectReferenceKeyframe f in k)
                    if (f.value == null) nulls++;
                    else ok++;
            }
            Debug.Log("MONKEYCLIPS: " + def.Clip + " frames=" + sprites.Count +
                      " duration=" + duration.ToString("F3") + " loop=" + def.Loop +
                      " bindings=" + found.Length + " keys=" + ok + " nulls=" + nulls);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MONKEYCLIPS: rebuilt " + built + "/" + Defs.Length + " clips");
    }
}
