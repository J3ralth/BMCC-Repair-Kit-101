using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Hit feedback: short freeze, camera shake, floating damage numbers, robot debris and the red edge when the player is hurt.
public class GameFeel : MonoBehaviour
{
    static bool shakeEnabled => GameSettings.ScreenShake;
    public static Vector3 ShakeOffset { get; private set; }

    static GameFeel instance;
    float shakeStrength, shakeEnd, shakeLength, hurtUntil, freezeUntil;
    bool freezing;

    struct Number { public Vector3 pos; public string text; public float born; public Color color; }
    readonly List<Number> numbers = new List<Number>();
    GUIStyle numberStyle;
    Texture2D vignette;
    static Sprite pixel;

    static GameFeel Get()
    {
        if (instance == null) instance = new GameObject("GameFeel").AddComponent<GameFeel>();
        return instance;
    }

    // Freezes the game for a moment so a big hit lands (60-120 ms reads as punchy)
    public static void HitStop(float seconds)
    {
        var g = Get();
        if (Time.timeScale == 0f && !g.freezing) return; // paused by a menu
        g.freezeUntil = Mathf.Max(g.freezeUntil, Time.unscaledTime + seconds);
        if (!g.freezing) g.StartCoroutine(g.Freeze());
    }

    IEnumerator Freeze()
    {
        freezing = true;
        Time.timeScale = 0f;
        while (Time.unscaledTime < freezeUntil) yield return null;
        if (Time.timeScale == 0f) Time.timeScale = 1f;
        freezing = false;
    }

    public static void Shake(float strength, float seconds)
    {
        var g = Get();
        if (strength < g.shakeStrength && Time.unscaledTime < g.shakeEnd) return;
        g.shakeStrength = strength;
        g.shakeLength = seconds;
        g.shakeEnd = Time.unscaledTime + seconds;
    }

    public static void DamageNumber(Vector3 worldPos, float amount, bool big = false)
    {
        Get().numbers.Add(new Number
        {
            pos = worldPos + new Vector3(Random.Range(-0.2f, 0.2f), 0f),
            text = Mathf.RoundToInt(amount).ToString(),
            born = Time.time,
            color = big ? new Color(1f, 0.85f, 0.3f) : Color.white
        });
    }

    public static void PlayerHurt() => Get().hurtUntil = Time.unscaledTime + 0.35f;

    // Little pieces that fly out and fall when a robot breaks
    public static void Debris(Vector3 pos, int count = 12, float size = 1f)
    {
        if (pixel == null) pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 48f);
        Color[] colors = { new Color(0.45f, 0.45f, 0.5f), new Color(0.3f, 0.3f, 0.35f), new Color(1f, 0.6f, 0.2f), new Color(1f, 0.9f, 0.5f) };
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Debris");
            go.transform.position = pos + Vector3.up * 0.4f * size;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = colors[i % colors.Length];
            sr.sortingOrder = Mathf.RoundToInt(-pos.y * 10f) + 5;
            go.transform.localScale = Vector3.one * Random.Range(0.8f, 1.6f) * size;
            var d = go.AddComponent<DebrisPiece>();
            float a = Random.Range(0f, Mathf.PI * 2f);
            d.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(1.5f, 3.5f) * size;
            d.lift = Random.Range(2f, 4f) * size;
        }
    }

    void LateUpdate()
    {
        float left = shakeEnd - Time.unscaledTime;
        if (!shakeEnabled || left <= 0f) { ShakeOffset = Vector3.zero; return; }
        float k = left / shakeLength;
        ShakeOffset = (Vector3)(Random.insideUnitCircle * shakeStrength * k * k);
    }

    void OnGUI()
    {
        UIFont.Use();
        if (Event.current.type != EventType.Repaint) return;
        var cam = Camera.main;
        int px = UIFont.Px;

        if (Time.unscaledTime < hurtUntil)
        {
            if (vignette == null) vignette = MakeVignette();
            GUI.color = new Color(1f, 1f, 1f, (hurtUntil - Time.unscaledTime) / 0.35f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette, ScaleMode.StretchToFill);
            GUI.color = Color.white;
        }

        if (cam == null || numbers.Count == 0) return;
        if (numberStyle == null) numberStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        numberStyle.fontSize = 6 * px;
        for (int i = numbers.Count - 1; i >= 0; i--)
        {
            var n = numbers[i];
            float age = Time.time - n.born;
            if (age > 0.7f) { numbers.RemoveAt(i); continue; }
            Vector3 s = cam.WorldToScreenPoint(n.pos + Vector3.up * (0.9f + age * 1.2f));
            var r = new Rect(s.x - 30 * px, Screen.height - s.y - 6 * px, 60 * px, 12 * px);
            float alpha = age < 0.45f ? 1f : 1f - (age - 0.45f) / 0.25f;
            numberStyle.normal.textColor = new Color(0.12f, 0.08f, 0.06f, alpha);
            foreach (var o in new[] { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(0, -1), new Vector2(0, 1) })
                GUI.Label(new Rect(r.x + o.x * px * 0.6f, r.y + o.y * px * 0.6f, r.width, r.height), n.text, numberStyle);
            var c = n.color; c.a = alpha;
            numberStyle.normal.textColor = Lin(c);
            GUI.Label(r, n.text, numberStyle);
        }
    }

    static Texture2D MakeVignette()
    {
        const int size = 64;
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var red = Lin(new Color(0.75f, 0.08f, 0.05f));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                red.a = Mathf.Clamp01((d - 0.6f) / 0.4f) * 0.7f;
                t.SetPixel(x, y, red);
            }
        t.Apply();
        return t;
    }

    static Color Lin(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;
}

// One piece of debris: flies out with a fake height arc, then fades
public class DebrisPiece : MonoBehaviour
{
    public Vector2 velocity;
    public float lift;
    float height, born;
    Vector3 ground;
    SpriteRenderer sr;

    void Start() { ground = transform.position; born = Time.time; sr = GetComponent<SpriteRenderer>(); }

    void Update()
    {
        float dt = Time.deltaTime;
        ground += (Vector3)(velocity * dt);
        velocity *= 1f - 3f * dt;
        lift -= 12f * dt;
        height = Mathf.Max(0f, height + lift * dt);
        if (height <= 0f) lift = Mathf.Abs(lift) * 0.3f < 0.5f ? 0f : Mathf.Abs(lift) * 0.3f;
        transform.position = ground + Vector3.up * height;
        float age = Time.time - born;
        if (age > 0.9f)
        {
            var c = sr.color; c.a = 1f - (age - 0.9f) / 0.4f; sr.color = c;
            if (age > 1.3f) Destroy(gameObject);
        }
    }
}
