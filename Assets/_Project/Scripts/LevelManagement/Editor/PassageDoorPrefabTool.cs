#if UNITY_EDITOR
// The interactable double doors (PassageDoor) are one prefab, Prefabs/Double_Door_Passage.prefab.
// Place it in any doorway - big enough leaves can reach into the wall; only what's seen is outlined.
//
// Tools > Read of Mask > Doors > Update Double Doors: a one-off that brings existing doors over to it
// (it saves the open scenes; running it again changes nothing that's already done).
//  1. The prefab: each leaf gets the school's door drawing on both faces (the handle at the free edge,
//     so the 3D handle is switched off), and the door one outline, round both leaves.
//  2. Doors still put together by hand become instances of it, keeping their sizes and settings.
//  3. The school's double doors - two single doors (SingleDoorFix) side by side in one doorway -
//     become instances of it, their leaves the size and place of the old ones.

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class PassageDoorPrefabTool
{
    private const string PrefabPath = "Assets/_Project/Prefabs/Double_Door_Passage.prefab";
    private const string SchoolDoorPrefab = "Assets/_Project/Prefabs/SingleDoorFix.prefab";
    private const string DoorDrawing = "Assets/_Project/Sprites/Props/Door_Aparment_2.png";

    [MenuItem("Tools/Read of Mask/Doors/Update Double Doors")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[DoorPrefab] Leave Play mode first.");
            return;
        }

        var log = new System.Text.StringBuilder();
        var touched = new HashSet<Scene>();

        // doors still made by hand: the first becomes the prefab, the rest instances of it
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        foreach (var door in SceneDoors().OrderBy(d => d.name.Contains("ToYard") ? 0 : 1))
        {
            if (PrefabUtility.IsPartOfPrefabInstance(door.gameObject))
                continue;
            MakeInstance(door, ref prefab, log);
            touched.Add(door.gameObject.scene);
        }
        if (prefab == null)
        {
            Debug.LogWarning("[DoorPrefab] No double door to make the prefab from.");
            return;
        }

        PreparePrefab(log);

        foreach (var (group, a, b) in SchoolDoubleDoors())
        {
            ReplaceSchoolDoor(group, a, b, prefab, log);
            touched.Add(group.gameObject.scene);
        }

        // the school's: square to their walls, and leaves filling the doorway with no gaps
        foreach (var door in SceneDoors())
        {
            if (door.name != "Double_Door")
                continue;
            bool straightened = Straighten(door, log);
            bool filled = FillDoorway(door, log);
            if (straightened || filled)
                touched.Add(door.gameObject.scene);
        }

        foreach (var scene in touched)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Debug.Log($"[DoorPrefab] Double doors updated.\n{log}");
    }

    private static List<PassageDoor> SceneDoors()
    {
        var doors = new List<PassageDoor>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (scene.isLoaded)
                foreach (var root in scene.GetRootGameObjects())
                    doors.AddRange(root.GetComponentsInChildren<PassageDoor>(true));
        }
        return doors;
    }

    // ── the prefab ──────────────────────────────────────────────────────────────

    private static void PreparePrefab(System.Text.StringBuilder log)
    {
        var drawing = AssetDatabase.LoadAssetAtPath<Sprite>(DoorDrawing);
        var schoolDoor = AssetDatabase.LoadAssetAtPath<GameObject>(SchoolDoorPrefab);
        var schoolSprite = schoolDoor != null ? schoolDoor.GetComponentInChildren<SpriteRenderer>(true) : null;
        var spriteMaterial = schoolSprite != null ? schoolSprite.sharedMaterial : null;

        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var door = root.GetComponent<PassageDoor>();
            var leaves = root.GetComponentsInChildren<PassageDoorLeaf>(true);
            bool changed = false;

            // one outline for the door, round both leaves, in a leaf's colour and width
            var outline = root.GetComponent<Outline>();
            if (outline == null)
            {
                var leafOutline = leaves.Select(l => l.GetComponent<Outline>()).FirstOrDefault(o => o != null);
                outline = root.AddComponent<Outline>();
                outline.OutlineColor = leafOutline != null ? leafOutline.OutlineColor : Color.black;
                outline.OutlineWidth = leafOutline != null ? leafOutline.OutlineWidth : 10f;
                outline.enabled = false;    // HighlightManager switches it on
                changed = true;
                log.AppendLine("  prefab: one outline for the whole door");
            }
            var so = new SerializedObject(door);
            if (so.FindProperty("_outline").objectReferenceValue != outline)
            {
                so.FindProperty("_outline").objectReferenceValue = outline;
                so.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            foreach (var leaf in leaves)
            {
                var own = leaf.GetComponent<Outline>();
                if (own != null)
                {
                    Object.DestroyImmediate(own);
                    changed = true;
                }

                foreach (Transform part in leaf.transform)
                    if (part.name == "Handle" && part.gameObject.activeSelf)
                    {
                        part.gameObject.SetActive(false);   // the drawing has its own handle
                        changed = true;
                    }

                if (drawing != null && leaf.GetComponent<MeshFilter>() != null && leaf.transform.Find("Drawing_Front") == null)
                {
                    AddDrawing(leaf.transform, "Drawing_Front", +1f, drawing, spriteMaterial);
                    AddDrawing(leaf.transform, "Drawing_Back", -1f, drawing, spriteMaterial);
                    changed = true;
                    log.AppendLine($"  prefab: door drawings on {leaf.transform.parent.name}'s leaf");
                }
            }

            if (changed)
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // The drawing over one face of the leaf, the face's size, read the right way round from that
    // side, with its handle at the free edge (it's drawn on the left).
    private static void AddDrawing(Transform leaf, string name, float face, Sprite sprite, Material material)
    {
        var b = leaf.GetComponent<MeshFilter>().sharedMesh.bounds;
        var hinge = leaf.parent;

        // which of the leaf's own axes runs through it (the thinnest), up it, and across it
        Vector3 scale = leaf.lossyScale;
        int thick = Enumerable.Range(0, 3).OrderBy(i => Mathf.Abs(b.size[i] * scale[i])).First();
        int up = Enumerable.Range(0, 3).Where(i => i != thick)
            .OrderByDescending(i => Mathf.Abs(Vector3.Dot(leaf.TransformDirection(Axis(i)), Vector3.up))).First();
        int across = 3 - thick - up;

        Vector3 upLocal = Axis(up) * Mathf.Sign(Vector3.Dot(leaf.TransformDirection(Axis(up)), Vector3.up));
        Vector3 outLocal = Axis(thick) * face;

        var go = new GameObject(name);
        go.layer = leaf.gameObject.layer;
        var t = go.transform;
        t.SetParent(leaf, false);
        // seen from outside, looking along its forward: the drawing isn't mirrored
        t.localRotation = Quaternion.LookRotation(-outLocal, upLocal);
        float margin = 0.003f / Mathf.Max(Mathf.Abs(scale[thick]), 1e-4f);
        t.localPosition = b.center + outLocal * (b.extents[thick] + margin);
        Vector2 native = sprite.bounds.size;
        t.localScale = new Vector3(b.size[across] / native.x, b.size[up] / native.y, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (material != null)
            sr.sharedMaterial = material;
        sr.shadowCastingMode = ShadowCastingMode.Off;
        sr.allowOcclusionWhenDynamic = false;
        Vector3 handle = t.position - t.right * 0.25f;
        Vector3 freeEdge = t.position + t.right * 0.25f;
        sr.flipX = Vector3.Distance(handle, hinge.position) < Vector3.Distance(freeEdge, hinge.position);
    }

    private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

    // ── doors made by hand → the prefab ─────────────────────────────────────────

    private static void MakeInstance(PassageDoor door, ref GameObject prefab, System.Text.StringBuilder log)
    {
        var go = door.gameObject;
        NameParts(door);
        if (prefab == null)
        {
            string sceneName = go.name;
            go.name = "Double_Door_Passage";
            prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(go, PrefabPath, InteractionMode.UserAction);
            go.name = sceneName;
            log.AppendLine($"  made the prefab from {PathOf(go.transform)}");
            return;
        }

        var settings = new ConvertToPrefabInstanceSettings
        {
            objectMatchMode = ObjectMatchMode.ByHierarchy,
            recordPropertyOverridesOfMatches = true,
            componentsNotMatchedBecomesOverride = true,
            gameObjectsNotMatchedBecomesOverride = true,
            changeRootNameToAssetName = false,
            logInfo = true,
        };
        PrefabUtility.ConvertToPrefabInstance(go, prefab, settings, InteractionMode.UserAction);
        log.AppendLine($"  {PathOf(go.transform)} is an instance of it now");
    }

    // Hinge_Left / Hinge_Right by which side of the doorway they're on; the leaf (with PassageDoorLeaf)
    // under each is Leaf, and the part under the leaf is Handle.
    private static void NameParts(PassageDoor door)
    {
        foreach (var leaf in door.GetComponentsInChildren<PassageDoorLeaf>(true))
        {
            var hinge = leaf.transform.parent;
            if (hinge == null || hinge == door.transform)
                continue;
            bool left = door.transform.InverseTransformPoint(hinge.position).x < 0f;
            Undo.RecordObject(hinge.gameObject, "Name door parts");
            hinge.name = left ? "Hinge_Left" : "Hinge_Right";
            Undo.RecordObject(leaf.gameObject, "Name door parts");
            leaf.name = "Leaf";
            foreach (Transform part in leaf.transform)
            {
                if (part.GetComponent<SpriteRenderer>() != null)
                    continue;
                Undo.RecordObject(part.gameObject, "Name door parts");
                part.name = "Handle";
            }
        }
    }

    // ── the school's double doors → the prefab ──────────────────────────────────

    // Two single school doors (SingleDoorFix) under the same parent: the halves of a double door.
    private static List<(Transform group, GameObject a, GameObject b)> SchoolDoubleDoors()
    {
        var single = AssetDatabase.LoadAssetAtPath<GameObject>(SchoolDoorPrefab);
        var found = new List<(Transform, GameObject, GameObject)>();
        if (single == null)
            return found;

        var halves = new Dictionary<Transform, List<GameObject>>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
                continue;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.parent == null || !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
                        continue;
                    if (PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject) != single)
                        continue;
                    if (!halves.TryGetValue(t.parent, out var list))
                        halves[t.parent] = list = new List<GameObject>();
                    list.Add(t.gameObject);
                }
        }
        foreach (var kv in halves)
            if (kv.Value.Count == 2)
                found.Add((kv.Key, kv.Value[0], kv.Value[1]));
        return found;
    }

    // an old leaf's box in the world: centre, its size across, up and through, and which way is through
    private static (Vector3 centre, Vector3 size, Vector3 through) LeafBoxOf(GameObject half)
    {
        var leaf = half.GetComponentInChildren<DoorInteractable>(true);
        var filter = leaf != null ? leaf.GetComponent<MeshFilter>() : null;
        if (filter == null)
            filter = half.GetComponentInChildren<MeshFilter>(true);
        var t = filter.transform;
        var b = filter.sharedMesh.bounds;
        Vector3[] axes = { t.right, t.up, t.forward };
        Vector3 lossy = t.lossyScale;
        float[] sizes = { Mathf.Abs(b.size.x * lossy.x), Mathf.Abs(b.size.y * lossy.y), Mathf.Abs(b.size.z * lossy.z) };
        int up = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(Vector3.Dot(axes[i], Vector3.up))).First();
        int thick = Enumerable.Range(0, 3).Where(i => i != up).OrderBy(i => sizes[i]).First();
        int across = 3 - up - thick;
        return (t.TransformPoint(b.center), new Vector3(sizes[across], sizes[up], sizes[thick]), axes[thick].normalized);
    }

    private static void ReplaceSchoolDoor(Transform group, GameObject a, GameObject b, GameObject prefab, System.Text.StringBuilder log)
    {
        var boxA = LeafBoxOf(a);
        var boxB = LeafBoxOf(b);

        // the door's own frame: z through the doorway (square to the leaves, so to the wall), x along it
        // from leaf A to leaf B, on the floor
        Vector3 forward = boxA.through;
        forward.y = 0f;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        if (Vector3.Dot(right, boxB.centre - boxA.centre) < 0f)
        {
            forward = -forward;
            right = -right;
        }
        float floor = Mathf.Min(boxA.centre.y - boxA.size.y * 0.5f, boxB.centre.y - boxB.size.y * 0.5f);
        Vector3 middle = (boxA.centre + boxB.centre) * 0.5f;
        middle.y = floor;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        Undo.RegisterCreatedObjectUndo(instance, "School double door");
        instance.name = "Double_Door";
        var root = instance.transform;
        root.SetPositionAndRotation(middle, Quaternion.LookRotation(forward, Vector3.up));
        root.localScale = Vector3.one;

        foreach (var leaf in instance.GetComponentsInChildren<PassageDoorLeaf>(true))
        {
            var hinge = leaf.transform.parent;
            bool left = hinge.name.Contains("Left");
            var old = left ? boxA : boxB;
            Vector3 c = root.InverseTransformPoint(old.centre);
            float width = old.size.x;
            // the hinge at the leaf's outer edge; both leaves in one plane
            hinge.localPosition = new Vector3(left ? c.x - width * 0.5f : c.x + width * 0.5f, 0f, 0f);
            hinge.localRotation = Quaternion.identity;
            var inHinge = new Vector3(left ? width * 0.5f : -width * 0.5f, c.y, 0f);
            SetBox(leaf.transform, leaf.GetComponent<MeshFilter>().sharedMesh.bounds, inHinge, old.size);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hinge);
            PrefabUtility.RecordPrefabInstancePropertyModifications(leaf.transform);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(root);

        string what = $"{PathOf(group)}: {a.name} + {b.name}";
        Undo.DestroyObjectImmediate(a);
        Undo.DestroyObjectImmediate(b);
        log.AppendLine($"  {what} -> one double door (the prefab)");
    }

    // A converted school door turned less than 2 degrees off square: turned square, both leaves in
    // one plane through its middle.
    private static bool Straighten(PassageDoor door, System.Text.StringBuilder log)
    {
        var root = door.transform;
        float yaw = root.eulerAngles.y;
        float square = Mathf.Round(yaw / 90f) * 90f;
        float off = Mathf.Abs(Mathf.DeltaAngle(yaw, square));
        if (off < 0.01f || off > 2f)
            return false;

        Undo.RecordObject(root, "Straighten door");
        root.rotation = Quaternion.Euler(0f, square, 0f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(root);
        foreach (var leaf in door.GetComponentsInChildren<PassageDoorLeaf>(true))
        {
            var hinge = leaf.transform.parent;
            Undo.RecordObject(hinge, "Straighten door");
            hinge.localPosition = new Vector3(hinge.localPosition.x, hinge.localPosition.y, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hinge);
        }
        log.AppendLine($"  {PathOf(root)}: squared to its wall ({off:0.00} degrees)");
        return true;
    }

    // The leaves meet in the middle and reach the doorway's sides (the inner edges of the frame round
    // it, where there is one), so there's no gap anywhere when it's shut.
    private static bool FillDoorway(PassageDoor door, System.Text.StringBuilder log)
    {
        var root = door.transform;
        float half = float.MaxValue;
        if (root.parent != null)
            foreach (Transform part in root.parent)
            {
                if (!part.name.StartsWith("Casing_Left") && !part.name.StartsWith("Casing_Right"))
                    continue;
                if (!part.TryGetComponent<Renderer>(out var casing))
                    continue;
                var b = casing.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    half = Mathf.Min(half, Mathf.Abs(root.InverseTransformPoint(corner).x));
                }
            }

        bool changed = false;
        foreach (var leaf in door.GetComponentsInChildren<PassageDoorLeaf>(true))
        {
            var hinge = leaf.transform.parent;
            var filter = leaf.GetComponent<MeshFilter>();
            if (hinge == null || filter == null || filter.sharedMesh == null)
                continue;
            float side = Mathf.Sign(hinge.localPosition.x);
            float edge = half < float.MaxValue && half > 0.1f ? half : Mathf.Abs(hinge.localPosition.x);

            // the leaf's box as it is now, in the hinge's space
            var t = leaf.transform;
            var mb = filter.sharedMesh.bounds;
            var size = Vector3.zero;
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = t.localRotation * Axis(i);
                int along = Enumerable.Range(0, 3).OrderByDescending(j => Mathf.Abs(dir[j])).First();
                size[along] = Mathf.Abs(t.localScale[i] * mb.size[i]);
            }
            var centre = t.localPosition + t.localRotation * Vector3.Scale(t.localScale, mb.center);

            if (Mathf.Abs(Mathf.Abs(hinge.localPosition.x) - edge) < 1e-4f && Mathf.Abs(size.x - edge) < 1e-4f)
                continue;

            Undo.RecordObject(hinge, "Fill doorway");
            Undo.RecordObject(t, "Fill doorway");
            hinge.localPosition = new Vector3(side * edge, hinge.localPosition.y, hinge.localPosition.z);
            SetBox(t, mb, new Vector3(-side * edge * 0.5f, centre.y, centre.z), new Vector3(edge, size.y, size.z));
            PrefabUtility.RecordPrefabInstancePropertyModifications(hinge);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            changed = true;
        }
        if (changed)
            log.AppendLine($"  {PathOf(root)}: leaves fill the doorway ({edge2(half)} each side of the middle)");
        return changed;

        static string edge2(float h) => h < float.MaxValue ? $"{h:0.000} m" : "meeting in the middle";
    }

    // Places and sizes a box-mesh object so its mesh fills a box given in its parent's space (axis
    // aligned there), whichever way round the mesh lies in it.
    private static void SetBox(Transform t, Bounds meshBounds, Vector3 centre, Vector3 size)
    {
        var scale = t.localScale;
        for (int i = 0; i < 3; i++)
        {
            Vector3 dir = t.localRotation * Axis(i);
            int along = Enumerable.Range(0, 3).OrderByDescending(j => Mathf.Abs(dir[j])).First();
            scale[i] = size[along] / Mathf.Max(meshBounds.size[i], 1e-6f);
        }
        t.localScale = scale;
        t.localPosition = centre - t.localRotation * Vector3.Scale(scale, meshBounds.center);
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
