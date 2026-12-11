using UnityEngine;

// Repair kit and money counters in the top-right corner. Hidden while a dialogue is open.
public class RepairKitHUD : MonoBehaviour
{
    public float margin = 16f;

    RepairKitManager manager;
    Texture2D icon, coinIcon;
    int moneyGain;
    float moneyToastEnd;
    GUIStyle countStyle, shadowStyle;
    int lastCount;
    bool toastPending;
    float toastEnd;
    public float toastTime = 2.5f;

    void Start()
    {
        manager = FindAnyObjectByType<RepairKitManager>();
        if (manager != null) lastCount = manager.GetRepairKits();
        icon = LoadIcon();
        coinIcon = LoadLinear("coin");
        MoneyManager.Get().OnChanged += OnMoney;
    }

    void OnDestroy() { var m = FindAnyObjectByType<MoneyManager>(); if (m != null) m.OnChanged -= OnMoney; }

    void OnMoney(int amount)
    {
        if (amount <= 0) return;
        moneyGain = Time.unscaledTime < moneyToastEnd ? moneyGain + amount : amount;
        moneyToastEnd = Time.unscaledTime + 1.5f;
    }

    static readonly System.Collections.Generic.Dictionary<string, Texture2D> cache = new System.Collections.Generic.Dictionary<string, Texture2D>();

    public static Texture2D LoadIcon() => LoadLinear("repair_kit");

    // IMGUI shows raw sRGB values too bright in Linear projects, so convert a copy once
    public static Texture2D LoadLinear(string name)
    {
        if (cache.TryGetValue(name, out var t) && t != null) return t;
        var src = Resources.Load<Texture2D>(name);
        if (src == null || !src.isReadable || QualitySettings.activeColorSpace != ColorSpace.Linear) return cache[name] = src;
        var px = src.GetPixels();
        for (int i = 0; i < px.Length; i++) { float a = px[i].a; px[i] = px[i].linear; px[i].a = a; }
        t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels(px);
        t.Apply();
        return cache[name] = t;
    }

    void OnGUI()
    {
        UIFont.Use();
        if (manager == null || icon == null) return;
        int count = manager.GetRepairKits();
        if (count > lastCount) { toastPending = true; Sfx.Play("kit", 1f, 0f); }
        lastCount = count;
        if (UIHandler.DialogueOpen) return;
        if (toastPending && Event.current.type == EventType.Repaint) { toastPending = false; toastEnd = Time.unscaledTime + toastTime; }
        if (countStyle == null)
        {
            countStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            shadowStyle = new GUIStyle(countStyle);
        }

        int px = UIFont.Px;
        float size = 24 * px;
        countStyle.fontSize = shadowStyle.fontSize = 7 * px;
        countStyle.normal.textColor = Color.white;
        shadowStyle.normal.textColor = new Color(0.1f, 0.08f, 0.07f);

        string text = manager.GetRepairKits() + "/" + RepairKitManager.TotalKits;
        float textW = countStyle.CalcSize(new GUIContent(text)).x;
        var iconRect = new Rect(Screen.width - margin - textW - 6 - size, margin, size, size);
        var textRect = new Rect(iconRect.xMax + 6, margin, textW + 4, size);

        GUI.DrawTexture(iconRect, icon);
        GUI.Label(new Rect(textRect.x + px * 0.5f, textRect.y + px * 0.5f, textRect.width, textRect.height), text, shadowStyle);
        GUI.Label(textRect, text, countStyle);

        // Money row under the kits
        string money = "$ " + MoneyManager.Get().Money;
        float moneyW = countStyle.CalcSize(new GUIContent(money)).x;
        float coin = 16 * px * 0.75f;
        var moneyText = new Rect(Screen.width - margin - moneyW - 4, iconRect.yMax + 2, moneyW + 4, size * 0.7f);
        if (coinIcon != null)
            GUI.DrawTexture(new Rect(moneyText.x - 6 - coin, moneyText.center.y - coin / 2, coin, coin), coinIcon);
        Shadowed(moneyText, money, px, Color.white);
        if (Time.unscaledTime < moneyToastEnd)
        {
            string gain = "+$" + moneyGain;
            float gw = countStyle.CalcSize(new GUIContent(gain)).x + 4;
            Shadowed(new Rect(moneyText.x - 12 - coin - gw, moneyText.y, gw, moneyText.height), gain, px, new Color(0.91f, 0.76f, 0.25f));
        }

        // Run timer under the money
        var q = QuestManager.Instance;
        if (q != null)
        {
            string time = (GameSettings.HardMode ? "HARD  " : "") + QuestManager.FormatTime(q.Elapsed);
            float tw = countStyle.CalcSize(new GUIContent(time)).x;
            Shadowed(new Rect(Screen.width - margin - tw - 4, moneyText.yMax + 2, tw + 4, size * 0.7f), time, px,
                     GameSettings.HardMode ? new Color(1f, 0.55f, 0.45f) : new Color(0.9f, 0.9f, 0.85f));
        }

        if (Time.unscaledTime < toastEnd)
        {
            const string toast = "+1 Repair Kit!";
            float w = countStyle.CalcSize(new GUIContent(toast)).x + 4;
            var r = new Rect(iconRect.x - 10 - w, margin, w, size);
            GUI.Label(new Rect(r.x + px * 0.5f, r.y + px * 0.5f, r.width, r.height), toast, shadowStyle);
            var old = countStyle.normal.textColor;
            countStyle.normal.textColor = new Color(0.91f, 0.76f, 0.25f);
            GUI.Label(r, toast, countStyle);
            countStyle.normal.textColor = old;
        }
    }

    void Shadowed(Rect r, string text, int px, Color color)
    {
        GUI.Label(new Rect(r.x + px * 0.5f, r.y + px * 0.5f, r.width, r.height), text, shadowStyle);
        var old = countStyle.normal.textColor;
        countStyle.normal.textColor = color;
        GUI.Label(r, text, countStyle);
        countStyle.normal.textColor = old;
    }
}
