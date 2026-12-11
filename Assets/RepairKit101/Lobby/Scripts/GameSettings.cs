using UnityEngine;

// Player options, saved between sessions (PlayerPrefs also works in the web build).
public static class GameSettings
{
    static bool loaded;
    static float music = 0.7f, sfx = 0.8f;
    static bool shake = true, hard;

    public static float MusicVolume { get { Load(); return music; } set { music = Mathf.Clamp01(value); Save(); } }
    public static float SfxVolume { get { Load(); return sfx; } set { sfx = Mathf.Clamp01(value); Save(); } }
    public static bool ScreenShake { get { Load(); return shake; } set { shake = value; Save(); } }
    // Hard mode: robots hit harder, shoot more often and have more health
    public static bool HardMode { get { Load(); return hard; } set { hard = value; Save(); } }

    // Best time in seconds for each difficulty, 0 = none yet
    public static float BestTime(bool hardMode) => PlayerPrefs.GetFloat(hardMode ? "rk_best_hard" : "rk_best", 0f);
    public static bool SubmitTime(bool hardMode, float seconds)
    {
        float best = BestTime(hardMode);
        if (best > 0f && seconds >= best) return false;
        PlayerPrefs.SetFloat(hardMode ? "rk_best_hard" : "rk_best", seconds);
        PlayerPrefs.Save();
        return true;
    }

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        music = PlayerPrefs.GetFloat("rk_music", music);
        sfx = PlayerPrefs.GetFloat("rk_sfx", sfx);
        shake = PlayerPrefs.GetInt("rk_shake", 1) == 1;
        hard = PlayerPrefs.GetInt("rk_hard", 0) == 1;
    }

    static void Save()
    {
        PlayerPrefs.SetFloat("rk_music", music);
        PlayerPrefs.SetFloat("rk_sfx", sfx);
        PlayerPrefs.SetInt("rk_shake", shake ? 1 : 0);
        PlayerPrefs.SetInt("rk_hard", hard ? 1 : 0);
        PlayerPrefs.Save();
    }
}
