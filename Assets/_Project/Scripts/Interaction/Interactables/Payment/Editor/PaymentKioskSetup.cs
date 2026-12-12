using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sets up paying at Chapter 03's kiosk, and the shared payment assets with it:
///  - imports the pictures in Sprites/Payment as sprites;
///  - makes Data/Payment/PaymentArt and a Money asset per note and coin (existing ones are kept,
///    only their empty slots are filled, so repainted or re-pointed art is never undone);
///  - puts a "Payment" object on the kiosk's counter: the interactable, the board lying on the
///    counter, the camera point above it and the shutter that closes the hatch once we've paid.
///    Run again after moving the counter or the hatch's frames to re-seat it;
///    the price, wallet and events set on it are kept.
/// Run with Chapter_03 open, out of Play mode. For another place, copy the Payment object there.
/// </summary>
public static class PaymentKioskSetup
{
    private const string SpriteFolder = "Assets/_Project/Sprites/Payment";
    private const string DataFolder = "Assets/_Project/Data/Payment";

    [MenuItem("Tools/Read of Mask/Payment/Set Up Kiosk Payment")]
    private static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[Payment] Leave Play mode first.");
            return;
        }

        var log = new System.Text.StringBuilder("[Payment] Kiosk payment set up.\n");
        ImportSprites(log);
        var art = MakeArt(log);
        var money = MakeMoney(log);
        AssetDatabase.SaveAssets();

        var counter = FindCounter();
        if (counter == null)
        {
            Debug.LogWarning(log + "  No kiosk counter in the open scenes (an object named 'Counter' under 'Kiosk') - open Chapter_03 and run again. The assets are ready.");
            return;
        }

        Place(counter, art, money, log);
        EditorSceneManager.MarkSceneDirty(counter.gameObject.scene);
        Debug.Log(log.ToString());
    }

    // ── assets ──────────────────────────────────────────────────────────────────

    private static void ImportSprites(System.Text.StringBuilder log)
    {
        int changed = PaymentSpriteImport.FixFolder();
        if (changed > 0)
            log.AppendLine($"  {changed} pictures in {SpriteFolder} imported as sprites");
    }

    private static Sprite Picture(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteFolder}/{name}.png");

    private static T Asset<T>(string name, out bool isNew) where T : ScriptableObject
    {
        if (!AssetDatabase.IsValidFolder(DataFolder))
        {
            Directory.CreateDirectory(DataFolder);
            AssetDatabase.Refresh();
        }
        string path = $"{DataFolder}/{name}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        isNew = asset == null;
        if (isNew)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }
        return asset;
    }

    private static PaymentArt MakeArt(System.Text.StringBuilder log)
    {
        var art = Asset<PaymentArt>("PaymentArt", out bool isNew);
        art.Tray = art.Tray != null ? art.Tray : Picture("Tray");
        art.HandOpen = art.HandOpen != null ? art.HandOpen : Picture("Hand_Open");
        art.HandGrab = art.HandGrab != null ? art.HandGrab : Picture("Hand_Grab");
        art.SellerHand = art.SellerHand != null ? art.SellerHand : Picture("Hand_Seller");
        art.PriceNote = art.PriceNote != null ? art.PriceNote : Picture("PriceNote");
        if (art.Digits == null || art.Digits.Length != 10)
            art.Digits = new Sprite[10];
        for (int i = 0; i < 10; i++)
            if (art.Digits[i] == null)
                art.Digits[i] = Picture($"Digit_{i}");
        EditorUtility.SetDirty(art);
        if (isNew)
            log.AppendLine($"  made {DataFolder}/PaymentArt.asset");
        return art;
    }

    // value -> its Money asset; the sample set is notes of 5, 10, 20, 50 and coins of 1, 2
    private static Dictionary<int, MoneyDenomination> MakeMoney(System.Text.StringBuilder log)
    {
        var all = new Dictionary<int, MoneyDenomination>();
        var set = new (int value, bool coin, float width)[]
        {
            (1, true, 0.065f), (2, true, 0.075f), (5, false, 0.2f), (10, false, 0.2f), (20, false, 0.2f), (50, false, 0.2f),
        };
        int made = 0;
        foreach (var (value, coin, width) in set)
        {
            string name = coin ? $"Money_Coin_{value}" : $"Money_Note_{value}";
            var asset = Asset<MoneyDenomination>(name, out bool isNew);
            var so = new SerializedObject(asset);
            if (isNew)
            {
                so.FindProperty("_value").intValue = value;
                so.FindProperty("_width").floatValue = width;
                so.FindProperty("_isCoin").boolValue = coin;
                made++;
            }
            var sprite = so.FindProperty("_sprite");
            if (sprite.objectReferenceValue == null)
                sprite.objectReferenceValue = Picture(name);
            so.ApplyModifiedPropertiesWithoutUndo();
            all[value] = asset;
        }
        if (made > 0)
            log.AppendLine($"  made {made} Money assets in {DataFolder}");
        return all;
    }

    // ── the kiosk ───────────────────────────────────────────────────────────────

    private static Renderer FindCounter()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Counter" && t.GetComponent<Renderer>() != null && HasParentNamed(t, "Kiosk"))
                        return t.GetComponent<Renderer>();
        return null;
    }

    private static bool HasParentNamed(Transform t, string name)
    {
        for (var p = t.parent; p != null; p = p.parent)
            if (p.name == name)
                return true;
        return false;
    }

    private static Transform ParentNamed(Transform t, string name)
    {
        for (var p = t.parent; p != null; p = p.parent)
            if (p.name == name)
                return p;
        return null;
    }

    private static void Place(Renderer counter, PaymentArt art, Dictionary<int, MoneyDenomination> money, System.Text.StringBuilder log)
    {
        var kiosk = ParentNamed(counter.transform, "Kiosk");
        var bounds = counter.bounds;
        var top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);

        // "away from us" is towards the seller, across the counter's short side
        bool alongZ = bounds.size.z <= bounds.size.x;
        Vector3 away = alongZ ? Vector3.forward : Vector3.right;
        var granny = kiosk.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("Granny"));
        if (granny != null && Vector3.Dot(granny.position - top, away) < 0f)
            away = -away;

        var existing = kiosk.Find("Payment");
        bool isNew = existing == null;
        GameObject root = isNew ? new GameObject("Payment") : existing.gameObject;
        if (isNew)
            Undo.RegisterCreatedObjectUndo(root, "Set up kiosk payment");
        root.transform.SetParent(kiosk, true);
        root.layer = LayerMask.NameToLayer("Interactable");
        root.transform.SetPositionAndRotation(top, Quaternion.LookRotation(away, Vector3.up));

        // what the player looks at to start: the space over the counter, in the hatch
        var box = Get<BoxCollider>(root);
        float across = alongZ ? bounds.size.z : bounds.size.x;
        box.size = new Vector3(Mathf.Min(alongZ ? bounds.size.x : bounds.size.z, 1.8f), 0.9f, across);
        box.center = new Vector3(0f, 0.45f, 0f);

        var board = Child(root.transform, "Board");
        board.SetPositionAndRotation(top + Vector3.up * 0.01f, Quaternion.LookRotation(Vector3.down, away));
        var boardScript = Get<PaymentBoard>(board.gameObject);
        Set(boardScript, "_art", art);

        // the camera hangs here, looking straight down; it sets its own height to fit the screen
        var point = Child(board, "CameraPoint");
        point.localPosition = new Vector3(0f, 0f, -0.8f);
        point.localRotation = Quaternion.identity;
        var look = Get<InteractionLookPoint>(point.gameObject);
        var lookSo = new SerializedObject(look);
        lookSo.FindProperty("_maxVerticalAngle").floatValue = 0f;
        lookSo.FindProperty("_maxHorizontalAngle").floatValue = 0f;
        lookSo.ApplyModifiedPropertiesWithoutUndo();

        var payment = Get<PaymentInteractable>(root);
        var so = new SerializedObject(payment);
        so.FindProperty("_board").objectReferenceValue = boardScript;
        so.FindProperty("<CameraSnapPoint>k__BackingField").objectReferenceValue = look;
        if (isNew)
        {
            // the sample: a list of three things for 37, out of 102 in notes and coins
            so.FindProperty("_hintLabel").stringValue = "Buy";
            so.FindProperty("_hintYOffset").floatValue = 0.55f;
            so.FindProperty("_price").intValue = 37;
            so.FindProperty("_shoppingList").objectReferenceValue = Picture("ShoppingList");
            var wallet = so.FindProperty("_wallet");
            var have = new (int value, int count)[] { (50, 1), (20, 1), (10, 2), (5, 1), (2, 2), (1, 3) };
            wallet.arraySize = have.Length;
            for (int i = 0; i < have.Length; i++)
            {
                var entry = wallet.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("Money").objectReferenceValue = money[have[i].value];
                entry.FindPropertyRelative("Count").intValue = have[i].count;
            }
            var products = so.FindProperty("_products");
            var pictures = new[] { "Product_Bread", "Product_Milk", "Product_Can" };
            products.arraySize = pictures.Length;
            for (int i = 0; i < pictures.Length; i++)
                products.GetArrayElementAtIndex(i).objectReferenceValue = Picture(pictures[i]);
        }
        var shutter = PlaceShutter(counter, root.transform, log);
        if (shutter != null)
            so.FindProperty("_shutter").objectReferenceValue = shutter;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(root);

        log.AppendLine(isNew
            ? $"  placed '{PathOf(root.transform)}' on the counter, seller towards {away}: price 37, a sample wallet of 102"
            : $"  re-seated '{PathOf(root.transform)}' on the counter (its price, wallet and events kept)");
    }

    // The window's shutter: a board filling the hatch's opening, between the frames on its sides,
    // from the counter up to the frame over it. It's hidden until the paying is done (HatchShutter).
    private static HatchShutter PlaceShutter(Renderer counter, Transform payment, System.Text.StringBuilder log)
    {
        var hatch = counter.transform.parent;
        var frames = hatch.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Frame_")).ToList();
        var top = frames.FirstOrDefault(r => r.name.StartsWith("Frame_Top"));
        var sides = frames.Where(r => r != top && (r.name.StartsWith("Frame_Left") || r.name.StartsWith("Frame_Right")))
                          .OrderBy(r => payment.InverseTransformPoint(r.bounds.center).x).ToList();
        if (top == null || sides.Count < 2)
        {
            log.AppendLine("  no shutter: the hatch has no Frame_Left / Frame_Right / Frame_Top to fit it to");
            return null;
        }

        // the opening, in the payment's space: x across, y up from the counter, z towards the seller
        (Vector3 min, Vector3 max) left = Local(sides[0], payment), right = Local(sides[sides.Count - 1], payment), over = Local(top, payment);
        float x0 = left.max.x, x1 = right.min.x, y1 = over.min.y;
        float z = (over.min.z + over.max.z) * 0.5f;
        const float thickness = 0.05f;

        var existing = payment.Find("Shutter");
        GameObject go = existing != null ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (existing == null)
        {
            go.name = "Shutter";
            Undo.RegisterCreatedObjectUndo(go, "Set up kiosk payment");
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(payment, false);
            go.layer = 0;
        }
        go.transform.localRotation = Quaternion.identity;
        go.transform.localPosition = new Vector3((x0 + x1) * 0.5f, y1 * 0.5f, z);
        go.transform.localScale = new Vector3(x1 - x0, y1, thickness);
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = top.sharedMaterial;
        renderer.enabled = false;       // out of the way while editing; it shows itself as it rolls down
        var shutter = Get<HatchShutter>(go);
        log.AppendLine($"  shutter over the hatch: {x1 - x0:0.00} wide, {y1:0.00} high (hidden until paid)");
        return shutter;
    }

    // a renderer's box in another object's space
    private static (Vector3 min, Vector3 max) Local(Renderer r, Transform space)
    {
        var b = r.bounds;
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 p = space.InverseTransformPoint(corner);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }
        return (min, max);
    }

    private static T Get<T>(GameObject go) where T : Component =>
        go.TryGetComponent<T>(out var c) ? c : Undo.AddComponent<T>(go);

    private static Transform Child(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
        }
        child.gameObject.layer = parent.gameObject.layer == LayerMask.NameToLayer("Interactable") ? 0 : parent.gameObject.layer;
        return child;
    }

    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
}
