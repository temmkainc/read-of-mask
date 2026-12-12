#if UNITY_EDITOR
// Flattens each board in the Level 09 school (the chalkboards, the felt stands, the periodic table, the
// map, the timetable, the honor board and the dark boards in the hall and canteen) into one sprite the size of the board, so the whole board can be repainted in Photoshop
// as a single file.
//
// The sprites that hang on a board (sheets, photos, the header, the chalk writing) are drawn into one
// transparent PNG covering the board's front, exactly as they sit on it, and replaced by a single sprite
// in the same place. Where nothing hangs, the PNG is transparent and the board itself shows through.
// Each board gets its own file in Sprites/School/Boards, named after the room
// (Class101_Mathematics_Chalkboard.png, Corridor_Board_Timetable.png). The old PNGs stay on
// disk. Nothing else in the scene is touched.
//
// Run from Tools > Read of Mask > School > Boards To Sprites with Chapter_02 open (it saves the
// scene). A board that already has its single sprite is left alone, so running it again is harmless.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SchoolBoardsToSprites
{
    private const string SchoolRoot = "Level_09";
    private const string Folder = "Assets/_Project/Sprites/School/Boards";
    private const string LetteringFolder = "Assets/_Project/Sprites/School/Lettering/";
    private const string Prefix = "Board_";        // the single sprite's object: Board_<file name>
    private const float PixelsPerUnit = 400f;
    private const int Supersample = 2;

    [MenuItem("Tools/Read of Mask/School/Boards To Sprites")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[SchoolBoards] Leave Play mode first.");
            return;
        }
        GameObject school = null;
        for (int i = 0; i < SceneManager.sceneCount && school == null; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded)
                school = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SchoolRoot);
        }
        if (school == null)
        {
            Debug.LogError($"[SchoolBoards] No {SchoolRoot} in the open scenes. Open Chapter_02 first.");
            return;
        }
        if (Convert(school.transform) > 0)
        {
            EditorSceneManager.MarkSceneDirty(school.scene);
            EditorSceneManager.SaveScene(school.scene);
        }
    }

    private class Job
    {
        public Transform Board;
        public string Place;
        public List<SpriteRenderer> Parts;
        public GameObject Flat;
        public string Path;
    }

    private static int Convert(Transform school)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder(Path.GetDirectoryName(Folder).Replace('\\', '/'), Path.GetFileName(Folder));

        var jobs = new List<Job>();
        var taken = new HashSet<string>();
        var log = new System.Text.StringBuilder();

        var boards = school.GetComponentsInChildren<Transform>(true).Where(t => Face(t.name, out _)).ToList();
        foreach (var board in boards)
        {
            string where = Place(board, school);
            string label = $"{where}/{board.name}";
            var parts = board.GetComponentsInChildren<SpriteRenderer>(true).Where(s => s.sprite != null).ToList();
            if (parts.Count == 0)
                continue;
            if (parts.Any(s => s.gameObject.name.StartsWith(Prefix) && s.transform.parent == board))
            {
                log.AppendLine($"  already one sprite: {label}");
                continue;
            }
            var fixedParts = parts.Where(s => PrefabUtility.IsPartOfPrefabInstance(s) && !PrefabUtility.IsAddedGameObjectOverride(s.gameObject)).ToList();
            if (fixedParts.Count > 0)
            {
                log.AppendLine($"  skipped (its sprites belong to the prefab): {label}");
                continue;
            }
            jobs.Add(new Job { Board = board, Place = where, Parts = parts, Path = FreePath(FileName(where, board, parts), taken) });
        }

        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var job in jobs)
                Draw(job);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.Refresh();

        foreach (var job in jobs)
        {
            var sprite = Import(job.Path);
            var sr = job.Flat.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = job.Parts.Max(p => p.sortingOrder);
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var part in job.Parts)
                Undo.DestroyObjectImmediate(part.gameObject);
            log.AppendLine($"  {job.Place}/{job.Board.name}: {job.Parts.Count} sprites -> {job.Path}");
        }

        Debug.Log($"[SchoolBoards] {jobs.Count} boards are one sprite each now.\n{log}");
        return jobs.Count;
    }

    // The board's flat front in its own space: the whole felt stand with its frame, or the blackboard's
    // middle panel with its frame (its wings are folded forward, so they stay as they are).
    private static bool Face(string name, out Rect face)
    {
        face = default;
        if (name.StartsWith("Chalkboard"))
        {
            face = Rect.MinMaxRect(-2.27f, 0f, 2.27f, 1.97f);
            return true;
        }
        var m = Regex.Match(name, @"^Board(?:Dark)?_(\d+(?:\.\d+)?)x(\d+(?:\.\d+)?)");
        if (!m.Success)
            return false;
        float w = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        float h = float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        face = Rect.MinMaxRect(-w * 0.5f, 0f, w * 0.5f, h);
        return true;
    }

    private static void Draw(Job job)
    {
        Face(job.Board.name, out var face);
        // just in front of the frontmost sprite on the board, facing out like them
        float z = job.Parts.Max(p => job.Board.InverseTransformPoint(p.transform.position).z) + 0.002f;

        var flat = new GameObject(Prefix + Path.GetFileNameWithoutExtension(job.Path));
        Undo.RegisterCreatedObjectUndo(flat, "Boards To Sprites");
        flat.transform.SetParent(job.Board, false);
        flat.transform.localPosition = new Vector3(face.center.x, face.center.y, z);
        flat.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // a sprite faces -z; turn it to face out
        flat.layer = job.Parts[0].gameObject.layer;
        GameObjectUtility.SetStaticEditorFlags(flat, GameObjectUtility.GetStaticEditorFlags(job.Parts[0].gameObject));
        job.Flat = flat;

        int w = Mathf.Max(1, Mathf.RoundToInt(face.width * PixelsPerUnit));
        int h = Mathf.Max(1, Mathf.RoundToInt(face.height * PixelsPerUnit));

        // back to front: lower sorting order first, then the ones further from the viewer
        var layers = job.Parts
            .OrderBy(p => p.sortingOrder)
            .ThenBy(p => job.Board.InverseTransformPoint(p.transform.position).z)
            .Select(p => new Source(p))
            .Where(s => s.Pixels != null)
            .ToList();
        // from the flat sprite's space straight into each part's, so any scale on the board or its parts is respected
        foreach (var layer in layers)
            layer.FromFlat = layer.WorldToLocal * flat.transform.localToWorldMatrix;

        var output = new Color32[w * h];
        float step = 1f / Supersample;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color sum = Color.clear;
            for (int sy = 0; sy < Supersample; sy++)
            for (int sx = 0; sx < Supersample; sx++)
            {
                // the flat sprite's local space: centred, 1 unit = 1 board unit, x along the sprite
                float u = ((x + (sx + 0.5f) * step) / w - 0.5f) * face.width;
                float v = ((y + (sy + 0.5f) * step) / h - 0.5f) * face.height;
                var p = new Vector3(u, v, 0f);
                Color c = Color.clear;
                foreach (var layer in layers)
                    c = Over(layer.Sample(p), c);
                sum += c;
            }
            output[y * w + x] = sum / (Supersample * Supersample);
        }

        var png = new Texture2D(w, h, TextureFormat.RGBA32, false);
        png.SetPixels32(output);
        png.Apply();
        File.WriteAllBytes(job.Path, png.EncodeToPNG());
        Object.DestroyImmediate(png);
    }

    // "a over b", straight alpha
    private static Color Over(Color a, Color b)
    {
        float outA = a.a + b.a * (1f - a.a);
        if (outA <= 0f)
            return Color.clear;
        var rgb = ((Vector4)a * a.a + (Vector4)b * b.a * (1f - a.a)) / outA;
        return new Color(rgb.x, rgb.y, rgb.z, outA);
    }

    // one sprite on the board, read straight from its PNG (full size, whatever the import settings)
    private class Source
    {
        public readonly Color32[] Pixels;
        private readonly int _w, _h;
        public readonly Matrix4x4 WorldToLocal;
        public Matrix4x4 FromFlat;
        private readonly Sprite _sprite;
        private readonly Color _tint;
        private readonly float _scale;

        public Source(SpriteRenderer sr)
        {
            WorldToLocal = sr.transform.worldToLocalMatrix;
            _sprite = sr.sprite;
            _tint = sr.color;
            string path = AssetDatabase.GetAssetPath(_sprite.texture);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(path)))
                return;
            _w = tex.width;
            _h = tex.height;
            Pixels = tex.GetPixels32();
            Object.DestroyImmediate(tex);
            _scale = (float)_w / _sprite.texture.width;
        }

        public Color Sample(Vector3 flatPoint)
        {
            var local = FromFlat.MultiplyPoint3x4(flatPoint);
            var rect = _sprite.textureRect;
            float px = (local.x * _sprite.pixelsPerUnit + _sprite.pivot.x + rect.x) * _scale - 0.5f;
            float py = (local.y * _sprite.pixelsPerUnit + _sprite.pivot.y + rect.y) * _scale - 0.5f;
            if (px < rect.x * _scale - 0.5f || py < rect.y * _scale - 0.5f
                || px > rect.xMax * _scale - 0.5f || py > rect.yMax * _scale - 0.5f)
                return Color.clear;
            int ix = Mathf.FloorToInt(px), iy = Mathf.FloorToInt(py);
            float fx = px - ix, fy = py - iy;
            Color a = At(ix, iy), b = At(ix + 1, iy), c = At(ix, iy + 1), d = At(ix + 1, iy + 1);
            // premultiplied bilinear, so transparent edges don't bleed dark
            Vector4 pa = Pre(a), pb = Pre(b), pc = Pre(c), pd = Pre(d);
            var p = Vector4.Lerp(Vector4.Lerp(pa, pb, fx), Vector4.Lerp(pc, pd, fx), fy);
            var col = p.w > 0f ? new Color(p.x / p.w, p.y / p.w, p.z / p.w, p.w) : Color.clear;
            return col * _tint;
        }

        private static Vector4 Pre(Color c) => new Vector4(c.r * c.a, c.g * c.a, c.b * c.a, c.a);

        private Color At(int x, int y) => Pixels[Mathf.Clamp(y, 0, _h - 1) * _w + Mathf.Clamp(x, 0, _w - 1)];
    }

    private static Sprite Import(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 4096;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Class101_Mathematics_Chalkboard, Class101_Mathematics_Board_Geometry, Class102_Chemistry_Board_PeriodicTable
    // where a board hangs, room first like the drawings: Class101_Mathematics, Corridor, EntranceHall
    private static string Place(Transform board, Transform school)
    {
        var chain = new List<string>();
        for (var x = board.parent; x != null && x != school; x = x.parent)
            chain.Insert(0, x.name);
        if (chain.Count >= 3 && chain[1] == "Classrooms")
            return chain[2].Replace("Classroom_", "Class");
        return chain.Count >= 2 ? chain[1] : chain.Count == 1 ? chain[0] : "School";
    }

    private static string FileName(string place, Transform board, List<SpriteRenderer> parts)
    {
        if (board.name.StartsWith("Chalkboard"))
            return place + "_Chalkboard";
        // the header lettering names the stand (Class101_Mathematics_Board_Geometry) ...
        foreach (var p in parts)
        {
            string path = AssetDatabase.GetAssetPath(p.sprite);
            if (path.StartsWith(LetteringFolder))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                int at = name.IndexOf("_Board_");
                if (at >= 0)
                    return place + name.Substring(at);
            }
        }
        // ... otherwise the drawing on it does (Class102_Chemistry_PeriodicTable -> Board_PeriodicTable)
        string drawing = parts.OrderByDescending(p => p.sprite.rect.width * p.sprite.rect.height).First().sprite.name;
        string what = drawing.StartsWith(place + "_") ? drawing.Substring(place.Length + 1) : drawing;
        return $"{place}_Board_{what}";
    }

    private static string FreePath(string name, HashSet<string> taken)
    {
        string path = $"{Folder}/{name}.png";
        for (int n = 2; taken.Contains(path) || File.Exists(path); n++)
            path = $"{Folder}/{name}_{n}.png";
        taken.Add(path);
        return path;
    }
}
#endif
