using UnityEngine;

// Final boss in the library. It sleeps until the player has all the Repair Kits.
// Three phases: each time its health runs out it falls, and the player uses a Repair Kit on it (X).
// The third kit repairs it for good.
public class BossRobot : MonoBehaviour
{
    public static BossRobot Instance { get; private set; }
    public enum State { Sleeping, Waiting, Fighting, Down, Repaired }
    enum Move { Normal, DashAim, Dashing, Stunned }

    [Header("Per phase (1, 2, 3)")]
    public float[] phaseHealth = { 400f, 500f, 600f };
    public float[] phaseSpeed = { 1.2f, 1.6f, 2.0f };
    public float[] phaseInterval = { 1.6f, 1.6f, 1.6f };
    public float[] phaseDamage = { 15f, 15f, 20f };

    [Header("Combat")]
    public float contactDamage = 20f;
    public float windupTime = 0.5f;
    public float shotSpeed = 4.2f;
    public float shotRange = 11f;
    [Tooltip("Boss bullets are this many times bigger than robot bullets")]
    public float shotSize = 1.8f;
    public float wakeDistance = 7f;
    public float keepDistance = 2.6f;
    [Tooltip("Where the boss can move (world units)")]
    public Rect arena = new Rect(49.4f, 5f, 7.2f, 6.5f);
    public bool spriteFacesRight = true;

    [Header("Phase 2 dash")]
    public float dashAimTime = 0.6f;
    public float dashSpeed = 9f;
    public float stunTime = 1.2f;

    public State CurrentState { get; private set; }
    public int Phase { get; private set; }
    public int KitsUsed { get; private set; }
    public float Health { get; private set; }
    public float MaxHealth => phaseHealth[Mathf.Min(Phase, phaseHealth.Length - 1)];
    public const int TotalPhases = 3;

    SpriteRenderer sr;
    Rigidbody2D rb;
    float nextShot, windupEnd = -1f, flashUntil, standUpAt = -1f, moveUntil;
    bool ringNext, dashNext;
    float ringTurn;
    int sweepLeft;
    float sweepNext, sweepAngle;
    Vector2 sweepAim;
    Move move;
    Vector2 dashDir, dashEnd;
    Transform dashLine;
    Vector3 baseScale;
    GUIStyle barTitle, promptStyle, panel, zzzStyle;

    Texture2D barBack, barFill;

    void Awake()
    {
        Instance = this;
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        baseScale = transform.localScale;
        Health = MaxHealth;
        BuildDashLine();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    bool hardApplied;
    public void ApplyDifficulty()
    {
        if (hardApplied || !GameSettings.HardMode) return;
        hardApplied = true;
        for (int i = 0; i < phaseHealth.Length; i++) { phaseHealth[i] *= 1.3f; phaseDamage[i] *= 1.4f; }
        Health = MaxHealth;
    }

    static bool PlayerInLibrary(PlayerCombat p) => p != null && p.Feet.x > 40f;
    static bool HasAllKits => QuestManager.Instance == null || QuestManager.Instance.CurrentStage >= QuestManager.Stage.Boss;
    public bool InFight => CurrentState == State.Fighting || CurrentState == State.Down;

    void Update()
    {
        if (UIHandler.DialogueOpen) return;
        var player = PlayerCombat.Instance;

        switch (CurrentState)
        {
            case State.Sleeping:
                // Slow breathing while asleep
                sr.color = new Color(0.62f, 0.62f, 0.72f);
                transform.localScale = new Vector3(baseScale.x, baseScale.y * (1f + 0.03f * Mathf.Sin(Time.time * 2f)), baseScale.z);
                if (HasAllKits && Near(player)) WakeUp();
                break;

            case State.Waiting:
                sr.color = PhaseTint();
                if (Near(player)) StartFight(false);
                break;

            case State.Fighting:
                if (!PlayerInLibrary(player)) { CurrentState = State.Waiting; ResetAttacks(); break; }
                UpdateFight(player);
                break;

            case State.Down:
                if (standUpAt >= 0f)
                {
                    if (Time.time >= standUpAt) StandUp();
                }
                else if (player != null && Vector2.Distance(player.Feet, transform.position) < 2.4f && RK_InputUtil.InteractPressed())
                    UseKit();
                break;
        }
    }

    bool Near(PlayerCombat p) => PlayerInLibrary(p) && Vector2.Distance(p.Feet, transform.position) < wakeDistance;

    void WakeUp()
    {
        transform.localScale = baseScale;
        Sfx.Play("boss_roar", 1f, 0f);
        GameFeel.Shake(0.25f, 0.9f);
        StartFight(true);
    }

    void StartFight(bool first)
    {
        CurrentState = State.Fighting;
        ResetAttacks();
        nextShot = Time.time + 1.5f;
        if (first) QuestManager.Instance?.ShowBanner("The robot boss woke up!", "Shoot it down, then repair it with a Repair Kit", true);
    }

    void ResetAttacks()
    {
        windupEnd = -1f;
        sweepLeft = 0;
        move = Move.Normal;
        dashLine.gameObject.SetActive(false);
    }

    void UpdateFight(PlayerCombat player)
    {
        bool stunned = move == Move.Stunned;
        sr.color = Time.time < flashUntil ? new Color(1f, 0.45f, 0.45f)
                 : stunned ? (Mathf.FloorToInt(Time.time * 8f) % 2 == 0 ? new Color(0.7f, 0.8f, 1f) : PhaseTint())
                 : (windupEnd >= 0f || move == Move.DashAim) && Mathf.FloorToInt(Time.time * 14f) % 2 == 0 ? new Color(1f, 0.95f, 0.6f)
                 : PhaseTint();
        if (!stunned) TouchDamage(player);

        switch (move)
        {
            case Move.DashAim:
                if (Time.time >= moveUntil) { move = Move.Dashing; dashLine.gameObject.SetActive(false); Sfx.Play("enemy_shoot", 1f, 0f); }
                return;
            case Move.Dashing:
                return; // FixedUpdate moves it
            case Move.Stunned:
                if (Time.time >= moveUntil) { move = Move.Normal; nextShot = Time.time + 0.6f; }
                return;
        }

        if (sweepLeft > 0)
        {
            if (Time.time >= sweepNext) SweepBurst();
            return;
        }
        if (windupEnd >= 0f) { if (Time.time >= windupEnd) Attack(player); }
        else if (Time.time >= nextShot)
        {
            // Phase 2 alternates the sweep with a dash
            if (Phase == 1 && dashNext) { StartDash(player); dashNext = false; return; }
            windupEnd = Time.time + windupTime;
            Face(player.Feet.x - transform.position.x);
            Sfx.Play("enemy_windup", 0.6f, 0f);
        }
    }

    void FixedUpdate()
    {
        if (CurrentState != State.Fighting || UIHandler.DialogueOpen) return;
        var player = PlayerCombat.Instance;
        if (player == null) return;
        Vector2 pos = rb.position;

        if (move == Move.Dashing)
        {
            Vector2 step = Vector2.MoveTowards(pos, dashEnd, dashSpeed * Time.fixedDeltaTime);
            rb.MovePosition(step);
            if ((step - dashEnd).sqrMagnitude < 0.0004f)
            {
                // Crashed into the edge of the arena: open for free hits
                move = Move.Stunned;
                moveUntil = Time.time + stunTime;
                Sfx.Play("explode", 0.8f, 0f);
                GameFeel.Shake(0.22f, 0.35f);
                GameFeel.Debris(transform.position, 8, 1.2f);
            }
            return;
        }
        if (move != Move.Normal || windupEnd >= 0f || sweepLeft > 0) return;

        // Keep some distance from the player instead of standing on top of them
        Vector2 away = pos - player.Feet;
        Vector2 goal = player.Feet + (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.right) * keepDistance;
        goal = ClampToArena(goal);
        Vector2 next = Vector2.MoveTowards(pos, goal, phaseSpeed[Phase] * Time.fixedDeltaTime);
        if (Mathf.Abs(next.x - pos.x) > 0.001f) Face(next.x - pos.x);
        rb.MovePosition(next);
    }

    Vector2 ClampToArena(Vector2 p) => new Vector2(Mathf.Clamp(p.x, arena.xMin, arena.xMax), Mathf.Clamp(p.y, arena.yMin, arena.yMax));

    void TouchDamage(PlayerCombat player)
    {
        Vector2 d = player.Feet - (Vector2)transform.position;
        if (Mathf.Abs(d.x) < 1.2f && d.y > -0.4f && d.y < 0.8f) player.Hit(contactDamage);
    }

    void Attack(PlayerCombat player)
    {
        windupEnd = -1f;
        nextShot = Time.time + phaseInterval[Phase];
        if (player == null) return;
        Vector2 from = ShotOrigin();
        Vector2 aim = (player.Feet - from).normalized;
        Face(aim.x);
        float dmg = phaseDamage[Phase];

        if (Phase == 0)
        {
            Sfx.Play("enemy_shoot", 0.8f);
            for (int i = -1; i <= 1; i++) Shoot(from, Rotate(aim, 15f * i), dmg);
        }
        else if (Phase == 1)
        {
            // Sweep: three bursts that turn like a fan
            sweepLeft = 3;
            sweepAim = aim;
            sweepAngle = Random.value < 0.5f ? -25f : 25f;
            sweepNext = Time.time;
            dashNext = true;
            SweepBurst();
        }
        else
        {
            Sfx.Play("enemy_shoot", 0.8f);
            if (ringNext)
            {
                // The ring turns a bit every time so the same gap doesn't always work
                ringTurn = (ringTurn + 17f) % 45f;
                for (int i = 0; i < 8; i++) Shoot(from, Rotate(Vector2.right, 45f * i + ringTurn), dmg);
                GameFeel.Shake(0.08f, 0.2f);
            }
            else for (int i = -2; i <= 2; i++) Shoot(from, Rotate(aim, 15f * i), dmg);
            ringNext = !ringNext;
        }
    }

    void SweepBurst()
    {
        int burst = 3 - sweepLeft;
        Vector2 dir = Rotate(sweepAim, sweepAngle * (burst - 1));
        Sfx.Play("enemy_shoot", 0.8f);
        for (int i = -1; i <= 1; i++) Shoot(ShotOrigin(), Rotate(dir, 20f * i), phaseDamage[Phase]);
        sweepLeft--;
        sweepNext = Time.time + 0.3f;
        if (sweepLeft == 0) nextShot = Time.time + phaseInterval[Phase];
    }

    void StartDash(PlayerCombat player)
    {
        Vector2 pos = rb.position;
        dashDir = (player.Feet - pos).normalized;
        if (dashDir == Vector2.zero) dashDir = Vector2.left;
        // Run until the edge of the arena
        float t = 0f;
        while (t < 20f && arena.Contains(pos + dashDir * (t + 0.1f))) t += 0.1f;
        dashEnd = ClampToArena(pos + dashDir * t);
        move = Move.DashAim;
        moveUntil = Time.time + dashAimTime;
        Face(dashDir.x);
        Sfx.Play("enemy_windup", 0.8f, 0f);

        // Red line on the floor showing where it will go
        float len = (dashEnd - pos).magnitude;
        dashLine.position = new Vector3(pos.x, pos.y + 0.15f, 0f);
        dashLine.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dashDir.y, dashDir.x) * Mathf.Rad2Deg);
        dashLine.localScale = new Vector3(len + 0.6f, 0.9f, 1f);
        dashLine.gameObject.SetActive(true);
    }

    void BuildDashLine()
    {
        var go = new GameObject("DashWarning");
        var s = go.AddComponent<SpriteRenderer>();
        s.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4f);
        s.color = new Color(1f, 0.15f, 0.1f, 0.4f);
        s.sortingOrder = -780;
        dashLine = go.transform;
        go.SetActive(false);
    }

    Vector2 ShotOrigin() => (Vector2)transform.position + Vector2.up * 0.2f;

    void Shoot(Vector2 from, Vector2 dir, float dmg) => Projectile.Fire(from + dir * 0.9f, dir * shotSpeed, false, dmg, shotRange, shotSize);

    static Vector2 Rotate(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    void Face(float dx)
    {
        if (Mathf.Abs(dx) < 0.0001f) return;
        sr.flipX = spriteFacesRight ? dx < 0f : dx > 0f;
    }

    Color PhaseTint() => Phase == 0 ? Color.white : Phase == 1 ? new Color(1f, 0.82f, 0.72f) : new Color(1f, 0.62f, 0.55f);

    bool InBody(Vector2 p)
    {
        Vector2 f = transform.position;
        return Mathf.Abs(p.x - f.x) < 1.3f && p.y > f.y - 0.3f && p.y < f.y + 1.3f;
    }

    // Area around the feet that player shots can hit
    public bool Contains(Vector2 p) => CurrentState == State.Fighting && InBody(p);

    // Shots bounce off it while it sleeps or lies down
    public bool Blocks(Vector2 p) => (CurrentState == State.Sleeping || CurrentState == State.Waiting) && InBody(p);

    public void TakeDamage(float amount)
    {
        if (CurrentState != State.Fighting) return;
        Health = Mathf.Max(0f, Health - amount);
        flashUntil = Time.time + 0.1f;
        Sfx.Play("hit", 0.7f, 0.1f);
        GameFeel.DamageNumber(transform.position + Vector3.up * 1.2f, amount, true);
        if (Health <= 0f) Fall();
    }

    void Fall()
    {
        CurrentState = State.Down;
        ResetAttacks();
        standUpAt = -1f;
        sr.color = new Color(0.55f, 0.55f, 0.6f);
        transform.localScale = new Vector3(baseScale.x, baseScale.y * 0.75f, baseScale.z);
        Sfx.Play("boss_fall", 1f, 0f);
        GameFeel.Debris(transform.position, 20, 1.5f);
        GameFeel.HitStop(0.15f);
        GameFeel.Shake(0.3f, 0.6f);
        foreach (var p in FindObjectsByType<Projectile>()) Destroy(p.gameObject);
        // Only explain it the first time; the "[X] Use Repair Kit" prompt stays every phase
        if (KitsUsed == 0) QuestManager.Instance?.ShowBanner("The boss is down!", "Get close and press X to use a Repair Kit", true);
    }

    void UseKit()
    {
        KitsUsed++;
        Sfx.Play("repair", 1f, 0f);
        if (KitsUsed >= TotalPhases)
        {
            CurrentState = State.Repaired;
            transform.localScale = baseScale;
            sr.color = new Color(0.75f, 1f, 0.8f);
            QuestManager.Instance?.BossRepaired();
            return;
        }
        standUpAt = Time.time + 1.6f;
        sr.color = new Color(0.8f, 0.95f, 1f);
        if (KitsUsed == 1) QuestManager.Instance?.ShowBanner($"Repair Kit used ({KitsUsed}/{TotalPhases})", "The virus is fighting back...", true);
    }

    void StandUp()
    {
        standUpAt = -1f;
        Phase = Mathf.Min(Phase + 1, TotalPhases - 1);
        Health = MaxHealth;
        transform.localScale = baseScale;
        CurrentState = State.Fighting;
        ResetAttacks();
        ringNext = false;
        dashNext = false;
        nextShot = Time.time + 1.2f;
    }

    void OnGUI()
    {
        UIFont.Use();
        var player = PlayerCombat.Instance;
        if (CurrentState == State.Repaired || !PlayerInLibrary(player) || ControlsIntro.Showing) return;
        if (barTitle == null) MakeStyles();
        int px = UIFont.Px;

        if (CurrentState == State.Sleeping) { DrawSleeping(px); return; }
        if (CurrentState == State.Waiting) return;

        // Health bar at the top center
        float w = Mathf.Min(Screen.width * 0.5f, 160 * px), h = 5 * px;
        var title = new Rect((Screen.width - w) / 2, 10 * px, w, 9 * px);
        var box = new Rect(title.x - 4 * px, title.y - 2 * px, w + 8 * px, title.height + h + 7 * px);
        GUI.color = new Color(1f, 1f, 1f, 0.55f);
        GUI.Box(box, GUIContent.none, panel);
        GUI.color = Color.white;
        barTitle.fontSize = 6 * px;
        string label = CurrentState == State.Down ? "ROBOT BOSS  -  down! Use a Repair Kit" : $"ROBOT BOSS  -  Phase {Phase + 1}/{TotalPhases}";
        GUI.Label(title, label, barTitle);
        var bar = new Rect(title.x, title.yMax + px, w, h);
        GUI.DrawTexture(bar, barBack);
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Health / MaxHealth, bar.height), barFill);

        // Prompt over the fallen boss
        if (CurrentState == State.Down && standUpAt < 0f) WorldLabel("[X] Use Repair Kit", 2.6f, promptStyle, px);
    }

    // Floating "Z z z" and, when the player comes close without the kits, a hint
    void DrawSleeping(int px)
    {
        zzzStyle.fontSize = 7 * px;
        for (int i = 0; i < 3; i++)
        {
            float t = (Time.time * 0.6f + i / 3f) % 1f;
            var c = zzzStyle.normal.textColor; c.a = Mathf.Sin(t * Mathf.PI); zzzStyle.normal.textColor = c;
            WorldLabel(i == 1 ? "z" : "Z", 1.9f + t * 1.2f, zzzStyle, px, 0.5f + t * 0.6f);
        }
        var p = PlayerCombat.Instance;
        if (!HasAllKits && p != null && Vector2.Distance(p.Feet, transform.position) < wakeDistance)
        {
            promptStyle.fontSize = 6 * px;
            WorldLabel("It's asleep... Collect 3 Repair Kits first", -0.7f, promptStyle, px);
        }
    }

    void WorldLabel(string text, float height, GUIStyle style, int px, float dx = 0f)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 s = cam.WorldToScreenPoint(transform.position + new Vector3(dx, height, 0f));
        var r = new Rect(s.x - 100 * px, Screen.height - s.y - 6 * px, 200 * px, 10 * px);
        var c = style.normal.textColor;
        style.normal.textColor = new Color(0.1f, 0.08f, 0.07f, c.a);
        GUI.Label(new Rect(r.x + px * 0.5f, r.y + px * 0.5f, r.width, r.height), text, style);
        style.normal.textColor = c;
        GUI.Label(r, text, style);
    }

    void MakeStyles()
    {
        barTitle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = Lin(new Color(0.66f, 0.30f, 0.12f)) } };
        promptStyle = new GUIStyle(barTitle) { normal = { textColor = Lin(new Color(0.6f, 1f, 0.6f)) } };
        zzzStyle = new GUIStyle(barTitle) { normal = { textColor = Lin(new Color(0.85f, 0.9f, 1f)) } };
        barTitle.hover.textColor = barTitle.normal.textColor;
        panel = new GUIStyle(GUI.skin.box) { border = new RectOffset(4, 4, 4, 4), normal = { background = UIHandler.Framed(Lin(new Color(0.96f, 0.89f, 0.75f)), Lin(new Color(0.48f, 0.30f, 0.17f))) } };
        barBack = Solid(Lin(new Color(0.25f, 0.17f, 0.13f)));
        barFill = Solid(Lin(new Color(0.75f, 0.27f, 0.22f)));
    }

    static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    static Texture2D Solid(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }
}
