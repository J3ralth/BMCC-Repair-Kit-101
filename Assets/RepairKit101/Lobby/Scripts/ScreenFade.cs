using System.Collections;
using UnityEngine;

// Full-screen fade used when moving between areas. Created on first use.
public class ScreenFade : MonoBehaviour
{
    static ScreenFade instance;
    float alpha;
    Texture2D tex;

    static ScreenFade Get()
    {
        if (instance == null) instance = new GameObject("ScreenFade").AddComponent<ScreenFade>();
        return instance;
    }

    public static IEnumerator To(float target, float time)
    {
        var f = Get();
        float start = f.alpha;
        for (float t = 0; t < time; t += Time.unscaledDeltaTime)
        {
            f.alpha = Mathf.Lerp(start, target, t / time);
            yield return null;
        }
        f.alpha = target;
    }

    void OnGUI()
    {
        UIFont.Use();
        if (alpha <= 0f) return;
        if (tex == null) tex = Texture2D.whiteTexture;
        GUI.depth = -90;
        GUI.color = new Color(0.08f, 0.06f, 0.05f, alpha);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), tex);
        GUI.color = Color.white;
    }
}
