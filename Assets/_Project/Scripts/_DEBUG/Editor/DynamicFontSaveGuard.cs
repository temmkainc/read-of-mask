#if UNITY_EDITOR
// Keeps the dynamic TextMesh Pro fonts from being saved.
//
// A dynamic font adds each letter it hasn't drawn yet to its atlas (opening a diary page in Play mode is
// enough), marks itself dirty, and the next save writes thousands of changed lines into its .asset. Those
// letters are a cache: the fonts clear them on build anyway (Clear Dynamic Data On Build), so the files
// only make noise in git. This drops dynamic font assets from every save; the letters still work while
// the editor is open and are drawn again the next time.
//
// To change a font's settings on purpose, turn on Tools > Read of Mask > Allow Saving Dynamic Fonts,
// save, and turn it off again.

using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

public class DynamicFontSaveGuard : AssetModificationProcessor
{
    private const string MenuPath = "Tools/Read of Mask/Allow Saving Dynamic Fonts";
    private const string PrefKey = "ReadOfMask.AllowSavingDynamicFonts";

    private static bool Allowed
    {
        get => EditorPrefs.GetBool(PrefKey, false);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        Allowed = !Allowed;
        Debug.Log(Allowed
            ? "[DynamicFontSaveGuard] Dynamic fonts will be saved. Turn this off again when you're done."
            : "[DynamicFontSaveGuard] Dynamic fonts are no longer saved.");
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Allowed);
        return true;
    }

    private static string[] OnWillSaveAssets(string[] paths)
    {
        if (Allowed)
            return paths;
        return paths.Where(path => !IsDynamicFont(path)).ToArray();
    }

    private static bool IsDynamicFont(string path)
    {
        if (!path.EndsWith(".asset") || AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(TMP_FontAsset))
            return false;
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        return font != null && font.atlasPopulationMode != AtlasPopulationMode.Static;
    }
}
#endif
