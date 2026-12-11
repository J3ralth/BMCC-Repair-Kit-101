using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Start menu (Play / Options / Quit), then the controls window. Everything is paused until the player presses Start.
public class ControlsIntro : MonoBehaviour
{
    public static bool Showing { get; private set; }

    static readonly string[,] Controls =
    {
        { "W A S D", "Move" },
        { "Mouse + click", "Aim and shoot" },
        { "Arrow keys", "Shoot in a direction" },
        { "X", "Talk / Interact / Next" },
        { "1 - 4 or Mouse", "Answer quiz questions" },
    };

    GUIStyle box, title, key, text, hint, button, selected;
    Texture2D overlay;
    float shownAt;
    bool onMenu = true, onOptions;
    int choice, optRow;
    GUIStyle barBack, barFill;

    // Quit does nothing in a browser, so the web build only shows Play
    static bool CanQuit => Application.platform != RuntimePlatform.WebGLPlayer;

    void Awake()
    {
        Showing = true;
        Time.timeScale = 0f;
        shownAt = Time.unscaledTime;
    }

    void OnDestroy()
    {
        if (!Showing) return;
        Showing = false;
        Time.timeScale = 1f;
    }

    void Update()
    {
        // Short delay so a key held from the editor doesn't skip the window
        if (Time.unscaledTime - shownAt < 0.3f) return;
        if (onOptions) UpdateOptions();
        else if (onMenu)
        {
            int dir = MenuMove();
            int count = MenuItems.Length;
            if (dir != 0) { choice = (choice + dir + count) % count; Sfx.Play("ui_move", 0.7f, 0f); }
            if (StartPressed()) Pick(choice);
        }
        else if (StartPressed()) Close();
    }

    static string[] MenuItems => CanQuit ? new[] { "Play", "Options", "Quit" } : new[] { "Play", "Options" };

    void Pick(int i)
    {
        Sfx.Play("ui_select", 0.8f, 0f);
        if (i == 0) { onMenu = false; shownAt = Time.unscaledTime; return; }
        if (i == 1) { onOptions = true; optRow = 0; shownAt = Time.unscaledTime; return; }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Rows: music, effects, screen shake, difficulty, back. A / D changes the value.
    void UpdateOptions()
    {
        int dir = MenuMove();
        if (dir != 0) { optRow = (optRow + dir + 5) % 5; Sfx.Play("ui_move", 0.7f, 0f); }
        int side = SideMove();
        if (side != 0)
        {
            if (optRow == 0) GameSettings.MusicVolume = Step(GameSettings.MusicVolume, side);
            else if (optRow == 1) { GameSettings.SfxVolume = Step(GameSettings.SfxVolume, side); }
            else if (optRow == 2) GameSettings.ScreenShake = !GameSettings.ScreenShake;
            else if (optRow == 3) GameSettings.HardMode = !GameSettings.HardMode;
            Sfx.Play("ui_move", 1f, 0f);
        }
        if (StartPressed())
        {
            if (optRow == 2) { GameSettings.ScreenShake = !GameSettings.ScreenShake; Sfx.Play("ui_move", 1f, 0f); }
            else if (optRow == 3) { GameSettings.HardMode = !GameSettings.HardMode; Sfx.Play("ui_move", 1f, 0f); }
            else if (optRow == 4) CloseOptions();
        }
    }

    static float Step(float v, int side) => Mathf.Round(Mathf.Clamp01(v + side * 0.1f) * 10f) / 10f;

    void CloseOptions()
    {
        Sfx.Play("ui_select", 0.8f, 0f);
        onOptions = false;
        shownAt = Time.unscaledTime;
    }

    static int SideMove()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null && (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame)) return -1;
        if (k != null && (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame)) return 1;
        var gp = Gamepad.current;
        if (gp != null && gp.dpad.left.wasPressedThisFrame) return -1;
        if (gp != null && gp.dpad.right.wasPressedThisFrame) return 1;
        return 0;
#else
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) return -1;
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) return 1;
        return 0;
#endif
    }

    public static int MenuMove()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null && (k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame)) return -1;
        if (k != null && (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame)) return 1;
        var gp = Gamepad.current;
        if (gp != null && gp.dpad.up.wasPressedThisFrame) return -1;
        if (gp != null && gp.dpad.down.wasPressedThisFrame) return 1;
        return 0;
#else
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return -1;
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return 1;
        return 0;
#endif
    }

    void Close()
    {
        foreach (var r in EnemyRobot.All) r.ApplyDifficulty();
        if (BossRobot.Instance != null) BossRobot.Instance.ApplyDifficulty();
        Showing = false;
        Time.timeScale = 1f;
        Destroy(gameObject);
    }

    public static bool StartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null && (k.xKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) return true;
        var gp = Gamepad.current;
        return gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.Return);
#endif
    }

    void OnGUI()
    {
        UIFont.UseScaled();
        if (box == null) MakeStyles();
        GUI.depth = -100;
        GUI.DrawTexture(new Rect(0, 0, UIFont.W, UIFont.H), overlay);
        if (onOptions) { DrawOptions(); return; }
        if (onMenu) { DrawMenu(); return; }

        float w = Mathf.Min(UIFont.W - 40, 620), h = 416;
        var r = new Rect((UIFont.W - w) / 2, (UIFont.H - h) / 2, w, h);
        GUI.Box(r, GUIContent.none, box);
        GUI.Label(new Rect(r.x, r.y + 20, r.width, 34), "BMCC: Repair Kit 101", title);
        GUI.Label(new Rect(r.x, r.y + 56, r.width, 26), "Controls", hint);

        float y = r.y + 100;
        for (int i = 0; i < Controls.GetLength(0); i++)
        {
            GUI.Label(new Rect(r.x + 40, y, r.width / 2 - 50, 30), Controls[i, 0], key);
            GUI.Label(new Rect(r.x + r.width / 2, y, r.width / 2 - 40, 30), Controls[i, 1], text);
            y += 36;
        }
        GUI.Label(new Rect(r.x + 30, y + 6, r.width - 60, 50),
            "Robots roam the hallways. Offices are safe zones.\nBuy snacks and drinks at the vending machines.", hint);

        var b = new Rect(r.center.x - 110, r.yMax - 62, 220, 42);
        if (GUI.Button(b, "Start  [X]", button)) Close();
    }

    void DrawMenu()
    {
        float w = Mathf.Min(UIFont.W - 40, 520), h = CanQuit ? 390 : 330;
        var r = new Rect((UIFont.W - w) / 2, (UIFont.H - h) / 2, w, h);
        GUI.Box(r, GUIContent.none, box);
        GUI.Label(new Rect(r.x, r.y + 34, r.width, 44), "BMCC: Repair Kit 101", title);
        GUI.Label(new Rect(r.x, r.y + 82, r.width, 26), "The campus robots need fixing!", hint);

        string[] items = MenuItems;
        for (int i = 0; i < items.Length; i++)
        {
            var b = new Rect(r.center.x - 120, r.y + 140 + i * 60, 240, 46);
            if (GUI.Button(b, items[i], i == choice ? selected : button)) Pick(i);
        }
        GUI.Label(new Rect(r.x, r.yMax - 36, r.width, 24), "W / S to choose, X to select", hint);
    }

    void DrawOptions()
    {
        float w = Mathf.Min(UIFont.W - 40, 560), h = 460;
        var r = new Rect((UIFont.W - w) / 2, (UIFont.H - h) / 2, w, h);
        GUI.Box(r, GUIContent.none, box);
        GUI.Label(new Rect(r.x, r.y + 24, r.width, 40), "Options", title);

        float y = r.y + 96;
        float m = VolumeRow(r, y, 0, "Music", GameSettings.MusicVolume); y += 58;
        if (m != GameSettings.MusicVolume) GameSettings.MusicVolume = m;
        float fx = VolumeRow(r, y, 1, "Sound effects", GameSettings.SfxVolume); y += 58;
        if (fx != GameSettings.SfxVolume) { GameSettings.SfxVolume = fx; Sfx.Play("ui_move", 1f, 0f); }

        var label = new Rect(r.x + 30, y, r.width * 0.42f, 40);
        GUI.Label(label, "Screen shake", optRow == 2 ? key : text);
        var toggle = new Rect(r.x + r.width * 0.5f, y + 2, 160, 38);
        if (GUI.Button(toggle, GameSettings.ScreenShake ? "On" : "Off", optRow == 2 ? selected : button))
        { optRow = 2; GameSettings.ScreenShake = !GameSettings.ScreenShake; Sfx.Play("ui_move", 1f, 0f); }
        y += 58;

        GUI.Label(new Rect(r.x + 30, y, r.width * 0.42f, 40), "Difficulty", optRow == 3 ? key : text);
        if (GUI.Button(new Rect(r.x + r.width * 0.5f, y + 2, 160, 38), GameSettings.HardMode ? "Hard" : "Normal", optRow == 3 ? selected : button))
        { optRow = 3; GameSettings.HardMode = !GameSettings.HardMode; Sfx.Play("ui_move", 1f, 0f); }
        y += 70;

        if (GUI.Button(new Rect(r.center.x - 110, y, 220, 44), "Back", optRow == 4 ? selected : button)) CloseOptions();
        GUI.Label(new Rect(r.x, r.yMax - 36, r.width, 24), "W / S to choose, A / D to change, X to select", hint);
    }

    // A volume bar the mouse can drag; A / D also move it when the row is selected
    float VolumeRow(Rect r, float y, int row, string name, float value)
    {
        GUI.Label(new Rect(r.x + 30, y, r.width * 0.42f, 40), name, optRow == row ? key : text);
        var bar = new Rect(r.x + r.width * 0.5f, y + 12, r.width * 0.32f, 16);
        GUI.Box(new Rect(bar.x - 3, bar.y - 3, bar.width + 6, bar.height + 6), GUIContent.none, optRow == row ? selected : button);
        GUI.Box(bar, GUIContent.none, barBack);
        GUI.Box(new Rect(bar.x, bar.y, bar.width * value, bar.height), GUIContent.none, barFill);
        GUI.Label(new Rect(bar.xMax + 10, y, 70, 40), Mathf.RoundToInt(value * 100) + "%", text);

        var e = Event.current;
        var hit = new Rect(bar.x - 6, bar.y - 10, bar.width + 12, bar.height + 20);
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && hit.Contains(e.mousePosition))
        {
            optRow = row;
            value = Mathf.Round(Mathf.Clamp01((e.mousePosition.x - bar.x) / bar.width) * 20f) / 20f;
            e.Use();
        }
        return value;
    }

    void MakeStyles()
    {
        overlay = Solid(new Color(0f, 0f, 0f, 0.55f));
        var ink = Lin(new Color(0.29f, 0.19f, 0.12f));
        var accent = Lin(new Color(0.66f, 0.30f, 0.12f));
        var edge = Lin(new Color(0.60f, 0.41f, 0.24f));
        box = new GUIStyle(GUI.skin.box) { border = new RectOffset(4, 4, 4, 4), normal = { background = UIHandler.Framed(Lin(new Color(0.96f, 0.89f, 0.75f, 0.98f)), Lin(new Color(0.48f, 0.30f, 0.17f))) } };
        title = new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = accent } };
        key = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight, normal = { textColor = accent } };
        text = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleLeft, normal = { textColor = ink } };
        hint = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Lin(new Color(0.50f, 0.38f, 0.28f)) } };
        foreach (var st in new[] { title, key, text, hint }) st.hover.textColor = st.normal.textColor;
        button = new GUIStyle(GUI.skin.button)
        {
            fontSize = 20, fontStyle = FontStyle.Bold, border = new RectOffset(3, 3, 3, 3),
            normal = { background = UIHandler.Framed(Lin(new Color(0.87f, 0.74f, 0.54f)), edge), textColor = ink },
            hover = { background = UIHandler.Framed(Lin(new Color(0.93f, 0.82f, 0.62f)), edge), textColor = ink },
            active = { background = UIHandler.Framed(Lin(new Color(0.97f, 0.88f, 0.70f)), edge), textColor = ink }
        };
        var hot = UIHandler.Framed(Lin(new Color(0.95f, 0.78f, 0.45f)), Lin(new Color(0.66f, 0.30f, 0.12f)));
        selected = new GUIStyle(button) { normal = { background = hot, textColor = accent }, hover = { background = hot, textColor = accent } };
        barBack = new GUIStyle { normal = { background = Solid(Lin(new Color(0.35f, 0.25f, 0.18f))) } };
        barFill = new GUIStyle { normal = { background = Solid(Lin(new Color(0.75f, 0.45f, 0.18f))) } };
    }

    static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    // Same look as the dialogue box in UIHandler
    static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
