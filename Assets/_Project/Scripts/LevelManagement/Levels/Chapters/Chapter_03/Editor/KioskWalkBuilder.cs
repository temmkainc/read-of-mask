// Builds Level 10 (Chapter 03) around Chapter 02's yard, copied into the level as it is
// (Level_10/Yard_FromChapter02): the walk, in a light white fog, from the player's door to the kiosk on
// the main road, where mom sends them for food.
//
// Out of the old yard's archway into the yard between two rows of khrushchevkas (a driveway down
// the middle, pavements along the blocks, two lawns in low fences with trees), and out onto the main
// road. The kiosk stands on its wide south pavement; the road runs both ways to the blocks closing
// its ends. Every building's footprint is laid out on one plan so none overlaps another; fences fill
// only the gaps between buildings.
//
// Plain 3D only, mostly found models: khrushchevkas, 9-storey towers, a kiosk, stalls, a bus stop,
// concrete poles with Soviet lamps, dead trees (free Sketchfab models in Assets/ThirdParty/
// Chapter03Models, credited in CREDITS.txt there), their textures turned to the game's greys; the
// rest in the game's own materials. Lettering, posters and drawings are left to be painted on by hand. Also sets the scene's
// light as Chapter 02's (its sky, white ambient and sun), plus a light white fog.
//
// Run Tools/Read of Mask/Build Kiosk Walk (Level 10) with Chapter_03 open; it replaces
// Level_10/Environment and leaves Level_10/Yard_FromChapter02 as it is.

#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;

public static class KioskWalkBuilder
{
    private const string LevelName = "Level_10";
    private const string EnvironmentName = "Environment";

    private const float G = -0.5f;          // the ground, as in Chapter 02's yard
    private const float Storey = 6.9f;      // Chapter 02's storey, kid-sized

    // the kiosk: the model's centre on the pavement, its hatch to the road (+z), at a kid's scale
    private static readonly Vector3 KioskCentre = new(64f, G + PaveTop, 25f);
    private const float KioskScale = 1.6f;
    // its inside, in the interior's own frame: x across (0..KW), z from the front glass (0) back (KD),
    // y up; the hatch in the model's front is where the frame says
    private const float KW = 8.3f, KD = 7.8f, KH = 6.3f;
    private const float Sill = 1.45f, WindowTop = 4.4f, HatchX0 = 2.95f, HatchX1 = 5.35f, HatchY0 = 1.45f, HatchY1 = 3.35f;

    private const string Mats = "Assets/_Project/Materials/";
    private const string OwnMats = "Assets/_Project/Materials/Chapter03/";
    private const string Models = "Assets/_Project/Models/";
    private const string Prefabs = "Assets/_Project/Prefabs/";
    private const string City = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole City Town Pack/Prefabs/";
    private const string Food = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Kitchen Food/Prefabs/";
    private const string Farm = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Farm Ranch Pack/Prefabs/";
    private const string Survival = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Survival Crafting Pack/Prefabs/";
    private const string Nature = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Nature Environment Pack/Prefabs/";
    private const string Tree = Nature + "Tree_17_Spring.prefab";
    private const string Downloads = "Assets/ThirdParty/Chapter03Models/";
    private const string KioskModel = Downloads + "Kiosk/simple_90s_kiosk.glb";
    private const string StallsModel = Downloads + "KioskRow/low-poly_russian_kiosk_meal_bread_and_techno.glb";
    private const string BlockModel = Downloads + "Khrushchevka/khrushchevka_linear.glb";
    private const string ArchBlockModel = Downloads + "Khrushchevka/khrushchevka_linear_arch.glb";
    private const string TowerModel = Downloads + "PanelHouse9/soviet_panel_house.glb";
    private const string LampHeads = Downloads + "Streetlights/soviet_streetlight_pack_remake_and_part_2.glb";
    private const string PoleModel = Downloads + "UtilityPole/rural_area_old_concrete_electric_utility_pole.glb";
    private const string DeadTrees = Downloads + "DeadTrees/psx_dead_tree_pack.glb";
    private const string BusStopModel = Downloads + "BusStop/simple_bus_stop.glb";
    // the cars of the time: the model, its real length (m), a material of it to leave out
    private static readonly (string path, float length, string hide)[] Cars = {
        (Downloads + "Cars/moskvich_412.glb", 4.25f, null), (Downloads + "Cars/lada_2107.glb", 4.13f, null),
        (Downloads + "Cars/vaz_2106.glb", 4.17f, null), (Downloads + "Cars/zaz_968.glb", 3.73f, "fire"),
        (Downloads + "Cars/uaz_452.glb", 4.36f, null) };
    private const string Lamp = Models + "street-light/source/StreetLight.obj";

    private static readonly Color FogColor = new(0.96f, 0.97f, 0.98f);   // a white haze, in the game's colours
    private const string Sky = "Assets/Day-Night Skyboxes/Materials/SkyNoon.mat";        // Chapter 02's sky
    private const string GameProfile = "Assets/_Project/Settings/GameSceneProfile.asset";

    private static Material _stucco, _stuccoDark, _ground, _white, _white2, _lightGray, _gray, _ink, _lamp;
    private static Material _kioskGlass, _glow;
    private static System.Random _random;

    [MenuItem("Tools/Read of Mask/Build Kiosk Walk (Level 10)")]
    public static void Build()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("[KioskWalkBuilder] Leave Play mode first.");
            return;
        }
        var scene = EditorSceneManager.GetActiveScene();
        var level = scene.GetRootGameObjects().FirstOrDefault(g => g.name == LevelName);
        if (level == null)
        {
            Debug.LogWarning($"[KioskWalkBuilder] No {LevelName} in the open scene - open Chapter_03.");
            return;
        }

        LoadMaterials();
        _random = new System.Random(10);
        var old = level.transform.Find(EnvironmentName);
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);
        var env = new GameObject(EnvironmentName).transform;
        env.SetParent(level.transform, false);
        Undo.RegisterCreatedObjectUndo(env.gameObject, "Build Kiosk Walk");

        BuildGround(Group(env, "Ground"));
        BuildYard(Group(env, "Yard"));
        BuildMainRoad(Group(env, "MainRoad"));
        BuildKiosk(env);
        MarkRoute(Group(env, "Route"));
        NoShadowsOnTheGround(env, byName: true);
        NoShadowsOnTheGround(level.transform.Find("Yard_FromChapter02"), byName: false);

        // the player starts at their own door in the old yard
        var spawn = level.transform.Find("SpawnPoint") ?? new GameObject("SpawnPoint").transform;
        spawn.SetParent(level.transform, false);
        spawn.SetPositionAndRotation(new Vector3(27.4f, 0.6f, -78.2f), Quaternion.Euler(0f, 90f, 0f));
        var levelBase = level.GetComponent<LevelBase>();
        if (levelBase != null)
        {
            var so = new SerializedObject(levelBase);
            so.FindProperty("_spawnPoint").objectReferenceValue = spawn;
            so.ApplyModifiedProperties();
        }

        ApplyLight(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[KioskWalkBuilder] Level 10 built under {LevelName}/{EnvironmentName}.");
    }

    private static void LoadMaterials()
    {
        Material Mat(string path) => AssetDatabase.LoadAssetAtPath<Material>(Mats + path + ".mat");
        _stucco = Mat("clean-pale-concrete-stucco-pattern 1");
        _stuccoDark = Mat("clean-pale-concrete-stucco-pattern 4");
        _ground = Mat("clean-pale-concrete-stucco-pattern 2");
        _white = Mat("White");
        _white2 = Mat("White 2");
        _lightGray = Mat("LightGray");
        _gray = Mat("Gray");
        _ink = Mat("DarkGray 6");
        _lamp = Mat("School/School_LampTube");
        var glass = Mat("School/School_Glass");
        _kioskGlass = OwnMaterial("Kiosk_Glass", () => new Material(glass), m =>
        {
            var c = glass.GetColor("_BaseColor");
            m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.07f));
        });
        _glow = _white;   // the display's back panel
    }

    // a material of this chapter's own, made once into Materials/Chapter03 and kept up to date
    private static Material OwnMaterial(string name, System.Func<Material> make, System.Action<Material> set)
    {
        string path = OwnMats + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder(OwnMats.TrimEnd('/')))
                AssetDatabase.CreateFolder(Mats.TrimEnd('/'), "Chapter03");
            mat = make();
            mat.name = name;
            AssetDatabase.CreateAsset(mat, path);
        }
        set(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }


    // ── Light and fog ─────────────────────────────────────────────────────────

    // Chapter 02's light (its sky, a white ambient, the sun), with a light white fog for depth
    private static void ApplyLight(UnityEngine.SceneManagement.Scene scene)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = 0.006f;
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(Sky);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white;

        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var cam in root.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                EditorUtility.SetDirty(cam);
            }
            foreach (var light in root.GetComponentsInChildren<Light>(true).Where(l => l.type == LightType.Directional))
            {
                light.intensity = 1.8f;
                light.color = Color.white;
                light.transform.rotation = Quaternion.Euler(57.8f, 0f, 353.4f);
                light.shadows = LightShadows.Hard;
                EditorUtility.SetDirty(light);
            }
            var volume = root.GetComponent<Volume>();
            if (volume != null && volume.isGlobal && root.name == "Global Volume")
            {
                volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GameProfile);
                EditorUtility.SetDirty(volume);
            }
        }
    }

    // ── The plan ─────────────────────────────────────────────────────────────
    // The old yard's archway opens at x 30..34 on z -46. The yard runs north from it between the
    // block rows' faces at x 17 and x 47 to the road's south frontage at z 20. The road: lawns and the
    // south pavement z 20..32, the carriageway z 32..40, the north pavement and lawns z 40..47, the north
    // row's faces at z 47; blocks close the road at x -40 and x 110.

    private const float YardWest = 17f, YardEast = 47f, YardSouth = -45.7f, Frontage = 20f;
    private const float RoadSouth = 32f, RoadNorth = 40f, NorthFaces = 47f, RoadWest = -40f, RoadEast = 104f, RoadEndGap = 6f;
    private const float DriveWest = 28.5f, DriveEast = 35.5f;
    // pavements stand a kerb's height above the road; the road runs on through arches at both ends to
    // the streets beyond (x -100 and 150)
    private const float PaveTop = 0.15f, OuterWest = -100f, OuterEast = 150f;

    // ── Ground ───────────────────────────────────────────────────────────────

    private static void BuildGround(Transform p)
    {
        // the earth starts where the old yard's floor ends, at its archway
        Box(p, "Earth", new Vector3(-130f, G - 0.5f, -45.9f), new Vector3(190f, G, 110f), _ground);
        float a = G + 0.02f;
        // the asphalt: the yard's driveway, and the road from the street beyond one arch to the other
        Box(p, "Driveway", new Vector3(DriveWest, G, -45.9f), new Vector3(DriveEast, a, RoadSouth), _gray);
        Box(p, "Road", new Vector3(OuterWest, G, RoadSouth), new Vector3(OuterEast, a, RoadNorth), _gray);

        // the yard's pavements: along both rows, across the old yard's front, round the yard's mouth
        Pavement(p, "Pavement_YardWest", YardWest, -43f, YardWest + 2.5f, 17f, "E");
        Pavement(p, "Pavement_YardEast", YardEast - 2.5f, -43f, YardEast, 17f, "W");
        Pavement(p, "Pavement_YardSouthWest", YardWest, YardSouth, DriveWest, -43f, "NE");
        Pavement(p, "Pavement_YardSouthEast", DriveEast, YardSouth, YardEast, -43f, "NW");
        Pavement(p, "Pavement_YardMouthWest", YardWest, 17f, DriveWest, 26f, "ESW");
        Pavement(p, "Pavement_YardMouthEast", DriveEast, 17f, YardEast, 26f, "WSE");
        // the road's pavements, and the kiosk's patch of it
        Pavement(p, "Pavement_South", RoadWest, 26f, DriveWest, RoadSouth, "N");
        Pavement(p, "Pavement_South", DriveEast, 26f, RoadEast, RoadSouth, "N");
        Pavement(p, "Pavement_Kiosk", 56f, Frontage, 72f, 26f, "WE");
        Pavement(p, "Pavement_North", RoadWest, RoadNorth, RoadEast, 43f, "SN");
        // kerbs where the south pavement meets the lawns, and along the driveway between the pavements
        KerbRow(p, new Vector3(RoadWest, G, 26f), new Vector3(YardWest, G, 26f));
        KerbRow(p, new Vector3(YardEast, G, 26f), new Vector3(56f, G, 26f));
        KerbRow(p, new Vector3(72f, G, 26f), new Vector3(RoadEast, G, 26f));
        foreach (float x in new[] { DriveWest, DriveEast })
        {
            float from = -43f;
            foreach (float door in new[] { YardSouth + BlockLength * 0.5f, Frontage - BlockLength * 0.5f })
            {
                KerbRow(p, new Vector3(x, G, from), new Vector3(x, G, door - 1.5f));
                from = door + 1.5f;
            }
            KerbRow(p, new Vector3(x, G, from), new Vector3(x, G, 17f));
        }
    }

    // A pavement of concrete slabs (2 m, a few lighter than the rest) on a base a kerb's height up,
    // its joints showing between them, kerb stones along the given sides (N S E W).
    private static void Pavement(Transform p, string name, float x0, float z0, float x1, float z1, string kerbs)
    {
        var g = Group(p, name);
        Box(g, "Base", new Vector3(x0, G, z0), new Vector3(x1, G + PaveTop, z1), _gray);
        int nx = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 2f)), nz = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / 2f));
        float dx = (x1 - x0) / nx, dz = (z1 - z0) / nz;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var min = new Vector3(x0 + i * dx + 0.04f, G + PaveTop, z0 + j * dz + 0.04f);
                var max = new Vector3(x0 + (i + 1) * dx - 0.04f, G + PaveTop + 0.012f, z0 + (j + 1) * dz - 0.04f);
                var slab = LBox(g, "Slab", Vector3.zero, max - min, _random.Next(9) == 0 ? _white2 : _lightGray, collider: false);
                slab.transform.position = (min + max) * 0.5f;
            }
        if (kerbs.Contains('N')) KerbRow(g, new Vector3(x0, G, z1), new Vector3(x1, G, z1));
        if (kerbs.Contains('S')) KerbRow(g, new Vector3(x0, G, z0), new Vector3(x1, G, z0));
        if (kerbs.Contains('E')) KerbRow(g, new Vector3(x1, G, z0), new Vector3(x1, G, z1));
        if (kerbs.Contains('W')) KerbRow(g, new Vector3(x0, G, z0), new Vector3(x0, G, z1));
    }

    // a row of kerb stones (1.6 m each, a hair apart) centred on a line, a little proud of the pavement
    private static void KerbRow(Transform p, Vector3 a, Vector3 b)
    {
        float len = Vector3.Distance(a, b);
        if (len < 0.3f)
            return;
        var dir = (b - a).normalized;
        var across = Vector3.Cross(Vector3.up, dir) * 0.11f;
        int count = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f));
        float each = len / count;
        for (int i = 0; i < count; i++)
        {
            var s0 = a + dir * (i * each + 0.02f);
            var s1 = a + dir * ((i + 1) * each - 0.02f);
            var min = Vector3.Min(s0 - across, s1 + across);
            var max = Vector3.Max(s0 - across, s1 + across);
            var stone = LBox(p, "Kerb", Vector3.zero, new Vector3(max.x - min.x, PaveTop + 0.03f, max.z - min.z), _white2, collider: false);
            stone.transform.position = new Vector3((min.x + max.x) * 0.5f, G + (PaveTop + 0.03f) * 0.5f, (min.z + max.z) * 0.5f);
        }
    }

    // ── The yard ─────────────────────────────────────────────────────────────

    private static void BuildYard(Transform p)
    {
        // the old yard's building seen from outside: a khrushchevka's face, its arch over the passage
        OldYardFront(p);

        // the two rows of blocks, their doors to the yard
        float rowLength = Frontage - YardSouth;
        Row(p, "Blocks_West", new Vector3(YardWest, G, Frontage), 90f, rowLength, Kind.Block, Kind.Block);
        Row(p, "Blocks_East", new Vector3(YardEast, G, YardSouth), -90f, rowLength, Kind.Block, Kind.Block);

        // lawns in their low fences either side of the driveway, cut by paths to the doors, trees on them
        var doors = new[] { Frontage - BlockLength * 0.5f, YardSouth + BlockLength * 0.5f };
        LawnStrip(p, "Lawn_West", true, -41f, 17f, YardWest + 3.5f, DriveWest - 1f, YardWest + 2.5f, DriveWest, doors, fencedSide: 1, parking: (-41f, -33f));
        LawnStrip(p, "Lawn_East", true, -41f, 17f, DriveEast + 1f, YardEast - 3.5f, DriveEast, YardEast - 2.5f, doors, fencedSide: 3, parking: (7f, 17f));
        // the bins by the old yard's arch
        BinSite(p, new Vector3(40f, G, -41.9f), 0f, 2);
        // cars in the parking pockets, noses to the driveway; one bay left empty
        float westBays = (YardWest + 3.5f + DriveWest - 1f) * 0.5f, eastBays = (DriveEast + 1f + YardEast - 3.5f) * 0.5f;
        ParkCar(p, new Vector3(westBays, G, -39.4f), 90f, 0);
        ParkCar(p, new Vector3(westBays, G, -36.2f), 90f, 2);
        ParkCar(p, new Vector3(eastBays, G, 8.6f), -90f, 1);
        ParkCar(p, new Vector3(eastBays, G, 15f), -90f, 4);
        // lamps along the driveway, their arms over it
        foreach (float z in new[] { -38f, -16f, 12f })
            StreetLamp(p, new Vector3(DriveWest - 0.5f, G, z), 90f);
    }

    // ── The main road ─────────────────────────────────────────────────────────

    private static void BuildMainRoad(Transform p)
    {
        // the south frontage either side of the yard's mouth
        Row(p, "Blocks_SouthWest", new Vector3(RoadWest, G, Frontage), 0f, (YardWest - BlockDepth) - RoadWest, Kind.Block);
        Row(p, "Blocks_SouthEast", new Vector3(YardEast + BlockDepth, G, Frontage), 0f, RoadEast - (YardEast + BlockDepth), Kind.Block);
        // the north side: blocks and towers by turns, fences between
        Row(p, "Blocks_North", new Vector3(RoadEast, G, NorthFaces), 180f, RoadEast - RoadWest, NorthRow);
        // the road runs out through an arch under the block at each end, a barrier across it, to the
        // street beyond (its far side a row of blocks)
        ArchEnd(p, "Block_WestEnd", RoadWest, 90f);
        ArchEnd(p, "Block_EastEnd", RoadEast, -90f);
        Row(p, "Blocks_BeyondWest", new Vector3(OuterWest, G, 69f), 90f, 66f, Kind.Block, Kind.Block);
        Row(p, "Blocks_BeyondEast", new Vector3(OuterEast, G, 3f), -90f, 66f, Kind.Block, Kind.Block);
        RoadMarkings(p);

        // lawns in low fences in front of the blocks (not at the yard's mouth or round the kiosk), cut by
        // paths to the doors, trees on them; the doors are in the middle of each building
        float westDoor = RoadWest + ((YardWest - BlockDepth) - RoadWest) * 0.5f;
        float eastDoor = (YardEast + BlockDepth) + (RoadEast - (YardEast + BlockDepth)) * 0.5f;
        LawnStrip(p, "Lawn_SouthWest", false, RoadWest + 1f, YardWest - 1f, Frontage + 0.5f, 25.5f, Frontage, 26f, new[] { westDoor }, fencedSide: 2, nearBuilding: 0);
        LawnStrip(p, "Lawn_SouthEast", false, YardEast + 1f, 49.5f, Frontage + 0.5f, 25.5f, Frontage, 26f, new float[0], fencedSide: 2, nearBuilding: 0);
        LawnStrip(p, "Lawn_SouthFar", false, 73f, RoadEast - 1f, Frontage + 0.5f, 25.5f, Frontage, 26f, new[] { eastDoor }, fencedSide: 2, nearBuilding: 0);
        LawnStrip(p, "Lawn_North", false, RoadWest + 1f, RoadEast - 1f, 43.5f, NorthFaces - 0.8f, 43f, NorthFaces, NorthDoors(), fencedSide: 0, nearBuilding: 2);
        // bins on the pavement by the kiosk; parallel parking marked along the road's north edge
        BinSite(p, new Vector3(53f, G, 21.6f), 0f, 2);
        for (float x = -30f; x <= 18f; x += 8f)
            Box(p, "Parking_Mark", new Vector3(x - 0.08f, G + 0.02f, 37.2f), new Vector3(x + 0.08f, G + 0.03f, RoadNorth), _white2);
        Box(p, "Parking_Line", new Vector3(-30f, G + 0.02f, 37.12f), new Vector3(18f, G + 0.03f, 37.28f), _white2);
        foreach (var (x, car) in new[] { (-26f, 3), (-18f, 0), (-2f, 4), (14f, 2) })
            ParkCar(p, new Vector3(x, G, 38.6f), 90f, car);

        // lamps along the south pavement, their arms over the road
        foreach (float x in new[] { -28f, -10f, 10f, 50f, 78f, 94f })
            StreetLamp(p, new Vector3(x, G + PaveTop, RoadSouth - 0.6f), 0f);
    }

    private static readonly Kind[] NorthRow = { Kind.Block, Kind.Tower, Kind.Block, Kind.Tower, Kind.Block };

    // A khrushchevka with an arch across the road's end (its face on x, turned by yaw to face the road),
    // the road through its arch; a striped barrier across the arch on our side, its gap closed.
    private static void ArchEnd(Transform p, string name, float x, float yaw)
    {
        float middle = (RoadSouth + RoadNorth) * 0.5f;
        var end = Group(p, name, new Vector3(x, G, middle), yaw);   // its x along the face, +z out to the road
        var block = Model(end, ArchBlockModel, new Vector3(0f, 0f, -BlockFront), 0f, BlockScale, "Khrushchevka", meshColliders: true, groundIt: false);
        if (block == null)
            return;
        // the barrier: a post on the pavement side, a red-and-white arm (here ink-and-white) across
        const float armY = 1.6f, z = 1.4f, half = 3.6f;
        LBox(end, "Barrier_Post", new Vector3(half, 0f, z - 0.2f), new Vector3(half + 0.4f, 1.9f, z + 0.2f), _gray);
        LBox(end, "Barrier_Counterweight", new Vector3(half + 0.4f, armY - 0.2f, z - 0.15f), new Vector3(half + 1.2f, armY + 0.2f, z + 0.15f), _ink, collider: false);
        int stripes = 9;
        for (int i = 0; i < stripes; i++)
        {
            float a = half - i * (2f * half / stripes), b = a - 2f * half / stripes;
            LBox(end, "Barrier_Arm", new Vector3(b, armY - 0.07f, z - 0.07f), new Vector3(a, armY + 0.07f, z + 0.07f), i % 2 == 0 ? _white2 : _ink, collider: false);
        }
        LBox(end, "Barrier_Rest", new Vector3(-half - 0.15f, 0f, z - 0.1f), new Vector3(-half + 0.1f, armY - 0.07f, z + 0.1f), _gray);
        // you can't duck under it: the arch is closed there
        var stop = new GameObject("Barrier_Block");
        stop.transform.SetParent(end, false);
        stop.transform.localPosition = new Vector3(0f, 3f, z);
        stop.AddComponent<BoxCollider>().size = new Vector3(2f * half + 0.4f, 6f, 0.4f);
    }

    // the road's markings and signs: edge lines, the centre line, the driveway's stop line and sign,
    // zebra crossings at the yard's mouth and by the kiosk with their signs
    private static void RoadMarkings(Transform p)
    {
        var m = Group(p, "Markings");
        float y0 = G + 0.02f, y1 = G + 0.03f;
        for (float x = OuterWest + 2f; x < OuterEast - 3f; x += 6f)
            Box(m, "Centre_Line", new Vector3(x, y0, 35.9f), new Vector3(x + 3f, y1, 36.1f), _white2);
        foreach (var (x0, x1) in new[] { (OuterWest, DriveWest), (DriveEast, OuterEast) })
            Box(m, "Edge_Line", new Vector3(x0, y0, RoadSouth + 0.3f), new Vector3(x1, y1, RoadSouth + 0.45f), _white2);
        foreach (var (x0, x1) in new[] { (OuterWest, -30f), (18f, OuterEast) })
            Box(m, "Edge_Line", new Vector3(x0, y0, RoadNorth - 0.45f), new Vector3(x1, y1, RoadNorth - 0.3f), _white2);
        // the driveway gives way to the road
        Box(m, "Stop_Line", new Vector3(DriveWest, y0, RoadSouth - 0.8f), new Vector3(DriveEast, y1, RoadSouth - 0.45f), _white2);
        Sign(m, "Prop_StreetSign_Stop", new Vector3(DriveEast + 0.5f, G + PaveTop, RoadSouth - 0.6f), 180f);
        // zebra crossings: one where the yard comes out, one by the kiosk
        foreach (float x0 in new[] { 21f, 57f })
        {
            for (float z = RoadSouth + 0.7f; z < RoadNorth - 0.6f; z += 1.2f)
                Box(m, "Zebra", new Vector3(x0, y0, z), new Vector3(x0 + 4f, y1, z + 0.6f), _white2);
            Sign(m, "Prop_StreetSign_Footpath_01", new Vector3(x0 - 0.6f, G + PaveTop, RoadSouth - 0.6f), 180f);
            Sign(m, "Prop_StreetSign_Footpath_01", new Vector3(x0 + 4.6f, G + PaveTop, RoadNorth + 0.6f), 0f);
        }
    }

    // a road sign (City pack) on the kerb's edge: only its pole to bump into
    private static void Sign(Transform p, string model, Vector3 at, float yaw)
    {
        var sign = Model(p, City + model + ".prefab", at, yaw, 1.4f, "Sign");
        if (sign == null)
            return;
        foreach (var c in sign.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        TrunkCollider(sign, 0.25f);
    }

    // the north row's buildings' middles (their doors), as Row lays them out from the east end
    private static float[] NorthDoors()
    {
        var widths = NorthRow.Select(k => k == Kind.Block ? BlockLength : TowerWidth).ToArray();
        float stretch = (RoadEast - RoadWest) / widths.Sum(), x = 0f;
        var doors = new List<float>();
        foreach (float w in widths)
        {
            doors.Add(RoadEast - (x + w * stretch * 0.5f));
            x += w * stretch;
        }
        return doors.ToArray();
    }

    // A strip of lawns from `from` to `to` along one axis (z when alongZ, else x), between c0 and c1 across
    // it: cut 3 m wide where a path crosses it to a door (the path paved from p0 to p1 across), and
    // where a parking pocket takes its place. Each piece gets the old metal fence on one side only
    // (the one facing the driveway or road; 0 south, 1 east, 2 north, 3 west), trees and bushes
    // scattered on it, kept off the side next to a building.
    private static void LawnStrip(Transform p, string name, bool alongZ, float from, float to, float c0, float c1, float p0, float p1, float[] paths,
        int fencedSide, int nearBuilding = -1, (float a, float b)? parking = null)
    {
        const float half = 1.5f;
        var cuts = paths.Where(c => c > from + half && c < to - half).OrderBy(c => c).ToList();
        var pieces = new List<(float a, float b)>();
        float start = from;
        foreach (float c in cuts)
        {
            pieces.Add((start, c - half));
            start = c + half;
        }
        pieces.Add((start, to));
        if (parking.HasValue)
        {
            var (pa, pb) = parking.Value;
            pieces = pieces.SelectMany(q => new[] { (q.a, Mathf.Min(q.b, pa - 0.5f)), (Mathf.Max(q.a, pb + 0.5f), q.b) }).Where(q => q.Item2 - q.Item1 > 0f).ToList();
            ParkingPocket(p, $"{name}_Parking", alongZ, pa, pb, c0, c1);
        }
        int n = 0;
        foreach (var (a, b) in pieces)
        {
            if (b - a < 2.5f)
                continue;
            var rect = alongZ ? new Rect(c0, a, c1 - c0, b - a) : new Rect(a, c0, b - a, c1 - c0);
            FencedLawn(p, $"{name}_{n}", rect.xMin, rect.yMin, rect.xMax, rect.yMax, fencedSide);
            Plant(p, rect, nearBuilding);
            n++;
        }
        foreach (float c in cuts)
        {
            if (alongZ)
                Pavement(p, $"{name}_Path", Mathf.Min(p0, p1), c - half, Mathf.Max(p0, p1), c + half, "NS");
            else
                Pavement(p, $"{name}_Path", c - half, Mathf.Min(p0, p1), c + half, Mathf.Max(p0, p1), "EW");
        }
    }

    // trees and bushes scattered over a lawn (x, z rect), none closer than 4.5 m to another tree,
    // none in the 3 m next to a building's side; a lawn too narrow for a crown gets bushes only
    private static void Plant(Transform p, Rect lawn, int nearBuilding)
    {
        var inner = new Rect(lawn.xMin + 1.4f, lawn.yMin + 1.4f, lawn.width - 2.8f, lawn.height - 2.8f);
        if (nearBuilding == 0) { inner.yMin = Mathf.Max(inner.yMin, lawn.yMin + 3f); }
        if (nearBuilding == 2) { inner.yMax = Mathf.Min(inner.yMax, lawn.yMax - 3f); }
        if (nearBuilding == 1) { inner.xMax = Mathf.Min(inner.xMax, lawn.xMax - 3f); }
        if (nearBuilding == 3) { inner.xMin = Mathf.Max(inner.xMin, lawn.xMin + 3f); }
        float Rand(float a, float b) => a + (float)_random.NextDouble() * (b - a);
        var trees = new List<Vector2>();
        if (inner.width > 0.5f && inner.height > 0.5f)
        {
            int want = Mathf.Max(1, Mathf.RoundToInt(lawn.width * lawn.height / 70f));
            for (int tries = 0; tries < want * 12 && trees.Count < want; tries++)
            {
                var at = new Vector2(Rand(inner.xMin, inner.xMax), Rand(inner.yMin, inner.yMax));
                if (trees.All(t => (t - at).sqrMagnitude > 4.5f * 4.5f))
                    trees.Add(at);
            }
            foreach (var t in trees)
                YardTree(p, new Vector3(t.x, G, t.y), Rand(0f, 360f), Rand(1.8f, 2.6f));
        }
        // bushes: a few, anywhere on the lawn but off the trees' trunks
        var shrubs = new[] { "Bush_04", "Bush_07", "Bush_10", "Bush_13" };
        int bushes = Mathf.Clamp(Mathf.RoundToInt(lawn.width * lawn.height / 45f), 1, 6);
        for (int i = 0; i < bushes; i++)
        {
            var at = new Vector2(Rand(lawn.xMin + 0.9f, lawn.xMax - 0.9f), Rand(lawn.yMin + 0.9f, lawn.yMax - 0.9f));
            if (trees.Any(t => (t - at).sqrMagnitude < 2.2f * 2.2f))
                continue;
            Prop(p, Nature + shrubs[_random.Next(shrubs.Length)] + ".prefab", new Vector3(at.x, G, at.y), Rand(0f, 360f), Rand(1.4f, 2.1f), false, _random.Next(3) == 0 ? _lightGray : _white2);
        }
    }

    // a parking pocket where a lawn would be: asphalt and white bay lines across it, every 3.2 m
    private static void ParkingPocket(Transform p, string name, bool alongZ, float a, float b, float c0, float c1)
    {
        float y = G + 0.025f;
        var rect = alongZ ? new Rect(c0, a, c1 - c0, b - a) : new Rect(a, c0, b - a, c1 - c0);
        Box(p, name, new Vector3(rect.xMin, G, rect.yMin), new Vector3(rect.xMax, y, rect.yMax), _gray);
        for (float t = a; t <= b + 0.01f; t += 3.2f)
        {
            if (alongZ)
                Box(p, name + "_Line", new Vector3(rect.xMin, y, t - 0.08f), new Vector3(rect.xMax, y + 0.01f, t + 0.08f), _white2);
            else
                Box(p, name + "_Line", new Vector3(t - 0.08f, y, rect.yMin), new Vector3(t + 0.08f, y + 0.01f, rect.yMax), _white2);
        }
    }

    // A parked car of the time: scaled to its real length (kid-sized), stood on its wheels, centred on
    // the spot; its windows dark, the rest in the game's greys; a box to bump into.
    private static void ParkCar(Transform p, Vector3 at, float yaw, int which)
    {
        var (path, length, hide) = Cars[which % Cars.Length];
        var car = Place(p, path, at, yaw, null);
        if (car == null)
            return;
        string tag = "Car_" + System.IO.Path.GetFileNameWithoutExtension(path);
        foreach (var r in car.GetComponentsInChildren<Renderer>(true))
        {
            if (hide != null && r.sharedMaterials.Any(m => m != null && m.name.ToLowerInvariant().Contains(hide)))
            {
                r.gameObject.SetActive(false);
                continue;
            }
            r.sharedMaterials = r.sharedMaterials.Select(m =>
            {
                if (m == null)
                    return _gray;
                string n = m.name.ToLowerInvariant();
                return n.Contains("window") || n.Contains("glass") || m.color.a < 0.95f ? _ink : GrayCopy(m, tag);
            }).ToArray();
        }
        var b = Bounds(car);
        float now = Mathf.Max(b.size.x, b.size.z);
        if (now > 0.01f)
            car.transform.localScale *= length * 1.6f / now;
        b = Bounds(car);
        var spot = p.TransformPoint(at);
        car.transform.position += new Vector3(spot.x - b.center.x, spot.y - b.min.y, spot.z - b.center.z);
        BoxCollider(car);
    }

    // a bin site: a concrete pad, the yard's dumpsters (Chapter 02's), bags by them
    private static void BinSite(Transform p, Vector3 at, float yaw, int bins)
    {
        var site = Group(p, "BinSite", at, yaw);
        const float width = 2.6f;
        float half = bins * width * 0.5f + 0.4f;
        LBox(site, "Pad", new Vector3(-half, 0f, -1.1f), new Vector3(half, 0.08f, 1.1f), _stuccoDark);
        for (int i = 0; i < bins; i++)
            Prop(site, Models + "TrashBin/model.fbx", new Vector3(-half + 0.4f + width * (i + 0.5f), 0.08f, 0f), 0f, 1.19f, true, _lightGray);
        Prop(site, City + "Prop_TrashBag_02.prefab", new Vector3(half + 0.5f, 0f, 0.3f), 40f, 1.6f, false, _lightGray);
        Prop(site, City + "Prop_TrashBag_01.prefab", new Vector3(half + 0.6f, 0f, -0.6f), 110f, 1.4f, false, _ink);
    }

    // The ground takes no shadows - the game's floors stay clean white: every flat surface the
    // builder lays (earth, pavements, roads, driveway, paths, parking, kerbs, pads, road marks) and the
    // old yard's floor.
    private static readonly string[] GroundNames = { "Earth", "Pavement", "Road", "Driveway", "Kerb", "Pad", "Parking", "Zebra", "Centre_Line", "Edge_Line", "Stop_Line" };

    // byName: the builder's own surfaces, known by name; otherwise (the copied yard) only its floor slab
    private static void NoShadowsOnTheGround(Transform root, bool byName)
    {
        if (root == null)
            return;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var b = r.bounds;
            var parent = r.transform.parent;
            bool paving = parent != null && (parent.name.StartsWith("Pavement") || parent.name.Contains("_Path"));
            bool named = byName && (paving || GroundNames.Any(n => r.name.StartsWith(n)) || r.name.Contains("_Path") || r.name.Contains("Parking"));
            // the copied yard's floor is one wide, flat slab with its top on the ground
            bool slab = b.size.y < 1.1f && b.size.x > 10f && b.size.z > 10f && b.max.y <= G + 0.05f;
            if (named || slab)
                r.receiveShadows = false;
        }
    }

    // empty markers along the way, for events to hang on later
    private static void MarkRoute(Transform p)
    {
        var points = new[] { new Vector3(31.9f, G, -50f), new Vector3(32f, G, -30f), new Vector3(32f, G, -5f), new Vector3(32f, G, 15f),
                             new Vector3(32f, G, 29f), new Vector3(42f, G, 29f), new Vector3(52f, G, 29f), new Vector3(62f, G, 31f) };
        for (int i = 0; i < points.Length; i++)
        {
            var go = new GameObject($"Point_{i + 1:00}");
            go.transform.SetParent(p, false);
            go.transform.position = points[i];
        }
    }

    // ── The kiosk ─────────────────────────────────────────────────────────────
    // Its own frame: x across the front (0 to KW), the front at z = 0 facing -z of the frame (turned to
    // face the road), the inside from z = 0 to KD, y up from the pad.

    private static void BuildKiosk(Transform env)
    {
        var k = Group(env, "Kiosk", KioskCentre, 0f);
        // the model, without its painted shelves of goods (the real ones go inside), with colliders
        Model(k, KioskModel, Vector3.zero, 0f, KioskScale, "Kiosk", meshColliders: true, hide: m => m == "vitea");
        // the inside's frame: x across from the kiosk's right (seen from the road), z back from the glass
        var inside = Group(k, "Interior", new Vector3(KW * 0.5f, 0f, 3.9f), 180f);
        KioskInside(Group(inside, "Inside"));
        KioskOutside(Group(inside, "Outside"));
        KioskHatch(inside);
    }

    private static void KioskInside(Transform i)
    {
        LBox(i, "Floor", new Vector3(0.12f, 0.1f, 0.12f), new Vector3(KW - 0.12f, 0.16f, KD - 0.12f), _gray, collider: false);
        LBox(i, "Ceiling", new Vector3(0.12f, KH - 0.1f, 0.12f), new Vector3(KW - 0.12f, KH, KD - 0.12f), _white, collider: false);
        LBox(i, "Lamp_Tube", new Vector3(1.5f, KH - 0.2f, 1.9f), new Vector3(5.5f, KH - 0.12f, 2.1f), _lamp, collider: false);

        // the display behind the front glass, both sides of the hatch: three shelves of goods facing out
        foreach (var (x0, x1) in new[] { (0.22f, HatchX0 - 0.1f), (HatchX1 + 0.1f, KW - 0.22f) })
        {
            LBox(i, "Display_Back", new Vector3(x0, Sill + 0.06f, 0.56f), new Vector3(x1, WindowTop - 0.1f, 0.6f), _glow, collider: false);
            int row = 0;
            foreach (float y in new[] { Sill + 0.08f, 2.15f, 2.85f, 3.55f })
            {
                LBox(i, "Display_Shelf", new Vector3(x0, y - 0.04f, 0.12f), new Vector3(x1, y, 0.56f), _white2, collider: false);
                LBox(i, "Display_Shelf_Edge", new Vector3(x0, y - 0.04f, 0.115f), new Vector3(x1, y, 0.12f), _ink, collider: false);
                Goods(i, x0 + 0.04f, x1 - 0.04f, y, 0.34f, 0.4f, row == 0 ? 0 : row == 1 ? 4 : row == 2 ? 1 : 2, row == 0 ? 0.42f : 0.5f);
                PriceTags(i, x0, x1, y, 0.12f, 0.75f);
                row++;
            }
        }

        // the counter behind the hatch, and what's on it
        LBox(i, "Counter", new Vector3(0.2f, 0.16f, 0.62f), new Vector3(KW - 0.2f, 1.4f, 1.3f), _white2, collider: false);
        LBox(i, "Counter_Top", new Vector3(0.15f, 1.4f, 0.6f), new Vector3(KW - 0.15f, 1.47f, 1.36f), _lightGray, collider: false);
        float top = 1.47f;
        Cyl(i, "Saucer", new Vector3(KW * 0.5f, top, 0.8f), new Vector3(KW * 0.5f, top + 0.03f, 0.8f), 0.14f, _white, collider: false);
        foreach (var (x, z) in new[] { (KW * 0.5f - 0.05f, 0.78f), (KW * 0.5f + 0.05f, 0.83f), (KW * 0.5f, 0.74f) })
            Cyl(i, "Coin", new Vector3(x, top + 0.03f, z), new Vector3(x, top + 0.045f, z), 0.035f, _gray, collider: false);
        CashRegister(Group(i, "CashRegister", new Vector3(6.1f, top, 0.95f), 0f));
        Scales(Group(i, "Scales", new Vector3(2.1f, top, 0.95f), 0f));
        Abacus(Group(i, "Abacus", new Vector3(7.3f, top, 0.95f), 0f));
        LBox(i, "Calculator", new Vector3(4.82f, top, 0.7f), new Vector3(5.08f, top + 0.04f, 1.0f), _gray, collider: false);
        LBox(i, "Calculator_Screen", new Vector3(4.85f, top + 0.04f, 0.92f), new Vector3(5.05f, top + 0.045f, 0.98f), _ink, collider: false);
        LBox(i, "Notebook", new Vector3(0.9f, top, 0.72f), new Vector3(1.4f, top + 0.03f, 1.1f), _white, collider: false);
        LBox(i, "Pen", new Vector3(1.45f, top, 0.8f), new Vector3(1.47f, top + 0.02f, 1.05f), _ink, collider: false);
        Prop(i, Models + "old_tea_cup.glb", new Vector3(1.75f, top, 1.15f), 30f, 1.6f, false, _white);
        for (int n = 0; n < 3; n++)
            Prop(i, Models + "bread_game-ready.glb", new Vector3(0.45f + n * 0.12f, top + n * 0.02f, 1.0f), 80f + n * 7f, 1.7f, false, _white2, groundIt: false);

        // the seller: one of the game's faceless grown-ups, behind the counter facing the hatch
        var seller = Prop(i, Prefabs + "[Interactable]Faceless_Character.prefab", new Vector3(KW * 0.5f, 0.16f, 2.6f), 180f, 1f, false, null);
        var fc = seller != null ? seller.GetComponentInChildren<FacelessCharacter>() : null;
        if (fc != null)
        {
            var so = new SerializedObject(fc);
            so.FindProperty("_canInteract").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // the back wall: shelves floor to ceiling, full
        LBox(i, "Shelving_Back", new Vector3(0.3f, 0.16f, KD - 0.4f), new Vector3(KW - 0.3f, 5.0f, KD - 0.34f), _white2, collider: false);
        float bays = (KW - 0.6f) / 3f;
        var bayEdges = new[] { 0.3f, 0.3f + bays, 0.3f + 2f * bays, KW - 0.35f };
        foreach (float x in bayEdges)
            LBox(i, "Shelving_Upright", new Vector3(x, 0.16f, KD - 1.05f), new Vector3(x + 0.05f, 5.0f, KD - 0.4f), _white2, collider: false);
        var rows = new (float y, int kind, float h)[] { (0.55f, 5, 0.55f), (1.2f, 2, 0.5f), (1.85f, 3, 0.5f), (2.5f, 1, 0.5f), (3.15f, 0, 0.42f), (3.8f, 1, 0.5f), (4.45f, 2, 0.45f) };
        foreach (var (y, kind, h) in rows)
        {
            LBox(i, "Shelf", new Vector3(0.3f, y - 0.04f, KD - 1.05f), new Vector3(KW - 0.3f, y, KD - 0.4f), _white2, collider: false);
            LBox(i, "Shelf_Edge", new Vector3(0.3f, y - 0.04f, KD - 1.055f), new Vector3(KW - 0.3f, y, KD - 1.05f), _ink, collider: false);
            for (int b = 0; b < 3; b++)
            {
                float b0 = bayEdges[b] + 0.05f, b1 = bayEdges[b + 1];
                Goods(i, b0 + 0.04f, b1 - 0.04f, y, KD - 0.73f, 0.55f, kind, h);
                PriceTags(i, b0, b1, y, KD - 1.05f, 1.0f);
            }
        }

        // the fridge with the radio on it, crates of potatoes and apples by the door, a heater, a calendar
        Prop(i, Food + "Prop_Fridge_01.prefab", new Vector3(0.75f, 0.16f, 2.4f), 90f, 1.2f, false, _white2);
        Prop(i, Survival + "Radio_01.prefab", new Vector3(0.75f, 2.96f, 2.4f), 90f, 1.4f, false, _gray);
        foreach (var (z, item) in new[] { (1.65f, "Food_Potato"), (2.75f, "Food_Apple") })
        {
            var crate = Prop(i, Farm + "Prop_WoodenCrates_01.prefab", new Vector3(KW - 0.75f, 0.16f, z), 90f, 0.85f, false, _gray);
            if (crate == null)
                continue;
            float cy = i.InverseTransformPoint(Bounds(crate).max).y;
            for (int n = 0; n < 6; n++)
                Prop(i, Food + item + ".prefab", new Vector3(KW - 0.95f + (n % 3) * 0.2f, cy - 0.05f, z - 0.2f + (n / 3) * 0.35f), n * 50f, 1.6f, false, item == "Food_Potato" ? _lightGray : _white2, groundIt: false);
        }
        Prop(i, Food + "Prop_Heater.prefab", new Vector3(2.2f, 0.16f, 3.6f), 200f, 1.2f, false, _gray);
        var cal = Group(i, "Calendar", new Vector3(KW - 0.05f, 2.9f, 3.6f), 90f);
        LBox(cal, "Paper", new Vector3(-0.35f, -0.45f, -0.01f), new Vector3(0.35f, 0.45f, 0f), _white, collider: false);
    }

    private static void CashRegister(Transform c)
    {
        LBox(c, "Base", new Vector3(-0.4f, 0f, -0.3f), new Vector3(0.4f, 0.25f, 0.28f), _lightGray, collider: false);
        LBox(c, "Drawer_Line", new Vector3(-0.4f, 0.04f, -0.305f), new Vector3(0.4f, 0.06f, -0.3f), _ink, collider: false);
        LBox(c, "Keys_Panel", new Vector3(-0.36f, 0.25f, -0.26f), new Vector3(0.36f, 0.33f, 0.06f), _white2, collider: false);
        for (int r = 0; r < 3; r++)
            for (int q = 0; q < 5; q++)
                LBox(c, "Key", new Vector3(-0.3f + q * 0.12f, 0.33f, -0.22f + r * 0.09f), new Vector3(-0.23f + q * 0.12f, 0.36f, -0.16f + r * 0.09f), r == 0 && q == 4 ? _gray : _ink, collider: false);
        LBox(c, "Tower", new Vector3(-0.2f, 0.25f, 0.08f), new Vector3(0.2f, 0.62f, 0.26f), _gray, collider: false);
        LBox(c, "Display", new Vector3(-0.16f, 0.48f, 0.075f), new Vector3(0.16f, 0.58f, 0.08f), _ink, collider: false);
        Cyl(c, "Paper_Roll", new Vector3(-0.3f, 0.25f, 0.18f), new Vector3(-0.3f, 0.33f, 0.18f), 0.06f, _white, collider: false);
    }

    private static void Scales(Transform s)
    {
        LBox(s, "Base", new Vector3(-0.32f, 0f, -0.28f), new Vector3(0.32f, 0.14f, 0.28f), _white2, collider: false);
        LBox(s, "Dial_Housing", new Vector3(-0.26f, 0.14f, 0.1f), new Vector3(0.26f, 0.66f, 0.24f), _white2, collider: false);
        Cyl(s, "Dial", new Vector3(0f, 0.42f, 0.085f), new Vector3(0f, 0.42f, 0.1f), 0.2f, _white, collider: false);
        LBox(s, "Needle", new Vector3(-0.01f, 0.42f, 0.075f), new Vector3(0.01f, 0.58f, 0.085f), _ink, collider: false);
        for (int t = 0; t < 7; t++)
        {
            float a = Mathf.Deg2Rad * (-60f + t * 20f);
            var c = new Vector3(Mathf.Sin(a) * 0.17f, 0.42f + Mathf.Cos(a) * 0.17f, 0.08f);
            LBox(s, "Tick", c - new Vector3(0.008f, 0.008f, 0.004f), c + new Vector3(0.008f, 0.008f, 0.004f), _ink, collider: false);
        }
        Cyl(s, "Pan", new Vector3(0f, 0.14f, -0.08f), new Vector3(0f, 0.18f, -0.08f), 0.24f, _gray, collider: false);
        Cyl(s, "Weight", new Vector3(0.1f, 0.18f, -0.08f), new Vector3(0.1f, 0.28f, -0.08f), 0.05f, _ink, collider: false);
    }

    // a Russian abacus lying flat: a frame, rods across it, beads
    private static void Abacus(Transform a)
    {
        const float w = 0.6f, d = 0.42f;
        LBox(a, "Frame_N", new Vector3(-w * 0.5f, 0f, d * 0.5f - 0.03f), new Vector3(w * 0.5f, 0.05f, d * 0.5f), _gray, collider: false);
        LBox(a, "Frame_S", new Vector3(-w * 0.5f, 0f, -d * 0.5f), new Vector3(w * 0.5f, 0.05f, -d * 0.5f + 0.03f), _gray, collider: false);
        LBox(a, "Frame_W", new Vector3(-w * 0.5f, 0f, -d * 0.5f), new Vector3(-w * 0.5f + 0.03f, 0.05f, d * 0.5f), _gray, collider: false);
        LBox(a, "Frame_E", new Vector3(w * 0.5f - 0.03f, 0f, -d * 0.5f), new Vector3(w * 0.5f, 0.05f, d * 0.5f), _gray, collider: false);
        for (int r = 0; r < 6; r++)
        {
            float z = -d * 0.5f + 0.07f + r * 0.056f;
            LBox(a, "Rod", new Vector3(-w * 0.5f, 0.022f, z - 0.004f), new Vector3(w * 0.5f, 0.03f, z + 0.004f), _ink, collider: false);
            int shift = (r * 3) % 4;
            for (int b = 0; b < 6; b++)
            {
                float x = -w * 0.5f + 0.07f + b * 0.045f + (b >= 3 ? 0.14f + shift * 0.03f : 0f);
                LBox(a, "Bead", new Vector3(x - 0.02f, 0.008f, z - 0.022f), new Vector3(x + 0.02f, 0.045f, z + 0.022f), b == 2 || b == 3 ? _ink : _white, collider: false);
            }
        }
    }

    private static void KioskOutside(Transform o)
    {
        // the ice-cream freezer in front, a cat asleep on it
        LBox(o, "Freezer", new Vector3(0.25f, 0.1f, -1.25f), new Vector3(2.05f, 1.15f, -0.2f), _white);
        LBox(o, "Freezer_Lid", new Vector3(0.2f, 1.15f, -1.3f), new Vector3(2.1f, 1.25f, -0.15f), _lightGray);
        LBox(o, "Freezer_Handle", new Vector3(0.9f, 1.05f, -1.32f), new Vector3(1.4f, 1.12f, -1.27f), _ink, collider: false);
        LBox(o, "Freezer_Base", new Vector3(0.25f, 0.1f, -1.27f), new Vector3(2.05f, 0.22f, -1.25f), _ink, collider: false);
        Prop(o, "Assets/PolyArt/Animals/Kittens/Prefabs/LowPoly_Kitten_Siamese.prefab", new Vector3(1.6f, 1.25f, -0.7f), 250f, 3.2f, false, _white2, groundIt: false);

        // empty-bottle crates by the side door, cardboard boxes round the back
        BottleCrates(o, new Vector3(KW + 0.9f, 0f, 1.2f), 3);
        BottleCrates(o, new Vector3(KW + 0.9f, 0f, 2.05f), 2);
        Prop(o, Models + "carton_box_05_closed.glb", new Vector3(KW + 0.9f, 0f, 4.5f), 20f, 0.55f, true, _white2);
        Prop(o, Models + "carton_box_05_closed.glb", new Vector3(KW + 0.8f, 0.58f, 4.6f), 70f, 0.45f, false, _white2, groundIt: false);

        // the left side: a pay phone
        var left = Group(o, "LeftSide", new Vector3(-0.35f, 0f, 1.5f), -90f);
        LBox(left, "Phone_Box", new Vector3(1.3f, 1.55f, 0f), new Vector3(1.8f, 2.4f, 0.3f), _lightGray);
        LBox(left, "Phone_Hood", new Vector3(1.2f, 2.4f, 0f), new Vector3(1.9f, 2.5f, 0.42f), _gray, collider: false);
        LBox(left, "Phone_Handset", new Vector3(1.32f, 1.75f, 0.3f), new Vector3(1.4f, 2.2f, 0.36f), _ink, collider: false);
        LBox(left, "Phone_Dial", new Vector3(1.48f, 1.9f, 0.3f), new Vector3(1.72f, 2.14f, 0.32f), _white, collider: false);
        LBox(left, "Phone_Cord", new Vector3(1.35f, 1.62f, 0.32f), new Vector3(1.37f, 1.75f, 0.34f), _ink, collider: false);
    }

    private static void BottleCrates(Transform o, Vector3 at, int stack)
    {
        var c = Group(o, "BottleCrates", at, 0f);
        const float w = 0.95f, d = 0.7f, h = 0.36f;
        for (int s = 0; s < stack; s++)
        {
            float y = s * h;
            LBox(c, "Crate_Bottom", new Vector3(-w * 0.5f, y, -d * 0.5f), new Vector3(w * 0.5f, y + 0.04f, d * 0.5f), _gray, collider: false);
            LBox(c, "Crate_N", new Vector3(-w * 0.5f, y, d * 0.5f - 0.04f), new Vector3(w * 0.5f, y + h, d * 0.5f), _gray, collider: false);
            LBox(c, "Crate_S", new Vector3(-w * 0.5f, y, -d * 0.5f), new Vector3(w * 0.5f, y + h, -d * 0.5f + 0.04f), _gray, collider: false);
            LBox(c, "Crate_W", new Vector3(-w * 0.5f, y, -d * 0.5f), new Vector3(-w * 0.5f + 0.04f, y + h, d * 0.5f), _gray, collider: false);
            LBox(c, "Crate_E", new Vector3(w * 0.5f - 0.04f, y, -d * 0.5f), new Vector3(w * 0.5f, y + h, d * 0.5f), _gray, collider: false);
        }
        float top = (stack - 1) * h + 0.04f;
        for (int r = 0; r < 3; r++)
            for (int q = 0; q < 4; q++)
                ModelItem(c, Survival + $"GlassBottle_0{1 + (r + q) % 3}.prefab", 0.5f, (r + q) % 3 == 0 ? _ink : _lightGray, new Vector3(-0.33f + q * 0.22f, top, -0.2f + r * 0.2f));
        var box = c.gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, stack * h * 0.5f, 0f);
        box.size = new Vector3(w, stack * h, d);
    }

    // the hatch: what the player looks through (Look Closer), for the minigame to come
    private static void KioskHatch(Transform k)
    {
        var hatch = new GameObject("Kiosk_Hatch");
        hatch.transform.SetParent(k, false);
        hatch.transform.localPosition = new Vector3((HatchX0 + HatchX1) * 0.5f, (HatchY0 + HatchY1) * 0.5f, 0f);
        var box = hatch.AddComponent<BoxCollider>();
        box.size = new Vector3(HatchX1 - HatchX0 + 0.1f, HatchY1 - HatchY0 + 0.1f, 0.25f);
        var point = new GameObject("LookPoint");
        point.transform.SetParent(hatch.transform, false);
        point.transform.localPosition = new Vector3(0f, 0.35f, -1.0f);
        point.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
        var look = point.AddComponent<InteractionLookPoint>();
        var so = new SerializedObject(hatch.AddComponent<LookCloserInteractableBase>());
        so.FindProperty("<CameraSnapPoint>k__BackingField").objectReferenceValue = look;
        so.FindProperty("_hintLabel").stringValue = "Look";
        so.FindProperty("_hintYOffset").floatValue = 0.6f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ── Goods ────────────────────────────────────────────────────────────────
    // A shelf's row, packed from x0 to x1, standing on y, centred on z. Kinds:
    // 0 bottles and cans, 1 packs and boxes, 2 jars and tins, 3 bread and milk, 4 sweets, 5 heavy things.

    private static void Goods(Transform k, float x0, float x1, float y, float z, float depth, int kind, float maxHeight)
    {
        float cursor = x0;
        int guard = 0;
        while (cursor < x1 - 0.1f && guard++ < 60)
        {
            var item = Item(k, kind, depth, maxHeight);
            if (item == null)
                break;
            var b = Bounds(item);
            if (cursor + b.size.x > x1)
            {
                Object.DestroyImmediate(item);
                break;
            }
            var target = k.TransformPoint(new Vector3(cursor + b.size.x * 0.5f, y, z));
            item.transform.position += new Vector3(target.x - b.center.x, target.y - b.min.y, target.z - b.center.z);
            cursor += b.size.x + 0.02f + (float)_random.NextDouble() * 0.03f;
        }
    }

    private static GameObject Item(Transform k, int kind, float depth, float maxHeight)
    {
        int pick = _random.Next(100);
        Material Tone(params Material[] m) => m[_random.Next(m.Length)];
        switch (kind)
        {
            case 0:   // lemonade, kefir, water, cans
                if (pick < 45)
                    return ModelItem(k, Survival + $"GlassBottle_0{1 + _random.Next(5)}.prefab", maxHeight, Tone(_lightGray, _gray, _ink));
                if (pick < 70)
                    return ModelItem(k, Survival + $"WaterBottle_0{1 + _random.Next(2)}.prefab", maxHeight * 0.85f, Tone(_white, _lightGray));
                return ModelItem(k, Survival + "SodaCan.prefab", Mathf.Min(0.24f, maxHeight), Tone(_gray, _ink, _lightGray));
            case 1:   // tea, salt, sugar, buckwheat: packs with a stripe
                bool dark = _random.Next(3) == 0;
                return Pack(k, 0.18f + (float)_random.NextDouble() * 0.14f, Mathf.Min(0.28f + (float)_random.NextDouble() * 0.16f, maxHeight), Mathf.Min(depth, 0.12f + (float)_random.NextDouble() * 0.1f),
                    dark ? Tone(_gray, _ink) : Tone(_white, _white2, _lightGray), dark ? _white : Tone(_ink, _gray));
            case 2:   // jars of jam and pickles, tins of fish and condensed milk
                if (pick < 40)
                {
                    var jar = Group(k, "Jar");
                    Cyl(jar, "Glass", Vector3.zero, new Vector3(0f, 0.24f, 0f), 0.11f, Tone(_white, _white2), collider: false);
                    Cyl(jar, "Lid", new Vector3(0f, 0.24f, 0f), new Vector3(0f, 0.28f, 0f), 0.1f, _ink, collider: false);
                    Cyl(jar, "Label", new Vector3(0f, 0.07f, 0f), new Vector3(0f, 0.15f, 0f), 0.113f, Tone(_gray, _lightGray), collider: false);
                    return jar.gameObject;
                }
                var tins = Group(k, "Tins");
                for (int n = 0; n < 3; n++)
                    ModelItem(tins, Survival + $"CannedFood_0{1 + _random.Next(5)}.prefab", 0.12f, n % 2 == 0 ? _gray : _lightGray, new Vector3(0f, n * 0.125f, 0f));
                return tins.gameObject;
            case 3:   // bread, milk, cheese, sausage, eggs
                if (pick < 35)
                    return Prop(k, Models + "bread_game-ready.glb", Vector3.zero, 90f, 1.7f, false, _white2, groundIt: false);
                var food = new[] { ("Food_Milk Bottle", _white), ("Food_Cheese", _white2), ("Food_Susage", _lightGray), ("Food_Bread", _white2), ("Food_Egg", _white) }[_random.Next(5)];
                return Prop(k, Food + food.Item1 + ".prefab", Vector3.zero, 0f, 1.6f, false, food.Item2, groundIt: false);
            case 4:   // chocolate bars and sweets, in little stacks
                var bars = Group(k, "Bars");
                int count = 2 + _random.Next(4);
                for (int n = 0; n < count; n++)
                    LBox(bars, "Bar", new Vector3(-0.14f, n * 0.035f, -0.05f), new Vector3(0.14f, n * 0.035f + 0.03f, 0.05f), n % 2 == 0 ? Tone(_ink, _gray) : Tone(_white, _white2), collider: false);
                return bars.gameObject;
            default:  // sunflower oil, sacks of flour and sugar, egg trays
                if (pick < 35)
                    return Prop(k, Food + "Food_Oil.prefab", Vector3.zero, 0f, 1.8f, false, _lightGray, groundIt: false);
                if (pick < 75)
                    return ModelItem(k, Farm + $"Prop_FoodSack_0{1 + _random.Next(4)}.prefab", maxHeight * 0.9f, Tone(_white, _white2));
                var tray = Group(k, "EggTray");
                for (int n = 0; n < 3; n++)
                    LBox(tray, "Tray", new Vector3(-0.17f, n * 0.09f, -0.17f), new Vector3(0.17f, n * 0.09f + 0.08f, 0.17f), _white2, collider: false);
                return tray.gameObject;
        }
    }

    // a model scaled to a height, in one of the game's materials, without colliders
    private static GameObject ModelItem(Transform parent, string path, float height, Material tint, Vector3 at = default)
    {
        var go = Place(parent, path, at, _random.Next(360), tint);
        if (go == null)
            return null;
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        float h = Bounds(go).size.y;
        if (h > 0.001f)
            go.transform.localScale *= height / h;
        var b = Bounds(go);
        go.transform.position += Vector3.up * (parent.TransformPoint(at).y - b.min.y);
        return go;
    }

    private static GameObject Pack(Transform k, float w, float h, float d, Material body, Material stripe)
    {
        var pack = Group(k, "Pack");
        LBox(pack, "Box", new Vector3(-w * 0.5f, 0f, -d * 0.5f), new Vector3(w * 0.5f, h, d * 0.5f), body, collider: false);
        LBox(pack, "Stripe", new Vector3(-w * 0.5f, h * 0.62f, -d * 0.5f - 0.005f), new Vector3(w * 0.5f, h * 0.74f, -d * 0.5f), stripe, collider: false);
        return pack.gameObject;
    }

    // blank price cards on a shelf's front edge
    private static void PriceTags(Transform k, float x0, float x1, float y, float zFront, float every)
    {
        for (float x = x0 + every * 0.5f; x < x1 - 0.1f; x += every)
            LBox(k, "PriceTag", new Vector3(x - 0.1f, y - 0.15f, zFront - 0.012f), new Vector3(x + 0.1f, y - 0.03f, zFront - 0.002f), _white, collider: false);
    }

    // ── Pieces ────────────────────────────────────────────────────────────────

    // A block's face in Chapter 02's style: stucco with a plinth, bands between the storeys, a heavy
    // cornice, Pandazole windows (some lit), entrances with a canopy, a door and a lamp. Its frame: x
    // along it (0 to length), the face at z = 0 looking out along +z, the wall a metre deep behind.
    // Openings: (x0, x1, top). Without a body it only dresses an existing wall.
    private static Transform Facade(Transform parent, string name, Vector3 origin, float yaw, float length, int storeys,
        bool body = true, float[] entrances = null, (float x0, float x1, float top)[] openings = null)
    {
        entrances ??= new float[0];
        openings ??= new (float, float, float)[0];
        var f = Group(parent, name, origin, yaw);
        float height = 2.2f + storeys * Storey;
        if (body)
        {
            float cursor = 0f;
            foreach (var o in openings.OrderBy(o => o.x0))
            {
                if (o.x0 > cursor)
                    WallPiece(f, cursor, o.x0, height);
                LBox(f, "Lintel", new Vector3(o.x0, o.top, -1f), new Vector3(o.x1, height, 0f), _stucco);
                cursor = o.x1;
            }
            if (cursor < length)
                WallPiece(f, cursor, length, height);
        }
        else
        {
            float cursor = 0f;
            foreach (var o in openings.OrderBy(o => o.x0))
            {
                if (o.x0 > cursor)
                    LBox(f, "Plinth", new Vector3(cursor, 0f, 0f), new Vector3(o.x0, 0.7f, 0.12f), _stuccoDark, collider: false);
                cursor = o.x1;
            }
            if (cursor < length)
                LBox(f, "Plinth", new Vector3(cursor, 0f, 0f), new Vector3(length, 0.7f, 0.12f), _stuccoDark, collider: false);
        }
        for (int s = 1; s < storeys; s++)
            LBox(f, "Band", new Vector3(0f, 2.2f + s * Storey - 0.25f, 0f), new Vector3(length, 2.2f + s * Storey + 0.25f, 0.5f), _lightGray, collider: false);
        LBox(f, "Cornice", new Vector3(0f, height - 0.5f, -1f), new Vector3(length, height + 0.5f, 0.5f), _lightGray, collider: false);

        int n = 0;
        for (float x = 3.5f; x < length - 2.4f; x += 6f, n++)
        {
            if (openings.Any(o => x > o.x0 - 3f && x < o.x1 + 3f))
                continue;
            for (int s = 0; s < storeys; s++)
            {
                if (s == 0 && entrances.Any(e => Mathf.Abs(e - x) < 3.5f))
                    continue;
                bool wide = (n + s) % 2 == 0;
                string model = s == 0 ? "Prop_BuildingWindow_04" : wide ? "Prop_BuildingWindow_08" : "Prop_BuildingWindow_09";
                float scale = s == 0 ? 1.63f : wide ? 1.55f : 1.99f;
                Window(f, model, scale, new Vector3(x, 5.9f + s * Storey, 0f));
            }
        }
        foreach (float e in entrances)
            Entrance(f, e);
        return f;
    }

    private static void WallPiece(Transform f, float x0, float x1, float height)
    {
        LBox(f, "Wall", new Vector3(x0, 0f, -1f), new Vector3(x1, height, 0f), _stucco);
        LBox(f, "Plinth", new Vector3(x0, 0f, 0f), new Vector3(x1, 0.7f, 0.12f), _stuccoDark, collider: false);
    }

    // a stairwell entrance: steps, a canopy, the door, a lamp over it
    private static void Entrance(Transform f, float x)
    {
        LBox(f, "Steps", new Vector3(x - 2.6f, 0f, 0f), new Vector3(x + 2.6f, 0.2f, 1.6f), _stuccoDark);
        LBox(f, "Canopy", new Vector3(x - 2.8f, 4.1f, 0f), new Vector3(x + 2.8f, 4.4f, 2.2f), _stuccoDark);
        LBox(f, "Lamp", new Vector3(x - 0.3f, 3.95f, 0.6f), new Vector3(x + 0.3f, 4.1f, 1.0f), _lamp, collider: false);
        var door = Place(f, Prefabs + "Double_Door.prefab", new Vector3(x, 0.2f, 0.1f), 0f, null);
        if (door != null)
            door.transform.localScale = new Vector3(0.8f, 0.93f, 1f);
    }

    // a window centred on a spot of a facade's face, standing out of it, in the game's light gray
    private static void Window(Transform f, string model, float scale, Vector3 centre)
    {
        var go = Place(f, City + model + ".prefab", Vector3.zero, 0f, _lightGray);
        if (go == null)
            return;
        go.transform.localScale = Vector3.one * scale;
        var b = Bounds(go);
        Vector3 lc = f.InverseTransformPoint(b.center);
        float depth = Mathf.Abs(f.InverseTransformVector(b.size).z);
        go.transform.localPosition += new Vector3(centre.x - lc.x, centre.y - lc.y, depth * 0.5f - 0.05f - lc.z);
    }

    // a lawn with the old low metal fence on one side (0 south, 1 east, 2 north, 3 west)
    private static void FencedLawn(Transform parent, string name, float x0, float z0, float x1, float z1, int fencedSide)
    {
        var g = Group(parent, name);
        var sides = new[] { (new Vector3(x0, G, z0), new Vector3(x1, G, z0)), (new Vector3(x1, G, z0), new Vector3(x1, G, z1)),
                            (new Vector3(x1, G, z1), new Vector3(x0, G, z1)), (new Vector3(x0, G, z1), new Vector3(x0, G, z0)) };
        if (fencedSide >= 0 && fencedSide < 4)
            LowFence(g, "Fence", sides[fencedSide].Item1, sides[fencedSide].Item2);
    }

    // a low metal fence (Farm pack) along a line, its sections stretched to fit exactly
    private static void LowFence(Transform parent, string name, Vector3 a, Vector3 b)
    {
        const float section = 2.46f, scale = 0.85f;
        float len = Vector3.Distance(a, b);
        int count = Mathf.Max(1, Mathf.RoundToInt(len / (section * scale)));
        float stretch = len / (count * section * scale);
        var dir = (b - a).normalized;
        float yaw = -Mathf.Atan2(dir.z, dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            var at = a + dir * (len * (i + 0.5f) / count);
            var go = Place(parent, Farm + "Env_MetalFence_01.prefab", parent.InverseTransformPoint(at), yaw, _gray);
            if (go == null)
                continue;
            go.name = name;
            go.transform.localScale = new Vector3(scale * stretch, scale, scale);
            var bnd = Bounds(go);
            go.transform.position += new Vector3(at.x - bnd.center.x, at.y - bnd.min.y, at.z - bnd.center.z);
            if (go.GetComponentInChildren<Collider>() == null)
                go.AddComponent<BoxCollider>();
        }
    }

    // a tall Soviet concrete panel fence between posts, its face to +z of its frame (x along it)
    private static void PanelFence(Transform parent, string name, Vector3 origin, float yaw, float length)
    {
        var f = Group(parent, name, origin, yaw);
        const float h = 3.2f, panel = 4f;
        LBox(f, "Panels", new Vector3(0f, 0f, -0.15f), new Vector3(length, h, 0.15f), _stuccoDark);
        for (float x = 0f; x <= length + 0.01f; x += panel)
            LBox(f, "Post", new Vector3(x - 0.15f, 0f, -0.2f), new Vector3(x + 0.15f, h + 0.25f, 0.2f), _lightGray);
    }

    // The concrete pole model, 2.65 times up: its crossarm reaches out to one side (its own -x), the
    // insulators along it; the numbers are the model's, from its top at 4.84.
    private const float PoleScale = 2.65f;
    private static readonly float[] Insulators = { -0.37f, -0.59f, -0.82f };
    private const float ArmEnd = -0.93f, ArmHeight = 4.3f, InsulatorTop = 4.84f;

    // a pole stood so its arm reaches along a direction
    private static GameObject Pole(Transform parent, Vector3 at, Vector3 armDirection)
    {
        // the model's -x is the arm, so its +x has to point the other way
        float yaw = -Mathf.Atan2(-armDirection.z, -armDirection.x) * Mathf.Rad2Deg;
        var pole = Model(parent, PoleModel, at, yaw, PoleScale, "Pole");
        if (pole != null)
            TrunkCollider(pole, 0.5f);
        return pole;
    }

    // a concrete pole with a Soviet street lamp hanging from the end of its arm, toward yaw
    private static void StreetLamp(Transform parent, Vector3 at, float yaw)
    {
        var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        if (Pole(parent, at, dir) == null)
            return;
        var root = parent.TransformPoint(at);
        var hang = root + dir * (-ArmEnd * PoleScale - 0.15f) + Vector3.up * (ArmHeight * PoleScale);
        var head = Place(parent, LampHeads, parent.InverseTransformPoint(hang), yaw, null);
        if (head == null)
            return;
        // one head of the four, level (the pack shows them tipped up), about a metre and a third long
        var keep = head.transform.GetChild(0);
        foreach (var child in head.transform.Cast<Transform>().Where(c => c != keep).ToList())
            Object.DestroyImmediate(child.gameObject);
        keep.localPosition = Vector3.zero;
        keep.localRotation = Quaternion.Euler(270f, 0f, 0f);
        foreach (var r in head.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = r.sharedMaterials.Select(m => GrayCopy(m, "Lamp")).ToArray();
        float length = Mathf.Max(Bounds(head).size.x, Bounds(head).size.z);
        if (length > 0.01f)
            head.transform.localScale *= 1.3f / length;
        var b = Bounds(head);
        head.transform.position += hang - new Vector3(b.center.x, b.max.y, b.center.z);
    }

    // ── Found models ─────────────────────────────────────────────────────────

    // The khrushchevka model: 12 x 9.05 (its door side +z, its front at z 6.05, its back at -3),
    // its own origin on the ground (a basement below it); and the nine-storey tower model.
    private const float BlockScale = 2.6f, TowerScale = 0.265f;
    private const float BlockLength = 12f * BlockScale, BlockDepth = 9.05f * BlockScale, BlockFront = 6.05f * BlockScale;
    private const float TowerWidth = 104f * TowerScale;
    private enum Kind { Block, Tower }

    // A row of buildings along a line (a frame like Facade's: x along it, the faces out along +z, the
    // buildings behind), end to end with no gaps: each is stretched a little along its length so the
    // row fills its line exactly - no leftover gaps to fence, no fence stubs.
    private static void Row(Transform parent, string name, Vector3 origin, float yaw, float length, params Kind[] items)
    {
        var row = Group(parent, name, origin, yaw);
        float[] widths = items.Select(k => k == Kind.Block ? BlockLength : TowerWidth).ToArray();
        float stretch = length / widths.Sum();
        if (stretch < 0.9f || stretch > 1.15f)
            Debug.LogWarning($"[KioskWalkBuilder] {name}: its buildings stretch by {stretch:0.00} to fill {length:0.0} m.");
        float x = 0f;
        for (int k = 0; k < items.Length; k++)
        {
            float w = widths[k] * stretch;
            if (items[k] == Kind.Block)
                PlaceBlock(row, x + w * 0.5f, stretch);
            else
                PlaceTower(row, x + w * 0.5f, stretch);
            x += w;
        }
    }

    // The old yard's building from outside: the arch khrushchevka (16 x 9.05, its arch 2.4 wide and
    // 1.9 high in the middle) pressed flat against the old wall, stretched to span the yard, its arch
    // over the old yard's passage (x 29.9..33.9, 4.5 high). Mesh colliders, so the arch stays open.
    private static void OldYardFront(Transform p)
    {
        const float height = 2.2f, depth = 0.3f;
        float width = YardEast - YardWest;
        // the model turns its mesh inside, so it's squashed through an upright group around it
        var group = Group(p, "OldYard_Front", new Vector3((YardWest + YardEast) * 0.5f, G, -44.6f), 0f);
        var front = Model(group, ArchBlockModel, Vector3.zero, 0f, 1f, "Khrushchevka", meshColliders: true, groundIt: false);
        if (front == null)
            return;
        // the model's middle on the group's origin, its front face on it
        var b = Bounds(front);
        front.transform.position += new Vector3(group.position.x - b.center.x, 0f, group.position.z - b.max.z);
        group.localScale = new Vector3(width / 16f, height, depth / 9.05f);
    }

    // a khrushchevka centred at x on a row's line, its door side on the line
    private static void PlaceBlock(Transform row, float x, float stretch)
    {
        var block = Model(row, BlockModel, new Vector3(x, 0f, -BlockFront), 0f, BlockScale, "Khrushchevka", groundIt: false);
        if (block == null)
            return;
        block.transform.localScale = Vector3.Scale(block.transform.localScale, new Vector3(stretch, 1f, 1f));
        BoxCollider(block);
    }

    // a tower centred at x on a row's line, its front on the line, standing on its own origin
    private static void PlaceTower(Transform row, float x, float stretch)
    {
        var tower = Model(row, TowerModel, new Vector3(x, 0f, 0f), 0f, TowerScale, "Tower", groundIt: false);
        if (tower == null)
            return;
        tower.transform.localScale = Vector3.Scale(tower.transform.localScale, new Vector3(stretch, 1f, 1f));
        var b = Bounds(tower);
        Vector3 lc = row.InverseTransformPoint(b.center), ls = Abs(row.InverseTransformVector(b.size));
        tower.transform.position += row.TransformVector(new Vector3(x - lc.x, 0f, -(lc.z + ls.z * 0.5f)));
        BoxCollider(tower);
    }

    // a yard tree: Chapter 02's and the dead ones, by turns, all in ink
    private static int _treeTurn;
    private static void YardTree(Transform parent, Vector3 at, float yaw, float scale)
    {
        if (_treeTurn++ % 2 == 0)
        {
            Prop(parent, Tree, at, yaw, scale, true, _ink, trunk: true);
            return;
        }
        var tree = Model(parent, DeadTrees, at, yaw, 1f, "DeadTree", keepChild: _random.Next(6), flat: _ink);
        if (tree == null)
            return;
        float h = Bounds(tree).size.y;
        if (h > 0.01f)
            tree.transform.localScale *= (4.5f * scale) / h;
        var b = Bounds(tree);
        tree.transform.position += Vector3.up * (parent.TransformPoint(at).y - b.min.y);
        TrunkCollider(tree, 0.6f);
    }

    // a downloaded model: scaled, its materials turned to the game's greys (or one flat material),
    // stood on the ground; optionally only one of its top children, some materials hidden, mesh colliders
    private static GameObject Model(Transform parent, string path, Vector3 at, float yaw, float scale, string tag,
        bool meshColliders = false, System.Func<string, bool> hide = null, int keepChild = -1, Material flat = null, bool groundIt = true)
    {
        var go = Place(parent, path, at, yaw, null);
        if (go == null)
            return null;
        if (keepChild >= 0 && go.transform.childCount > 0)
        {
            var keep = go.transform.GetChild(keepChild % go.transform.childCount);
            foreach (var child in go.transform.Cast<Transform>().Where(c => c != keep).ToList())
                Object.DestroyImmediate(child.gameObject);
            // the kept one sits off to the side inside the model; put it on the model's spot
            keep.localPosition = new Vector3(0f, keep.localPosition.y, 0f);
        }
        go.transform.localScale *= scale;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (hide != null && r.sharedMaterials.Any(m => m != null && hide(m.name)))
            {
                r.gameObject.SetActive(false);
                continue;
            }
            r.sharedMaterials = r.sharedMaterials.Select(m => flat != null ? flat : GrayCopy(m, tag)).ToArray();
            var mf = r.GetComponent<MeshFilter>();
            if (meshColliders && mf != null && mf.sharedMesh != null)
                r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
        if (groundIt)
        {
            var b = Bounds(go);
            go.transform.position += Vector3.up * (parent.TransformPoint(at).y - b.min.y);
        }
        return go;
    }

    private static readonly Dictionary<Material, Material> GrayCopies = new();

    // a model's material in the game's greys: its texture desaturated and lifted (as the school's bought-in
    // props), saved into Materials/Chapter03/Models; anything see-through becomes the kiosk's glass
    private static Material GrayCopy(Material original, string tag)
    {
        if (original == null)
            return _lightGray;
        if (GrayCopies.TryGetValue(original, out var cached) && cached != null)
            return cached;
        var color = original.color;
        string lower = original.name.ToLowerInvariant();
        if (color.a < 0.95f || lower.Contains("trans") || lower.Contains("glass"))
            return GrayCopies[original] = _kioskGlass;
        string folder = OwnMats + "Models";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder(OwnMats.TrimEnd('/'), "Models");
        string name = $"Gray_{tag}_{Safe(original.name)}";
        string path = $"{folder}/{name}.mat";
        var gray = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (gray == null)
        {
            gray = new Material(_lightGray) { name = name };
            AssetDatabase.CreateAsset(gray, path);
        }
        float l = color.grayscale + (1f - color.grayscale) * 0.55f;
        gray.SetColor("_BaseColor", new Color(l, l, l, 1f));
        gray.SetTexture("_BaseMap", original.mainTexture is Texture2D texture ? GrayTexture(texture, tag) : null);
        gray.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(gray);
        return GrayCopies[original] = gray;
    }

    private static Texture2D GrayTexture(Texture2D source, string tag)
    {
        string folder = OwnMats + "Models/Textures";
        string path = $"{folder}/Gray_{tag}_{Safe(source.name)}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
            return existing;
        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        var pixels = copy.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            float luminance = pixels[i].r * 0.3f + pixels[i].g * 0.59f + pixels[i].b * 0.11f;
            byte v = (byte)Mathf.Clamp(luminance + (255f - luminance) * 0.55f, 0f, 255f);
            pixels[i] = new Color32(v, v, v, 255);
        }
        copy.SetPixels32(pixels);
        System.IO.Directory.CreateDirectory(folder);
        System.IO.File.WriteAllBytes(path, copy.EncodeToPNG());
        Object.DestroyImmediate(copy);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static string Safe(string name) => new string(name.Trim().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    // a box collider round a model's bounds (models here turn only by quarter turns)
    private static void BoxCollider(GameObject go)
    {
        var b = Bounds(go);
        var box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        box.size = Abs(go.transform.InverseTransformVector(b.size));
    }

    // a thin upright collider for poles and trunks
    private static void TrunkCollider(GameObject go, float width)
    {
        var b = Bounds(go);
        var box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(new Vector3(go.transform.position.x, b.center.y, go.transform.position.z));
        box.size = Abs(go.transform.InverseTransformVector(new Vector3(width, b.size.y, width)));
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static Transform Group(Transform parent, string name) => Group(parent, name, Vector3.zero, 0f);

    private static Transform Group(Transform parent, string name, Vector3 at, float yaw)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        return go.transform;
    }

    // a box between two corners in world space
    private static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, Material material)
    {
        var go = LBox(parent, name, Vector3.zero, max - min, material);
        go.transform.position = (min + max) * 0.5f;
        return go;
    }

    // a box between two corners in the parent's own frame
    private static GameObject LBox(Transform parent, string name, Vector3 min, Vector3 max, Material material, bool collider = true)
    {
        Vector3 size = max - min;
        size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, size);
        var go = pb.gameObject;
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (min + max) * 0.5f;
        Finish(pb, material);
        if (collider)
        {
            var box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
        }
        return go;
    }

    // a cylinder from one point to another in the parent's frame
    private static GameObject Cyl(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material material, bool collider = true, int sides = 10)
    {
        float len = Mathf.Max(Vector3.Distance(a, b), 0.001f);
        var pb = ShapeGenerator.GenerateCylinder(PivotLocation.Center, sides, radius, len, 0);
        var go = pb.gameObject;
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = (a + b) * 0.5f;
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
        Finish(pb, material);
        if (collider)
        {
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = len + radius * 2f;
            c.direction = 1;
        }
        return go;
    }

    private static void Finish(ProBuilderMesh pb, Material material)
    {
        pb.SetMaterial(pb.faces, material);
        pb.ToMesh();
        pb.Refresh();
        // ProBuilder leaves an empty second submesh behind, and the outline would draw on that
        var mesh = pb.GetComponent<MeshFilter>().sharedMesh;
        if (mesh.subMeshCount > 1)
            mesh.subMeshCount = 1;
        GameObjectUtility.SetStaticEditorFlags(pb.gameObject, (StaticEditorFlags)~0);
    }

    // a model or prefab at a spot in the parent's frame, turned by yaw, in one of the game's materials
    private static GameObject Place(Transform parent, string path, Vector3 at, float yaw, Material tint)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning($"[KioskWalkBuilder] Missing {path}.");
            return null;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
        if (tint != null)
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials = Enumerable.Repeat(tint, r.sharedMaterials.Length).ToArray();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, SchoolInteractables.IsInteractable(t.gameObject) || t.GetComponentInParent<Animator>() != null ? 0 : (StaticEditorFlags)~0);
        return go;
    }

    // a prop, scaled, standing on the ground (models' pivots aren't always at their feet), with a box to bump into
    private static GameObject Prop(Transform parent, string path, Vector3 at, float yaw, float scale, bool collider, Material tint, bool trunk = false, bool groundIt = true)
    {
        var go = Place(parent, path, at, yaw, tint);
        if (go == null)
            return null;
        go.transform.localScale = Vector3.Scale(go.transform.localScale, Vector3.one * scale);
        var b = Bounds(go);
        if (groundIt)
            go.transform.position += Vector3.up * (parent.TransformPoint(at).y - b.min.y);
        if (collider && go.GetComponentInChildren<Collider>() == null)
        {
            b = Bounds(go);
            var box = go.AddComponent<BoxCollider>();
            var size = go.transform.InverseTransformVector(trunk ? new Vector3(0.6f, b.size.y, 0.6f) : b.size);
            box.center = go.transform.InverseTransformPoint(b.center);
            box.size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }
        return go;
    }

    private static Bounds Bounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs)
            b.Encapsulate(r.bounds);
        return b;
    }
}
#endif
