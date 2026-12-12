#if UNITY_EDITOR
// Turns every 3D TextMeshPro in the Level 09 school (door signs, the Cloakroom sign, chalkboards,
// headers, banners, the canteen menu) into a sprite with the same look, place and size, so each one
// can be repainted in Photoshop like the school's other drawings.
//
// Each text is drawn into a transparent PNG in Sprites/School/Lettering, named after the room it is in
// (Class101_Mathematics_Board_Geometry.png). The sprite's pivot and pixels-per-unit put it exactly where
// the text was. Nothing else in the scene is touched: the text object is replaced by a SpriteRenderer
// with the same name, parent, order, transform, layer and static flags. Texts that something else
// references, or that sit inside a prefab instance, are left alone and listed in the log.
//
// Run from Tools > Read of Mask > School > Lettering To Sprites with Chapter_02 open (it saves the
// scene), or in batch mode with -executeMethod SchoolLetteringToSprites.BatchRun.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SchoolLetteringToSprites
{
    private const string ScenePath = "Assets/_Project/Scenes/Chapter_02.unity";
    private const string SchoolRoot = "Level_09";
    private const string Folder = "Assets/_Project/Sprites/School/Lettering";
    private const float PixelsPerUnit = 400f;   // ~1.5 m door sign -> 600 px wide
    private const int MaxSide = 4096;
    private const float Margin = 0.04f;         // metres of empty space around the letters

    [MenuItem("Tools/Read of Mask/School/Lettering To Sprites")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[SchoolLettering] Leave Play mode first.");
            return;
        }
        GameObject root = null;
        for (int i = 0; i < SceneManager.sceneCount && root == null; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded)
                root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SchoolRoot);
        }
        if (root == null)
        {
            Debug.LogError($"[SchoolLettering] No {SchoolRoot} in the open scenes. Open Chapter_02 first.");
            return;
        }
        int done = Convert(root);
        if (done > 0)
        {
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
        }
    }

    public static void BatchRun()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SchoolRoot);
            if (root == null)
                throw new System.Exception($"No {SchoolRoot} in {ScenePath}");
            if (Convert(root) > 0)
                EditorSceneManager.SaveScene(scene);
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    private static int Convert(GameObject root)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), Path.GetFileName(Folder));

        ShaderUtilities.GetShaderPropertyIDs();
        var texts = root.GetComponentsInChildren<TextMeshPro>(true);
        var referenced = ReferencedObjects(root.scene, texts);
        var report = new StringBuilder();
        var made = new List<(TextMeshPro tmp, string path, Rect bounds, float ppu)>();
        var taken = new HashSet<string>();

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var tmp in texts)
            {
                string where = PathOf(tmp.transform);
                if (PrefabUtility.IsPartOfPrefabInstance(tmp))
                {
                    report.AppendLine($"  skipped (inside a prefab instance): {where}");
                    continue;
                }
                if (referenced.Contains(tmp) || referenced.Contains(tmp.gameObject))
                {
                    report.AppendLine($"  skipped (referenced by another component): {where}");
                    continue;
                }
                if (!Draw(tmp, out var pixels, out int w, out int h, out var bounds, out float ppu))
                {
                    report.AppendLine($"  skipped (no visible letters): {where}");
                    continue;
                }
                string path = FreePath(FileName(tmp.transform, root.transform), taken);
                var png = new Texture2D(w, h, TextureFormat.RGBA32, false);
                png.SetPixels32(pixels);
                png.Apply();
                File.WriteAllBytes(path, png.EncodeToPNG());
                Object.DestroyImmediate(png);
                made.Add((tmp, path, bounds, ppu));
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }

        AssetDatabase.Refresh();
        foreach (var (tmp, path, bounds, ppu) in made)
        {
            var sprite = Import(path, bounds, ppu);
            string where = PathOf(tmp.transform);
            Replace(tmp, sprite);
            report.AppendLine($"  {where} -> {path}");
        }

        Debug.Log($"[SchoolLettering] {made.Count} of {texts.Length} texts in {SchoolRoot} are sprites now.\n{report}");
        foreach (var other in Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include))
            if (other.gameObject.scene == root.scene && !other.transform.IsChildOf(root.transform))
                Debug.Log($"[SchoolLettering] 3D text outside {SchoolRoot}, left as is: {PathOf(other.transform)} \"{other.text}\"");
        return made.Count;
    }

    // --- drawing -----------------------------------------------------------------------------------

    // Draws the text's glyph quads from its SDF atlas into a pixel buffer covering its rect (and any
    // letters sticking out of it), in the text's own colours, on a transparent background.
    private static bool Draw(TextMeshPro tmp, out Color32[] pixels, out int w, out int h, out Rect bounds, out float ppu)
    {
        pixels = null; w = h = 0; ppu = PixelsPerUnit;
        tmp.ForceMeshUpdate(true, true);
        var info = tmp.textInfo;

        bounds = tmp.rectTransform.rect;
        bool any = false;
        for (int c = 0; c < info.characterCount; c++)
        {
            var ch = info.characterInfo[c];
            if (!ch.isVisible)
                continue;
            any = true;
            var verts = info.meshInfo[ch.materialReferenceIndex].vertices;
            for (int k = 0; k < 4; k++)
            {
                var v = verts[ch.vertexIndex + k];
                bounds.xMin = Mathf.Min(bounds.xMin, v.x); bounds.xMax = Mathf.Max(bounds.xMax, v.x);
                bounds.yMin = Mathf.Min(bounds.yMin, v.y); bounds.yMax = Mathf.Max(bounds.yMax, v.y);
            }
        }
        if (!any)
            return false;
        bounds.xMin -= Margin; bounds.yMin -= Margin; bounds.xMax += Margin; bounds.yMax += Margin;

        ppu = Mathf.Min(PixelsPerUnit, MaxSide / Mathf.Max(bounds.width, bounds.height));
        w = Mathf.Max(1, Mathf.CeilToInt(bounds.width * ppu));
        h = Mathf.Max(1, Mathf.CeilToInt(bounds.height * ppu));
        ppu = w / bounds.width;   // exact, so the sprite is exactly the bounds' size
        float ppuY = h / bounds.height;

        var color = new Color[w * h];
        var atlases = new Dictionary<int, (float[] a, int aw, int ah, float gradient)>();

        for (int c = 0; c < info.characterCount; c++)
        {
            var ch = info.characterInfo[c];
            if (!ch.isVisible)
                continue;
            int m = ch.materialReferenceIndex;
            if (!atlases.TryGetValue(m, out var atlas))
                atlases[m] = atlas = ReadAtlas(info.meshInfo[m].material != null ? info.meshInfo[m].material : tmp.fontSharedMaterial);
            if (atlas.a == null)
                continue;

            var mesh = info.meshInfo[m];
            int vi = ch.vertexIndex;
            var p = new Vector2[4];
            var uv = new Vector2[4];
            for (int k = 0; k < 4; k++)
            {
                var v = mesh.vertices[vi + k];
                p[k] = new Vector2((v.x - bounds.xMin) * ppu, (v.y - bounds.yMin) * ppuY);
                uv[k] = new Vector2(mesh.uvs0[vi + k].x * atlas.aw, mesh.uvs0[vi + k].y * atlas.ah);
            }
            Color tint = mesh.colors32[vi];
            // atlas texels per output pixel, for the edge's softness
            float texelsPerPixel = Mathf.Max(0.0001f, (uv[2] - uv[0]).magnitude / Mathf.Max(0.0001f, (p[2] - p[0]).magnitude));
            float pxPerUnitDistance = 2f * atlas.gradient / texelsPerPixel;

            Triangle(p[0], p[1], p[2], uv[0], uv[1], uv[2], atlas, tint, pxPerUnitDistance, color, w, h);
            Triangle(p[2], p[3], p[0], uv[2], uv[3], uv[0], atlas, tint, pxPerUnitDistance, color, w, h);
        }

        pixels = new Color32[w * h];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = color[i];
        return true;
    }

    private static void Triangle(Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc,
        (float[] a, int aw, int ah, float gradient) atlas, Color tint, float sharpness, Color[] target, int w, int h)
    {
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
        float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
        if (Mathf.Abs(area) < 1e-6f)
            return;

        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var q = new Vector2(x + 0.5f, y + 0.5f);
            float wa = ((b.x - q.x) * (c.y - q.y) - (c.x - q.x) * (b.y - q.y)) / area;
            float wb = ((c.x - q.x) * (a.y - q.y) - (a.x - q.x) * (c.y - q.y)) / area;
            float wc = 1f - wa - wb;
            const float eps = -1e-4f;
            if (wa < eps || wb < eps || wc < eps)
                continue;
            var t = ua * wa + ub * wb + uc * wc;
            float d = Sample(atlas.a, atlas.aw, atlas.ah, t.x - 0.5f, t.y - 0.5f);
            float alpha = Mathf.Clamp01((d - 0.5f) * sharpness + 0.5f) * tint.a;
            if (alpha <= 0f)
                continue;
            int i = y * w + x;
            var prev = target[i];
            if (alpha > prev.a)
                target[i] = new Color(tint.r, tint.g, tint.b, alpha);
        }
    }

    private static float Sample(float[] a, int aw, int ah, float x, float y)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        float At(int px, int py) => a[Mathf.Clamp(py, 0, ah - 1) * aw + Mathf.Clamp(px, 0, aw - 1)];
        return Mathf.Lerp(Mathf.Lerp(At(ix, iy), At(ix + 1, iy), fx), Mathf.Lerp(At(ix, iy + 1), At(ix + 1, iy + 1), fx), fy);
    }

    // The font atlas's distance field (its alpha) as floats, whether or not the texture is readable.
    private static (float[] a, int aw, int ah, float gradient) ReadAtlas(Material material)
    {
        var tex = material != null ? material.GetTexture(ShaderUtilities.ID_MainTex) as Texture2D : null;
        if (tex == null)
            return (null, 0, 0, 0f);
        float gradient = material.HasProperty(ShaderUtilities.ID_GradientScale) ? material.GetFloat(ShaderUtilities.ID_GradientScale) : 5f;

        Color32[] raw;
        if (tex.isReadable)
            raw = tex.GetPixels32();
        else
        {
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Graphics.Blit(tex, rt);
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            raw = copy.GetPixels32();
            Object.DestroyImmediate(copy);
        }
        var a = new float[raw.Length];
        for (int i = 0; i < raw.Length; i++)
            a[i] = raw[i].a / 255f;
        return (a, tex.width, tex.height, gradient);
    }

    // --- assets and scene --------------------------------------------------------------------------

    private static Sprite Import(string path, Rect bounds, float ppu)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = MaxSide;
        importer.spritePixelsPerUnit = ppu;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = new Vector2(-bounds.xMin / bounds.width, -bounds.yMin / bounds.height);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static void Replace(TextMeshPro tmp, Sprite sprite)
    {
        var old = tmp.gameObject;
        var t = old.transform;
        var renderer = old.GetComponent<MeshRenderer>();

        var go = new GameObject(old.name);
        Undo.RegisterCreatedObjectUndo(go, "Lettering To Sprites");
        go.transform.SetParent(t.parent, false);
        go.transform.SetSiblingIndex(t.GetSiblingIndex());
        go.transform.SetLocalPositionAndRotation(t.localPosition, t.localRotation);
        go.transform.localScale = t.localScale;
        go.layer = old.layer;
        go.tag = old.tag;
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(old));

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (renderer != null)
        {
            sr.sortingLayerID = renderer.sortingLayerID;
            sr.sortingOrder = renderer.sortingOrder;
            sr.enabled = renderer.enabled;
        }
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // TMP's own sub-mesh children (letters from a fallback font) go with it; anything else moves over
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            var child = t.GetChild(i);
            if (child.GetComponent<TMP_SubMesh>() == null)
                Undo.SetTransformParent(child, go.transform, "Lettering To Sprites");
        }
        go.SetActive(old.activeSelf);
        Undo.DestroyObjectImmediate(old);
    }

    // every object some component outside the texts themselves points at
    private static HashSet<Object> ReferencedObjects(Scene scene, TextMeshPro[] texts)
    {
        var own = new HashSet<GameObject>(texts.Select(x => x.gameObject));
        var found = new HashSet<Object>();
        foreach (var rootGo in scene.GetRootGameObjects())
        foreach (var component in rootGo.GetComponentsInChildren<Component>(true))
        {
            // only scripts can point at a text; skip ProBuilder's big vertex lists
            // (a TMP_SubMesh is the text's own helper for letters from a fallback font)
            if (!(component is MonoBehaviour) || component is TMP_SubMesh || own.Contains(component.gameObject)
                || component.GetType().Namespace?.StartsWith("UnityEngine.ProBuilder") == true)
                continue;
            var so = new SerializedObject(component);
            var it = so.GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null)
                    found.Add(it.objectReferenceValue);
        }
        return found;
    }

    // Room first, like the school's drawings:
    //   Level_09/Furniture/Classrooms/Classroom_101_Mathematics/Board_4x2 "Geometry" -> Class101_Mathematics_Board_Geometry
    //   Level_09/Furniture/Corridor/Board_5.2x3 "Timetable"                          -> Corridor_Board_Timetable
    //   Level_09/Environment/Doors/Door_Z-35_22/Sign "Canteen"                         -> Door_Canteen
    private static string FileName(Transform text, Transform root)
    {
        var chain = new List<string>();
        for (var x = text.parent; x != null && x != root; x = x.parent)
            chain.Insert(0, x.name);
        string label = Words(text.GetComponent<TextMeshPro>().text);
        if (label.Length > 32)
            label = label.Substring(0, 32);

        if (chain.Count >= 2 && chain[0] == "Environment" && chain[1] == "Doors")
            return Join("Door", label);
        string room = chain.Count >= 2 ? chain[1] : "School";
        if (room == "Classrooms" && chain.Count >= 3)
            room = chain[2].Replace("Classroom_", "Class");
        string holder = chain.Count >= 3 ? chain[chain.Count - 1].Split('_')[0] : "";   // Board_4x2 -> Board
        if (room.EndsWith(holder))
            holder = "";
        return Join(room, holder, label);
    }

    private static string Join(params string[] parts) => string.Join("_", parts.Where(s => !string.IsNullOrEmpty(s)));

    // letters and digits only, words run together in capitals: "Rules for Pupils" -> RulesForPupils
    private static string Words(string text)
    {
        text = System.Text.RegularExpressions.Regex.Replace(text ?? "", "<[^>]*>", " ");
        var sb = new StringBuilder();
        bool start = true;
        foreach (char ch in text)
        {
            if (char.IsLetterOrDigit(ch) && ch < 128)
            {
                sb.Append(start ? char.ToUpperInvariant(ch) : ch);
                start = false;
            }
            else
                start = true;
        }
        return sb.ToString();
    }

    private static string FreePath(string name, HashSet<string> taken)
    {
        string path = $"{Folder}/{name}.png";
        for (int n = 2; taken.Contains(path) || File.Exists(path); n++)
            path = $"{Folder}/{name}_{n}.png";
        taken.Add(path);
        return path;
    }

    private static string PathOf(Transform t)
    {
        var s = t.name;
        for (var x = t.parent; x != null; x = x.parent)
            s = x.name + "/" + s;
        return s;
    }
}
#endif
