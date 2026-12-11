using UnityEngine;

// Dark oval around the screen edges that closes in as the player gets more tired.
public class TiredVignette : MonoBehaviour
{
    Texture2D oval, black;
    float shown;

    void Awake()
    {
        // Transparent ellipse in the middle, black towards the edges
        const int size = 256;
        oval = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.95f, r));
                px[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255));
            }
        oval.SetPixels32(px);
        oval.Apply();
        black = Texture2D.whiteTexture;
    }

    void OnDestroy() { if (oval != null) Destroy(oval); }

    void OnGUI()
    {
        var s = PlayerStats.Instance;
        if (s == null) return;
        // Only shows from half tiredness up, then grows until the max
        float target = Mathf.InverseLerp(s.maxTiredness * 0.5f, s.maxTiredness, s.Tiredness);
        shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 0.8f);
        if (shown <= 0.001f) return;

        GUI.depth = 50; // behind the HUD
        // The oval shrinks and darkens as tiredness grows
        float scale = Mathf.Lerp(1.3f, 0.55f, shown);
        float w = Screen.width * scale, h = Screen.height * scale;
        // Whole pixels so the oval and the black bands meet without a seam
        float x0 = Mathf.Round((Screen.width - w) / 2f), y0 = Mathf.Round((Screen.height - h) / 2f);
        var r = new Rect(x0, y0, Screen.width - 2 * x0, Screen.height - 2 * y0);
        GUI.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.6f, 1f, shown));
        GUI.DrawTexture(r, oval);
        // Fill whatever the oval does not cover
        if (r.x > 0)
        {
            GUI.DrawTexture(new Rect(0, 0, r.x, Screen.height), black);
            GUI.DrawTexture(new Rect(r.xMax, 0, Screen.width - r.xMax, Screen.height), black);
        }
        if (r.y > 0)
        {
            GUI.DrawTexture(new Rect(r.x, 0, r.width, r.y), black);
            GUI.DrawTexture(new Rect(r.x, r.yMax, r.width, Screen.height - r.yMax), black);
        }
        GUI.color = Color.white;
    }
}
