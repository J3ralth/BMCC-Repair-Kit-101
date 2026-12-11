using System.Collections.Generic;
using UnityEngine;

// Robot enemy: wanders the hallways (never the offices), shoots at the player, drops money when destroyed.
// Each kind plays differently: guard bots are tough and fire bursts, tread bots charge at you,
// hover bots are fragile but fast and fire a spread.
public class EnemyRobot : MonoBehaviour
{
    public static readonly List<EnemyRobot> All = new List<EnemyRobot>();
    public enum Kind { Guard, Tread, Hover }
    public Kind kind;

    [Header("Health")]
    public float maxHealth = 100f;
    public int moneyDrop = 10;

    [Header("Movement")]
    public float moveSpeed = 1.6f;
    [Tooltip("Check if the art faces right")]
    public bool spriteFacesRight = false;

    [Header("Shooting")]
    public float sightRange = 6f;
    [Tooltip("Seconds between shots (plus a random extra)")]
    public float fireInterval = 2.2f;
    public float fireIntervalRandom = 0.8f;
    [Tooltip("Warning flash before each shot")]
    public float windupTime = 0.45f;
    public float shotSpeed = 4.5f;
    public float shotRange = 8f;
    public float shotDamage = 15f;

    [Header("Tread bot charge")]
    public float chargeSpeed = 3.6f;
    public float contactDamage = 15f;

    float health;
    int burstLeft;
    float burstNext, repath;
    SpriteRenderer sr;
    Rigidbody2D rb;
    List<Vector2> path = new List<Vector2>();
    int pathIndex;
    float waitUntil, nextShot, windupEnd = -1f, flashUntil;
    Transform barRoot, barFill;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        SetupKind();
        health = maxHealth;
        BuildHealthBar();
    }

    // The kind comes from the robot's art (guardbot, treadbot, hoverbot)
    void SetupKind()
    {
        string n = name.ToLower();
        kind = n.Contains("tread") ? Kind.Tread : n.Contains("hover") ? Kind.Hover : Kind.Guard;
        switch (kind)
        {
            case Kind.Guard: maxHealth = 140f; moveSpeed = 1.2f; fireInterval = 2.6f; moneyDrop = 15; break;
            case Kind.Tread: maxHealth = 110f; moveSpeed = 1.4f; fireInterval = 3.2f; sightRange = 7f; break;
            case Kind.Hover: maxHealth = 60f; moveSpeed = 2.4f; fireInterval = 1.8f; shotSpeed = 5.2f; shotDamage = 10f; break;
        }
    }

    // Called when the player starts the game (the difficulty is picked in the start menu)
    bool hardApplied;
    public void ApplyDifficulty()
    {
        if (hardApplied || !GameSettings.HardMode) return;
        hardApplied = true;
        shotDamage *= 1.5f; fireInterval *= 0.75f; contactDamage *= 1.5f; maxHealth *= 1.25f;
        health = maxHealth;
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    void Start()
    {
        // Don't shoot right away when the level starts
        nextShot = Time.time + 2f + Random.Range(0f, 1.5f);
        waitUntil = Time.time + Random.Range(0f, 1f);
    }

    void Update()
    {
        if (UIHandler.DialogueOpen) return;

        sr.color = Time.time < flashUntil ? new Color(1f, 0.45f, 0.45f)
                 : windupEnd >= 0f && Mathf.FloorToInt(Time.time * 14f) % 2 == 0 ? new Color(1f, 0.95f, 0.6f)
                 : Color.white;

        var player = PlayerCombat.Instance;
        if (burstLeft > 0)
        {
            if (Time.time >= burstNext) Fire(player);
            return;
        }
        if (kind == Kind.Tread && player != null && !player.InSafeZone)
        {
            Vector2 d = player.Feet - (Vector2)transform.position;
            if (Mathf.Abs(d.x) < 0.6f && d.y > -0.35f && d.y < 0.5f) player.Hit(contactDamage);
        }
        if (windupEnd >= 0f)
        {
            if (Time.time >= windupEnd) Shoot(player);
            return;
        }
        if (player != null && Time.time >= nextShot && CanSee(player))
        {
            windupEnd = Time.time + windupTime;
            Face(player.Feet.x - transform.position.x);
            Sfx.Play("enemy_windup", 0.35f);
        }
    }

    void FixedUpdate()
    {
        if (UIHandler.DialogueOpen || windupEnd >= 0f || burstLeft > 0) return;
        var player = PlayerCombat.Instance;
        bool charging = kind == Kind.Tread && player != null && CanSee(player);
        if (charging && Time.time >= repath)
        {
            // Tread bots run at the player along the hallway grid
            repath = Time.time + 0.4f;
            var start = LobbyNav.NearestWalkable(rb.position);
            path = LobbyNav.FindPath(start, LobbyNav.NearestWalkable(player.Feet));
            path.Insert(0, LobbyNav.Center(start));
            pathIndex = 1;
            waitUntil = 0f;
        }
        if (Time.time < waitUntil) return;
        if (pathIndex >= path.Count) { PickNewPath(); return; }

        Vector2 target = path[pathIndex];
        Vector2 pos = rb.position;
        Vector2 step = Vector2.MoveTowards(pos, target, (charging ? chargeSpeed : moveSpeed) * Time.fixedDeltaTime);
        Face(step.x - pos.x);
        rb.MovePosition(step);
        if ((step - target).sqrMagnitude < 0.0004f)
        {
            pathIndex++;
            if (pathIndex >= path.Count) waitUntil = Time.time + Random.Range(0.4f, 1.4f);
        }
    }

    void PickNewPath()
    {
        var start = LobbyNav.NearestWalkable(rb.position);
        var goal = LobbyNav.RandomCellNear(start, 3, 9);
        path = LobbyNav.FindPath(start, goal);
        path.Insert(0, LobbyNav.Center(start));
        pathIndex = 0;
    }

    bool CanSee(PlayerCombat player)
    {
        if (player.InSafeZone) return false;
        Vector2 from = transform.position, to = player.Feet;
        if ((to - from).sqrMagnitude > sightRange * sightRange) return false;
        foreach (var h in Physics2D.LinecastAll(from, to))
        {
            var c = h.collider;
            if (c.isTrigger || c.GetComponentInParent<EnemyRobot>() != null) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.CompareTag("Player")) continue;
            return false;
        }
        return true;
    }

    void Shoot(PlayerCombat player)
    {
        windupEnd = -1f;
        nextShot = Time.time + fireInterval + Random.Range(0f, fireIntervalRandom);
        burstLeft = kind == Kind.Guard ? 3 : 1;
        Fire(player);
    }

    // Guard: 3 quick shots in a row. Hover: 3 shots in a small fan. Tread: one shot.
    void Fire(PlayerCombat player)
    {
        burstLeft--;
        burstNext = Time.time + 0.18f;
        if (player == null || player.InSafeZone) { burstLeft = 0; return; }
        Vector2 from = (Vector2)transform.position + Vector2.up * 0.1f;
        Vector2 dir = (player.Feet - from).normalized;
        Face(dir.x);
        if (kind == Kind.Hover)
            for (int i = -1; i <= 1; i++) Projectile.Fire(from + dir * 0.4f, Rotate(dir, 18f * i) * shotSpeed, false, shotDamage, shotRange);
        else Projectile.Fire(from + dir * 0.4f, dir * shotSpeed, false, shotDamage, shotRange);
        Sfx.Play("enemy_shoot", 0.5f);
    }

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

    // Area around the feet that player shots can hit
    public bool Contains(Vector2 p)
    {
        Vector2 f = transform.position;
        return Mathf.Abs(p.x - f.x) < 0.55f && p.y > f.y - 0.25f && p.y < f.y + 0.6f;
    }

    public void TakeDamage(float amount)
    {
        if (health <= 0f) return;
        health = Mathf.Max(0f, health - amount);
        flashUntil = Time.time + 0.1f;
        Sfx.Play("hit", 0.7f, 0.1f);
        GameFeel.DamageNumber(transform.position, amount);
        barRoot.gameObject.SetActive(true);
        barFill.localScale = new Vector3(health / maxHealth, 1f, 1f);
        if (health <= 0f) Die();
    }

    void Die()
    {
        CoinPickup.Spawn(transform.position + Vector3.up * 0.2f, moneyDrop);
        Sfx.Play("explode");
        GameFeel.Debris(transform.position);
        GameFeel.HitStop(0.08f);
        GameFeel.Shake(0.15f, 0.3f);
        Destroy(gameObject);
    }

    void BuildHealthBar()
    {
        var white = Texture2D.whiteTexture;
        var pixel = Sprite.Create(white, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);
        float top = sr.sprite != null ? sr.sprite.bounds.max.y : 1.3f;

        barRoot = new GameObject("HealthBar").transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = new Vector3(-0.4f, top + 0.12f, 0f);
        var bg = NewBar(barRoot, pixel, new Color(0.15f, 0.1f, 0.08f), 10);
        bg.localScale = new Vector3(0.8f, 0.1f, 1f);
        var fillHolder = new GameObject("Fill").transform;
        fillHolder.SetParent(barRoot, false);
        fillHolder.localPosition = new Vector3(0.02f, 0f, 0f);
        barFill = fillHolder;
        var fill = NewBar(fillHolder, pixel, new Color(0.66f, 0.29f, 0.25f), 11);
        fill.localScale = new Vector3(0.76f, 0.06f, 1f);
        barRoot.gameObject.SetActive(false);
    }

    static Transform NewBar(Transform parent, Sprite s, Color c, int order)
    {
        var go = new GameObject("Bar");
        go.transform.SetParent(parent, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = s;
        r.color = c;
        r.sortingOrder = order;
        return go.transform;
    }
}
