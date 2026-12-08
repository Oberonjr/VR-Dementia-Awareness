using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Environment > Set Up Baked Sun + AO (Open Scene)
///
/// Prepares the open scene (Nov_26) for a bake with ambient occlusion and a baked sun:
///   - gives the scene its own Lighting Settings asset, carrying over Nov_26's current bake
///     values (40 texels/unit, padding 2, GPU lightmapper, 32/512/256 samples, 2 bounces,
///     directional maps), then turns AO on and sets Lighting Mode = Subtractive
///   - sets the sun to Mixed with Soft Shadows (the lightmapper only bakes shadows from a light
///     whose Shadow Type is on; at runtime QuestFoveation switches the realtime shadows off again)
///   - links the sun into QuestFoveation (right grip + B = realtime sun shadows on/off)
/// It does NOT bake. Press Generate Lighting in Window > Rendering > Lighting afterwards.
/// Backup of the previous lighting: graduation/unity/backups/Nov_26_lighting_2026-12-03_before_AO
/// </summary>
public static class BakedAOSetup
{
    [MenuItem("Tools/Environment/Set Up Baked Sun + AO (Open Scene)")]
    static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path)) { EditorUtility.DisplayDialog("Baked AO", "Save the scene first.", "OK"); return; }

        string folder = scene.path.Substring(0, scene.path.Length - ".unity".Length); // e.g. Assets/Scenes/Prototype/Nov_26
        string settingsPath = folder + "/" + scene.name + "_Lighting.lighting";

        LightingSettings current = null;
        try { current = Lightmapping.lightingSettings; } catch { /* scene has no settings asset */ }

        var suns = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(l => l.type == LightType.Directional).ToList();
        var fov = Object.FindFirstObjectByType<QuestFoveation>(FindObjectsInactive.Include);

        // ---- Preview ----
        var sb = new StringBuilder();
        sb.AppendLine($"Scene: {scene.name}\n");
        sb.AppendLine(current != null
            ? $"1. Use the scene's lighting settings '{current.name}' and change:"
            : $"1. CREATE {settingsPath}\n   (copies Nov_26's current bake values) and set:");
        sb.AppendLine("   Ambient Occlusion ON, Max Distance 1 m, Indirect 1, Direct 0.5");
        sb.AppendLine("   Lighting Mode = Subtractive");
        sb.AppendLine();
        if (suns.Count == 0) sb.AppendLine("2. No directional light found!");
        else foreach (var s in suns)
            sb.AppendLine($"2. {s.name}: {s.lightmapBakeType} -> Mixed, shadows {s.shadows} -> Soft (baked)");
        sb.AppendLine(fov ? "3. Link sun to QuestFoveation (right grip + B = realtime shadows, starts OFF)."
                          : "3. No QuestFoveation - realtime sun shadows will stay ON at runtime.");
        sb.AppendLine("\nThis does NOT bake. Afterwards: save, then Window > Rendering > Lighting > Generate Lighting.");
        if (!EditorUtility.DisplayDialog("Baked sun + AO - preview", sb.ToString(), "Apply", "Cancel")) return;

        // ---- 1. Lighting settings ----
        LightingSettings ls = current;
        if (ls == null)
        {
            ls = new LightingSettings { name = scene.name + "_Lighting" };
            // Nov_26's existing bake values (from the scene file, 2026-12-03)
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = 40;
            ls.lightmapPadding = 2;
            ls.lightmapMaxSize = 1024;
            ls.directionalityMode = LightmapsMode.CombinedDirectional;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 512;
            ls.environmentSampleCount = 256;
            ls.maxBounces = 2;
            ls.lightProbeSampleCountMultiplier = 4;
            AssetDatabase.CreateAsset(ls, settingsPath);
            Lightmapping.lightingSettings = ls;
        }
        Undo.RecordObject(ls, "Baked AO settings");
        ls.ao = true;
        ls.aoMaxDistance = 1f;
        ls.aoExponentIndirect = 1f;
        ls.aoExponentDirect = 0.5f;
        ls.mixedBakeMode = MixedLightingMode.Subtractive;
        EditorUtility.SetDirty(ls);
        AssetDatabase.SaveAssets();

        // ---- 2. Sun ----
        foreach (var s in suns)
        {
            Undo.RecordObject(s, "Sun mixed");
            s.lightmapBakeType = LightmapBakeType.Mixed;
            s.shadows = LightShadows.Soft;
            EditorUtility.SetDirty(s);
        }

        // ---- 3. Runtime toggle ----
        if (fov != null && suns.Count > 0)
        {
            Undo.RecordObject(fov, "Link sun");
            fov.sun = suns[0];
            fov.realtimeSunShadows = false;
            EditorUtility.SetDirty(fov);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[BakedAO] Ready. Save the scene, then Lighting window > Generate Lighting. Settings: {AssetDatabase.GetAssetPath(ls)}");
    }
}
