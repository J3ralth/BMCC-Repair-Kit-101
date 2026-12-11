using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// Builds the library (second floor area) to the right of the lobby in the same scene,
// so kits, money and missions carry over. The stairs move the player between the two areas.
public static class LibraryBuilder
{
    const string Menu = "Tools/Repair Kit 101/Build Library (2nd floor)";
    const string Art = "Assets/RepairKit101/Lobby/Art";
    const string Tiles = "Assets/RepairKit101/Lobby/Tiles";
    const int X0 = 40, Y0 = 0;

    static readonly string[] Rows =
    {
        "##########################",
        "#PPPPPPPPPPPPPPPPPPPPPPPP#",
        "#PPPPPPPPPPPPPPPPPPPPPPPP#",
        "#,,,,,,,,,,,,,,,,,,,,,,,,#",
        "#,,,,,,,,,,,,,,,,,,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,ssssssssss,,,,,,,#",
        "#,,,,,,,,,,,,,,,,,,,,,,,,#",
        "#,,,,,,,,,,,,,,,,,,,,,,,,#",
        "#,,,,,,,,,,,,,,,,,,,ddddd#",
        "#,,,,,,,,,,,,,,,,,,,ddddd#",
        "##########################",
    };
    static int W => Rows[0].Length;
    static int H => Rows.Length;

    // Local x, row (from the top), kind (prop/floor/wall), collider size, y nudge
    struct P { public string sprite, kind; public float x, dy, cw, ch; public int row; }
    static P Prop(string s, float x, int row, float cw = 0, float ch = 0) => new P { sprite = s, kind = "prop", x = x, row = row, cw = cw, ch = ch };
    static P Wall(string s, float x, int row, float dy) => new P { sprite = s, kind = "wall", x = x, row = row, dy = dy };

    [MenuItem(Menu)]
    static void Build()
    {
        var ground = GameObject.Find("Grid/Ground")?.GetComponent<Tilemap>();
        var walls = GameObject.Find("Grid/Walls")?.GetComponent<Tilemap>();
        if (ground == null || walls == null) { Debug.LogWarning("[Library] Grid/Ground or Grid/Walls not found"); return; }

        Undo.RegisterCompleteObjectUndo(new Object[] { ground, walls }, "Build Library");
        PaintTiles(ground, walls);

        var old = GameObject.Find("Library");
        if (old != null) Undo.DestroyObjectImmediate(old);
        var root = new GameObject("Library");
        Undo.RegisterCreatedObjectUndo(root, "Build Library");

        foreach (var p in Props()) PlaceProp(root.transform, p);
        var counter = GameObject.Find("Library/Counter");
        if (counter != null) Label("LIBRARY", counter.transform, counter.transform.position + new Vector3(0, 1.45f, 0), Color.white);

        var arrival = Marker(root.transform, "LibraryArrival", World(22.5f, 13, 0.2f));
        var bossSpawn = Marker(root.transform, "BossSpawn", World(12.5f, 8, 0f));
        var boss = BuildBoss(root.transform, bossSpawn.position);
        CopyVending(root.transform, "SnackMachine", World(9.0f, 3, 0.02f));
        CopyVending(root.transform, "DrinkMachine", World(10.2f, 3, 0.02f));
        AddEntranceVending(root.transform);
        var qm = Object.FindAnyObjectByType<QuestManager>(FindObjectsInactive.Include);
        if (qm != null) { Undo.RecordObject(qm, "Build Library"); qm.boss = boss; EditorUtility.SetDirty(qm); }
        var lobbyReturn = Marker(root.transform, "LobbyReturn", new Vector3(27f, 16.3f, 0f));

        // Library stairs down -> lobby
        var down = new GameObject("StairsDown_Library");
        down.transform.SetParent(root.transform, false);
        down.transform.position = World(22.5f, 16, 0.5f);
        var bc = down.AddComponent<BoxCollider2D>();
        bc.isTrigger = true;
        bc.size = new Vector2(5f, 1f);
        down.AddComponent<StairsTrigger>().destination = lobbyReturn;
        Label("DOWN", down.transform, World(22.5f, 15, 1.05f), new Color(0.7f, 0.9f, 1f));

        // Lobby stairs up -> library
        var up = GameObject.Find("Triggers/StairsUp")?.GetComponent<StairsTrigger>();
        if (up != null)
        {
            Undo.RecordObject(up, "Build Library");
            up.destination = arrival;
            up.targetScene = "";
            EditorUtility.SetDirty(up);
        }
        else Debug.LogWarning("[Library] Lobby StairsUp not found");

        var follow = Object.FindAnyObjectByType<CameraFollow2D>();
        if (follow != null)
        {
            Undo.RecordObject(follow, "Build Library");
            follow.areas = new[]
            {
                new CameraFollow2D.Area { name = "Lobby", min = follow.boundsMin, max = follow.boundsMax },
                new CameraFollow2D.Area { name = "Library", min = new Vector2(X0, Y0), max = new Vector2(X0 + W, Y0 + H) },
            };
            EditorUtility.SetDirty(follow);
        }

        var scene = root.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Library] Built at x=" + X0);
    }

    static P[] Props()
    {
        var list = new System.Collections.Generic.List<P>
        {
            Wall("window_tall", 4.5f, 2, 0.3f), Wall("clock", 9.0f, 1, 0.15f), Wall("window_big", 12.5f, 2, 0.25f),
            Wall("corkboard", 16.2f, 2, 0.5f), Wall("window_tall", 21.0f, 2, 0.3f),
            Prop("plant_big", 7.4f, 3, 0.5f, 0.4f), Prop("plant_big", 17.6f, 3, 0.5f, 0.4f),
            Prop("table_red", 21.0f, 7, 1.4f, 0.6f), Prop("chair", 19.8f, 7, 0.45f, 0.35f), Prop("chair", 22.2f, 7, 0.45f, 0.35f),
            Prop("table_red", 21.0f, 11, 1.4f, 0.6f), Prop("chair", 19.8f, 11, 0.45f, 0.35f), Prop("chair", 22.2f, 11, 0.45f, 0.35f),
            Prop("plant_tall", 18.6f, 16, 0.5f, 0.4f), Prop("plant_tall", 1.5f, 13, 0.5f, 0.4f),
        };
        // Shelves against the top wall and two aisles on the left
        for (int i = 0; i < 9; i++) list.Add(Prop("bookshelf", 1.45f + i * 0.67f, 3, 0.6f, 0.4f));
        for (int i = 0; i < 9; i++) list.Add(Prop("bookshelf", 18.4f + i * 0.67f, 3, 0.6f, 0.4f));
        for (int i = 0; i < 8; i++) list.Add(Prop("bookshelf", 1.8f + i * 0.67f, 7, 0.6f, 0.4f));
        for (int i = 0; i < 8; i++) list.Add(Prop("bookshelf", 1.8f + i * 0.67f, 10, 0.6f, 0.4f));
        var counter = Prop("counter_wood", 4.6f, 15, 4.6f, 0.8f);
        counter.kind = "counter";
        list.Add(counter);
        return list.ToArray();
    }

    // Big treadbot, hidden until the player has all the Repair Kits
    static BossRobot BuildBoss(Transform root, Vector3 pos)
    {
        var go = new GameObject("RobotBoss");
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.AddComponent<SpriteRenderer>();
        var anim = go.AddComponent<SpriteSheetAnimator>();
        anim.sheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/Mechs/treadbot1sheet.png");
        anim.frameCount = 5;
        anim.framesPerSecond = 8f;
        anim.pixelsPerUnit = 10f;
        go.AddComponent<SortingGroup>();
        go.AddComponent<SortByY>();
        var col = go.AddComponent<BoxCollider2D>();
        col.size = new Vector2(2.0f, 0.6f);
        col.offset = new Vector2(0f, 0.3f);
        var rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        var boss = go.AddComponent<BossRobot>();
        boss.spriteFacesRight = true;
        return boss;
    }

    // Copies the lobby's snack and drink machines so the player can heal between boss phases
    // Two more machines next to where the player arrives from the stairs
    [MenuItem("Tools/Repair Kit 101/Add Library Entrance Vending")]
    static void AddEntranceVendingMenu()
    {
        var root = GameObject.Find("Library");
        if (root == null) { Debug.LogWarning("[Library] Library not found"); return; }
        foreach (var n in new[] { "SnackMachine_Entrance", "DrinkMachine_Entrance" })
        {
            var old = root.transform.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }
        AddEntranceVending(root.transform);
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("[Library] Entrance vending added");
    }

    static void AddEntranceVending(Transform root)
    {
        CopyVending(root, "SnackMachine", World(23.3f, 12, 0.02f), "SnackMachine_Entrance");
        CopyVending(root, "DrinkMachine", World(24.4f, 12, 0.02f), "DrinkMachine_Entrance");
    }

    static void CopyVending(Transform root, string name, Vector3 pos, string newName = null)
    {
        var src = GameObject.Find("VendingMachines/" + name);
        if (src == null) { Debug.LogWarning("[Library] Missing " + name); return; }
        var go = Object.Instantiate(src, root);
        go.name = newName ?? name;
        go.transform.position = pos;
        Undo.RegisterCreatedObjectUndo(go, "Add vending");
    }

    static Vector3 World(float x, int row, float dy) => new Vector3(X0 + x, Y0 + H - 1 - row + dy, 0f);

    static void PlaceProp(Transform root, P p)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/Props/{p.sprite}.png");
        if (sprite == null) { Debug.LogWarning("[Library] Missing sprite " + p.sprite); return; }
        var go = new GameObject(p.kind == "counter" ? "Counter" : p.sprite);
        go.transform.SetParent(root, false);
        go.transform.position = World(p.x, p.row, p.dy);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = p.kind == "wall" ? -850 : Mathf.RoundToInt(-go.transform.position.y * 10f);
        if (p.cw > 0 && p.ch > 0)
        {
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(p.cw, p.ch);
            bc.offset = new Vector2(0, p.ch / 2f);
        }
        go.isStatic = true;
    }

    static Transform Marker(Transform root, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        return go.transform;
    }

    static void PaintTiles(Tilemap ground, Tilemap walls)
    {
        for (int r = 0; r < H; r++)
            for (int c = 0; c < W; c++)
            {
                var cell = new Vector3Int(X0 + c, Y0 + H - 1 - r, 0);
                ground.SetTile(cell, null);
                walls.SetTile(cell, null);
                char ch = Rows[r][c];
                switch (ch)
                {
                    case '#': walls.SetTile(cell, Tile("wall_top")); break;
                    case 'P': walls.SetTile(cell, Tile(r > 0 && Rows[r - 1][c] == 'P' ? "wall_wood_bot" : "wall_wood_top")); break;
                    case ',': ground.SetTile(cell, Tile("floor_wood")); break;
                    case 's': ground.SetTile(cell, Tile("floor_stone")); break;
                    case 'd': ground.SetTile(cell, Tile("stairs_down")); break;
                }
            }
    }

    // Reuses the lobby's tile assets; creates floor_stone the first time
    static TileBase Tile(string name)
    {
        string path = $"{Tiles}/{name}.asset";
        var t = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (t != null) return t;
        t = ScriptableObject.CreateInstance<Tile>();
        t.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/Tiles/{name}.png");
        AssetDatabase.CreateAsset(t, path);
        AssetDatabase.SaveAssets();
        return t;
    }

    // Copies an existing name label so the font and style match the lobby
    static void Label(string text, Transform parent, Vector3 pos, Color color)
    {
        TextMesh template = null;
        foreach (var tm in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
            if (tm.text == "INFO" && tm.name.StartsWith("Label_")) { template = tm; break; }
        if (template == null) { Debug.LogWarning("[Library] No label to copy"); return; }
        var go = Object.Instantiate(template.gameObject, parent);
        go.name = "Label_" + text;
        go.transform.position = pos;
        foreach (var tm in go.GetComponentsInChildren<TextMesh>(true)) tm.text = text;
        go.GetComponent<TextMesh>().color = color;
    }
}
