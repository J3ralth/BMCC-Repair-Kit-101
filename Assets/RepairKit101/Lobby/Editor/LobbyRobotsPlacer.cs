using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Places the enemy robots in the lobby hallways (replaces the mech preview).
public static class LobbyRobotsPlacer
{
    const string Folder = LobbyArtImporter.ArtRoot + "/Mechs/";

    [MenuItem("Tools/Repair Kit 101/Place Lobby Robots")]
    static void Place()
    {
        foreach (var n in new[] { "MechPreview", "Robots" })
        {
            var old = GameObject.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old);
        }

        var root = new GameObject("Robots");
        Undo.RegisterCreatedObjectUndo(root, "Place Lobby Robots");
        // Hallway cells: lobby hall and the east corridor, away from the entrance
        Add(root, "guardbot1", 3, 5f, new Vector3(3.5f, 22.2f, 0), false);
        Add(root, "hoverbot1sheet", 3, 6f, new Vector3(22.5f, 17.2f, 0), false);
        Add(root, "treadbot1sheet", 5, 8f, new Vector3(15.5f, 17.2f, 0), true);
        Add(root, "guardbot1", 3, 5f, new Vector3(8.5f, 22.2f, 0), false);
        Add(root, "hoverbot1sheet", 3, 6f, new Vector3(28.5f, 16.2f, 0), false);
        Add(root, "treadbot1sheet", 5, 8f, new Vector3(11.5f, 16.2f, 0), true);

        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Robots] Placed " + root.transform.childCount + " robots");
    }

    // facesRight: which way the original art looks
    static void Add(GameObject root, string file, int frames, float fps, Vector3 pos, bool facesRight)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + file + ".png");
        if (tex == null) { Debug.LogWarning("[Robots] Missing " + Folder + file + ".png"); return; }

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
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        go.AddComponent<EnemyRobot>().spriteFacesRight = facesRight;
    }
}
