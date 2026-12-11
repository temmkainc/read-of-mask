// Procedural textures for the Level 09 school, near the white of the game's other places, with darks
// only where the game draws its ink lines (blackboards, window frames, the thin wall rail): the poured
// terrazzo of a post-Soviet school's corridors and canteen (and the older checkered tiles), painted
// classroom floorboards, the gym's narrow strips and small ceramic toilet tiles; the glossy oil paint
// of the lower walls and their trim, whitewashed plaster for the upper walls and ceilings; and for the
// furniture, speckled laminate, worn metal, painted wood, white-painted window frames and radiators,
// blackboards, wool, porcelain, plant leaves and mirror.
// Generated once (SchoolBuilder calls this) and kept as PNGs, so they can be painted over or
// replaced like any other texture; delete one and the next build draws it again, or redraw them all
// (Tools/Read of Mask/School Props/Redraw School Textures).

#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SchoolTextures
{
    private const string Folder = "Assets/_Project/Materials/School";
    private const int Size = 1024;

    private static readonly string[] Floors = { "Tiles", "Terrazzo", "Boards", "Gym", "SmallTiles" };

    // floors are School_Floor_*, everything else just School_*
    private static string AssetName(string name) => System.Array.IndexOf(Floors, name) >= 0 ? $"School_Floor_{name}" : $"School_{name}";

    /// <summary>Makes (or loads) the material. <paramref name="metresPerTexture"/> is how much surface one copy of the texture covers.</summary>
    public static Material Get(string name, float metresPerTexture, float smoothness)
    {
        string matPath = $"{Folder}/{AssetName(name)}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat != null)
        {
            // its texture deleted, to have it drawn again
            if (mat.GetTexture("_BaseMap") == null)
                mat.SetTexture("_BaseMap", Texture(name));
            return mat;
        }

        var texture = Texture(name);
        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = AssetName(name) };
        mat.SetTexture("_BaseMap", texture);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTextureScale("_BaseMap", Vector2.one / metresPerTexture);
        mat.SetFloat("_Smoothness", smoothness);
        AssetDatabase.CreateAsset(mat, matPath);
        return mat;
    }

    private static readonly string[] Names =
    {
        "Tiles", "Boards", "Gym", "WallPaint", "Trim", "Plaster", "Laminate", "Metal", "Terrazzo", "WoodPaint", "WindowPaint",
        "Chalkboard", "Porcelain", "Fabric", "FabricLight", "Leather", "Leaf", "Foliage", "Mirror", "SmallTiles",
    };

    [MenuItem("Tools/Read of Mask/School Props/Redraw School Textures")]
    public static void RedrawAllMenu()
    {
        if (!EditorUtility.DisplayDialog("Redraw school textures",
                $"Redraw every texture in {Folder}/Textures from the code? Anything you painted there will be replaced.", "Redraw", "Cancel"))
            return;
        RedrawAll();
    }

    /// <summary>Draws every school texture that's there again, in place (same files, same materials).</summary>
    public static void RedrawAll()
    {
        foreach (var name in Names)
            if (AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/Textures/{AssetName(name)}.png") != null)
                Texture(name, redraw: true);
    }

    private static Texture2D Texture(string name, bool redraw = false)
    {
        string path = $"{Folder}/Textures/{AssetName(name)}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null && !redraw)
            return existing;

        var pixels = name switch
        {
            "Tiles" => TerrazzoTiles(),
            // clean whites like the Chapter 02 yard: faint texture, light seams, only the blackboards dark
            "Boards" => SimpleBoards(planks: 6, baseShade: 0.97f, seam: 0.84f, variation: 0.025f, seed: 3),
            "Gym" => SimpleBoards(planks: 10, baseShade: 0.98f, seam: 0.88f, variation: 0.015f, seed: 9),
            "WallPaint" => OilPaint(baseShade: 1f, streaks: 0.012f, wear: 0.008f, chips: 0f, seed: 31),
            "Trim" => OilPaint(baseShade: 0.86f, streaks: 0.02f, wear: 0.02f, chips: 0.006f, seed: 41),
            "Plaster" => Plaster(baseShade: 1f, mottle: 0.008f, seed: 51),
            "Laminate" => Laminate(baseShade: 1f, seed: 61),
            "Metal" => OilPaint(baseShade: 0.92f, streaks: 0.012f, wear: 0.02f, chips: 0.004f, seed: 71),
            "Terrazzo" => Terrazzo(),
            "WoodPaint" => OilPaint(baseShade: 0.97f, streaks: 0.02f, wear: 0.02f, chips: 0.005f, seed: 81),
            "WindowPaint" => OilPaint(baseShade: 1f, streaks: 0.012f, wear: 0.012f, chips: 0.003f, seed: 91),
            "Chalkboard" => Chalkboard(),
            "Porcelain" => Plaster(baseShade: 1f, mottle: 0.006f, seed: 101),
            "Fabric" => Fabric(baseShade: 0.88f, seed: 111),
            "FabricLight" => Fabric(baseShade: 0.98f, seed: 121),
            "Leather" => Fabric(baseShade: 0.84f, seed: 131),
            "Leaf" => Plaster(baseShade: 0.82f, mottle: 0.05f, seed: 141),
            "Foliage" => Plaster(baseShade: 0.92f, mottle: 0.04f, seed: 181),
            "Mirror" => Plaster(baseShade: 0.86f, mottle: 0.015f, seed: 151),
            _ => SmallTiles(),
        };

        if (!AssetDatabase.IsValidFolder(Folder + "/Textures"))
            AssetDatabase.CreateFolder(Folder, "Textures");
        var tex = new Texture2D(Size, Size, TextureFormat.RGB24, true);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // 4 x 4 big tiles, light and dark in a checker, speckled with chips like terrazzo, a bit worn
    private static Color[] TerrazzoTiles()
    {
        const int tile = Size / 4, grout = 3;
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int tx = x / tile, ty = y / tile, lx = x % tile, ly = y % tile;
            float v = ((tx + ty) & 1) == 0 ? 0.98f : 0.9f;
            v += (Hash(tx, ty, 1) - 0.5f) * 0.02f;
            v += (Noise(x, y, 96, 2) - 0.5f) * 0.025f;                      // wear
            if (Hash(x / 3, y / 3, 7) > 0.93f)                                // terrazzo chips
                v += (Hash(x / 3, y / 3, 8) - 0.5f) * 0.12f;
            v += (Hash(x, y, 5) - 0.5f) * 0.015f;

            int edge = Mathf.Min(Mathf.Min(lx, tile - 1 - lx), Mathf.Min(ly, tile - 1 - ly));
            if (edge < grout)
                v = 0.72f + (Hash(x, y, 11) - 0.5f) * 0.03f;
            else if (edge < grout + 3)
                v *= 0.97f;                                                   // worn tile edge
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // The poured mosaic floor of Soviet school corridors and canteens: one even shade, dense with stone
    // chips of every size, polished smooth and dulled by wear, cut into big squares by dark divider strips.
    private static Color[] Terrazzo()
    {
        const int panel = Size / 2, strip = 4;
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float v = 0.98f;
            v += (Noise(x, y, 256, 161) - 0.5f) * 0.015f;                   // poured unevenly
            v += (Noise(x, y, 48, 162) - 0.5f) * 0.015f;                    // worn paths, polish
            // chips: a few big ones, many small ones, dark and light
            if (Hash(x / 6, y / 6, 163) > 0.9f)
                v += (Hash(x / 6, y / 6, 164) - 0.5f) * 0.07f;
            else if (Hash(x / 2, y / 2, 165) > 0.78f)
                v += (Hash(x / 2, y / 2, 166) - 0.5f) * 0.05f;
            v += (Hash(x, y, 167) - 0.5f) * 0.015f;

            int lx = x % panel, ly = y % panel;
            if (Mathf.Min(lx, panel - 1 - lx) < strip / 2 || Mathf.Min(ly, panel - 1 - ly) < strip / 2)
                v = 0.8f + (Hash(x, y, 168) - 0.5f) * 0.03f;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // a well-used blackboard: dark, never quite clean - the haze of wiped chalk and old smudges
    private static Color[] Chalkboard()
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float v = 0.2f;
            v += Mathf.Max(0f, Noise(x, y / 2, 96, 171) - 0.55f) * 0.18f;  // wiped-out chalk, smeared sideways
            v += (Noise(x, y, 24, 172) - 0.5f) * 0.03f;
            v += (Hash(x, y, 173) - 0.5f) * 0.02f;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // woollen cloth: a fine weave over soft unevenness
    private static Color[] Fabric(float baseShade, int seed)
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float v = baseShade;
            v += (Noise(x, y, 128, seed) - 0.5f) * 0.03f;
            v += (((x / 3 + y / 3) & 1) == 0 ? 0.01f : -0.01f);             // the weave
            v += (Hash(x, y, seed + 1) - 0.5f) * 0.02f;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // plain, drawn-looking boards: each a flat shade with a little variation, thin seams, staggered joints - no grain
    private static Color[] SimpleBoards(int planks, float baseShade, float seam, float variation, int seed)
    {
        int width = Size / planks, length = Size / 2;
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int plank = x / width, lx = x % width;
            int along = (y + (plank % 2) * (length / 2) + (int)(Hash(plank, 0, seed) * 3) * (length / 6)) % Size;
            int board = along / length, ly = along % length;
            float v = baseShade + (Hash(plank, board, seed + 1) - 0.5f) * variation * 2f;
            v += (Noise(x, y, 256, seed + 2) - 0.5f) * 0.02f;
            if (lx < 3 || ly < 3)
                v = seam;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // oil paint rolled on in horizontal strokes, a little uneven, with grime and (for the dark trim) chips
    private static Color[] OilPaint(float baseShade, float streaks, float wear, float chips, int seed)
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float v = baseShade;
            // long horizontal roller strokes: noise stretched along x
            v += (Noise(x / 8, y, 24, seed) - 0.5f) * streaks;
            v += (Noise(x / 3, y, 8, seed + 1) - 0.5f) * streaks * 0.5f;
            v += (Noise(x, y, 160, seed + 2) - 0.5f) * wear;                  // grime, uneven coats
            v += (Hash(x, y, seed + 3) - 0.5f) * 0.008f;                      // fine grain
            if (chips > 0f && Noise(x, y, 6, seed + 4) > 1f - chips * 20f && Hash(x / 5, y / 5, seed + 5) > 0.6f)
                v += 0.16f;                                                    // chipped paint shows the lighter coat under it
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // whitewashed plaster: soft blotches at a few sizes, faint trowel marks, fine grain
    private static Color[] Plaster(float baseShade, float mottle, int seed)
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float v = baseShade;
            v += (Noise(x, y, 256, seed) - 0.5f) * mottle;
            v += (Noise(x, y, 64, seed + 1) - 0.5f) * mottle * 0.6f;
            v += (Noise(x, y, 16, seed + 2) - 0.5f) * mottle * 0.3f;
            v += (Noise((x + y) / 6, (x - y + Size) / 2, 32, seed + 3) - 0.5f) * mottle * 0.4f;   // diagonal trowel sweeps
            v += (Hash(x, y, seed + 4) - 0.5f) * 0.008f;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // speckled canteen laminate (formica)
    private static Color[] Laminate(float baseShade, int seed)
    {
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float v = baseShade + (Noise(x, y, 128, seed) - 0.5f) * 0.015f + (Hash(x, y, seed + 1) - 0.5f) * 0.015f;
            if (Hash(x / 2, y / 2, seed + 2) > 0.96f)
                v -= 0.05f + Hash(x / 2, y / 2, seed + 3) * 0.05f;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    // 8 x 8 small white tiles with gray grout
    private static Color[] SmallTiles()
    {
        const int tile = Size / 8, grout = 3;
        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int tx = x / tile, ty = y / tile, lx = x % tile, ly = y % tile;
            float v = 0.99f + (Hash(tx, ty, 21) - 0.5f) * 0.015f + (Noise(x, y, 128, 22) - 0.5f) * 0.015f;
            int edge = Mathf.Min(Mathf.Min(lx, tile - 1 - lx), Mathf.Min(ly, tile - 1 - ly));
            if (edge < grout)
                v = 0.88f + (Hash(x, y, 23) - 0.5f) * 0.03f;
            px[y * Size + x] = Gray(v);
        }
        return px;
    }

    private static Color Gray(float v)
    {
        v = Mathf.Clamp01(v);
        return new Color(v, v, v, 1f);
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }
    }

    // smooth value noise that tiles across the texture (cell = pixels per lattice step)
    private static float Noise(int x, int y, int cell, int seed)
    {
        int cells = Mathf.Max(1, Size / cell);
        float fx = (float)x / cell, fy = (float)y / cell;
        int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
        float tx = fx - ix, ty = fy - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        int Wrap(int i) => ((i % cells) + cells) % cells;
        float a = Hash(Wrap(ix), Wrap(iy), seed), b = Hash(Wrap(ix + 1), Wrap(iy), seed);
        float c = Hash(Wrap(ix), Wrap(iy + 1), seed), d = Hash(Wrap(ix + 1), Wrap(iy + 1), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }
}
#endif
