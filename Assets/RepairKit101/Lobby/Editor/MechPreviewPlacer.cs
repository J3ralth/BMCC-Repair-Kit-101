using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Places the three mech sprites next to the player spawn to preview them in the lobby.
public static class MechPreviewPlacer
{
    const string Folder = LobbyArtImporter.ArtRoot + "/Mechs/";

    [MenuItem("Tools/Repair Kit 101/Place Mech Preview")]
    static void Place()
    {
        var old = GameObject.Find("MechPreview");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("MechPreview");
        Undo.RegisterCreatedObjectUndo(root, "Place Mech Preview");
        var spawn = GameObject.Find("PlayerSpawn");
        Vector3 origin = spawn != null ? spawn.transform.position : Vector3.zero;

        Add(root, "guardbot1", 3, 5f, origin + new Vector3(2.0f, 0.6f, 0));
        Add(root, "hoverbot1sheet", 3, 6f, origin + new Vector3(3.6f, 0.6f, 0));
        Add(root, "treadbot1sheet", 5, 8f, origin + new Vector3(5.2f, 0.6f, 0));

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Selection.activeGameObject = root;
    }

    static void Add(GameObject root, string file, int frames, float fps, Vector3 pos)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + file + ".png");
        if (tex == null) { Debug.LogWarning("[Mech Preview] Missing " + Folder + file + ".png"); return; }

        var go = new GameObject(file.Replace("sheet", ""));
        go.transform.SetParent(root.transform);
        go.transform.position = pos;
        go.AddComponent<SpriteRenderer>();
        var anim = go.AddComponent<SpriteSheetAnimator>();
        anim.sheet = tex;
        anim.frameCount = frames;
        anim.framesPerSecond = fps;
        go.AddComponent<SortingGroup>();
        go.AddComponent<SortByY>();
        var col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.9f, 0.35f);
        col.offset = new Vector2(0f, 0.17f);
    }
}
