using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// The kiosk at the north end of Chapter 03's street: a 90s street kiosk built from plain boxes,
/// filling the street from wall to wall and closing it off. Five bays across - four barred
/// windows with shelves behind them and the serving hatch in the middle, where the granny cashier
/// (a drawing, Granny_2) stands. A sloping awning over the front and a blank sign board on top,
/// left for hand-drawn lettering.
///
/// Rebuilds only its own object, "Kiosk", under the yard's Level10 in Chapter_03. Run with Chapter_03 open, out of Play mode.
/// </summary>
public static class KioskStandBuilder
{
    // ── The plan (world space, Chapter_03) ────────────────────────────────────
    // the street's walls (inner faces) and its open north end
    private const float XLeft = 25.45f, XRight = 38.45f;
    private const float Ground = -0.5f;
    private const float Back = -39.94f;            // where the street's floor ends
    private const float Depth = 2.6f;
    private const float Front = Back - Depth;      // the kiosk's front face

    // heights above the ground (the player's eyes are about 2.3 above it)
    private const float Plinth = 0.15f;
    private const float Sill = 1.7f;               // top of the lower panels and the counter
    private const float GlassTop = 3.7f;
    private const float RoofTop = 4.1f;
    private const float SignTop = 5.0f;

    private const int Bays = 5, HatchBay = 2;
    private const float BayWidth = (XRight - XLeft) / Bays;
    private const float HatchWidth = 1.6f, HatchHeight = 1.5f;

    private const string GrannySprite = "Assets/_Project/Sprites/Props/Grannys/Granny_2.png";
    private const float GrannyHeight = 2.5f;       // the figure itself, head to heel
    // in the drawing the figure runs from 3% to 91% of the picture's height
    private const float GrannyFigureShare = 0.88f, GrannyFeetFromBottom = 0.089f;

    private static Material _white, _light, _gray, _dark, _glass;

    [MenuItem("Tools/Read of Mask/Build Kiosk (Chapter 03)")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[KioskStand] Leave Play mode first.");
            return;
        }
        var scene = SceneManager.GetSceneByName("Chapter_03");
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Debug.LogWarning("[KioskStand] Open Chapter_03 first.");
            return;
        }

        _white = Load("White");
        _light = Load("LightGray");
        _gray = Load("Gray");
        _dark = Load("DarkGray 6");
        _glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Chapter03/Kiosk_Glass.mat") ?? _light;

        // the kiosk belongs to the level (the yard), so it switches and batches with it
        var level = Object.FindFirstObjectByType<Level10>(FindObjectsInactive.Include);
        foreach (var old in scene.GetRootGameObjects())
            foreach (var t in old.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == "Kiosk" && (t.parent == null || t.parent == level?.transform))
                    Object.DestroyImmediate(t.gameObject);

        var root = new GameObject("Kiosk");
        SceneManager.MoveGameObjectToScene(root, scene);
        if (level != null)
            root.transform.SetParent(level.transform, true);

        BuildBody(root.transform);
        BuildFront(root.transform);
        BuildAwning(root.transform);
        BuildSign(root.transform);
        BuildShelves(root.transform);
        PlaceGranny(root.transform);

        // one solid block for the body, so the player stops at the front
        var block = root.AddComponent<BoxCollider>();
        block.center = new Vector3((XLeft + XRight) / 2f, Ground + RoofTop / 2f, (Front + Back) / 2f);
        block.size = new Vector3(XRight - XLeft, RoofTop, Depth);

        foreach (var t in root.GetComponentsInChildren<Transform>())
            if (t.GetComponent<SpriteRenderer>() == null)
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("[KioskStand] Built the kiosk.");
    }

    // ── Parts ────────────────────────────────────────────────────────────────

    private static void BuildBody(Transform root)
    {
        var body = Group(root, "Body");
        Box(body, "Floor", new(XLeft, Ground, Front), new(XRight, Ground + Plinth, Back), _light);
        Box(body, "BackWall", new(XLeft, Ground, Back - 0.12f), new(XRight, Ground + RoofTop, Back), _white);
        Box(body, "Roof", new(XLeft, Ground + RoofTop - 0.15f, Front), new(XRight, Ground + RoofTop, Back), _light);
        // the roof's front edge, above the windows
        Box(body, "Fascia", new(XLeft, Ground + GlassTop, Front), new(XRight, Ground + RoofTop, Front + 0.1f), _white);
        Box(body, "FasciaTrim", new(XLeft, Ground + GlassTop - 0.05f, Front - 0.04f), new(XRight, Ground + GlassTop + 0.03f, Front + 0.02f), _gray);
    }

    private static void BuildFront(Transform root)
    {
        var front = Group(root, "Front");
        // lower panels all along, and the sill on top of them
        Box(front, "LowerPanels", new(XLeft, Ground + Plinth, Front), new(XRight, Ground + Sill, Front + 0.08f), _white);
        Box(front, "Skirting", new(XLeft, Ground, Front - 0.03f), new(XRight, Ground + Plinth + 0.1f, Front + 0.02f), _gray);
        Box(front, "Sill", new(XLeft, Ground + Sill, Front - 0.08f), new(XRight, Ground + Sill + 0.06f, Front + 0.12f), _light);

        // posts between the bays
        for (int i = 0; i <= Bays; i++)
        {
            float x = XLeft + i * BayWidth;
            float half = i == 0 || i == Bays ? 0.06f : 0.07f;
            float x0 = Mathf.Max(XLeft, x - half), x1 = Mathf.Min(XRight, x + half);
            Box(front, $"Post_{i}", new(x0, Ground + Sill, Front - 0.04f), new(x1, Ground + GlassTop, Front + 0.1f), _light);
            // and its line down the lower panels, so the front reads as panels, not one slab
            Box(front, $"Seam_{i}", new(x0, Ground + Plinth, Front - 0.02f), new(x1, Ground + Sill, Front + 0.02f), _gray);
        }

        for (int bay = 0; bay < Bays; bay++)
        {
            float x0 = XLeft + bay * BayWidth + 0.07f, x1 = XLeft + (bay + 1) * BayWidth - 0.07f;
            if (bay == HatchBay)
                BuildHatch(front, x0, x1);
            else
                BuildWindow(front, bay, x0, x1);
        }
    }

    // a glazed bay with a plain grid of bars in front of the glass
    private static void BuildWindow(Transform parent, int bay, float x0, float x1)
    {
        var win = Group(parent, $"Window_{bay}");
        float y0 = Ground + Sill + 0.06f, y1 = Ground + GlassTop;
        Box(win, "Glass", new(x0, y0, Front + 0.03f), new(x1, y1, Front + 0.05f), _glass, shadows: false);
        const int columns = 4, rows = 4;
        const float bar = 0.035f;
        for (int c = 1; c < columns; c++)
        {
            float x = Mathf.Lerp(x0, x1, c / (float)columns);
            Box(win, $"Bar_V{c}", new(x - bar, y0, Front - 0.02f), new(x + bar, y1, Front + 0.02f), _gray);
        }
        for (int r = 1; r < rows; r++)
        {
            float y = Mathf.Lerp(y0, y1, r / (float)rows);
            Box(win, $"Bar_H{r}", new(x0, y - bar, Front - 0.03f), new(x1, y + bar, Front + 0.01f), _gray);
        }
    }

    // the serving hatch: an open window over the counter, panels round it
    private static void BuildHatch(Transform parent, float x0, float x1)
    {
        var hatch = Group(parent, "Hatch");
        float mid = (x0 + x1) / 2f;
        float hx0 = mid - HatchWidth / 2f, hx1 = mid + HatchWidth / 2f;
        float hy0 = Ground + Sill + 0.06f, hy1 = hy0 + HatchHeight;
        Box(hatch, "Panel_Left", new(x0, hy0, Front), new(hx0, Ground + GlassTop, Front + 0.08f), _white);
        Box(hatch, "Panel_Right", new(hx1, hy0, Front), new(x1, Ground + GlassTop, Front + 0.08f), _white);
        Box(hatch, "Panel_Top", new(hx0, hy1, Front), new(hx1, Ground + GlassTop, Front + 0.08f), _white);
        // a frame round the opening
        const float f = 0.05f;
        Box(hatch, "Frame_Left", new(hx0 - f, hy0, Front - 0.03f), new(hx0, hy1 + f, Front + 0.1f), _gray);
        Box(hatch, "Frame_Right", new(hx1, hy0, Front - 0.03f), new(hx1 + f, hy1 + f, Front + 0.1f), _gray);
        Box(hatch, "Frame_Top", new(hx0, hy1, Front - 0.03f), new(hx1, hy1 + f, Front + 0.1f), _gray);
        // the counter, out over the pavement and in to the seller
        var counter = Box(hatch, "Counter", new(hx0 - 0.15f, Ground + Sill, Front - 0.45f), new(hx1 + 0.15f, Ground + Sill + 0.07f, Front + 0.5f), _light);
        counter.AddComponent<BoxCollider>();
    }

    // a sloping awning over the whole front, on three brackets
    private static void BuildAwning(Transform root)
    {
        var awning = Group(root, "Awning");
        const float reach = 1.05f, drop = 0.32f;
        float yHinge = Ground + GlassTop + 0.02f;
        float angle = Mathf.Atan2(drop, reach) * Mathf.Rad2Deg;
        float length = Mathf.Sqrt(reach * reach + drop * drop);
        var centre = new Vector3((XLeft + XRight) / 2f, yHinge - drop / 2f, Front - reach / 2f);
        var tilt = Quaternion.Euler(-angle, 0f, 0f);
        BoxAt(awning, "Sheet", centre, new Vector3(XRight - XLeft, 0.05f, length), tilt, _gray);
        // ridges close together, so it reads as corrugated sheet
        for (float x = XLeft + 0.18f; x < XRight - 0.1f; x += 0.32f)
            BoxAt(awning, "Ridge", centre + tilt * new Vector3(x - centre.x, 0.04f, 0f), new Vector3(0.1f, 0.04f, length), tilt, _light);
        BoxAt(awning, "Lip", new Vector3(centre.x, yHinge - drop - 0.06f, Front - reach), new Vector3(XRight - XLeft, 0.14f, 0.05f), Quaternion.identity, _white);
        // under the posts either side of the hatch and near the walls, never in front of the hatch
        foreach (float x in new[] { XLeft + 0.3f, XLeft + HatchBay * BayWidth, XLeft + (HatchBay + 1) * BayWidth, XRight - 0.3f })
        {
            // a diagonal strut from the post under the awning's edge
            var a = new Vector3(x, Ground + GlassTop - 0.7f, Front);
            var b = new Vector3(x, yHinge - drop * 0.8f, Front - reach * 0.8f);
            BoxAt(awning, "Bracket", (a + b) / 2f, new Vector3(0.05f, 0.05f, Vector3.Distance(a, b)), Quaternion.LookRotation(b - a), _dark);
        }
    }

    // a blank board on the roof, for the drawn lettering
    private static void BuildSign(Transform root)
    {
        var sign = Group(root, "Sign");
        // grey, so it stands out against the white sky
        Box(sign, "Frame", new(XLeft + 0.5f, Ground + RoofTop - 0.05f, Front + 0.06f), new(XRight - 0.5f, Ground + SignTop + 0.08f, Front + 0.18f), _dark);
        Box(sign, "Board", new(XLeft + 0.6f, Ground + RoofTop + 0.03f, Front + 0.02f), new(XRight - 0.6f, Ground + SignTop, Front + 0.08f), _light);
    }

    // shelves along the back wall, with plain boxes and tins on them, seen through the windows
    private static void BuildShelves(Transform root)
    {
        var shelves = Group(root, "Shelves");
        float z0 = Back - 0.62f, z1 = Back - 0.12f;
        var random = new System.Random(10);
        var mats = new[] { _white, _light, _gray, _white };
        foreach (float h in new[] { 0.9f, 1.65f, 2.4f, 3.1f })
        {
            float y = Ground + h;
            Box(shelves, "Shelf", new(XLeft + 0.15f, y - 0.04f, z0), new(XRight - 0.15f, y, z1), _light);
            for (float x = XLeft + 0.3f; x < XRight - 0.4f;)
            {
                float w = 0.18f + (float)random.NextDouble() * 0.3f;
                float tall = 0.2f + (float)random.NextDouble() * 0.38f;
                float d = 0.2f + (float)random.NextDouble() * 0.2f;
                if (random.NextDouble() > 0.18)   // leave a gap here and there
                    Box(shelves, "Goods", new(x, y, z1 - 0.05f - d), new(x + w, y + tall, z1 - 0.05f), mats[random.Next(mats.Length)], shadows: false);
                x += w + 0.04f + (float)random.NextDouble() * 0.08f;
            }
        }
        // shelf brackets
        for (float x = XLeft + 0.2f; x < XRight; x += 2.6f)
            Box(shelves, "Upright", new(x, Ground + Plinth, Back - 0.16f), new(x + 0.05f, Ground + 3.2f, Back - 0.12f), _dark, shadows: false);
    }

    // the cashier, a drawing, standing behind the hatch and facing out
    private static void PlaceGranny(Transform root)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(GrannySprite);
        if (sprite == null)
        {
            Debug.LogWarning($"[KioskStand] No sprite at {GrannySprite}.");
            return;
        }
        float pictureHeight = GrannyHeight / GrannyFigureShare;
        float scale = pictureHeight / sprite.bounds.size.y;
        float hatchX = XLeft + (HatchBay + 0.5f) * BayWidth;
        float feet = Ground + Plinth;
        // the sprite's pivot is its centre
        float centreY = feet - GrannyFeetFromBottom * pictureHeight + pictureHeight / 2f;

        var go = new GameObject("Granny_Cashier");
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(hatchX, centreY, Front + 0.95f);
        go.transform.localScale = new Vector3(scale, scale, 1f);   // a sprite faces -z: out of the hatch
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.receiveShadows = false;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{name}.mat");

    private static Transform Group(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Mesh _cube;

    private static GameObject Box(Transform parent, string name, Vector3 min, Vector3 max, Material material, bool shadows = true)
        => BoxAt(parent, name, (min + max) / 2f, max - min, Quaternion.identity, material, shadows);

    private static GameObject BoxAt(Transform parent, string name, Vector3 centre, Vector3 size, Quaternion rotation, Material material, bool shadows = true)
    {
        if (_cube == null)
            _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(centre, rotation);
        go.transform.localScale = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        go.AddComponent<MeshFilter>().sharedMesh = _cube;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }
}
