using UnityEngine;

// Pixel-art health (H) and tiredness (E) bars in the bottom-right corner.
public class StatusBarsHUD : MonoBehaviour
{
    public float margin = 16f;
    public float fillSpeed = 60f; // points per second

    const int W = 13, H = 60, TroughTop = 13, TroughBottom = 56;

    float shownHealth = -1f, shownEnergy = -1f;
    Texture2D healthFrame, energyFrame, white, tipTex;
    GUIStyle tipStyle;

    static readonly Color Outline = Hex(0x2a1d18), WoodLight = Hex(0x9c7454), Wood = Hex(0x7a563e),
        WoodDark = Hex(0x553a2a), Trough = Hex(0x2e2420), TroughShade = Hex(0x221a17);

    void Awake()
    {
        white = Texture2D.whiteTexture;
        healthFrame = MakeFrame(GlyphH, Hex(0xb8574a));
        energyFrame = MakeFrame(GlyphE, Hex(0xd2b05e));
        tipTex = MakeTip();
    }

    void Update()
    {
        var s = PlayerStats.Instance;
        if (s == null) return;
        shownHealth = shownHealth < 0 ? s.Health : Mathf.MoveTowards(shownHealth, s.Health, fillSpeed * Time.deltaTime);
        shownEnergy = shownEnergy < 0 ? s.Tiredness : Mathf.MoveTowards(shownEnergy, s.Tiredness, fillSpeed * Time.deltaTime);
    }

    void OnGUI()
    {
        UIFont.Use();
        var s = PlayerStats.Instance;
        if (s == null || shownHealth < 0 || UIHandler.DialogueOpen) return;

        int px = UIFont.Px;
        float bw = W * px, bh = H * px;
        float y = Screen.height - margin - bh;
        float xE = Screen.width - margin - bw;
        float xH = xE - bw - 3 * px;

        DrawBar(new Rect(xH, y, bw, bh), healthFrame, shownHealth / s.maxHealth, px, false);
        DrawBar(new Rect(xE, y, bw, bh), energyFrame, shownEnergy / s.maxTiredness, px, true);

        Vector2 m = Event.current.mousePosition;
        if (new Rect(xH, y, bw, bh).Contains(m)) DrawTip(m, $"{Mathf.CeilToInt(s.Health)}/{s.maxHealth:0}", px);
        else if (new Rect(xE, y, bw, bh).Contains(m)) DrawTip(m, $"{Mathf.CeilToInt(s.Tiredness)}/{s.maxTiredness:0}", px);
    }

    // highIsBad: a full bar is red (tiredness)
    void DrawBar(Rect r, Texture2D frame, float t, int px, bool highIsBad)
    {
        t = Mathf.Clamp01(t);
        GUI.DrawTexture(r, frame);

        float full = (TroughBottom - TroughTop + 1) * px;
        float h = Mathf.Round(full * t);
        if (h <= 0) return;
        var fill = new Rect(r.x + 3 * px, r.y + TroughTop * px + full - h, 7 * px, h);

        Color c = BarColor(highIsBad ? 1f - t : t);
        var old = GUI.color;
        GUI.color = Fix(c);
        GUI.DrawTexture(fill, white);
        GUI.color = Fix(Color.Lerp(c, Color.white, 0.2f));
        GUI.DrawTexture(new Rect(fill.x + px, fill.y, px, fill.height), white);
        GUI.color = Fix(Color.Lerp(c, Color.black, 0.3f));
        GUI.DrawTexture(new Rect(fill.xMax - px, fill.y, px, fill.height), white);
        GUI.DrawTexture(new Rect(fill.x, fill.y, fill.width, Mathf.Min(px, fill.height)), white);
        GUI.color = old;
    }

    void DrawTip(Vector2 m, string text, int px)
    {
        if (tipStyle == null)
            tipStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        tipStyle.fontSize = 5 * px;
        tipStyle.normal.textColor = Fix(Hex(0x2a1d18));

        Vector2 size = tipStyle.CalcSize(new GUIContent(text));
        var r = new Rect(m.x - size.x - 8 * px, m.y - size.y / 2 - 2 * px, size.x + 6 * px, size.y + 4 * px);
        r.x = Mathf.Round(r.x); r.y = Mathf.Round(r.y);
        var old = GUI.color;
        GUI.color = Fix(Outline); GUI.DrawTexture(r, white);
        GUI.color = Fix(WoodDark); GUI.DrawTexture(Inset(r, px), white);
        GUI.color = Color.white; GUI.DrawTexture(Inset(r, 2 * px), tipTex);
        GUI.color = old;
        GUI.Label(r, text, tipStyle);
    }

    static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, r.width - 2 * d, r.height - 2 * d);

    static Color BarColor(float t)
    {
        Color green = Hex(0x7f9e57), yellow = Hex(0xc9a552), red = Hex(0xa84b40);
        return t > 0.5f ? Color.Lerp(yellow, green, (t - 0.5f) * 2f) : Color.Lerp(red, yellow, t * 2f);
    }

    // 5x7 letters, top row first
    static readonly string[] GlyphH = { "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
    static readonly string[] GlyphE = { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };

    static Texture2D MakeFrame(string[] glyph, Color letter)
    {
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[W * H];
        void Set(int x, int y, Color c) { if (x >= 0 && x < W && y >= 0 && y < H) px[(H - 1 - y) * W + x] = Fix(c); }

        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool edge = x == 0 || x == W - 1 || y == 0 || y == H - 1;
                Color c = edge ? Outline : Wood;
                if (!edge)
                {
                    if (y == 1 || x == 1) c = WoodLight;
                    else if (y == H - 2 || x == W - 2) c = WoodDark;
                    else if ((x * 7 + y * 3) % 11 == 0) c = Color.Lerp(Wood, WoodDark, 0.5f); // grain
                }
                Set(x, y, c);
            }
        // Corners rounded
        Color clear = new Color(0, 0, 0, 0);
        Set(0, 0, clear); Set(W - 1, 0, clear); Set(0, H - 1, clear); Set(W - 1, H - 1, clear);

        // Letter plate separator
        for (int x = 2; x < W - 2; x++) { Set(x, TroughTop - 2, WoodDark); Set(x, TroughTop - 1, Outline); }

        // Letter with drop shadow
        for (int gy = 0; gy < 7; gy++)
            for (int gx = 0; gx < 5; gx++)
                if (glyph[gy][gx] == '#') Set(4 + gx + 1, 2 + gy + 1, Outline);
        for (int gy = 0; gy < 7; gy++)
            for (int gx = 0; gx < 5; gx++)
                if (glyph[gy][gx] == '#') Set(4 + gx, 2 + gy, letter);

        // Trough
        for (int y = TroughTop - 1; y <= TroughBottom + 1; y++) { Set(2, y, Outline); Set(W - 3, y, Outline); }
        for (int x = 2; x <= W - 3; x++) Set(x, TroughBottom + 1, Outline);
        for (int y = TroughTop; y <= TroughBottom; y++)
            for (int x = 3; x <= W - 4; x++)
                Set(x, y, x == 3 || y == TroughTop ? TroughShade : Trough);

        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    static Texture2D MakeTip()
    {
        var t = new Texture2D(1, 1) { filterMode = FilterMode.Point };
        t.SetPixel(0, 0, Fix(Hex(0xd9c3a0)));
        t.Apply();
        return t;
    }

    // IMGUI skips sRGB decoding in Linear projects, so pre-convert colors
    static Color Fix(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c;

    static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
}
