//
//  Outline.cs
//  QuickOutline
//
//  Created by Chris Nolet on 3/30/18.
//  Copyright © 2018 Chris Nolet. All rights reserved.
//

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[DisallowMultipleComponent]

public class Outline : MonoBehaviour {
  // read-of-mask: drawn by ScreenOutlines as an outline round the part of the object the camera
  // actually sees - over everything, but never round what's hidden behind a wall or inside a
  // cabinet. Colour and width as before (width: thousandths of the view height, so the same on
  // screen near and far); the Mode is no longer used. The baked smooth normals below are kept only
  // so the objects that carry them stay unchanged; nothing reads them at runtime any more.

  public enum Mode {
    OutlineAll,
    OutlineVisible,
    OutlineHidden,
    OutlineAndSilhouette,
    OutlineAndAdditiveHidden,
    SilhouetteOnly
  }

  public Mode OutlineMode {
    get { return outlineMode; }
    set { outlineMode = value; }
  }

  public Color OutlineColor {
    get { return outlineColor; }
    set { outlineColor = value; }
  }

  public float OutlineWidth {
    get { return outlineWidth; }
    set { outlineWidth = value; }
  }

  [Serializable]
  private class ListVector3 {
    public List<Vector3> data;
  }

  [SerializeField]
  private Mode outlineMode;

  [SerializeField]
  private Color outlineColor = Color.white;

  [SerializeField, Range(0f, 100f)]
  private float outlineWidth = 2f;

  [Header("Optional")]

  [SerializeField, Tooltip("Precompute enabled: Per-vertex calculations are performed in the editor and serialized with the object. "
  + "Precompute disabled: Per-vertex calculations are performed at runtime in Awake(). This may cause a pause for large meshes.")]
  private bool precomputeOutline;

  [SerializeField, HideInInspector]
  private List<Mesh> bakeKeys = new List<Mesh>();

  [SerializeField, HideInInspector]
  private List<ListVector3> bakeValues = new List<ListVector3>();

  // read-of-mask: precomputed normals live in shared OutlineSmoothNormals assets (one per mesh)
  // instead of bakeKeys/bakeValues above, which are kept only so un-migrated objects still work.
  [SerializeField, HideInInspector]
  private List<OutlineSmoothNormals> sharedBakes = new List<OutlineSmoothNormals>();

  private Renderer[] renderers;

  /// <summary>Everything this outline goes round (its object and the ones under it).</summary>
  public Renderer[] Renderers => renderers ??= GetComponentsInChildren<Renderer>();

  void Awake() {
    renderers = GetComponentsInChildren<Renderer>();
  }

  void OnEnable() {
    ScreenOutlines.Add(this);
  }

  void OnDisable() {
    ScreenOutlines.Remove(this);
  }

  void OnValidate() {

    // Clear cache when baking is disabled or corrupted
    if (!precomputeOutline && (bakeKeys.Count != 0 || sharedBakes.Count != 0) || bakeKeys.Count != bakeValues.Count) {
      bakeKeys.Clear();
      bakeValues.Clear();
      sharedBakes.Clear();
    }

#if UNITY_EDITOR
    // Generate smooth normals when baking is enabled (asset creation isn't allowed inside OnValidate)
    if (precomputeOutline && bakeKeys.Count == 0 && sharedBakes.Count == 0 && !Application.isPlaying) {
      UnityEditor.EditorApplication.delayCall += () => {
        if (this != null && precomputeOutline && sharedBakes.Count == 0) {
          Bake();
        }
      };
    }
#endif
  }

#if UNITY_EDITOR
  /// <summary>Points this Outline at shared smooth-normal assets for every mesh under it, replacing any inline data.</summary>
  public void Bake(bool forceRebake = false) {
    sharedBakes.Clear();
    bakeKeys.Clear();
    bakeValues.Clear();

    // Generate smooth normals for each mesh
    var bakedMeshes = new HashSet<Mesh>();

    foreach (var meshFilter in GetComponentsInChildren<MeshFilter>(true)) {

      // Skip duplicates
      if (!bakedMeshes.Add(meshFilter.sharedMesh)) {
        continue;
      }

      // Meshes that aren't assets (e.g. scene-embedded ProBuilder meshes) are small and computed at runtime
      var shared = OutlineSmoothNormals.GetOrCreate(meshFilter.sharedMesh, forceRebake);
      if (shared != null) {
        sharedBakes.Add(shared);
      }
    }

    // Skinned meshes too (their smooth normals go into tangents at runtime, see LoadSmoothNormals)
    foreach (var skinnedMeshRenderer in GetComponentsInChildren<SkinnedMeshRenderer>(true)) {
      if (!bakedMeshes.Add(skinnedMeshRenderer.sharedMesh)) {
        continue;
      }

      var shared = OutlineSmoothNormals.GetOrCreate(skinnedMeshRenderer.sharedMesh, forceRebake);
      if (shared != null) {
        sharedBakes.Add(shared);
      }
    }

    UnityEditor.EditorUtility.SetDirty(this);
    if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this)) {
      UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
    }
  }

  // Used by the migration tool to verify coverage.
  public bool HasSharedBakeFor(Mesh mesh) => FindSharedBake(mesh) != null;
  public bool HasInlineBakeData => bakeKeys.Count != 0 || bakeValues.Count != 0;
  public bool PrecomputeOutline => precomputeOutline;
#endif

  OutlineSmoothNormals FindSharedBake(Mesh mesh) {
    for (int i = 0; i < sharedBakes.Count; i++) {
      if (sharedBakes[i] != null && sharedBakes[i].Matches(mesh)) {
        return sharedBakes[i];
      }
    }
    return null;
  }
}
