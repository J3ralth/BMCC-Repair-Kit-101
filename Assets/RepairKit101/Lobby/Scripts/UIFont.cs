using UnityEngine;

// Pixel art font (Pixelify Sans, OFL) for all on-screen text and the world labels.
public static class UIFont
{
    static Font font;
    static bool loaded;

    public static Font Get()
    {
        if (!loaded) { loaded = true; font = Resources.Load<Font>("Fonts/PixelifySans"); }
        return font;
    }

    // Call at the top of every OnGUI, before styles are made
    public static void Use()
    {
        var f = Get();
        if (f != null && GUI.skin.font != f) GUI.skin.font = f;
    }

    // Menus and dialogue were laid out for a 480 px tall screen; bigger screens (and retina web canvases) scale them up
    public static float Scale => Mathf.Max(1f, Screen.height / 480f);
    public static float W => Screen.width / Scale;
    public static float H => Screen.height / Scale;
    public static void UseScaled()
    {
        Use();
        float s = Scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
    }

    // Pixel size for the HUD, banners and labels (bigger minimum so text reads well in a small browser window)
    public static int Px => Mathf.Max(3, Mathf.RoundToInt(Screen.height / 240f));

    // World labels (NPC names, [X] Talk) a bit bigger so they read well in the browser
    const float LabelScale = 1.35f;

    // Runs on every scene load, including restarts (AfterSceneLoad only fires once per app launch)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Hook()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => ApplyToLabels();

    static void ApplyToLabels()
    {
        var f = Get();
        if (f == null) return;
        foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include))
        {
            t.font = f;
            if (t.transform.parent == null || t.transform.parent.GetComponent<TextMesh>() == null)
                t.transform.localScale *= LabelScale;
            var r = t.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = f.material;
        }
    }
}
