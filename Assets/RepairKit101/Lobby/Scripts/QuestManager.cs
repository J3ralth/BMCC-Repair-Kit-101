using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Story missions: big banners in the middle of the screen and a mission list in the top-left corner.
public class QuestManager : MonoBehaviour
{
    public class Objective
    {
        public Func<string> text, detail;
        public Func<bool> done;
    }

    public class Quest
    {
        public Func<string> title;
        public readonly List<Objective> objectives = new List<Objective>();

        public Quest(string t) { title = () => t; }
        public Quest(Func<string> t) { title = t; }

        public Quest Add(Func<string> text, Func<bool> done, Func<string> detail = null)
        {
            objectives.Add(new Objective { text = text, done = done, detail = detail });
            return this;
        }
    }

    public enum Stage { Robots, TalkToGuide, Kits, Boss, Won }

    public static QuestManager Instance { get; private set; }
    public static bool OfficesOpen => Instance == null || Instance.CurrentStage >= Stage.Kits;
    public static bool GameWon => Instance != null && Instance.CurrentStage == Stage.Won && Instance.winShown;
    public static bool GameOver => Instance != null && Instance.gameOver;

    // Typing this during the game jumps straight to the boss fight (for testing)
    public const string SkipCode = "BMCC";

    [Tooltip("Hidden until the lobby robots are defeated")]
    public NonPlayerCharacter guide;
    [Tooltip("Hidden until all Repair Kits are collected")]
    public BossRobot boss;
    public float bannerTime = 3.2f;
    [Tooltip("During a fight banners are smaller, higher up and shorter")]
    public float combatBannerTime = 1.6f;
    public float fadeTime = 0.8f;

    public Stage CurrentStage { get; private set; }
    public readonly List<Quest> active = new List<Quest>();

    readonly Queue<(string title, string sub)> banners = new Queue<(string, string)>();
    (string title, string sub) banner;
    float bannerStart = -100f, bannerLen;
    bool bannerCompact;
    float white;
    int robotTotal;
    RepairKitManager kits;
    NPCInteractionTracker finAid;
    GUIStyle panelStyle, headStyle, itemStyle, doneStyle, detailStyle, bannerStyle, bannerSubStyle, shadowStyle;
    Texture2D boxOpen, boxDone, whiteTex;
    Color haloColor;
    bool winShown, gameOver, gameOverShown;
    float gameOverAt;
    int gameOverChoice;
    GUIStyle overTitle, overItem;
    string typed = "";
    // Run timer: starts when the player presses Play, stops at the win
    float startTime = -1f, finishTime = -1f;
    bool newRecord;
    public float Elapsed => startTime < 0f ? 0f : (finishTime >= 0f ? finishTime : Time.time - startTime);
    public static string FormatTime(float s) => $"{(int)(s / 60f):00}:{(int)(s % 60f):00}";
    GUIStyle winTitle, winText, winButton;

    void Awake() { Instance = this; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        kits = FindAnyObjectByType<RepairKitManager>();
        finAid = FindAnyObjectByType<NPCInteractionTracker>();
        if (guide != null) guide.gameObject.SetActive(false);
        if (boss != null) boss.gameObject.SetActive(true); // asleep in the library until the kits are collected
        robotTotal = EnemyRobot.All.Count;

        CurrentStage = Stage.Robots;
        active.Add(new Quest("Help BMCC").Add(
            () => "Defeat all the robots in the main lobby",
            () => EnemyRobot.All.Count == 0,
            () => $"Defeated: {robotTotal - EnemyRobot.All.Count}    Left: {EnemyRobot.All.Count}"));
        ShowBanner("BMCC needs your help!", "Defeat all the robots");
    }

    // urgent: drop waiting banners and show this one right away
    public void ShowBanner(string title, string sub, bool urgent = false)
    {
        if (!urgent) { banners.Enqueue((title, sub)); return; }
        banners.Clear();
        StartBanner((title, sub));
    }

    void StartBanner((string title, string sub) b)
    {
        banner = b;
        bannerStart = Time.unscaledTime;
        bannerCompact = InCombat();
        bannerLen = bannerCompact ? combatBannerTime : bannerTime;
    }

    // A robot close to the player or the boss fight going on
    static bool InCombat()
    {
        var p = PlayerCombat.Instance;
        if (p == null) return false;
        var boss = BossRobot.Instance;
        if (boss != null && boss.isActiveAndEnabled && p.Feet.x > 40f
            && (boss.CurrentState == BossRobot.State.Fighting || boss.CurrentState == BossRobot.State.Down)) return true;
        foreach (var r in EnemyRobot.All)
            if (((Vector2)r.transform.position - p.Feet).sqrMagnitude < 7f * 7f) return true;
        return false;
    }

    void Update()
    {
        if (startTime < 0f && !ControlsIntro.Showing) startTime = Time.time;
        bool bannerFree = Time.unscaledTime - bannerStart > bannerLen;
        if (bannerFree && banners.Count > 0 && !UIHandler.DialogueOpen && white <= 0f)
        {
            StartBanner(banners.Dequeue());
            Sfx.Play("banner", 0.6f, 0f);
        }

        if (CurrentStage == Stage.Robots && EnemyRobot.All.Count == 0)
        {
            CurrentStage = Stage.TalkToGuide;
            StartCoroutine(LobbyCleared());
        }
        else if (CurrentStage == Stage.Kits && kits != null && kits.GetRepairKits() >= RepairKitManager.TotalKits)
            StartBossStage();

        if (SkipCodeTyped()) SkipToBoss();
    }

    void StartBossStage()
    {
        CurrentStage = Stage.Boss;
        active.Clear();
        active.Add(new Quest("Robot Boss")
            .Add(() => "Go upstairs to the library", () => boss != null && boss.CurrentState >= BossRobot.State.Fighting
                 || PlayerCombat.Instance != null && PlayerCombat.Instance.Feet.x > 40f)
            .Add(() => "Defeat and repair the robot boss", () => boss != null && boss.CurrentState == BossRobot.State.Repaired,
                 () => boss == null ? "" : $"Repair Kits used: {boss.KitsUsed}/{BossRobot.TotalPhases}"));
        ShowBanner("All Repair Kits collected!", "The robot boss is waiting in the library");
    }

    // Called by the boss when the last Repair Kit is used
    public void BossRepaired()
    {
        CurrentStage = Stage.Won;
        finishTime = Time.time - startTime;
        newRecord = GameSettings.SubmitTime(GameSettings.HardMode, finishTime);
        StartCoroutine(ShowWin());
    }

    IEnumerator ShowWin()
    {
        ShowBanner("Robot boss repaired!", "The virus is gone. BMCC is safe again!", true);
        yield return new WaitForSeconds(3.5f);
        winShown = true;
        Sfx.Play("win", 1f, 0f);
        Time.timeScale = 0f;
    }

    // Called by PlayerCombat when health reaches zero
    string gameOverReason;

    public void PlayerDied(string reason = null)
    {
        if (gameOver || CurrentStage == Stage.Won) return;
        gameOver = true;
        gameOverReason = reason;
        gameOverAt = Time.unscaledTime;
        StartCoroutine(ShowGameOver());
    }

    IEnumerator ShowGameOver()
    {
        var player = FindAnyObjectByType<TopDownPlayerController>();
        if (player != null)
        {
            player.canMove = false;
            foreach (var sr in player.GetComponentsInChildren<SpriteRenderer>()) sr.color = new Color(0.5f, 0.5f, 0.55f);
        }
        foreach (var p in FindObjectsByType<Projectile>()) Destroy(p.gameObject);
        Sfx.Play("game_over", 1f, 0f);
        yield return new WaitForSecondsRealtime(1.2f);
        gameOverShown = true;
        Time.timeScale = 0f;
    }

    // Test shortcut: kills the lobby robots, gives all kits and moves the player to the library
    public bool SkipUsed { get; private set; }

    void SkipToBoss()
    {
        if (CurrentStage >= Stage.Boss) return;
        SkipUsed = true;
        StopAllCoroutines();
        white = 0f;
        banners.Clear();
        bannerStart = -100f;
        foreach (var r in EnemyRobot.All.ToArray()) Destroy(r.gameObject);
        if (guide != null) guide.gameObject.SetActive(true);
        if (kits != null) { kits.CompleteGuide(); kits.CompleteOpenHouse(); kits.CompleteSecondOffice(); }
        StartBossStage();

        var player = FindAnyObjectByType<TopDownPlayerController>();
        var arrival = GameObject.Find("Library/LibraryArrival");
        if (player != null && arrival != null)
        {
            player.canMove = true;
            player.transform.position = arrival.transform.position;
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = arrival.transform.position;
            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(arrival.transform.position.x, arrival.transform.position.y, cam.transform.position.z);
        }
        Debug.Log("[Test] Skipped to the boss");
    }

    bool SkipCodeTyped()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return false;
        char c = k.bKey.wasPressedThisFrame ? 'B' : k.mKey.wasPressedThisFrame ? 'M' : k.cKey.wasPressedThisFrame ? 'C' : '\0';
        if (c == '\0') { if (k.anyKey.wasPressedThisFrame) typed = ""; return false; }
#else
        if (Input.inputString.Length == 0) return false;
        char c = char.ToUpperInvariant(Input.inputString[0]);
#endif
        typed = (typed + c);
        if (typed.Length > SkipCode.Length) typed = typed.Substring(typed.Length - SkipCode.Length);
        return typed == SkipCode;
    }

    // Screen fades to white, the player is sent back to the entrance and the guide appears
    IEnumerator LobbyCleared()
    {
        yield return new WaitForSeconds(1.2f);
        var player = FindAnyObjectByType<TopDownPlayerController>();
        if (player != null) player.canMove = false;
        for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime) { white = t / fadeTime; yield return null; }
        white = 1f;

        foreach (var p in FindObjectsByType<Projectile>()) Destroy(p.gameObject);

        var spawn = GameObject.Find("PlayerSpawn");
        if (player != null && spawn != null)
        {
            var rb = player.GetComponent<Rigidbody2D>();
            player.transform.position = spawn.transform.position;
            if (rb != null) rb.position = spawn.transform.position;
            var cam = Camera.main;
            if (cam != null) cam.transform.position = new Vector3(spawn.transform.position.x, spawn.transform.position.y, cam.transform.position.z);
        }
        if (guide != null) guide.gameObject.SetActive(true);

        active.Clear();
        active.Add(new Quest("Help BMCC").Add(() => "Talk to the guide at the INFO desk", () => CurrentStage > Stage.TalkToGuide));

        yield return new WaitForSecondsRealtime(0.6f);
        for (float t = 0; t < fadeTime; t += Time.unscaledDeltaTime) { white = 1f - t / fadeTime; yield return null; }
        white = 0f;
        if (player != null) player.canMove = true;
        ShowBanner("Lobby cleared!", "Talk to the guide at the INFO desk");
    }

    // What the guide says. The first talk gives a Repair Kit and starts the kit mission.
    public string[] GuideLines()
    {
        if (CurrentStage == Stage.TalkToGuide)
        {
            if (kits != null) kits.CompleteGuide();
            CurrentStage = Stage.Kits;
            active.Clear();
            active.Add(new Quest(() => $"Repair Kits  {Kits}/{RepairKitManager.TotalKits}")
                .Add(() => "Guide: thank you gift", () => kits != null && kits.GuideDone)
                .Add(() => "Open House: pass the quiz", () => kits != null && kits.OpenHouseDone)
                .Add(FinAidText, () => kits != null && kits.SecondOfficeDone));
            ShowBanner("New mission!", $"Get all {RepairKitManager.TotalKits} Repair Kits");
            return new[]
            {
                "Thank you so much! The robots were infected with a virus and you stopped them.",
                "But their boss is still in the library. To beat it and repair it, you need 3 Repair Kits.",
                UIHandler.RewardTag + "Here is the first one! Get the others from the Open House and Financial Aid offices."
            };
        }
        if (CurrentStage == Stage.Boss)
            return new[] { "You have all 3 Repair Kits! The robot boss is waiting for you in the library." };
        return new[] { "Get the other Repair Kits from the Open House and Financial Aid offices." };
    }

    int Kits => kits != null ? kits.GetRepairKits() : 0;

    string FinAidText()
    {
        if (finAid == null || (kits != null && kits.SecondOfficeDone)) return "Financial Aid: help the advisor";
        if (!UIHandler.TaskStarted) return "Financial Aid: talk to the advisor";
        int total = finAid.requiredNPCs != null ? finAid.requiredNPCs.Length : 0;
        if (!finAid.AllNPCsVisited()) return $"Financial Aid: talk to FAFSA and TAP ({finAid.GetVisitedCount()}/{total})";
        return "Financial Aid: go back to the advisor";
    }

    void OnGUI()
    {
        UIFont.Use();
        GUI.depth = -50;
        if (panelStyle == null) MakeStyles();
        int px = UIFont.Px;

        if (!UIHandler.DialogueOpen && active.Count > 0) DrawPanel(px);
        DrawBanner(px);

        if (winShown) DrawWin(px);
        if (gameOver) DrawGameOver();

        if (white > 0f)
        {
            GUI.color = new Color(1f, 1f, 1f, white);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), whiteTex);
            GUI.color = Color.white;
        }
    }

    void DrawPanel(int px)
    {
        headStyle.fontSize = 6 * px;
        itemStyle.fontSize = doneStyle.fontSize = Mathf.RoundToInt(5.5f * px);
        detailStyle.fontSize = Mathf.RoundToInt(4.5f * px);
        float w = 128 * px, pad = 5 * px, line = 9 * px, box = 4 * px;

        // Measure first
        float h = pad * 2;
        foreach (var q in active)
        {
            h += line + 2 * px;
            foreach (var o in q.objectives) h += line + (o.detail != null ? line * 0.85f : 0f);
        }

        var r = new Rect(16, 16, w, h);
        // Mostly see-through so the map stays visible; text keeps full opacity
        GUI.color = new Color(1f, 1f, 1f, 0.35f);
        GUI.Box(r, GUIContent.none, panelStyle);
        GUI.color = Color.white;
        float y = r.y + pad;
        foreach (var q in active)
        {
            Halo(new Rect(r.x + pad, y, w - pad * 2, line), q.title(), headStyle, px);
            y += line + 2 * px;
            foreach (var o in q.objectives)
            {
                bool done = o.done();
                GUI.DrawTexture(new Rect(r.x + pad, y + (line - box) / 2, box, box), done ? boxDone : boxOpen);
                Halo(new Rect(r.x + pad + box + 3 * px, y, w - pad * 2 - box - 3 * px, line), o.text(), done ? doneStyle : itemStyle, px);
                y += line;
                if (o.detail != null)
                {
                    Halo(new Rect(r.x + pad + box + 3 * px, y, w - pad * 2, line * 0.85f), o.detail(), detailStyle, px);
                    y += line * 0.85f;
                }
            }
        }
    }

    // Cream outline keeps dark text readable over dark walls
    void Halo(Rect r, string text, GUIStyle style, int px)
    {
        var c = style.normal.textColor;
        style.normal.textColor = haloColor;
        float o = Mathf.Max(1f, px * 0.5f);
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx * o, r.y + dy * o, r.width, r.height), text, style);
        style.normal.textColor = c;
        GUI.Label(r, text, style);
    }

    void DrawWin(int px)
    {
        if (winTitle == null) DrawWinStyles();
        DrawWinPanel();
    }

    void DrawWinStyles()
    {
        {
            winTitle = new GUIStyle(bannerStyle) { fontSize = 32 };
            winText = new GUIStyle(bannerSubStyle) { fontSize = 20, wordWrap = true };
            winButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20, fontStyle = FontStyle.Bold, border = new RectOffset(3, 3, 3, 3),
                normal = { background = UIHandler.Framed(Lin(new Color(0.87f, 0.74f, 0.54f)), Lin(new Color(0.60f, 0.41f, 0.24f))), textColor = itemStyle.normal.textColor },
                hover = { background = UIHandler.Framed(Lin(new Color(0.95f, 0.78f, 0.45f)), Lin(new Color(0.66f, 0.30f, 0.12f))), textColor = itemStyle.normal.textColor }
            };
        }
    }

    void DrawWinPanel()
    {
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), whiteTex);
        GUI.color = Color.white;
        bool canQuit = Application.platform != RuntimePlatform.WebGLPlayer;
        float w = Mathf.Min(Screen.width - 40, 560), h = canQuit ? 400 : 340;
        var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
        GUI.Box(r, GUIContent.none, panelStyle);
        GUI.Label(new Rect(r.x, r.y + 28, w, 44), "You win!", winTitle);
        GUI.Label(new Rect(r.x + 30, r.y + 80, w - 60, 60), "You repaired the robot boss with the 3 Repair Kits. BMCC is safe again!", winText);
        bool hard = GameSettings.HardMode;
        string stats = $"Time {FormatTime(finishTime)}" + (hard ? "  (Hard)" : "")
                     + (newRecord ? "   New record!" : $"   Best {FormatTime(GameSettings.BestTime(hard))}")
                     + $"\nSecrets found {Secrets.Found}/{Secrets.Total}";
        GUI.Label(new Rect(r.x + 30, r.y + 146, w - 60, 56), stats, winText);
        r.y += 70;
        if (GUI.Button(new Rect(r.center.x - 120, r.y + 160, 240, 46), "Play again", winButton) || RK_InputUtil.InteractPressed())
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
        if (canQuit && GUI.Button(new Rect(r.center.x - 120, r.y + 220, 240, 46), "Quit", winButton))
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    // Screen fades to black, then a red GAME OVER with Try again / Exit
    void DrawGameOver()
    {
        if (overTitle == null)
        {
            overTitle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            overItem = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            overItem.hover.textColor = overItem.normal.textColor = Color.white;
        }
        GUI.depth = -200;
        float t = Time.unscaledTime - gameOverAt;
        GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / 1.2f));
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), whiteTex);
        float a = Mathf.Clamp01((t - 1.2f) / 0.6f);
        GUI.color = new Color(1f, 1f, 1f, a);
        if (!gameOverShown) { GUI.color = Color.white; return; }

        int px = UIFont.Px;
        overTitle.fontSize = 30 * px;
        var title = new Rect(0, Screen.height * 0.3f - 20 * px, Screen.width, 40 * px);
        overTitle.normal.textColor = overTitle.hover.textColor = Lin(new Color(0.35f, 0.02f, 0.02f));
        GUI.Label(new Rect(title.x + 2 * px, title.y + 2 * px, title.width, title.height), "GAME OVER", overTitle);
        overTitle.normal.textColor = overTitle.hover.textColor = Lin(new Color(0.9f, 0.1f, 0.1f));
        GUI.Label(title, "GAME OVER", overTitle);
        if (!string.IsNullOrEmpty(gameOverReason))
        {
            overItem.fontSize = 8 * px;
            GUI.Label(new Rect(0, title.yMax + 2 * px, Screen.width, 16 * px), gameOverReason, overItem);
        }

        // OnGUI runs several times per frame, so read the keys only once
        if (a >= 1f && Event.current.type == EventType.Layout)
        {
            int dir = ControlsIntro.MenuMove();
            if (dir != 0) { gameOverChoice = (gameOverChoice + dir + 2) % 2; Sfx.Play("ui_move", 0.7f, 0f); }
            if (ControlsIntro.StartPressed()) PickGameOver(gameOverChoice);
        }
        overItem.fontSize = 12 * px;
        string[] items = { "Try again", "Exit" };
        for (int i = 0; i < 2; i++)
        {
            var r = new Rect(Screen.width / 2f - 80 * px, Screen.height * 0.58f + i * 20 * px, 160 * px, 16 * px);
            bool sel = i == gameOverChoice;
            overItem.normal.textColor = overItem.hover.textColor = sel ? Color.white : new Color(0.55f, 0.55f, 0.55f);
            if (GUI.Button(r, sel ? $">  {items[i]}  <" : items[i], overItem) && a >= 1f) PickGameOver(i);
        }
        overItem.fontSize = 6 * px;
        overItem.normal.textColor = overItem.hover.textColor = new Color(0.45f, 0.45f, 0.45f);
        GUI.Label(new Rect(0, Screen.height - 20 * px, Screen.width, 10 * px), "W / S to choose, X to select", overItem);
        GUI.color = Color.white;
    }

    void PickGameOver(int i)
    {
        Sfx.Play("ui_select", 0.8f, 0f);
        Time.timeScale = 1f;
        // In the web build Exit goes back to the start menu (a browser tab can't be closed)
        if (i == 0 || Application.platform == RuntimePlatform.WebGLPlayer)
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            return;
        }
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void DrawBanner(int px)
    {
        float t = Time.unscaledTime - bannerStart;
        if (t > bannerLen || banner.title == null) return;
        const float fade = 0.25f;
        float a = Mathf.Clamp01(Mathf.Min(t / fade, (bannerLen - t) / fade));

        // Compact: a narrow ribbon at the bottom so it doesn't hide the fight
        float k = bannerCompact ? 0.55f : 1f;
        bannerStyle.fontSize = shadowStyle.fontSize = Mathf.RoundToInt(15 * px * k);
        bannerSubStyle.fontSize = Mathf.RoundToInt(8 * px * (bannerCompact ? 0.75f : 1f));
        float h = 44 * px * (bannerCompact ? 0.62f : 1f);
        float w = bannerCompact ? Mathf.Min(Screen.width, 200 * px) : Screen.width;
        var r = new Rect((Screen.width - w) / 2, bannerCompact ? Screen.height - h - 10 * px : Screen.height * 0.5f - h / 2, w, h);
        GUI.color = new Color(1f, 1f, 1f, a * (bannerCompact ? 0.75f : 0.9f));
        GUI.Box(r, GUIContent.none, panelStyle);
        GUI.color = new Color(1f, 1f, 1f, a);
        var title = new Rect(r.x, r.y + 3 * px * k, w, 22 * px * k);
        GUI.Label(new Rect(title.x + px, title.y + px, title.width, title.height), banner.title, shadowStyle);
        GUI.Label(title, banner.title, bannerStyle);
        GUI.Label(new Rect(r.x, title.yMax, w, 14 * px * (bannerCompact ? 0.7f : 1f)), banner.sub, bannerSubStyle);
        GUI.color = Color.white;
    }

    void MakeStyles()
    {
        var ink = Lin(new Color(0.29f, 0.19f, 0.12f));
        var accent = Lin(new Color(0.66f, 0.30f, 0.12f));
        var dim = Lin(new Color(0.55f, 0.47f, 0.40f));
        var edge = Lin(new Color(0.48f, 0.30f, 0.17f));
        panelStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(4, 4, 4, 4), normal = { background = UIHandler.Framed(Lin(new Color(0.96f, 0.89f, 0.75f, 0.93f)), edge) } };
        headStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, normal = { textColor = accent } };
        itemStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, normal = { textColor = ink } };
        doneStyle = new GUIStyle(itemStyle) { normal = { textColor = dim } };
        detailStyle = new GUIStyle(itemStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Lin(new Color(0.70f, 0.38f, 0.10f)) } };
        bannerStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = accent } };
        shadowStyle = new GUIStyle(bannerStyle) { normal = { textColor = Lin(new Color(0.48f, 0.30f, 0.17f, 0.35f)) } };
        bannerSubStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, normal = { textColor = ink } };
        foreach (var s in new[] { headStyle, itemStyle, doneStyle, detailStyle, bannerStyle, shadowStyle, bannerSubStyle }) s.hover.textColor = s.normal.textColor;
        boxOpen = UIHandler.Framed(Lin(new Color(0.99f, 0.95f, 0.86f)), Lin(new Color(0.60f, 0.41f, 0.24f)));
        boxDone = UIHandler.Framed(Lin(new Color(0.50f, 0.62f, 0.34f)), Lin(new Color(0.33f, 0.42f, 0.22f)));
        whiteTex = Texture2D.whiteTexture;
        haloColor = Lin(new Color(0.98f, 0.94f, 0.85f, 0.9f));
    }

    static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
}
