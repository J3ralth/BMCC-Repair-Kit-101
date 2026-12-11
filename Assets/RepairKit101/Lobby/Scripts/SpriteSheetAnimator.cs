using UnityEngine;

// Plays a horizontal sprite strip (frames side by side) on a SpriteRenderer.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteSheetAnimator : MonoBehaviour
{
    public Texture2D sheet;
    public int frameCount = 3;
    public float framesPerSecond = 6f;
    [Tooltip("24 = twice the lobby pixel size")]
    public float pixelsPerUnit = 24f;

    SpriteRenderer sr;
    Sprite[] frames;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        Build();
    }

    void Build()
    {
        if (sheet == null || frameCount < 1) return;
        frames = new Sprite[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            int x0 = i * sheet.width / frameCount, x1 = (i + 1) * sheet.width / frameCount;
            frames[i] = Sprite.Create(sheet, new Rect(x0, 0, x1 - x0, sheet.height), new Vector2(0.5f, 0f), pixelsPerUnit);
            frames[i].name = $"{sheet.name}_{i}";
        }
        sr.sprite = frames[0];
    }

    void Update()
    {
        if (frames == null) return;
        sr.sprite = frames[(int)(Time.time * framesPerSecond) % frames.Length];
    }
}
