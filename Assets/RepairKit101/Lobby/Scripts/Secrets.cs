using UnityEngine;

// Hidden golden gears in out-of-the-way corners. They only sparkle when you get close.
// Each one gives money; finding all of them doubles the player's shot damage.
public class Secrets : MonoBehaviour
{
    public static int Found { get; private set; }
    public static int Total => Spots.Length;
    public const int Reward = 25;

    // World positions, picked in corners players don't need to visit
    static readonly Vector2[] Spots = { new Vector2(1.5f, 25.5f), new Vector2(11.5f, 25.5f), new Vector2(41.5f, 13.5f) };

    SpriteRenderer body, glint;
    float seed;
    static Sprite gear, star;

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
        Found = 0;
        if (FindAnyObjectByType<QuestManager>() == null) return;
        foreach (var p in Spots) new GameObject("Secret").AddComponent<Secrets>().transform.position = p;
    }

    void Start()
    {
        if (gear == null) { gear = MakeGear(); star = MakeStar(); }
        seed = Random.value * 10f;
        body = gameObject.AddComponent<SpriteRenderer>();
        body.sprite = gear;
        body.sortingOrder = Mathf.RoundToInt(-transform.position.y * 10f);
        var g = new GameObject("Glint");
        g.transform.SetParent(transform, false);
        glint = g.AddComponent<SpriteRenderer>();
        glint.sprite = star;
        glint.sortingOrder = body.sortingOrder + 1;
    }

    void Update()
    {
        var p = PlayerCombat.Instance;
        if (p == null || UIHandler.DialogueOpen) return;
        float d = Vector2.Distance(p.Feet, transform.position);
        // Barely visible from afar, clear up close
        float a = Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(4f, 1.5f, d));
        body.color = new Color(1f, 1f, 1f, a);
        transform.localPosition = new Vector3(transform.position.x, transform.position.y, 0f);
        body.transform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 40f);
        float t = (Time.time + seed) % 2.5f;
        glint.color = new Color(1f, 1f, 1f, t < 0.3f ? Mathf.Sin(t / 0.3f * Mathf.PI) * a : 0f);
        glint.transform.rotation = Quaternion.identity;
        glint.transform.position = transform.position + new Vector3(0.15f, 0.15f, 0f);
        if (d < 0.6f) Collect();
    }

    void Collect()
    {
        Found++;
        MoneyManager.Get().Add(Reward);
        Sfx.Play("kit", 1f, 0f);
        GameFeel.Debris(transform.position, 8, 0.6f);
        if (Found >= Total)
        {
            if (PlayerCombat.Instance != null) PlayerCombat.Instance.shotDamage *= 2f;
            QuestManager.Instance?.ShowBanner("All secrets found!", "Your shots now do double damage!", true);
        }
        else QuestManager.Instance?.ShowBanner($"Secret found! ({Found}/{Total})", $"+${Reward}. There are more hidden around BMCC", true);
        Destroy(gameObject);
    }

    static Sprite MakeGear()
    {
        const int n = 12;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var gold = new Color(1f, 0.8f, 0.25f);
        var dark = new Color(0.5f, 0.32f, 0.08f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 v = new Vector2(x - 5.5f, y - 5.5f);
                float r = v.magnitude;
                float ang = Mathf.Atan2(v.y, v.x);
                bool tooth = Mathf.Cos(ang * 8f) > 0.3f;
                float outer = tooth ? 5.8f : 4.4f;
                Color c = Color.clear;
                if (r < outer) c = r > outer - 1.1f ? dark : gold;
                if (r < 1.6f) c = r < 1f ? Color.clear : dark;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 26f);
    }

    static Sprite MakeStar()
    {
        const int n = 7;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                tex.SetPixel(x, y, (x == 3 || y == 3) && Mathf.Abs(x - 3) + Mathf.Abs(y - 3) <= 3 ? Color.white : Color.clear);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 26f);
    }
}
