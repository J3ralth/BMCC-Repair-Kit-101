using UnityEngine;

// Shooting (aim with the mouse and click, or arrow keys like Isaac) and taking hits. Added to the player automatically.
public class PlayerCombat : MonoBehaviour
{
    public static PlayerCombat Instance { get; private set; }

    [Header("Shooting")]
    public float fireInterval = 0.35f;
    public float shotSpeed = 8f;
    public float shotRange = 7f;
    public float shotDamage = 20f;
    [Tooltip("How much of the player's movement is added to the shot")]
    public float inheritVelocity = 0.3f;

    [Header("Getting hit")]
    public float invulnerableTime = 1f;

    TopDownPlayerController controller;
    Rigidbody2D rb;
    Collider2D feet;
    SpriteRenderer[] renderers;
    float nextShot, invulnerableUntil;
    bool blinkOff, mouseBlocked;
    Texture2D aimTex;
    Vector3 respawnPoint;

    public Vector2 Feet => feet != null ? (Vector2)feet.bounds.center : (Vector2)transform.position;
    public bool InSafeZone => LobbyNav.IsSafeZone(Feet);

    void Awake()
    {
        Instance = this;
        controller = GetComponent<TopDownPlayerController>();
        rb = GetComponent<Rigidbody2D>();
        foreach (var c in GetComponents<Collider2D>()) if (c.enabled && !c.isTrigger) { feet = c; break; }
        renderers = GetComponentsInChildren<SpriteRenderer>();
        var spawn = GameObject.Find("PlayerSpawn");
        respawnPoint = spawn != null ? spawn.transform.position : transform.position;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Update()
    {
        bool invulnerable = Time.time < invulnerableUntil;
        bool hide = invulnerable && Mathf.FloorToInt(Time.time * 12f) % 2 == 0;
        if (hide != blinkOff)
        {
            blinkOff = hide;
            foreach (var r in renderers) if (r != null) r.enabled = !hide;
        }

        // A click that closed a menu or answered a quiz should not also shoot
        bool mouseHeld = RK_InputUtil.MouseShootHeld();
        if (!mouseHeld) mouseBlocked = false;
        if (UIHandler.DialogueOpen || (controller != null && !controller.canMove)) { if (mouseHeld) mouseBlocked = true; return; }
        Vector2 dir = RK_InputUtil.ReadShoot();
        if (dir == Vector2.zero && mouseHeld && !mouseBlocked) dir = MouseAim();
        if (dir == Vector2.zero || Time.time < nextShot) return;
        nextShot = Time.time + fireInterval;

        Vector2 v = dir * shotSpeed;
#if UNITY_6000_0_OR_NEWER
        Vector2 move = rb != null ? rb.linearVelocity : Vector2.zero;
#else
        Vector2 move = rb != null ? rb.velocity : Vector2.zero;
#endif
        // Only the sideways part of the movement bends the shot, like in Isaac
        v += (move - Vector2.Dot(move, dir) * dir) * inheritVelocity;
        Projectile.Fire(Feet + dir * 0.3f, v, true, shotDamage, shotRange);
        Sfx.Play("shoot", 0.45f, 0.08f);
    }

    // Direction from the player to the mouse, any angle
    Vector2 MouseAim()
    {
        var cam = Camera.main;
        if (cam == null) return Vector2.zero;
        Vector2 m = cam.ScreenToWorldPoint(RK_InputUtil.MouseScreen());
        Vector2 d = m - Feet;
        return d.sqrMagnitude < 0.0001f ? Vector2.zero : d.normalized;
    }

    // Small crosshair in place of the cursor while playing
    void OnGUI()
    {
        bool playing = !UIHandler.DialogueOpen && Time.timeScale > 0f;
        Cursor.visible = !playing;
        if (!playing || Event.current.type != EventType.Repaint) return;
        if (aimTex == null) aimTex = Texture2D.whiteTexture;
        Vector2 m = RK_InputUtil.MouseScreen();
        m.y = Screen.height - m.y;
        int px = UIFont.Px;
        float len = 4 * px, gap = 2 * px, th = px;
        void Bar(float x, float y, float w, float h)
        {
            GUI.color = new Color(0.1f, 0.08f, 0.07f, 0.9f);
            GUI.DrawTexture(new Rect(x - 1, y - 1, w + 2, h + 2), aimTex);
            GUI.color = new Color(1f, 0.85f, 0.3f);
            GUI.DrawTexture(new Rect(x, y, w, h), aimTex);
        }
        Bar(m.x - gap - len, m.y - th / 2, len, th);
        Bar(m.x + gap, m.y - th / 2, len, th);
        Bar(m.x - th / 2, m.y - gap - len, th, len);
        Bar(m.x - th / 2, m.y + gap, th, len);
        GUI.color = Color.white;
    }

    void OnDisable() { Cursor.visible = true; }

    // Area around the feet that enemy shots can hit
    public bool Contains(Vector2 p)
    {
        Vector2 f = Feet;
        return Mathf.Abs(p.x - f.x) < 0.4f && p.y > f.y - 0.3f && p.y < f.y + 0.4f;
    }

    public void Hit(float damage)
    {
        if (Time.time < invulnerableUntil) return;
        invulnerableUntil = Time.time + invulnerableTime;
        var stats = PlayerStats.Instance;
        if (stats == null) return;
        stats.TakeDamage(damage);
        stats.AddTiredness(PlayerStats.TirednessPerHit);
        Sfx.Play("player_hurt");
        GameFeel.PlayerHurt();
        GameFeel.Shake(0.12f, 0.25f);
        GameFeel.HitStop(0.05f);
        if (stats.Health > 0f) return;
        if (QuestManager.Instance != null) QuestManager.Instance.PlayerDied();
        else Respawn(stats);
    }

    // Fallback when there is no QuestManager: back to the entrance with full health
    void Respawn(PlayerStats stats)
    {
        if (rb != null) rb.position = respawnPoint;
        transform.position = respawnPoint;
        stats.Heal(stats.maxHealth);
        invulnerableUntil = Time.time + 2f;
    }
}
