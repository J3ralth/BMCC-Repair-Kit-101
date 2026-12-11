using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Simple dialogue and quiz box. Created automatically the first time it is used.
public class UIHandler : MonoBehaviour
{
    static UIHandler _instance;
    public static UIHandler instance
    {
        get
        {
            if (_instance == null) _instance = new GameObject("UIHandler").AddComponent<UIHandler>();
            return _instance;
        }
    }

    public float closeDistance = 3f;
    [Tooltip("Letters per second when a line is typed out")]
    public float typeSpeed = 45f;
    float lineShownAt;

    NonPlayerCharacter current;
    int line;
    string[] lines;
    bool offerQuiz;
    readonly HashSet<NonPlayerCharacter> quizPassed = new HashSet<NonPlayerCharacter>();
    bool taskStarted, taskDone;
    readonly HashSet<NonPlayerCharacter> talkedForTask = new HashSet<NonPlayerCharacter>();
    QuizManager quiz;
    int answered;
    int lastAdvanceFrame = -1;
    TopDownPlayerController player;
    GUIStyle portraitStyle, boxStyle, nameStyle, textStyle, hintStyle, buttonStyle, rightStyle, wrongStyle, dimStyle, rewardStyle;

    // Answer feedback
    public float feedbackTime = 0.9f;
    public float shakeTime = 0.35f;
    public float shakeStrength = 10f;
    int picked = -1;
    bool pickedRight;
    float feedbackStart, shakeStart = -10f;
    Texture2D checkIcon, crossIcon;
    static readonly Color RightColor = new Color(0.50f, 0.62f, 0.34f), WrongColor = new Color(0.66f, 0.29f, 0.25f);

    bool ShowingFeedback => picked >= 0;

    // FAFSA and TAP each give a short quiz during the Financial Aid task. Passing it counts as visiting them.
    static readonly Dictionary<string, QuizQuestion[]> AidQuizzes = new Dictionary<string, QuizQuestion[]>
    {
        ["FAFSA"] = new[]
        {
            Q("What does FAFSA stand for?", 0, "Free Application for Federal Student Aid", "Federal Aid For Students Abroad", "Free Account For Student Savings"),
            Q("Where can you fill out the FAFSA for free?", 1, "A website that charges a fee", "studentaid.gov", "At the vending machines"),
            Q("How often should you fill out the FAFSA?", 2, "Only once in your life", "Only if you fail a class", "Every school year"),
        },
        ["TAP"] = new[]
        {
            Q("What is TAP?", 1, "A federal student loan", "New York State's Tuition Assistance Program", "A BMCC entrance exam"),
            Q("Do you have to pay back a TAP grant?", 0, "No, it's a grant", "Yes, after you graduate", "Yes, every semester"),
            Q("When should you apply for TAP?", 2, "Only in your last semester", "Before high school starts", "Right after your FAFSA"),
        },
    };

    static QuizQuestion Q(string q, int right, params string[] a) => new QuizQuestion { question = q, answers = a, correctAnswer = right };
    static bool IsAidNpc(NonPlayerCharacter npc) => npc != null && AidQuizzes.ContainsKey(npc.npcName);

    // The quiz for FAFSA / TAP is added when it is first needed
    static QuizManager AidQuiz(NonPlayerCharacter npc)
    {
        var q = npc.GetComponent<QuizManager>();
        if (q == null) q = npc.gameObject.AddComponent<QuizManager>();
        q.questions = AidQuizzes[npc.npcName];
        return q;
    }
    bool kitEarned;
    Texture2D kitIcon;

    void Awake()
    {
        if (_instance != null && _instance != this) { Destroy(gameObject); return; }
        _instance = this;
    }

    // Same NPC again = next line. After the last line: quiz if the NPC has one, otherwise close.
    public void DisplayDialogue(NonPlayerCharacter npc)
    {
        if (lastAdvanceFrame == Time.frameCount) return;
        lastAdvanceFrame = Time.frameCount;
        Sfx.Play("talk", 0.6f, 0.05f);
        if (quiz != null)
        {
            if (ShowingFeedback) return;
            if (quiz.IsFinished()) Close();
            return;
        }
        if (npc == null || npc.dialogue == null || npc.dialogue.Length == 0) { Close(); return; }
        if (current != npc) { current = npc; line = 0; lines = PickLines(npc); lineShownAt = Time.unscaledTime; return; }
        // First X shows the rest of the line, the next one moves on
        if (!LineDone) { lineShownAt = -1000f; return; }
        lineShownAt = Time.unscaledTime;
        if (++line < lines.Length) return;

        var q = IsAidNpc(npc) ? AidQuiz(npc) : npc.GetComponent<QuizManager>();
        if (offerQuiz) StartQuiz(q);
        else Close();
    }

    // Chooses what the NPC says based on quiz and second office task progress
    string[] PickLines(NonPlayerCharacter npc)
    {
        var q = npc.GetComponent<QuizManager>();
        offerQuiz = !IsAidNpc(npc) && q != null && q.questions != null && q.questions.Length > 0;

        // Story gates: the guide has its own lines, offices wait until the lobby robots are gone
        var story = QuestManager.Instance;
        if (story != null && npc == story.guide) { offerQuiz = false; return story.GuideLines(); }
        if (!QuestManager.OfficesOpen) { offerQuiz = false; return new[] { "The robots are out of control! Please help BMCC first." }; }

        if (offerQuiz && quizPassed.Contains(npc))
        {
            offerQuiz = false;
            return new[] { "I have nothing else to teach you.", "If you haven't yet, visit the Financial Aid office for another Repair Kit." };
        }

        var tracker = FindAnyObjectByType<NPCInteractionTracker>();
        if (tracker == null) return npc.dialogue;
        var giver = tracker.GetComponent<NonPlayerCharacter>();
        string giverName = giver != null ? giver.npcName : "the office";
        string others = tracker.requiredNPCs == null ? "" : string.Join(" and ", System.Array.ConvertAll(tracker.requiredNPCs, n => n != null ? n.npcName : "?"));
        if (tracker.gameObject != npc.gameObject)
        {
            bool required = tracker.requiredNPCs != null && System.Array.IndexOf(tracker.requiredNPCs, npc) >= 0;
            if (!required) return npc.dialogue;
            if (taskDone) return new[] { "Good luck with your financial aid application!" };
            if (talkedForTask.Contains(npc))
                return new[] { tracker.AllNPCsVisited() ? $"We already talked. Go back to {giverName} for your reward." : "We already talked. You still need to visit the others." };
            if (!taskStarted) return npc.dialogue;
            // During the task, FAFSA and TAP explain and then quiz the player
            if (IsAidNpc(npc)) { offerQuiz = true; return npc.dialogue; }
            tracker.RegisterInteraction(npc);
            talkedForTask.Add(npc);
            return npc.dialogue;
        }

        if (taskDone) return new[] { "Remember to renew your FAFSA every school year!" };
        if (!taskStarted)
        {
            taskStarted = true;
            tracker.StartTask();
            return npc.dialogue;
        }
        if (tracker.repairKitManager == null) tracker.repairKitManager = FindAnyObjectByType<RepairKitManager>();
        if (!tracker.AllNPCsVisited())
        {
            int total = tracker.requiredNPCs != null ? tracker.requiredNPCs.Length : 0;
            return new[] { $"You still need to talk to {others}. ({tracker.GetVisitedCount()}/{total} done)" };
        }
        tracker.CompleteTask();
        taskDone = true;
        return new[] { $"Great job! Now you know how {others} can help you pay for college.", UIHandler.RewardTag + "Here is your reward. Thank you for your help!" };
    }

    int Revealed => Mathf.FloorToInt((Time.unscaledTime - lineShownAt) * typeSpeed);
    bool LineDone => lines == null || line >= lines.Length || Revealed >= lines[line].Length;

    // A line starting with this shows the same "You earned a Repair Kit!" reward as the quiz
    public const string RewardTag = "\u0001";

    public bool IsShowing => current != null;
    public static bool TaskStarted => _instance != null && _instance.taskStarted;
    public static bool DialogueOpen => (_instance != null && _instance.current != null) || ControlsIntro.Showing || QuestManager.GameWon || QuestManager.GameOver;

    void StartQuiz(QuizManager q)
    {
        quiz = q;
        quiz.StartQuiz();
        answered = 0;
        picked = -1;
        kitEarned = false;
        SetPlayerMove(false);
    }

    void Close()
    {
        current = null;
        lines = null;
        quiz = null;
        picked = -1;
        SetPlayerMove(true);
    }

    void SetPlayerMove(bool on)
    {
        if (player == null) player = FindAnyObjectByType<TopDownPlayerController>();
        if (player != null) player.canMove = on;
    }

    void Update()
    {
        if (current == null) return;

        // X advances an open box even when the player's raycast misses the NPC
        if (TalkPressed()) DisplayDialogue(current);
        if (current == null) return;

        if (quiz != null)
        {
            if (ShowingFeedback)
            {
                if (Time.unscaledTime - feedbackStart >= feedbackTime) { picked = -1; answered++; }
                return;
            }
            int n = AnswerKeyPressed();
            if (n >= 0) Submit(n);
            return;
        }

        var p = GameObject.FindWithTag("Player");
        if (p != null && Vector2.Distance(p.transform.position, current.transform.position) > closeDistance)
            Close();
    }

    static bool TalkPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.xKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.X);
#endif
    }

    // Keys 1-4, -1 if none
    static int AnswerKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return -1;
        if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return 0;
        if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return 1;
        if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return 2;
        if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) return 3;
#else
        for (int i = 0; i < 4; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) return i;
#endif
        return -1;
    }

    void OnGUI()
    {
        if (current == null) return;
        UIFont.UseScaled();
        if (boxStyle == null) MakeStyles();

        if (quiz != null) { DrawQuiz(); return; }

        string text = lines[line];
        bool reward = text.StartsWith(RewardTag);
        text = text.TrimStart(RewardTag[0]);
        Rect r = Panel(reward ? 180 : 150);
        float left = DrawPortrait(r) + 16;
        GUI.Label(new Rect(left, r.y + 12, r.xMax - left - 20, 30), current.npcName, nameStyle);
        if (reward) DrawReward(r, "You earned a Repair Kit!", left);
        int shown = Mathf.Clamp(Revealed, 0, text.Length);
        GUI.Label(new Rect(left, r.y + 46, r.xMax - left - (reward ? 104 : 20), 56), text.Substring(0, shown), textStyle);
        string hint = line < lines.Length - 1 || offerQuiz ? "[X] Next" : "[X] Close";
        GUI.Label(new Rect(r.x + 20, r.yMax - 30, r.width - 40, 24), hint, hintStyle);
    }

    void DrawQuiz()
    {
        if (quiz.IsFinished() && !ShowingFeedback)
        {
            Rect r = Panel(150);
            bool passed = quiz.HasPassed();
            GUI.Label(new Rect(r.x + 20, r.y + 12, r.width - 40, 30), current.npcName, nameStyle);
            string msg = $"Score: {quiz.CalculateScore():0}%   " + (passed ? "You passed!" : "Not passed. Talk to me to try again.");
            GUI.Label(new Rect(r.x + 20, r.y + 46, r.width - 40, 60), msg, textStyle);
            if (passed && IsAidNpc(current))
            {
                var tracker = FindAnyObjectByType<NPCInteractionTracker>();
                bool all = tracker != null && tracker.AllNPCsVisited();
                GUI.Label(new Rect(r.x + 20, r.yMax - 66, r.width - 40, 30), all ? "Go back to Financial Aid for your Repair Kit!" : "Now talk to the other advisor.", rewardStyle);
            }
            else if (passed) DrawReward(r, kitEarned ? "You earned a Repair Kit!" : "You already have this Repair Kit.");
            GUI.Label(new Rect(r.x + 20, r.yMax - 30, r.width - 40, 24), "[X] Close", hintStyle);
            return;
        }

        QuizQuestion q = quiz.questions[answered];
        Rect p = Panel(110 + 44 * q.answers.Length);
        GUI.Label(new Rect(p.x + 20, p.y + 12, p.width - 40, 30),
                  $"{current.npcName}  ({answered + 1}/{quiz.questions.Length})", nameStyle);
        GUI.Label(new Rect(p.x + 20, p.y + 44, p.width - 40, 50), q.question, textStyle);
        for (int i = 0; i < q.answers.Length; i++)
        {
            var b = new Rect(p.x + 20, p.y + 96 + 44 * i, p.width - 40, 38);
            string label = $"{i + 1}. {q.answers[i]}";
            if (!ShowingFeedback)
            {
                if (GUI.Button(b, label, buttonStyle)) Submit(i);
                continue;
            }
            bool isRight = i == q.correctAnswer;
            if (i == picked || isRight)
            {
                GUI.Box(b, label, isRight ? rightStyle : wrongStyle);
                var icon = new Rect(b.xMax - 34, b.y + 7, 24, 24);
                GUI.DrawTexture(icon, isRight ? checkIcon : crossIcon);
            }
            else GUI.Box(b, label, dimStyle);
        }
    }

    // Only this class submits answers, so it can count them
    void Submit(int i)
    {
        if (ShowingFeedback || quiz.IsFinished() || i >= quiz.questions[answered].answers.Length) return;
        pickedRight = i == quiz.questions[answered].correctAnswer;
        quiz.SubmitAnswer(i);
        picked = i;
        feedbackStart = Time.unscaledTime;
        if (!pickedRight) shakeStart = Time.unscaledTime;
        Sfx.Play(pickedRight ? "ui_select" : "error", 0.8f, 0f);

        // FAFSA / TAP: passing counts as talking to them for the Financial Aid task
        if (IsAidNpc(current))
        {
            if (quiz.HasPassed())
            {
                var tracker = FindAnyObjectByType<NPCInteractionTracker>();
                if (tracker != null) tracker.RegisterInteraction(current);
                talkedForTask.Add(current);
            }
            return;
        }

        // Award repair kit if the quiz is passed
        if (quiz.HasPassed())
        {
            if (quiz.IsFinished()) quizPassed.Add(current);

            RepairKitManager manager =
                FindAnyObjectByType<RepairKitManager>();

            if (manager != null)
            {
                int before = manager.GetRepairKits();
                manager.CompleteOpenHouse();
                kitEarned = manager.GetRepairKits() > before;
            }
        }
    }

    // Head of the NPC's sprite in a frame on the left; it bobs while the text is being typed. Returns the right edge.
    float DrawPortrait(Rect r)
    {
        var sr = current.GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return r.x + 4;
        const float s = 96f;
        var frame = new Rect(r.x + 16, r.y + (r.height - s) / 2, s, s);
        GUI.Box(frame, GUIContent.none, portraitStyle);
        var sp = sr.sprite;
        var tr = sp.textureRect;
        var tex = sp.texture;
        // Top part of the sprite, square
        float side = Mathf.Min(tr.width, tr.height * 0.45f);
        var uv = new Rect((tr.x + (tr.width - side) / 2) / tex.width, (tr.yMax - side) / tex.height, side / tex.width, side / tex.height);
        if (sr.flipX) { uv.x += uv.width; uv.width = -uv.width; }
        float bob = LineDone ? 0f : Mathf.Abs(Mathf.Sin(Time.unscaledTime * 14f)) * 3f;
        GUI.DrawTextureWithTexCoords(new Rect(frame.x + 6, frame.y + 6 - bob, s - 12, s - 12), tex, uv);
        return frame.xMax;
    }

    // Kit icon on the right and the reward line under the text
    void DrawReward(Rect r, string reward, float left = -1f)
    {
        if (left < 0f) left = r.x + 20;
        if (kitIcon == null) kitIcon = RepairKitHUD.LoadIcon();
        const float s = 64f;
        if (kitIcon != null) GUI.DrawTexture(new Rect(r.xMax - 20 - s, r.y + 14, s, s), kitIcon);
        GUI.Label(new Rect(left, r.yMax - 66, r.xMax - left - 40 - s, 30), reward, rewardStyle);
    }

    Rect Panel(float h)
    {
        float w = Mathf.Min(UIFont.W - 40, 900);
        var r = new Rect((UIFont.W - w) / 2 + ShakeOffset(), UIFont.H - h - 20, w, h);
        GUI.Box(r, GUIContent.none, boxStyle);
        return r;
    }

    float ShakeOffset()
    {
        float t = (Time.unscaledTime - shakeStart) / shakeTime;
        if (t >= 1f) return 0f;
        return Mathf.Sin(t * Mathf.PI * 8f) * shakeStrength * (1f - t);
    }

    void MakeStyles()
    {
        // Warm parchment box with a wood frame
        var ink = Lin(new Color(0.29f, 0.19f, 0.12f));
        boxStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(4, 4, 4, 4), normal = { background = Framed(Lin(new Color(0.96f, 0.89f, 0.75f, 0.97f)), Lin(new Color(0.48f, 0.30f, 0.17f))) } };
        portraitStyle = new GUIStyle(GUI.skin.box) { border = new RectOffset(4, 4, 4, 4), normal = { background = Framed(Lin(new Color(0.80f, 0.68f, 0.50f)), Lin(new Color(0.48f, 0.30f, 0.17f))) } };
        nameStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, normal = { textColor = Lin(new Color(0.66f, 0.30f, 0.12f)) } };
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, normal = { textColor = ink } };
        hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.LowerRight, normal = { textColor = Lin(new Color(0.50f, 0.38f, 0.28f)) } };
        buttonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 18, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 14, 4, 4), border = new RectOffset(3, 3, 3, 3),
            normal = { background = Framed(Lin(new Color(0.87f, 0.74f, 0.54f)), Lin(new Color(0.60f, 0.41f, 0.24f))), textColor = ink },
            hover = { background = Framed(Lin(new Color(0.93f, 0.82f, 0.62f)), Lin(new Color(0.60f, 0.41f, 0.24f))), textColor = ink },
            active = { background = Framed(Lin(new Color(0.97f, 0.88f, 0.70f)), Lin(new Color(0.60f, 0.41f, 0.24f))), textColor = ink }
        };
        rightStyle = new GUIStyle(buttonStyle) { normal = { background = Solid(Lin(RightColor)), textColor = Color.white } };
        wrongStyle = new GUIStyle(buttonStyle) { normal = { background = Solid(Lin(WrongColor)), textColor = Color.white } };
        rewardStyle = new GUIStyle(textStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Lin(new Color(0.70f, 0.38f, 0.10f)) } };
        dimStyle = new GUIStyle(buttonStyle) { normal = { background = Framed(Lin(new Color(0.85f, 0.79f, 0.68f)), Lin(new Color(0.70f, 0.60f, 0.48f))), textColor = Lin(new Color(0.55f, 0.47f, 0.40f)) } };
        foreach (var st in new[] { nameStyle, textStyle, hintStyle, rewardStyle }) st.hover.textColor = st.normal.textColor;
        checkIcon = Icon(new[] { "........", ".......#", "......##", "#....##.", "##..##..", ".####...", "..##....", "........" });
        crossIcon = Icon(new[] { "##....##", "###..###", ".######.", "..####..", "..####..", ".######.", "###..###", "##....##" });
    }

    // 8x8 white pixel icon with a dark outline, top row first
    static Texture2D Icon(string[] rows)
    {
        const int n = 10;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        bool On(int x, int y) => x >= 0 && x < 8 && y >= 0 && y < 8 && rows[y][x] == '#';
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool on = On(x - 1, y - 1), edge = false;
                for (int dy = -1; dy <= 1 && !on; dy++)
                    for (int dx = -1; dx <= 1; dx++) edge |= On(x - 1 + dx, y - 1 + dy);
                px[(n - 1 - y) * n + x] = on ? Color.white : edge ? new Color(0.1f, 0.08f, 0.07f) : Color.clear;
            }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    // Match the HUD bars in Linear color space
    static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    // 8x8 texture with a 2 px edge, drawn 9-sliced by the style border
    public static Texture2D Framed(Color fill, Color edge)
    {
        const int n = 8;
        var t = new Texture2D(n, n) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool corner = (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                bool rim = x < 2 || y < 2 || x >= n - 2 || y >= n - 2;
                t.SetPixel(x, y, corner ? Color.clear : rim ? edge : fill);
            }
        t.Apply();
        return t;
    }

    static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
