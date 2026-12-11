using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Places the snack and drink vending machines against the corridor wall.
public static class VendingMachinesPlacer
{
    const string Folder = LobbyArtImporter.ArtRoot + "/Props/";

    [MenuItem("Tools/Repair Kit 101/Place Vending Machines")]
    static void Place()
    {
        var old = GameObject.Find("VendingMachines");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("VendingMachines");
        Undo.RegisterCreatedObjectUndo(root, "Place Vending Machines");
        Add(root, "vending_snack", VendingShop.Kind.Snack, 20f, new Vector3(24.0f, 17.02f, 0));
        Add(root, "vending_drink", VendingShop.Kind.Drink, 25f, new Vector3(25.2f, 17.02f, 0));

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Vending] Placed " + root.transform.childCount + " machines");
    }

    static void Add(GameObject root, string file, VendingShop.Kind kind, float amount, Vector3 pos)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Folder + file + ".png");
        if (sprite == null) { Debug.LogWarning("[Vending] Missing " + Folder + file + ".png"); return; }

        var go = new GameObject(kind == VendingShop.Kind.Snack ? "SnackMachine" : "DrinkMachine");
        go.transform.SetParent(root.transform);
        go.transform.position = pos;
        go.AddComponent<SpriteRenderer>().sprite = sprite;
        go.AddComponent<SortingGroup>();
        go.AddComponent<SortByY>();
        var col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.8f, 0.4f);
        col.offset = new Vector2(0f, 0.2f);
        var machine = go.AddComponent<VendingMachine>();
        machine.recoveryAmount = amount;
        go.AddComponent<VendingShop>().kind = kind;
    }
}
