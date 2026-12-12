using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Any picture put in Sprites/Payment is ready to use in a payment straight away (as a product, a
/// note, a hand ...). Unity can bring a new PNG in as a plain texture, or as a "Multiple" sprite
/// with no slices - either way with no sprite inside to assign. This turns those into one whole
/// sprite as soon as they arrive. A picture that already has a sprite is left alone, whatever its
/// settings.
/// </summary>
public class PaymentSpriteImport : AssetPostprocessor
{
    public const string Folder = "Assets/_Project/Sprites/Payment";
    private static readonly System.Collections.Generic.HashSet<string> Tried = new System.Collections.Generic.HashSet<string>();

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported.Concat(moved))
            if (path.StartsWith(Folder + "/"))
                Fix(path);
    }

    // the pictures that were already there before this script
    [InitializeOnLoadMethod]
    private static void OnLoad() => EditorApplication.delayCall += () => FixFolder();

    /// <summary>Makes a single sprite of every picture in the folder that has none; returns how many.</summary>
    public static int FixFolder()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            return 0;
        return AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }).Count(guid => Fix(AssetDatabase.GUIDToAssetPath(guid)));
    }

    private static bool Fix(string path)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            return false;
        bool hasSprite = importer.textureType == TextureImporterType.Sprite
                      && AssetDatabase.LoadAllAssetRepresentationsAtPath(path).OfType<Sprite>().Any();
        // (tried once already and it still has none: leave it, don't go round in circles)
        if (hasSprite || !Tried.Add(path))
            return false;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        Debug.Log($"[Payment] '{path}' is now a sprite, ready to use.");
        return true;
    }
}
