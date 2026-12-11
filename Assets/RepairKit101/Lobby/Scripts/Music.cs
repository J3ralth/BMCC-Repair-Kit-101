using UnityEngine;

// Background music: calm theme in the lobby, boss theme during the fight, silence after winning.
// Tracks live in Resources/Audio/Music (CC0, see CREDITS.txt there).
public class Music : MonoBehaviour
{
    // 100% in the options menu = half of full volume, so the music stays under the effects
    static float volume => GameSettings.MusicVolume * 0.5f;
    public float fadeTime = 1.2f;

    AudioSource a, b; // crossfade between two sources
    string current;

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
        if (FindAnyObjectByType<Music>() == null) new GameObject("Music").AddComponent<Music>();
    }

    void Awake()
    {
        a = NewSource();
        b = NewSource();
    }

    AudioSource NewSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true;
        s.playOnAwake = false;
        s.volume = 0f;
        return s;
    }

    void Update()
    {
        string want = Wanted();
        if (want != current)
        {
            current = want;
            (a, b) = (b, a); // a is always the track fading in
            a.clip = want == null ? null : Resources.Load<AudioClip>("Audio/Music/" + want);
            if (a.clip != null) a.Play();
        }
        float step = Time.unscaledDeltaTime / fadeTime * 0.5f;
        a.volume = a.clip == null ? 0f : Mathf.MoveTowards(a.volume, volume, step);
        b.volume = Mathf.MoveTowards(b.volume, 0f, step * 1.5f);
        if (b.volume <= 0f && b.isPlaying) b.Stop();
    }

    static string Wanted()
    {
        if (QuestManager.Instance != null && QuestManager.Instance.CurrentStage == QuestManager.Stage.Won || QuestManager.GameOver) return null;
        var boss = BossRobot.Instance;
        var p = PlayerCombat.Instance;
        bool inLibrary = p != null && p.Feet.x > 40f;
        if (boss != null && boss.isActiveAndEnabled && inLibrary
            && (boss.CurrentState == BossRobot.State.Fighting || boss.CurrentState == BossRobot.State.Down)) return "boss";
        return "lobby";
    }
}
