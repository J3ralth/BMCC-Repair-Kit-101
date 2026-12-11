using UnityEngine;

// Small arrow next to the player that points to the next person to talk to (guide, then the offices, then the boss).
// It points to the stairs when the target is on the other floor. Hidden after the BMCC test code.
public class ObjectiveArrow : MonoBehaviour
{
    public float hideDistance = 2.5f;
    Texture2D arrow;

    // Runs on every scene load, including restarts (AfterSceneLoad only fires once per app launch)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Create();

    static void Create()
    {
        if (FindAnyObjectByType<QuestManager>() == null) return;
        new GameObject("ObjectiveArrow").AddComponent<ObjectiveArrow>();
    }

    static bool InLibrary(Vector2 p) => p.x > 40f;

    // Where the player should go now, or null
    static Transform Target()
    {
        var q = QuestManager.Instance;
        var p = PlayerCombat.Instance;
        if (q == null || p == null || q.SkipUsed) return null;
        // Tired: lead to the nearest drink first
        if (PlayerStats.Instance != null && PlayerStats.Instance.IsTired)
        {
            var drink = NearestDrink(p.Feet);
            if (drink != null) return drink;
        }
        switch (q.CurrentStage)
        {
            case QuestManager.Stage.TalkToGuide: return q.guide != null ? q.guide.transform : null;
            case QuestManager.Stage.Kits: return NextKitGiver();
            case QuestManager.Stage.Boss: return q.boss != null ? q.boss.transform : null;
        }
        return null;
    }

    static Transform NearestDrink(Vector2 from)
    {
        Transform best = null;
        float bestD = float.MaxValue;
        bool inLibrary = from.x > 40f;
        foreach (var v in FindObjectsByType<VendingShop>())
        {
            if (v.kind != VendingShop.Kind.Drink) continue;
            // Prefer a machine on the same floor
            float d = Vector2.Distance(from, v.transform.position) + ((v.transform.position.x > 40f) == inLibrary ? 0f : 1000f);
            if (d < bestD) { bestD = d; best = v.transform; }
        }
        return best;
    }

    static Transform NextKitGiver()
    {
        var kits = FindAnyObjectByType<RepairKitManager>();
        if (kits == null) return null;
        if (!kits.OpenHouseDone)
        {
            var quiz = FindAnyObjectByType<QuizManager>();
            if (quiz != null) return quiz.transform;
        }
        if (!kits.SecondOfficeDone)
        {
            var t = FindAnyObjectByType<NPCInteractionTracker>();
            if (t == null) return null;
            if (t.IsStarted && t.requiredNPCs != null)
                foreach (var n in t.requiredNPCs)
                    if (n != null && !t.Visited(n)) return n.transform;
            return t.transform;
        }
        return null;
    }

    // The stairs that take the player to the target's floor
    static Transform StairsTo(bool upToLibrary)
    {
        foreach (var s in FindObjectsByType<StairsTrigger>())
        {
            if (s.destination == null) continue;
            bool goesUp = !InLibrary(s.transform.position) && InLibrary(s.destination.position);
            bool goesDown = InLibrary(s.transform.position) && !InLibrary(s.destination.position);
            if (upToLibrary ? goesUp : goesDown) return s.transform;
        }
        return null;
    }

    void OnGUI()
    {
        if (UIHandler.DialogueOpen || Camera.main == null) return;
        var p = PlayerCombat.Instance;
        var target = Target();
        if (p == null || target == null) return;
        Vector2 goal = target.position;
        if (InLibrary(goal) != InLibrary(p.Feet))
        {
            var stairs = StairsTo(InLibrary(goal));
            if (stairs != null) goal = stairs.position;
        }
        Vector2 d = goal - p.Feet;
        if (d.magnitude < hideDistance) return;

        if (arrow == null) arrow = MakeArrow();
        int px = UIFont.Px;
        Vector3 s = Camera.main.WorldToScreenPoint(p.Feet + Vector2.up * 0.6f);
        Vector2 center = new Vector2(s.x, Screen.height - s.y);
        Vector2 dir = new Vector2(d.x, -d.y).normalized;
        float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.08f;
        float radius = 22 * px;
        Vector2 at = center + dir * radius;
        float size = 9 * px * pulse;
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, at);
        GUI.color = new Color(1f, 1f, 1f, 0.9f);
        GUI.DrawTexture(new Rect(at.x - size / 2, at.y - size / 2, size, size), arrow);
        GUI.color = Color.white;
        GUI.matrix = m;
    }

    // Yellow arrow pointing right, with a dark outline
    static Texture2D MakeArrow()
    {
        string[] rows =
        {
            "..........",
            "...##.....",
            "...###....",
            "...####...",
            "#########.",
            "##########",
            "#########.",
            "...####...",
            "...###....",
            "...##.....",
        };
        int n = rows.Length + 2;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        bool On(int x, int y) => x >= 1 && y >= 1 && x <= n - 2 && y <= n - 2 && rows[y - 1][x - 1] == '#';
        var fill = new Color(1f, 0.82f, 0.25f);
        var edge = new Color(0.25f, 0.15f, 0.05f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool edgeNear = On(x - 1, y) || On(x + 1, y) || On(x, y - 1) || On(x, y + 1);
                t.SetPixel(x, n - 1 - y, On(x, y) ? fill : edgeNear ? edge : Color.clear);
            }
        t.Apply();
        return t;
    }
}
