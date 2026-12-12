using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Draws a world-space UI graphic (an Image, a TextMeshProUGUI, TMP's sub-meshes) over everything:
/// it ignores the depth of the scene, so no wall, door or shelf can hide it or cut through it.
/// Put it on the graphic's object; WorldHintLabel adds it to its own parts.
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class DrawOnTop : MonoBehaviour, IMaterialModifier
{
    private static readonly int ZTestId = Shader.PropertyToID("unity_GUIZTestMode");
    private const int OverlayQueue = (int)RenderQueue.Overlay;

    // one copy per base material, shared by every graphic drawn on top
    private static readonly Dictionary<Material, Material> Copies = new Dictionary<Material, Material>();

    public Material GetModifiedMaterial(Material baseMaterial)
    {
        if (baseMaterial == null)
            return null;
        if (!Copies.TryGetValue(baseMaterial, out var copy) || copy == null)
        {
            copy = new Material(baseMaterial)
            {
                name = baseMaterial.name + " (On Top)",
                hideFlags = HideFlags.HideAndDontSave,
            };
            Copies[baseMaterial] = copy;
        }
        copy.CopyPropertiesFromMaterial(baseMaterial);   // follow changes to the base (font atlas growing, etc.)
        copy.SetInt(ZTestId, (int)CompareFunction.Always);
        copy.renderQueue = OverlayQueue;
        return copy;
    }

    private void OnEnable() => Refresh();
    private void OnDisable() => Refresh();

    private void Refresh()
    {
        if (TryGetComponent<Graphic>(out var graphic))
            graphic.SetMaterialDirty();
    }
}
