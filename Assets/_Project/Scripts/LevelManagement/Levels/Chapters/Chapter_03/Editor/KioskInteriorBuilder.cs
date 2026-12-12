using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// What's inside Chapter 03's kiosk, as seen from the street through the hatch and the windows:
///  - the shelves along the back wall stocked with goods (tins, boxes, bottles, jars, loaves, milk,
///    pumpkins, sacks ...), stacked to fill the tall gaps between them;
///  - goods standing behind the glass, on the counters under the windows;
///  - stock on the floor: crates, barrels and sacks piled high enough to show over the counter;
///  - the granny's corner: her chair and table, a fridge, a cabinet with an old TV, a lamp over her.
///
/// It measures the kiosk as it stands in the scene (its shelves, counters, back wall, the granny),
/// so it follows hand edits to them, and builds only its own object, "Kiosk/Interior" - nothing of
/// the hand-built kiosk or the Payment is touched. Run again after changing the kiosk to refit it.
/// Models come from the Pandazole packs, in the project's white and grey materials; the goods on
/// the shelves that the packs don't have are plain cylinders and boxes. Same layout every run.
/// Run with Chapter_03 open, out of Play mode.
/// </summary>
public static class KioskInteriorBuilder
{
    private const string Home = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Home Interior/Prefabs/";
    private const string Food = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Kitchen Food/Prefabs/";
    private const string Farm = "Assets/Pandazole_Lowpoly_Asset_Bundle/Pandazole Farm Ranch Pack/Prefabs/";

    // this world is built about 1.4 times life size (the granny is 2.5 m tall)
    private const float S = 1.4f;

    private static Material _white, _white2, _light, _gray, _dark;
    private static Mesh _cube, _cylinder, _sphere;
    private static System.Random _random;
    private static int _made, _missing;

    // the kiosk, measured
    private static float _inward;       // +1 or -1 along z: from the hatch towards the back wall
    private static float _floor, _ceiling, _xMin, _xMax, _frontZ, _backZ;

    [MenuItem("Tools/Read of Mask/Build Kiosk Interior (Chapter 03)")]
    private static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[KioskInterior] Leave Play mode first.");
            return;
        }

        var kiosk = FindKiosk();
        if (kiosk == null)
        {
            Debug.LogWarning("[KioskInterior] No 'Kiosk' with a 'Shelves' child in the open scenes - open Chapter_03.");
            return;
        }

        _white = Load("White"); _white2 = Load("White 2"); _light = Load("LightGray"); _gray = Load("Gray"); _dark = Load("DarkGray 6");
        _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        _cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        _sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        _random = new System.Random(3);
        _made = _missing = 0;

        var old = kiosk.Find("Interior");
        if (old != null)
            Undo.DestroyObjectImmediate(old.gameObject);

        // ── measure ──
        var mine = new HashSet<Renderer>();
        var all = kiosk.GetComponentsInChildren<Renderer>(true).Where(r => r.GetComponentInParent<IInteractable>() == null).ToList();
        var counter = all.FirstOrDefault(r => r.name == "Counter");
        var backWall = all.FirstOrDefault(r => r.name == "BackWall");
        // (only shelves deep and long enough to stand things on)
        var shelves = all.Where(r => r.name.StartsWith("Shelf") && r.bounds.size.z >= 0.45f && r.bounds.size.x >= 1.2f)
                         .OrderBy(r => r.bounds.max.y).ToList();
        var sideCounters = all.Where(r => r.name.StartsWith("Counter") && r != counter).ToList();
        var granny = kiosk.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Granny"));
        var fascia = all.FirstOrDefault(r => r.name == "Fascia");
        if (counter == null || backWall == null)
        {
            Debug.LogWarning("[KioskInterior] The kiosk needs a 'Counter' (in its hatch) and a 'BackWall' to measure the room from.");
            return;
        }

        _inward = Mathf.Sign(backWall.bounds.center.z - counter.bounds.center.z);
        _floor = backWall.bounds.min.y;
        _ceiling = fascia != null ? fascia.bounds.min.y : backWall.bounds.max.y;
        _xMin = backWall.bounds.min.x + 0.2f;
        _xMax = backWall.bounds.max.x - 0.2f;
        _frontZ = Edge(counter.bounds, _inward);                                        // the counter's inner edge
        _backZ = shelves.Count > 0 ? shelves.Select(s => Edge(s.bounds, -_inward)).Aggregate((a, b) => _inward > 0 ? Mathf.Min(a, b) : Mathf.Max(a, b))
                                   : Edge(backWall.bounds, -_inward);                    // the shelves' front edge
        Vector3 grannyAt = granny != null ? granny.position : new Vector3(counter.bounds.center.x, 0f, _frontZ);

        var root = new GameObject("Interior");
        Undo.RegisterCreatedObjectUndo(root, "Build kiosk interior");
        root.transform.SetParent(kiosk, false);

        // ── build ──
        var shelfGoods = Group(root.transform, "ShelfGoods");
        for (int i = 0; i < shelves.Count; i++)
        {
            var b = shelves[i].bounds;
            float above = i + 1 < shelves.Count ? shelves[i + 1].bounds.min.y : _ceiling;
            float room = Mathf.Min(above - b.max.y - 0.12f, 1.5f);
            StockRun(Group(shelfGoods, $"Shelf_{i}"), b.min.x + 0.2f, b.max.x - 0.2f, b.max.y,
                     Edge(b, -_inward), Mathf.Min(b.size.z - 0.1f, 0.9f), room, 1.0f, 2.3f);
        }

        var windowGoods = Group(root.transform, "WindowGoods");
        for (int i = 0; i < sideCounters.Count; i++)
        {
            // only the part of the counter that's inside, behind the glass
            var b = sideCounters[i].bounds;
            float inner = Edge(b, _inward);
            const float depth = 0.5f;
            StockRun(Group(windowGoods, $"Counter_{i}"), b.min.x + 0.25f, b.max.x - 0.25f, b.max.y,
                     inner - _inward * depth, depth - 0.05f, 1.3f, 0.7f, 1.5f);
        }

        FloorStock(Group(root.transform, "FloorStock"), grannyAt);
        GrannyCorner(Group(root.transform, "GrannyCorner"), grannyAt);

        EditorSceneManager.MarkSceneDirty(kiosk.gameObject.scene);
        Debug.Log($"[KioskInterior] Built 'Kiosk/Interior': {_made} pieces on {shelves.Count} shelves, {sideCounters.Count} window counters, the floor and the granny's corner."
                  + (_missing > 0 ? $" {_missing} model(s) weren't found and became plain boxes." : ""));
    }

    // ── stocking a run of shelf ─────────────────────────────────────────────────

    // Fills a shelf (or counter) from x0 to x1 with groups of goods, each group one kind. `frontZ` is
    // the edge nearest the street, where the goods stand; `room` is the height free above it.
    private static void StockRun(Transform parent, float x0, float x1, float y, float frontZ, float depth, float room, float minGroup, float maxGroup)
    {
        int last = -1;
        float x = x0;
        while (x < x1 - 0.5f)
        {
            float width = Mathf.Min(Range(minGroup, maxGroup), x1 - x);
            int kind;
            do kind = _random.Next(Kinds); while (kind == last);
            last = kind;
            Fill(kind, Group(parent, KindNames[kind]), x, x + width, y, frontZ, depth, room);
            x += width + Range(0.14f, 0.3f);
        }
    }

    private const int Kinds = 12;
    private static readonly string[] KindNames =
    {
        "Tins", "Boxes", "Bottles", "Jars", "Bread", "Milk", "Oil", "Pumpkins", "Cheese", "Sacks", "Crates", "Pots",
    };

    private static void Fill(int kind, Transform g, float x0, float x1, float y, float frontZ, float depth, float room)
    {
        switch (kind)
        {
            case 0: Tins(g, x0, x1, y, frontZ, depth, room); break;
            case 1: Boxes(g, x0, x1, y, frontZ, depth, room); break;
            case 2: Bottles(g, x0, x1, y, frontZ, depth); break;
            case 3: Jars(g, x0, x1, y, frontZ, room); break;
            case 4: ModelRow(g, Food + "Food_Bread.prefab", x0, x1, y, frontZ, depth, 0.24f * S, 0.5f * S, room, 3, _white2); break;
            case 5: ModelRow(g, Food + "Food_Milk Bottle.prefab", x0, x1, y, frontZ, depth, 0.42f * S, 0.3f * S, room, 1, _white); break;
            case 6: ModelRow(g, Food + "Food_Oil.prefab", x0, x1, y, frontZ, depth, 0.42f * S, 0.3f * S, room, 1, _light); break;
            case 7: ModelRow(g, Farm + (Chance(0.5f) ? "food_Pumpkin.prefab" : "food_Watermelon.prefab"), x0, x1, y, frontZ, depth, 0.34f * S, 0.5f * S, room, 1, _gray); break;
            case 8: ModelRow(g, Food + "Food_Cheese.prefab", x0, x1, y, frontZ, depth, 0.2f * S, 0.4f * S, room, 3, _white2); break;
            case 9: ModelRow(g, Farm + $"Prop_FoodSack_0{_random.Next(1, 5)}.prefab", x0, x1, y, frontZ, depth, 0.5f * S, 0.5f * S, room, 1, _light); break;
            case 10: ModelRow(g, Farm + $"Prop_WoodenBox_0{_random.Next(1, 7)}.prefab", x0, x1, y, frontZ, depth, 0.36f * S, 0.55f * S, room, 2, _gray); break;
            default: ModelRow(g, Food + $"Prop_Pot_0{_random.Next(1, 7)}.prefab", x0, x1, y, frontZ, depth, 0.26f * S, 0.4f * S, room, 1, _dark); break;
        }
    }

    // a pyramid of tins, two rows deep at the bottom
    private static void Tins(Transform g, float x0, float x1, float y, float frontZ, float depth, float room)
    {
        float d = Range(0.17f, 0.21f) * S, h = Range(0.2f, 0.26f) * S;
        var material = Pick(_white, _light, _gray);
        int n = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / (d + 0.02f)));
        int tiers = Mathf.Clamp(Mathf.FloorToInt(room / h), 1, 3);
        for (int tier = 0; tier < tiers && tier < n; tier++)
            for (int i = 0; i < n - tier; i++)
            {
                float x = x0 + d / 2f + (i + tier * 0.5f) * (d + 0.02f);
                Cylinder(g, "Tin", new Vector3(x, y + tier * h, frontZ + _inward * (d / 2f + 0.06f)), d, h, material);
                if (tier == 0 && depth > d * 2.2f)
                    Cylinder(g, "Tin", new Vector3(x, y, frontZ + _inward * (d * 1.5f + 0.09f)), d, h, material);
            }
    }

    private static void Boxes(Transform g, float x0, float x1, float y, float frontZ, float depth, float room)
    {
        float w = Range(0.24f, 0.36f) * S, h = Range(0.22f, 0.34f) * S, d = Mathf.Min(Range(0.2f, 0.3f) * S, depth - 0.1f);
        var a = Pick(_white, _light, _white2);
        var b = Pick(_light, _gray);
        int n = Mathf.Max(1, Mathf.FloorToInt((x1 - x0) / (w + 0.03f)));
        int tiers = Mathf.Clamp(Mathf.FloorToInt(room / h), 1, 3);
        for (int tier = 0; tier < tiers; tier++)
            for (int i = 0; i < n; i++)
            {
                if (tier > 0 && Chance(0.3f))
                    continue;       // an uneven top
                var centre = new Vector3(x0 + w / 2f + i * (w + 0.03f), y + (tier + 0.5f) * h, frontZ + _inward * (d / 2f + 0.06f));
                Box(g, "Box", centre, new Vector3(w, h, d), Quaternion.Euler(0f, Range(-4f, 4f), 0f), (i + tier) % 2 == 0 ? a : b);
            }
    }

    // two staggered rows of bottles: a body and a dark neck
    private static void Bottles(Transform g, float x0, float x1, float y, float frontZ, float depth)
    {
        float d = Range(0.1f, 0.13f) * S, body = Range(0.26f, 0.34f) * S, neck = body * 0.42f;
        var glass = Pick(_white, _light, _gray);
        float step = d + 0.07f;
        int rows = depth > d * 2.6f ? 2 : 1;
        for (int row = 0; row < rows; row++)
            for (float x = x0 + d / 2f + row * step * 0.5f; x < x1 - d / 2f; x += step)
            {
                var at = new Vector3(x, y, frontZ + _inward * (d / 2f + 0.06f + row * (d + 0.05f)));
                Cylinder(g, "Bottle", at, d, body, glass);
                Cylinder(g, "Neck", at + Vector3.up * body, d * 0.42f, neck, _dark);
            }
    }

    private static void Jars(Transform g, float x0, float x1, float y, float frontZ, float room)
    {
        float d = Range(0.16f, 0.2f) * S, h = Range(0.2f, 0.28f) * S, lid = 0.035f * S;
        var glass = Pick(_white, _light);
        int tiers = Mathf.Clamp(Mathf.FloorToInt(room / (h + lid)), 1, 2);
        for (int tier = 0; tier < tiers; tier++)
            for (float x = x0 + d / 2f; x < x1 - d / 2f; x += d + 0.04f)
            {
                if (tier > 0 && Chance(0.35f))
                    continue;
                var at = new Vector3(x, y + tier * (h + lid), frontZ + _inward * (d / 2f + 0.06f));
                Cylinder(g, "Jar", at, d, h, glass);
                Cylinder(g, "Lid", at + Vector3.up * h, d * 1.04f, lid, _gray);
            }
    }

    // a row of one model, side by side, stacked in tiers where they stack
    private static void ModelRow(Transform g, string prefab, float x0, float x1, float y, float frontZ, float depth, float height, float maxWidth, float room, int maxTiers, Material material)
    {
        float x = x0;
        var footprint = Vector3.zero;
        while (x < x1 - 0.1f)
        {
            float top = y;
            int tiers = Mathf.Max(1, Mathf.Min(maxTiers, _random.Next(1, maxTiers + 1)));
            for (int tier = 0; tier < tiers; tier++)
            {
                // measured once it's placed: where it really reaches
                var size = Model(g, prefab, new Vector3(x, top, frontZ), height, Mathf.Min(maxWidth, depth), Range(-6f, 6f), material, alignLeftFront: true);
                if (tier == 0)
                    footprint = size;
                top += size.y;
                if (top - y + size.y > room)
                    break;
            }
            if (footprint.x < 0.05f)
                break;
            x += footprint.x + 0.04f;
            if (x + footprint.x > x1)
                break;
        }
    }

    // ── the floor ───────────────────────────────────────────────────────────────

    // Piles along the side walls and across the back, in front of the shelves; the middle, behind
    // the hatch, is the granny's. From the street only what rises over the counter shows.
    private static void FloorStock(Transform parent, Vector3 granny)
    {
        float near = _frontZ + _inward * 0.9f, far = _backZ - _inward * 0.7f;
        float depth = Mathf.Abs(far - near);
        float cornerLeft = granny.x - 3.7f, cornerRight = granny.x + 4.4f;

        // (x from, x to, depth from, depth to, tallest pile)
        var zones = new (float x0, float x1, float d0, float d1, int tallest)[]
        {
            (_xMin + 0.3f, cornerLeft, 0f, depth, 3),
            (cornerRight, _xMax - 0.3f, 0f, depth, 3),
            (cornerLeft + 0.3f, cornerRight - 0.3f, depth * 0.6f, depth, 2),
        };
        foreach (var zone in zones)
        {
            if (zone.x1 - zone.x0 < 0.8f)
                continue;
            const float cell = 1.15f;
            for (float x = zone.x0 + cell / 2f; x < zone.x1 - cell * 0.3f; x += cell)
                for (float d = zone.d0 + cell / 2f; d < zone.d1 - cell * 0.2f + 0.01f; d += cell)
                {
                    if (Chance(0.22f))
                        continue;
                    var at = new Vector3(x + Range(-0.07f, 0.07f), _floor, near + _inward * (d + Range(-0.07f, 0.07f)));
                    Pile(parent, at, zone.tallest);
                }
        }
    }

    private static void Pile(Transform parent, Vector3 at, int tallest)
    {
        var g = Group(parent, "Pile");
        int kind = _random.Next(4);
        int count = _random.Next(Mathf.Max(1, tallest - 1), tallest + 1);
        float y = at.y;
        if (Chance(0.35f))
            y += Model(g, Farm + $"Prop_Pallete_0{_random.Next(1, 3)}.prefab", at, 0.14f * S, 0.72f * S, Range(-8f, 8f), _gray).y;

        for (int i = 0; i < count; i++)
        {
            var spot = new Vector3(at.x + Range(-0.05f, 0.05f), y, at.z + Range(-0.05f, 0.05f));
            Vector3 size;
            switch (kind)
            {
                case 0: size = Model(g, Farm + $"Prop_WoodenCrates_0{_random.Next(1, 5)}.prefab", spot, 0.62f * S, 0.68f * S, Range(-10f, 10f), _light); break;
                case 1: size = Model(g, Farm + $"Prop_WoodenBox_0{_random.Next(1, 7)}.prefab", spot, 0.6f * S, 0.68f * S, Range(-10f, 10f), _gray); break;
                case 2: size = Model(g, Farm + (Chance(0.5f) ? "Prop_Berrel_03.prefab" : "Prop_MetalBerrel_01.prefab"), spot, 0.8f * S, 0.62f * S, Range(0f, 360f), _gray); break;
                default: size = Model(g, Farm + $"Prop_FoodSack_0{_random.Next(1, 5)}.prefab", spot, 0.5f * S, 0.68f * S, Range(0f, 360f), _white2); break;
            }
            y += size.y * (kind == 3 ? 0.85f : 1f);     // sacks sink into each other a little
        }
    }

    // ── the granny's corner ─────────────────────────────────────────────────────

    private static void GrannyCorner(Transform g, Vector3 granny)
    {
        float Z(float metresIn) => granny.z + _inward * metresIn;
        float facingStreet = _inward > 0 ? 180f : 0f;

        // her chair and a small table beside her, with the phone and her cup
        Model(g, Home + "Prop_KitchenChair_01.prefab", new Vector3(granny.x + 0.95f, _floor, Z(0.9f)), 0.95f * S, 0.75f * S, facingStreet + 20f, _light);
        var table = new Vector3(granny.x + 2.15f, _floor, Z(1.05f));
        float tableTop = _floor + Model(g, Home + "Prop_Table_01.prefab", table, 0.76f * S, 1.1f * S, facingStreet, _white2).y;
        Model(g, Home + "Prop_Telephone.prefab", new Vector3(table.x - 0.2f, tableTop, table.z), 0.16f * S, 0.3f * S, facingStreet + 25f, _dark);
        Model(g, Food + "Prop_Cup_01.prefab", new Vector3(table.x + 0.3f, tableTop, table.z - _inward * 0.1f), 0.12f * S, 0.14f * S, 0f, _white);

        // a cabinet with the old TV on it - tall enough to be seen from the street
        var cabinet = new Vector3(granny.x + 3.5f, _floor, Z(1.7f));
        float cabinetTop = _floor + Model(g, Home + "Prop_Cabinet_01.prefab", cabinet, 1.35f * S, 1.2f * S, facingStreet, _light).y;
        Model(g, Home + "Prop_OldTV.prefab", new Vector3(cabinet.x, cabinetTop, cabinet.z), 0.5f * S, 0.7f * S, facingStreet - 15f, _gray);

        // the fridge on her other side, the radio on top of it
        var fridge = new Vector3(granny.x - 2.7f, _floor, Z(1.5f));
        float fridgeTop = _floor + Model(g, Home + "Prop_Refrigerator_01.prefab", fridge, 1.85f * S, 1.0f * S, facingStreet, _white).y;
        Model(g, Home + "Prop_HomeSpeaker_01.prefab", new Vector3(fridge.x, fridgeTop, fridge.z), 0.24f * S, 0.4f * S, facingStreet + 10f, _dark);
        Model(g, Home + "Prop_WaterGallon.prefab", new Vector3(fridge.x + 1.1f, _floor, Z(1.3f)), 0.55f * S, 0.45f * S, 0f, _light);

        // a bare lamp hanging over her: cord, shade, bulb
        var lamp = new Vector3(granny.x + 0.3f, 0f, Z(0.8f));
        float shadeY = Mathf.Min(_ceiling - 0.9f, _floor + 4.1f);
        Cylinder(g, "Lamp_Cord", new Vector3(lamp.x, shadeY, lamp.z), 0.03f, _ceiling - shadeY, _dark, shadows: false);
        Cylinder(g, "Lamp_Shade", new Vector3(lamp.x, shadeY - 0.16f, lamp.z), 0.6f, 0.16f, _dark);
        var bulb = Primitive(g, "Lamp_Bulb", _sphere, new Vector3(lamp.x, shadeY - 0.24f, lamp.z), Vector3.one * 0.2f, Quaternion.identity, _white);
        bulb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ── pieces ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// Stands a model with its bottom centre at `at`, `height` tall (but no wider than `maxWidth`),
    /// all in one material. With alignLeftFront, `at` is its left front bottom corner instead (the
    /// street side, on a shelf). Returns its size as it stands.
    /// </summary>
    private static Vector3 Model(Transform parent, string path, Vector3 at, float height, float maxWidth, float yaw, Material material, bool alignLeftFront = false)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            _missing++;
            var size = new Vector3(Mathf.Min(height, maxWidth), height, Mathf.Min(height, maxWidth));
            var centre = alignLeftFront ? at + new Vector3(size.x / 2f, size.y / 2f, _inward * (size.z / 2f + 0.06f)) : at + Vector3.up * size.y / 2f;
            Box(parent, System.IO.Path.GetFileNameWithoutExtension(path), centre, size, Quaternion.Euler(0f, yaw, 0f), material);
            return size;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        var t = go.transform;
        t.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation);
        if (!Measure(go, out var b))
        {
            Object.DestroyImmediate(go);
            return Vector3.zero;
        }

        float scale = height / Mathf.Max(b.size.y, 0.001f);
        float widest = Mathf.Max(b.size.x, b.size.z) * scale;
        if (widest > maxWidth)
            scale *= maxWidth / widest;
        t.localScale *= scale;
        Measure(go, out b);

        Vector3 anchor = alignLeftFront
            ? new Vector3(b.min.x, b.min.y, _inward > 0 ? b.min.z - 0.06f : b.max.z + 0.06f)
            : new Vector3(b.center.x, b.min.y, b.center.z);
        t.position += at - anchor;

        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var materials = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = material;
            r.sharedMaterials = materials;
        }
        // nobody gets in here: no need for its colliders
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            c.enabled = false;
        _made++;
        return b.size;
    }

    private static bool Measure(GameObject go, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer)
                continue;
            if (!any) bounds = r.bounds; else bounds.Encapsulate(r.bounds);
            any = true;
        }
        return any;
    }

    // an upright cylinder standing on `bottom`
    private static GameObject Cylinder(Transform parent, string name, Vector3 bottom, float diameter, float height, Material material, bool shadows = true)
    {
        var go = Primitive(parent, name, _cylinder, bottom + Vector3.up * height / 2f, new Vector3(diameter, height / 2f, diameter), Quaternion.identity, material);
        if (!shadows)
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static GameObject Box(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion rotation, Material material)
        => Primitive(parent, name, _cube, centre, size, rotation, material);

    private static GameObject Primitive(Transform parent, string name, Mesh mesh, Vector3 centre, Vector3 scale, Quaternion rotation, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(centre, rotation);
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        _made++;
        return go;
    }

    private static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    // ── small helpers ───────────────────────────────────────────────────────────

    private static Transform FindKiosk()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Kiosk" && (t.Find("Shelves") != null || t.Find("Front") != null))
                        return t;
        return null;
    }

    // a box's face along z: the one on the `side` (+1 / -1) asked for
    private static float Edge(Bounds b, float side) => side > 0 ? b.max.z : b.min.z;

    private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{name}.mat");
    private static float Range(float a, float b) => a + (float)_random.NextDouble() * (b - a);
    private static bool Chance(float p) => _random.NextDouble() < p;
    private static Material Pick(params Material[] materials) => materials[_random.Next(materials.Length)];
}
