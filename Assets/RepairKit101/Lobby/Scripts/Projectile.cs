using UnityEngine;

// A shot that flies in a straight line. Like in Isaac, it is drawn above its shadow and collides at the shadow.
public class Projectile : MonoBehaviour
{
    public const float Height = 0.55f;

    bool fromPlayer;
    float damage, size = 1f;
    Vector2 ground, velocity;
    float rangeLeft;
    float popTime = -1f;
    SpriteRenderer body, shadow;

    static Sprite playerShot, enemyShot, shadowSprite;

    // size: 1 = normal, bigger shots are drawn bigger and hit from further away
    public static void Fire(Vector2 groundPos, Vector2 velocity, bool fromPlayer, float damage, float range, float size = 1f)
    {
        var go = new GameObject(fromPlayer ? "PlayerShot" : "RobotShot");
        var p = go.AddComponent<Projectile>();
        p.fromPlayer = fromPlayer;
        p.damage = damage;
        p.ground = groundPos;
        p.velocity = velocity;
        p.rangeLeft = range;
        p.size = size;
        p.Setup();
        go.transform.localScale = Vector3.one * size;
    }

    void Setup()
    {
        if (playerShot == null)
        {
            playerShot = MakeDot(new Color(0.55f, 0.83f, 1f), new Color(0.16f, 0.36f, 0.6f));
            enemyShot = MakeDot(new Color(1f, 0.45f, 0.25f), new Color(0.45f, 0.12f, 0.08f));
            shadowSprite = MakeDot(new Color(0f, 0f, 0f, 0.3f), new Color(0f, 0f, 0f, 0.3f));
        }
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = fromPlayer ? playerShot : enemyShot;
        var s = new GameObject("Shadow");
        s.transform.SetParent(transform, false);
        shadow = s.AddComponent<SpriteRenderer>();
        shadow.sprite = shadowSprite;
        shadow.sortingOrder = -790;
        s.transform.localScale = new Vector3(0.9f, 0.45f, 1f);
        Place();
    }

    void Update()
    {
        if (popTime >= 0f)
        {
            float t = (Time.time - popTime) / 0.12f;
            transform.localScale = Vector3.one * size * (1f + t);
            body.color = new Color(1f, 1f, 1f, 1f - t);
            if (t >= 1f) Destroy(gameObject);
            return;
        }
        if (UIHandler.DialogueOpen) return;

        Vector2 next = ground + velocity * Time.deltaTime;
        foreach (var h in Physics2D.LinecastAll(ground, next))
        {
            var c = h.collider;
            if (c.isTrigger || c.GetComponentInParent<EnemyRobot>() != null || c.GetComponentInParent<BossRobot>() != null) continue;
            if (c.attachedRigidbody != null && c.attachedRigidbody.CompareTag("Player")) continue;
            ground = h.point;
            Pop();
            return;
        }
        rangeLeft -= (next - ground).magnitude;
        ground = next;

        if (fromPlayer)
        {
            foreach (var r in EnemyRobot.All)
                if (r.Contains(ground)) { r.TakeDamage(damage); Pop(); return; }
            var boss = BossRobot.Instance;
            if (boss != null && boss.isActiveAndEnabled && boss.Contains(ground)) { boss.TakeDamage(damage); Pop(); return; }
            if (boss != null && boss.isActiveAndEnabled && boss.Blocks(ground)) { Sfx.Play("hit", 0.4f); Pop(); return; }
        }
        else if (PlayerCombat.Instance != null && (PlayerCombat.Instance.Contains(ground)
                 || size > 1f && Vector2.Distance(ground, PlayerCombat.Instance.Feet) < 0.2f * size))
        {
            PlayerCombat.Instance.Hit(damage);
            Pop();
            return;
        }

        if (rangeLeft <= 0f) { Pop(); return; }
        Place();
    }

    void Place()
    {
        transform.position = ground + Vector2.up * Height;
        shadow.transform.position = ground;
        body.sortingOrder = Mathf.RoundToInt(-ground.y * 10f) + 2;
    }

    void Pop()
    {
        Place();
        shadow.enabled = false;
        popTime = Time.time;
    }

    // 8x8 round shot with a dark rim
    static Sprite MakeDot(Color fill, Color rim)
    {
        const int n = 8;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - 3.5f, y - 3.5f).magnitude;
                Color c = d < 2.6f ? fill : d < 3.8f ? rim : Color.clear;
                if (d < 1.2f && x <= 3 && y >= 4) c = Color.Lerp(fill, Color.white, 0.6f);
                px[y * n + x] = c;
            }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 22f);
    }
}
