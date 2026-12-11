using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Tools > Repair Kit 101 > Lobby Builder: builds the lobby scene from Data/LobbyLayout.json
public class LobbyBuilderWindow : EditorWindow
{
    const string Root = "Assets/RepairKit101/Lobby";
    const string TilesFolder = Root + "/Tiles";

    GameObject playerPrefab;
    Sprite playerSprite;
    float playerHeight = 1.6f;
    bool addMovementScript = true;
    bool disableOldColliders = true;
    bool addLabels = true;
    float cameraSize = 6f;
    string scenePath = "Assets/Scenes/Lobby_2FL.unity";

    [MenuItem("Tools/Repair Kit 101/Lobby Builder")]
    static void Open()
    {
        var w = GetWindow<LobbyBuilderWindow>("Lobby Builder");
        w.minSize = new Vector2(380, 330);
    }

    void OnEnable()
    {
        if (playerPrefab == null) playerPrefab = GuessPlayerPrefab();
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("BMCC: Repair Kit 101 — Lobby 2FL", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Drag your character prefab (or a sprite), then press Build Lobby. " +
                                "A new scene is created; your current scene is not changed.", MessageType.Info);

        playerPrefab = (GameObject)EditorGUILayout.ObjectField("Character (prefab)", playerPrefab, typeof(GameObject), false);
        if (playerPrefab == null)
            playerSprite = (Sprite)EditorGUILayout.ObjectField("…or character sprite", playerSprite, typeof(Sprite), false);

        playerHeight = EditorGUILayout.Slider(new GUIContent("Character height (tiles)", "1 tile = 48 px"), playerHeight, 0.8f, 3f);
        addMovementScript = EditorGUILayout.Toggle(new GUIContent("Add top-down movement", "TopDownPlayerController (WASD/arrows)"), addMovementScript);
        disableOldColliders = EditorGUILayout.Toggle(new GUIContent("Disable prefab colliders", "Uses a small collider at the feet"), disableOldColliders);
        addLabels = EditorGUILayout.Toggle("Show labels", addLabels);
        cameraSize = EditorGUILayout.Slider("Camera size", cameraSize, 3f, 15f);
        scenePath = EditorGUILayout.TextField("Save scene to", scenePath);

        GUILayout.Space(8);
        if (GUILayout.Button("Build Lobby", GUILayout.Height(32))) Build();
        if (GUILayout.Button("Reimport art and create Tiles only")) { FixImportSettings(); BuildTiles(LoadLayout()); }
    }

    [Serializable] class LegendEntry { public string ch; public string tile; public bool solid; public bool face; }
    [Serializable] class PropDef { public string name, sprite, kind, label, group; public float x, dy, colW, colH; public int row; }
    [Serializable] class MarkerDef { public string name, kind, label, tint, npcName; public string[] dialogue; public QuizQuestion[] quiz; public float x; public int row; }
    [Serializable] class TriggerDef { public string name, kind, target, label; public float x; public int row, w, h; }
    [Serializable] class Layout { public int width, height; public string[] rows; public LegendEntry[] legend; public PropDef[] props; public MarkerDef[] markers; public TriggerDef[] triggers; }

    const int OrderGround = -1000, OrderWalls = -900, OrderWallDecor = -850, OrderFloorDecor = -800, OrderLabels = 1000;

    static Layout LoadLayout()
    {
        var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/LobbyLayout.json");
        if (ta == null) throw new Exception("Not found: " + Root + "/Data/LobbyLayout.json");
        return JsonUtility.FromJson<Layout>(ta.text);
    }

    void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            EditorUtility.DisplayProgressBar("Lobby Builder", "Setting up sprites…", 0.1f);
            FixImportSettings();
            var L = LoadLayout();
            EditorUtility.DisplayProgressBar("Lobby Builder", "Creating scene…", 0.3f);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int W = L.width, H = L.height;

            // Load tiles after NewScene, which unloads earlier asset references
            EditorUtility.DisplayProgressBar("Lobby Builder", "Creating Tiles…", 0.5f);
            var tiles = BuildTiles(L);

            BuildTilemaps(L, tiles);
            var props = BuildProps(L);
            Vector3 spawn = new Vector3(W / 2f, H / 2f, 0);
            foreach (var m in L.markers)
            {
                float y = H - 1 - m.row;
                if (m.name == "PlayerSpawn")
                {
                    spawn = new Vector3(m.x, y + 0.1f, 0);
                    var sp = new GameObject("PlayerSpawn"); sp.transform.position = spawn;
                }
                else if (m.kind == "npc" || m.name == "GuideNPC") BuildNpc(props.transform, m, new Vector3(m.x, y + 0.05f, 0));
            }
            BuildTriggers(L);

            var bounds = new GameObject("MapBounds").AddComponent<EdgeCollider2D>();
            bounds.points = new[] { new Vector2(0, 0), new Vector2(W, 0), new Vector2(W, H), new Vector2(0, H), new Vector2(0, 0) };

            EditorUtility.DisplayProgressBar("Lobby Builder", "Placing player and camera…", 0.8f);
            var player = BuildPlayer(spawn);
            BuildCamera(player, spawn, W, H);

            EnsureFolder(Path.GetDirectoryName(scenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, scenePath);
            AddSceneToBuild(scenePath);
            Selection.activeGameObject = player;
            if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[Lobby Builder] Scene created: " + scenePath);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Lobby Builder", "Build failed: " + e.Message + "\nSee the Console.", "OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    static void FixImportSettings()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { LobbyArtImporter.ArtRoot }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti != null && LobbyArtImporter.Apply(ti, p)) ti.SaveAndReimport();
        }
    }

    static Sprite LoadSprite(string sub, string name)
    {
        string p = $"{LobbyArtImporter.ArtRoot}/{sub}/{name}.png";
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
        if (s == null) Debug.LogWarning("[Lobby Builder] Missing sprite: " + p);
        return s;
    }

    static Dictionary<string, Tile> BuildTiles(Layout L)
    {
        EnsureFolder(TilesFolder);
        var dict = new Dictionary<string, Tile>();
        foreach (var e in L.legend)
        {
            var names = e.face ? new[] { e.tile + "_top", e.tile + "_bot" } : new[] { e.tile };
            foreach (var n in names)
            {
                string path = $"{TilesFolder}/{n}.asset";
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
                if (tile == null)
                {
                    tile = CreateInstance<Tile>();
                    AssetDatabase.CreateAsset(tile, path);
                }
                tile.sprite = LoadSprite("Tiles", n);
                tile.colliderType = e.solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
                EditorUtility.SetDirty(tile);
                dict[n] = tile;
            }
        }
        AssetDatabase.SaveAssets();
        return dict;
    }

    static void BuildTilemaps(Layout L, Dictionary<string, Tile> tiles)
    {
        var legend = new Dictionary<char, LegendEntry>();
        foreach (var e in L.legend) legend[e.ch[0]] = e;

        var grid = new GameObject("Grid").AddComponent<Grid>();
        Tilemap ground = NewTilemap(grid.transform, "Ground", OrderGround);
        Tilemap walls = NewTilemap(grid.transform, "Walls", OrderWalls);
        walls.gameObject.AddComponent<TilemapCollider2D>();

        int H = L.height;
        for (int r = 0; r < H; r++)
        {
            string row = L.rows[r];
            for (int c = 0; c < row.Length; c++)
            {
                if (!legend.TryGetValue(row[c], out var e)) continue;
                string n = e.tile;
                if (e.face) n += (r > 0 && L.rows[r - 1][c] == row[c]) ? "_bot" : "_top";
                var pos = new Vector3Int(c, H - 1 - r, 0);
                Tile t = tiles[n];
                if (t == null) t = AssetDatabase.LoadAssetAtPath<Tile>($"{TilesFolder}/{n}.asset");
                (e.solid ? walls : ground).SetTile(pos, t);
            }
        }
        Debug.Log($"[Lobby Builder] Tiles painted: ground={CountTiles(ground)}, walls={CountTiles(walls)}");
    }

    static int CountTiles(Tilemap tm)
    {
        int n = 0;
        foreach (var p in tm.cellBounds.allPositionsWithin) if (tm.HasTile(p)) n++;
        return n;
    }

    static Tilemap NewTilemap(Transform parent, string name, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tm = go.AddComponent<Tilemap>();
        var tr = go.AddComponent<TilemapRenderer>();
        tr.sortingOrder = order;
        return tm;
    }

    GameObject BuildProps(Layout L)
    {
        var root = new GameObject("Props");
        var groups = new Dictionary<string, Transform>();
        int H = L.height;
        foreach (var p in L.props)
        {
            string gname = string.IsNullOrEmpty(p.group) ? "Decor" : p.group;
            if (!groups.TryGetValue(gname, out var gt))
            {
                gt = new GameObject(gname).transform; gt.SetParent(root.transform, false); groups[gname] = gt;
            }
            var go = new GameObject(p.name);
            go.transform.SetParent(gt, false);
            float y = H - 1 - p.row + p.dy;
            go.transform.position = new Vector3(p.x, y, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("Props", p.sprite);
            switch (p.kind)
            {
                case "floor": sr.sortingOrder = OrderFloorDecor; break;
                case "wall": sr.sortingOrder = OrderWallDecor; break;
                default: sr.sortingOrder = Mathf.RoundToInt(-y * 10f); break;
            }
            if (p.kind == "prop" && p.colW > 0 && p.colH > 0)
            {
                var bc = go.AddComponent<BoxCollider2D>();
                bc.size = new Vector2(p.colW, p.colH);
                bc.offset = new Vector2(0, p.colH / 2f);
            }
            go.isStatic = true;
            if (addLabels && !string.IsNullOrEmpty(p.label) && sr.sprite != null)
                CreateLabel(p.label, go.transform, new Vector3(p.x, y + sr.sprite.bounds.size.y + 0.1f, 0), Color.white);
        }
        return root;
    }

    void BuildNpc(Transform parent, MarkerDef m, Vector3 pos)
    {
        var npc = new GameObject(m.name);
        npc.transform.SetParent(parent, false);
        npc.transform.position = pos;
        var sr = npc.AddComponent<SpriteRenderer>();
        sr.sprite = LoadSprite("Props", "npc_guide");
        sr.sortingOrder = Mathf.RoundToInt(-pos.y * 10f);
        if (!string.IsNullOrEmpty(m.tint) && ColorUtility.TryParseHtmlString(m.tint, out var tint)) sr.color = tint;
        var bc = npc.AddComponent<BoxCollider2D>();
        bc.size = new Vector2(0.6f, 0.35f);
        bc.offset = new Vector2(0, 0.175f);
        var data = npc.AddComponent<NonPlayerCharacter>();
        data.npcName = string.IsNullOrEmpty(m.npcName) ? m.name : m.npcName;
        data.dialogue = m.dialogue ?? new string[0];
        if (m.quiz != null && m.quiz.Length > 0) npc.AddComponent<QuizManager>().questions = m.quiz;
        string label = string.IsNullOrEmpty(m.label) ? m.name : m.label;
        if (addLabels && sr.sprite != null)
            CreateLabel(label, npc.transform, pos + new Vector3(0, sr.sprite.bounds.size.y + 0.1f, 0), new Color(1f, 0.85f, 0.4f));
    }

    void BuildTriggers(Layout L)
    {
        var root = new GameObject("Triggers");
        int H = L.height;
        foreach (var t in L.triggers)
        {
            var go = new GameObject(t.name);
            go.transform.SetParent(root.transform, false);
            float yBottom = H - 1 - t.row;
            go.transform.position = new Vector3(t.x + t.w / 2f, yBottom + t.h / 2f, 0);
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(t.w, t.h);
            if (t.kind == "blocker") { bc.isTrigger = false; continue; }   // invisible wall
            bc.isTrigger = true;

            if (t.kind == "stairs")
            {
                var st = go.AddComponent<StairsTrigger>();
                st.targetScene = t.target;
                if (addLabels && !string.IsNullOrEmpty(t.label))
                    CreateLabel(t.label, go.transform, go.transform.position + new Vector3(0, -0.2f, 0), new Color(0.7f, 0.9f, 1f));
            }
            else
            {
                var iz = go.AddComponent<InteractableZone>();
                var prompt = CreateLabel(string.IsNullOrEmpty(t.label) ? "[E]" : t.label, go.transform,
                                         new Vector3(t.x + t.w / 2f, yBottom + t.h + 0.2f, 0), new Color(0.6f, 1f, 0.6f));
                prompt.SetActive(false);
                iz.prompt = prompt;
            }
        }
    }

    GameObject BuildPlayer(Vector3 spawn)
    {
        GameObject player;
        if (playerPrefab != null)
        {
            player = PrefabUtility.IsPartOfPrefabAsset(playerPrefab)
                ? (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab)
                : Instantiate(playerPrefab);
            player.name = "Player";
        }
        else
        {
            player = new GameObject("Player");
            var sr = player.AddComponent<SpriteRenderer>();
            if (playerSprite != null) sr.sprite = playerSprite;
            else
            {
                sr.sprite = LoadSprite("Props", "npc_guide");
                sr.color = new Color(0.65f, 0.8f, 1f);
                Debug.LogWarning("[Lobby Builder] No character assigned, using a placeholder.");
            }
        }
        player.tag = "Player";
        player.transform.position = spawn;
        player.transform.rotation = Quaternion.identity;

        // Scale to height and put the feet on the spawn point
        Bounds b;
        if (TryGetBounds(player, out b) && b.size.y > 0.01f)
        {
            float k = playerHeight / b.size.y;
            player.transform.localScale = player.transform.localScale * k;
            TryGetBounds(player, out b);
            player.transform.position += new Vector3(spawn.x - b.center.x, spawn.y - b.min.y, 0);
            TryGetBounds(player, out b);
        }
        else b = new Bounds(spawn + Vector3.up * 0.8f, new Vector3(1, 1.6f, 0));

        var rb = player.GetComponent<Rigidbody2D>();
        if (rb == null) rb = player.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (disableOldColliders)
            foreach (var c in player.GetComponentsInChildren<Collider2D>()) if (!c.isTrigger) c.enabled = false;

        var feet = player.AddComponent<BoxCollider2D>();
        Vector3 ls = player.transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));
        feet.size = new Vector2(0.55f / sx, 0.3f / sy);
        Vector3 local = player.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y + 0.15f, 0));
        feet.offset = new Vector2(local.x, local.y);

        if (addMovementScript && player.GetComponent<TopDownPlayerController>() == null)
            player.AddComponent<TopDownPlayerController>();

        if (player.GetComponent<SortingGroup>() == null) player.AddComponent<SortingGroup>();
        var sort = player.GetComponent<SortByY>();
        if (sort == null) sort = player.AddComponent<SortByY>();
        sort.feetOffset = b.min.y - player.transform.position.y;
        player.GetComponent<SortingGroup>().sortingOrder = Mathf.RoundToInt(-b.min.y * 10f);
        return player;
    }

    void BuildCamera(GameObject player, Vector3 spawn, int W, int H)
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = cameraSize;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.2f, 0.17f, 0.22f);
        cam.nearClipPlane = 0.3f; cam.farClipPlane = 100f;
        go.transform.position = new Vector3(spawn.x, spawn.y + 0.8f, -10f);
        go.AddComponent<AudioListener>();
        var follow = go.AddComponent<CameraFollow2D>();
        follow.target = player.transform;
        follow.boundsMin = Vector2.zero;
        follow.boundsMax = new Vector2(W, H);
    }

    static bool TryGetBounds(GameObject go, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    static Font labelFont;
    static Font LabelFont()
    {
        if (labelFont != null) return labelFont;
#if UNITY_2022_2_OR_NEWER
        labelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
        labelFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
        return labelFont;
    }

    static GameObject CreateLabel(string text, Transform parent, Vector3 worldPos, Color color)
    {
        var font = LabelFont();
        var go = new GameObject("Label_" + text);
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        // shadow
        var shadow = new GameObject("Shadow");
        shadow.transform.SetParent(go.transform, false);
        shadow.transform.localPosition = new Vector3(0.03f, -0.03f, 0);
        SetupText(shadow.AddComponent<TextMesh>(), text, font, new Color(0, 0, 0, 0.85f), OrderLabels);
        SetupText(go.AddComponent<TextMesh>(), text, font, color, OrderLabels + 1);
        return go;
    }

    static void SetupText(TextMesh tm, string text, Font font, Color color, int order)
    {
        tm.text = text;
        tm.fontSize = 48;
        tm.characterSize = 0.065f;
        tm.anchor = TextAnchor.LowerCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        var mr = tm.GetComponent<MeshRenderer>();
        if (font != null) { tm.font = font; mr.sharedMaterial = font.material; }
        mr.sortingOrder = order;
    }

    static void EnsureFolder(string path)
    {
        if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void AddSceneToBuild(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (list.Exists(s => s.path == path)) return;
        list.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    static GameObject GuessPlayerPrefab()
    {
        string[] keys = { "student", "player", "character", "girl", "boy" };
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.StartsWith(Root) || !p.StartsWith("Assets/")) continue;
            string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            foreach (var k in keys)
                if (n.Contains(k)) return AssetDatabase.LoadAssetAtPath<GameObject>(p);
        }
        return null;
    }
}
