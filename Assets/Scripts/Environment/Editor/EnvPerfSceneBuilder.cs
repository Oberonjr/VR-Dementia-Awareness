using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Environment > Build Env Perf Scene
///
/// Makes an environment-only copy of the open scene (meant for Nov_26) at
/// Assets/Scenes/Todor/Nov_26_EnvPerf.unity:
///   - removes the gameplay objects (character, managers, test cube, ...)
///   - keeps the Meta camera rig, moves it onto a new "EnvPerfPlayer" with a
///     CharacterController + SimpleVRWalker (left stick walk, right stick snap turn)
///   - adds MeshColliders to the environment meshes so you can walk on them
/// The original scene file is never changed. A confirm dialog lists everything first.
/// </summary>
public static class EnvPerfSceneBuilder
{
    const string OutFolder = "Assets/Scenes/Todor";
    const string OutPath = OutFolder + "/Nov_26_EnvPerf.unity";

    // Root objects that are gameplay, not environment.
    static readonly string[] RemoveRoots =
    {
        "Juliette Character",
        "Managers_V2",
        "[BuildingBlock] Cube",
    };

    // Root holding the player rig. The camera rig inside it is kept, everything else goes.
    const string CharacterRoot = "Character";

    // Environment roots that get MeshColliders so the walker has ground to stand on.
    static readonly string[] WalkableRoots = { "A_1", "SM_TestHouse" };

    [MenuItem("Tools/Environment/Build Env Perf Scene")]
    static void Build()
    {
        Scene src = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(src.path))
        {
            EditorUtility.DisplayDialog("Env Perf Scene", "Save the open scene first.", "OK");
            return;
        }
        if (!src.name.StartsWith("Nov_26") &&
            !EditorUtility.DisplayDialog("Env Perf Scene",
                $"The open scene is '{src.name}', not Nov_26. Continue anyway?", "Continue", "Cancel"))
            return;

        // ---- Dry run: work out what will happen, show it, wait for OK ----
        var roots = src.GetRootGameObjects();
        var toRemove = roots.Where(r => RemoveRoots.Contains(r.name)).ToList();
        GameObject character = roots.FirstOrDefault(r => r.name == CharacterRoot);
        Transform rig = character != null ? FindCameraRig(character.transform) : null;
        var keep = roots.Where(r => !toRemove.Contains(r) && r != character).ToList();
        var walkable = keep.Where(r => WalkableRoots.Any(w => r.name.StartsWith(w))).ToList();

        if (rig == null)
        {
            EditorUtility.DisplayDialog("Env Perf Scene",
                "Couldn't find an OVRCameraRig under 'Character'. Nothing was changed.", "OK");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"Copy '{src.name}' (including unsaved changes) to:\n{OutPath}\n");
        sb.AppendLine("REMOVE from the copy:");
        foreach (var r in toRemove) sb.AppendLine("  - " + r.name);
        sb.AppendLine($"  - {CharacterRoot} (except '{rig.name}', which moves to the new EnvPerfPlayer)");
        sb.AppendLine("\nKEEP:");
        foreach (var r in keep) sb.AppendLine("  - " + r.name);
        sb.AppendLine("\nADD: EnvPerfPlayer (walk rig)");
        sb.AppendLine("ADD MeshColliders under: " + (walkable.Count > 0 ? string.Join(", ", walkable.Select(w => w.name)) : "(none found)"));
        sb.AppendLine($"\n{src.name} itself is not changed.");

        if (File.Exists(OutPath)) sb.AppendLine($"\nNOTE: {OutPath} already exists and will be OVERWRITTEN.");

        if (!EditorUtility.DisplayDialog("Build Env Perf Scene - preview", sb.ToString(), "Build it", "Cancel"))
            return;

        // ---- Save a copy, then open it ----
        if (!AssetDatabase.IsValidFolder(OutFolder))
            AssetDatabase.CreateFolder("Assets/Scenes", "Todor");

        if (!EditorSceneManager.SaveScene(src, OutPath, true))
        {
            Debug.LogError("[EnvPerf] Could not save the copy.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene copy = EditorSceneManager.OpenScene(OutPath, OpenSceneMode.Single);

        // Re-find everything inside the copy.
        roots = copy.GetRootGameObjects();
        character = roots.FirstOrDefault(r => r.name == CharacterRoot);
        rig = FindCameraRig(character.transform);

        // ---- Player ----
        var player = new GameObject("EnvPerfPlayer");
        SceneManager.MoveGameObjectToScene(player, copy);
        player.transform.SetPositionAndRotation(
            rig.position, Quaternion.Euler(0f, rig.eulerAngles.y, 0f));

        // A prefab child can't be re-parented while its prefab is connected.
        var rigPrefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(rig.gameObject);
        if (rigPrefabRoot != null && rigPrefabRoot != rig.gameObject)
            PrefabUtility.UnpackPrefabInstance(rigPrefabRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        rig.SetParent(player.transform, true);

        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.7f;
        cc.radius = 0.25f;
        cc.center = new Vector3(0f, 0.85f, 0f);
        cc.stepOffset = 0.3f;
        cc.slopeLimit = 50f;

        var walker = player.AddComponent<SimpleVRWalker>();
        walker.head = FindDeep(rig, "CenterEyeAnchor");

        // ---- Remove gameplay roots ----
        foreach (var r in roots)
            if (RemoveRoots.Contains(r.name) || r.name == CharacterRoot)
                Object.DestroyImmediate(r);

        // ---- Colliders on walkable environment ----
        int colliders = 0;
        foreach (var r in copy.GetRootGameObjects().Where(r => WalkableRoots.Any(w => r.name.StartsWith(w))))
            foreach (var mf in r.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                {
                    mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    colliders++;
                }

        AddToggles(copy);

        EditorSceneManager.MarkSceneDirty(copy);
        EditorSceneManager.SaveScene(copy);
        Selection.activeGameObject = player;
        Debug.Log($"[EnvPerf] Built {OutPath}: player at {player.transform.position}, " +
                  $"head = {(walker.head ? walker.head.name : "NOT FOUND")}, {colliders} MeshColliders added.");
    }

    [MenuItem("Tools/Environment/Add Perf Toggles To Open Scene")]
    static void AddTogglesMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.StartsWith(OutFolder) &&
            !EditorUtility.DisplayDialog("Perf Toggles",
                $"'{scene.name}' is not in {OutFolder}. The toggles are meant for your test scene only. Add anyway?",
                "Add", "Cancel"))
            return;
        AddToggles(scene);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // Adds (or reuses) the EnvPerfToggles object and its stand-in material for the interior shader.
    static void AddToggles(Scene scene)
    {
        const string matPath = OutFolder + "/M_EnvPerfInteriorStandIn.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder(OutFolder)) AssetDatabase.CreateFolder("Assets/Scenes", "Todor");
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", new Color(0.35f, 0.33f, 0.3f));
            AssetDatabase.CreateAsset(mat, matPath);
        }

        var existing = Object.FindFirstObjectByType<EnvPerfToggles>();
        var toggles = existing != null ? existing : new GameObject("EnvPerfToggles").AddComponent<EnvPerfToggles>();
        if (existing == null) SceneManager.MoveGameObjectToScene(toggles.gameObject, scene);
        toggles.interiorStandIn = mat;
        EditorUtility.SetDirty(toggles);
        Debug.Log($"[EnvPerf] Perf toggles ready in '{scene.name}'.");
    }

    // ---------------------------------------------------------------------------------
    // Grass weights test: give the test scene its OWN grass data, then favour Grass_A.
    // ---------------------------------------------------------------------------------
    const string TestGrassDataPath = OutFolder + "/EnvPerf_GrassScatter.asset";

    [MenuItem("Tools/Environment/Perf Test - Grass Weights (A heavy)")]
    static void GrassWeightsTest()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.path.StartsWith(OutFolder))
        {
            EditorUtility.DisplayDialog("Grass weights test",
                $"Open your test scene (in {OutFolder}) first. This never runs on Nov_26 or A_1.", "OK");
            return;
        }
        var gs = Object.FindFirstObjectByType<GrassScatter>();
        if (gs == null) { EditorUtility.DisplayDialog("Grass weights test", "No GrassScatter in this scene.", "OK"); return; }

        string currentData = gs.data ? AssetDatabase.GetAssetPath(gs.data) : "(none)";
        bool needsOwnData = currentData != TestGrassDataPath;

        // Preview
        var sb = new StringBuilder();
        if (needsOwnData)
            sb.AppendLine($"1. Copy grass data\n   {currentData}\n   -> {TestGrassDataPath}\n   and point this scene at the copy (A_1 / Nov_26 keep the original).\n");
        else
            sb.AppendLine("1. Already using its own grass data copy.\n");
        sb.AppendLine("2. Weights (Grass_A / GrassDry_A = 4, all others = 1):");
        foreach (var z in gs.zones)
        {
            sb.AppendLine($"   Zone {(z.material ? z.material.name : "?")}:");
            foreach (var p in z.prefabs)
                if (p.prefab) sb.AppendLine($"     {p.prefab.name}: {p.weight:0.##} -> {NewWeight(p.prefab.name):0.##}");
        }
        sb.AppendLine("\nThen press Rebuild on the GrassScatter (it only rewrites the copy).");
        if (!EditorUtility.DisplayDialog("Grass weights test - preview", sb.ToString(), "Apply", "Cancel")) return;

        Undo.RecordObject(gs, "Grass weights test");
        if (needsOwnData)
        {
            if (gs.data != null)
            {
                if (AssetDatabase.LoadAssetAtPath<GrassScatterData>(TestGrassDataPath) == null)
                    AssetDatabase.CopyAsset(currentData, TestGrassDataPath);
                gs.data = AssetDatabase.LoadAssetAtPath<GrassScatterData>(TestGrassDataPath);
            }
            else
            {
                var d = ScriptableObject.CreateInstance<GrassScatterData>();
                AssetDatabase.CreateAsset(d, TestGrassDataPath);
                gs.data = d;
            }
        }
        foreach (var z in gs.zones)
            foreach (var p in z.prefabs)
                if (p.prefab) p.weight = NewWeight(p.prefab.name);

        EditorUtility.SetDirty(gs);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = gs.gameObject;
        Debug.Log($"[EnvPerf] Grass weights set (Grass_A heavy), data = {TestGrassDataPath}. Press Rebuild, save, build.");
    }

    // ---------------------------------------------------------------------------------
    // Carry the three tested fixes into the open working scene (Nov_26):
    //   1. foveation High (QuestFoveation object)
    //   2. Grass_A-heavy weights, on Nov_26's OWN grass data copy (A_1 scene untouched)
    //   3. no realtime shadows on directional lights
    // ---------------------------------------------------------------------------------
    const string Nov26GrassDataPath = "Assets/Models/Scenarios/A_1/Nov_26_GrassScatter.asset";

    [MenuItem("Tools/Environment/Apply Perf Fixes To Open Scene")]
    static void ApplyPerfFixes()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path.StartsWith(OutFolder))
        {
            EditorUtility.DisplayDialog("Perf fixes", "This is the test scene. Open Nov_26 first.", "OK");
            return;
        }
        if (!scene.name.StartsWith("Nov_26") &&
            !EditorUtility.DisplayDialog("Perf fixes",
                $"The open scene is '{scene.name}', not Nov_26. Continue anyway?", "Continue", "Cancel"))
            return;

        var gs = Object.FindFirstObjectByType<GrassScatter>();
        var shadowLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(l => l.type == LightType.Directional && l.shadows != LightShadows.None).ToList();
        bool hasFov = Object.FindFirstObjectByType<QuestFoveation>(FindObjectsInactive.Include) != null;
        string currentData = gs != null && gs.data ? AssetDatabase.GetAssetPath(gs.data) : "(none)";
        bool needsOwnData = gs != null && currentData != Nov26GrassDataPath;

        // ---- Preview ----
        var sb = new StringBuilder();
        sb.AppendLine($"Scene: {scene.name}\n");
        sb.AppendLine(hasFov ? "1. Foveation: QuestFoveation already in scene (skip)."
                             : "1. ADD object 'QuestFoveation' (foveation High at start).");
        sb.AppendLine();
        if (shadowLights.Count == 0) sb.AppendLine("2. Shadows: no directional light casts shadows (skip).");
        else
        {
            sb.AppendLine("2. Shadow Type -> No Shadows on:");
            foreach (var l in shadowLights) sb.AppendLine($"   - {l.name} (now {l.shadows})");
        }
        sb.AppendLine();
        if (gs == null) sb.AppendLine("3. Grass: no GrassScatter found (skip).");
        else
        {
            if (needsOwnData)
                sb.AppendLine($"3. Copy grass data\n   {currentData}\n   -> {Nov26GrassDataPath}\n   so a Rebuild here no longer changes the A_1 scene.");
            sb.AppendLine("   Weights: Grass_A / GrassDry_A = 4, all others = 1");
            foreach (var z in gs.zones)
                sb.AppendLine($"   Zone {(z.material ? z.material.name : "?")}: " +
                    string.Join(", ", z.prefabs.Where(p => p.prefab)
                        .Select(p => $"{p.prefab.name} {p.weight:0.#}->{NewWeight(p.prefab.name):0.#}")));
        }
        sb.AppendLine("\nNothing is saved until you save the scene (Ctrl+Z undoes it).");
        if (!EditorUtility.DisplayDialog("Apply perf fixes - preview", sb.ToString(), "Apply", "Cancel")) return;

        // ---- 1. Foveation ----
        if (!hasFov)
        {
            var go = new GameObject("QuestFoveation");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<QuestFoveation>();
            Undo.RegisterCreatedObjectUndo(go, "Add QuestFoveation");
        }

        // ---- 2. Shadows ----
        foreach (var l in shadowLights)
        {
            Undo.RecordObject(l, "Sun shadows off");
            l.shadows = LightShadows.None;
            EditorUtility.SetDirty(l);
        }

        // ---- 3. Grass ----
        if (gs != null)
        {
            Undo.RecordObject(gs, "Grass weights");
            if (needsOwnData && gs.data != null)
            {
                if (AssetDatabase.LoadAssetAtPath<GrassScatterData>(Nov26GrassDataPath) == null)
                    AssetDatabase.CopyAsset(currentData, Nov26GrassDataPath);
                gs.data = AssetDatabase.LoadAssetAtPath<GrassScatterData>(Nov26GrassDataPath);
            }
            foreach (var z in gs.zones)
                foreach (var p in z.prefabs)
                    if (p.prefab) p.weight = NewWeight(p.prefab.name);
            EditorUtility.SetDirty(gs);
            Selection.activeGameObject = gs.gameObject;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[EnvPerf] Perf fixes applied. Next: press Rebuild on the GrassScatter, save the scene, build to Quest.");
    }

    static float NewWeight(string prefabName) =>
        prefabName.StartsWith("Grass_A") || prefabName.StartsWith("GrassDry_A") ? 4f : 1f;

    // Finds the object carrying OVRCameraRig by type name (no hard reference to the Meta assembly).
    static Transform FindCameraRig(Transform root)
    {
        foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb != null && mb.GetType().Name == "OVRCameraRig")
                return mb.transform;
        return null;
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            var f = FindDeep(c, name);
            if (f != null) return f;
        }
        return null;
    }
}
