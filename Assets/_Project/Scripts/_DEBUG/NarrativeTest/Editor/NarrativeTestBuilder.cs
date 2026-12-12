using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the narrative designer's test scenes and their own Windows build:
///   NarrativeTest                  - player, camera, UI and the location switcher (NarrativeTestPanel)
///   NarrativeTest_Ch02_YardSchool  - Chapter 02's yard and school, without the apartment and stairwell
///   NarrativeTest_Ch03_YardKiosk   - Chapter 03's yard with the kiosk
/// Each location is cut from a copy of its chapter scene (so nothing moves between scenes), with
/// the levels, their conditions and the obligatory sequences taken out. The house entrance door
/// back to the apartment stays shut.
///
/// Rerun after changing Chapter_02 or Chapter_03: the test scenes are made again from them.
/// Batch: -executeMethod NarrativeTestBuilder.BatchBuild
/// </summary>
public static class NarrativeTestBuilder
{
    private const string Folder = "Assets/_Project/Scenes/NarrativeTest";
    private const string MainScene = Folder + "/NarrativeTest.unity";
    private const string YardSchoolScene = Folder + "/NarrativeTest_Ch02_YardSchool.unity";
    private const string YardKioskScene = Folder + "/NarrativeTest_Ch03_YardKiosk.unity";
    private const string Chapter02 = "Assets/_Project/Scenes/Chapter_02.unity";
    private const string Chapter03 = "Assets/_Project/Scenes/Chapter_03.unity";
    // the location scenes' SceneContexts take their bindings from the main scene's
    private const string Contract = "NarrativeTest";

    public const string BuildFolder = "Builds/NarrativeTest";
    private const string ExeName = "ReadOfMask_NarrativeTest.exe";
    private const string BuildProductName = "readofmask NarrativeTest";

    [MenuItem("Tools/Read of Mask/Narrative Test/Make Scenes")]
    public static void MakeScenes()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[NarrativeTest] Leave Play mode first.");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Directory.CreateDirectory(Folder);
        MakeYardSchool();
        MakeYardKiosk();
        MakeMain();
        EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
        Debug.Log("[NarrativeTest] Made the test scenes.");
    }

    [MenuItem("Tools/Read of Mask/Narrative Test/Make Scenes and Build")]
    public static void MakeScenesAndBuild()
    {
        MakeScenes();
        Build();
    }

    // for -executeMethod: quits with 1 if anything failed
    public static void BatchBuild()
    {
        try
        {
            MakeScenes();
            if (!Build())
                EditorApplication.Exit(1);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // ── The locations ────────────────────────────────────────────────────────

    private static void MakeYardSchool()
    {
        var scene = CopyAndOpen(Chapter02, YardSchoolScene);
        // the yard, the house front it's bounded by, the school, and the door between them
        KeepRoots(scene, "Level_08", "Shared_Level_06-08", "Shared_Level_08-09", "Level_09", "SceneContext");
        DestroyChild(scene, "Shared_Level_06-08/ApartmentFront");
        StripLevels(scene);

        // the house entrance: no way back to the stairwell and the apartment
        var toYard = Find(scene, "Shared_Level_06-08/HouseFront/Double_Door_ToYard");
        if (toYard != null)
            ShutForGood(toYard);
        else
            Debug.LogWarning("[NarrativeTest] No Double_Door_ToYard in Chapter 02.");

        AddLocation(scene, "Chapter 02 - yard + school",
            Find(scene, "Level_08/SpawnPoint"),
            Find(scene, "Level_09")?.gameObject);
        Save(scene);
    }

    private static void MakeYardKiosk()
    {
        var scene = CopyAndOpen(Chapter03, YardKioskScene);
        KeepRoots(scene, "Yard_FromChapter02", "SceneContext");
        StripLevels(scene);
        // its house door is a LevelDoor: only a level opens it, so with none it stays shut -
        // but its leaves have no colliders, so block the doorway
        var houseDoor = Find(scene, "Yard_FromChapter02/HouseFront/Double_Door (1)");
        if (houseDoor != null)
            BlockDoorway(scene, houseDoor);
        else
            Debug.LogWarning("[NarrativeTest] No house door in Chapter 03.");
        AddLocation(scene, "Chapter 03 - yard + kiosk",
            Find(scene, "Yard_FromChapter02/SpawnPoint"),
            Find(scene, "Yard_FromChapter02")?.gameObject);
        Save(scene);
    }

    // ── The main scene ───────────────────────────────────────────────────────

    private static void MakeMain()
    {
        var scene = CopyAndOpen(Chapter03, MainScene);
        // the place comes from the location scenes; the light and volume stay here
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "Yard_FromChapter02" || root.name == "Prefab Indexer")
                Object.DestroyImmediate(root);
        StripLevels(scene);

        var context = Find(scene, "SceneContext");
        var installer = context.GetComponent<AppInstaller>();
        var so = new SerializedObject(installer);
        var core = so.FindProperty("_coreModuleConfigData");
        core.FindPropertyRelative("<Levels>k__BackingField").arraySize = 0;
        core.FindPropertyRelative("<WithLevelsScenario>k__BackingField").boolValue = false;
        var next = core.FindPropertyRelative("<NextSceneName>k__BackingField");
        next.FindPropertyRelative("sceneAsset").objectReferenceValue = null;
        next.FindPropertyRelative("sceneName").stringValue = "";
        so.ApplyModifiedPropertiesWithoutUndo();
        SetStrings(context.GetComponent<Zenject.SceneContext>(), "_contractNames", Contract);

        // the locations don't carry occlusion data of their own
        var camera = Find(scene, "Main Camera")?.GetComponent<Camera>();
        if (camera != null)
            camera.useOcclusionCulling = false;

        var panel = new GameObject("NarrativeTestPanel").AddComponent<NarrativeTestPanel>();
        SceneManager.MoveGameObjectToScene(panel.gameObject, scene);
        panel.Setup(new[]
        {
            new NarrativeTestPanel.Location { Title = "Chapter 02 - yard + school", ScenePath = YardSchoolScene },
            new NarrativeTestPanel.Location { Title = "Chapter 03 - yard + kiosk", ScenePath = YardKioskScene },
        });
        EditorUtility.SetDirty(panel);
        Save(scene);
    }

    // ── The build ────────────────────────────────────────────────────────────

    public static bool Build()
    {
        Directory.CreateDirectory(BuildFolder);
        string productName = PlayerSettings.productName;
        try
        {
            // its own name, so its saves and settings don't mix with the real game's
            PlayerSettings.productName = BuildProductName;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainScene, YardSchoolScene, YardKioskScene },
                locationPathName = Path.Combine(BuildFolder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Debug.Log($"[NarrativeTest] Build {summary.result}: {summary.outputPath}, {summary.totalSize / (1024 * 1024)} MB, {summary.totalErrors} errors, {summary.totalTime}");
            return summary.result == BuildResult.Succeeded;
        }
        finally
        {
            PlayerSettings.productName = productName;
            AssetDatabase.SaveAssets();
        }
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static Scene CopyAndOpen(string from, string to)
    {
        AssetDatabase.DeleteAsset(to);
        if (!AssetDatabase.CopyAsset(from, to))
            throw new System.Exception($"Couldn't copy {from} to {to}");
        return EditorSceneManager.OpenScene(to, OpenSceneMode.Single);
    }

    private static void KeepRoots(Scene scene, params string[] keep)
    {
        foreach (var root in scene.GetRootGameObjects())
            if (!keep.Contains(root.name))
                Object.DestroyImmediate(root);
        foreach (var name in keep)
            if (Find(scene, name) == null)
                Debug.LogWarning($"[NarrativeTest] {scene.name}: no {name}.");

        // the location's SceneContext only hands on the main scene's bindings
        var context = Find(scene, "SceneContext")?.GetComponent<Zenject.SceneContext>();
        if (context == null)
            return;
        var so = new SerializedObject(context);
        so.FindProperty("_monoInstallers").arraySize = 0;
        so.FindProperty("_scriptableObjectInstallers").arraySize = 0;
        so.FindProperty("_installerPrefabs").arraySize = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        foreach (var installer in context.GetComponents<Zenject.MonoInstaller>())
            Object.DestroyImmediate(installer);
        SetStrings(context, "_parentContractNames", Contract);
    }

    // levels, their complete conditions, obligatory sequences and trigger lines out
    private static void StripLevels(Scene scene)
    {
        var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).Where(m => m != null).ToList();
        int removed = 0;
        foreach (var m in all.Where(m => m is ILevelCompleteCondition || m is ObligatoryStepGate || m is ObligatoryStepTriggerGate || m is DeactivateTriggerLine))
        {
            Object.DestroyImmediate(m);
            removed++;
        }
        foreach (var m in all.Where(m => m != null && (m is ObligatoryStep || m is ObligatorySequence)))
        {
            Object.DestroyImmediate(m);
            removed++;
        }
        foreach (var m in all.Where(m => m != null && m is LevelBase))
        {
            Object.DestroyImmediate(m);
            removed++;
        }
        Debug.Log($"[NarrativeTest] {scene.name}: took out {removed} level/sequence components.");
    }

    // a PassageDoor that never opens: the leaves stay as they are, shut, with their colliders
    private static void ShutForGood(Transform door)
    {
        // the double door is a prefab instance; in this copy it's just a shut door
        if (PrefabUtility.IsPartOfPrefabInstance(door.gameObject))
            PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(door.gameObject),
                PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var leaf in door.GetComponentsInChildren<PassageDoorLeaf>(true))
            Object.DestroyImmediate(leaf);
        foreach (var passage in door.GetComponentsInChildren<PassageDoor>(true))
            Object.DestroyImmediate(passage);
    }

    // an invisible wall over a door, the size of its leaves
    private static void BlockDoorway(Scene scene, Transform door)
    {
        var renderers = door.GetComponentsInChildren<Renderer>(true);
        var bounds = renderers[0].bounds;
        foreach (var r in renderers)
            bounds.Encapsulate(r.bounds);
        var block = new GameObject("NarrativeTest_DoorBlock");
        SceneManager.MoveGameObjectToScene(block, scene);
        block.transform.position = bounds.center;
        block.AddComponent<BoxCollider>().size = bounds.size;
    }

    private static void AddLocation(Scene scene, string title, Transform spawn, GameObject batchRoot)
    {
        if (spawn == null)
            throw new System.Exception($"{scene.name}: no spawn point.");
        var go = new GameObject("NarrativeTestLocation");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<NarrativeTestLocation>().Setup(title, spawn, batchRoot != null ? new[] { batchRoot } : new GameObject[0]);
    }

    private static void DestroyChild(Scene scene, string path)
    {
        var t = Find(scene, path);
        if (t != null)
            Object.DestroyImmediate(t.gameObject);
        else
            Debug.LogWarning($"[NarrativeTest] {scene.name}: no {path}.");
    }

    private static Transform Find(Scene scene, string path)
    {
        var parts = path.Split('/');
        var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == parts[0]);
        if (root == null)
            return null;
        return parts.Length == 1 ? root.transform : root.transform.Find(string.Join("/", parts.Skip(1)));
    }

    private static void SetStrings(Object target, string property, params string[] values)
    {
        var so = new SerializedObject(target);
        var list = so.FindProperty(property);
        list.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            list.GetArrayElementAtIndex(i).stringValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new System.Exception($"Couldn't save {scene.path}");
    }
}
