using System.Collections.Generic;
using UnityEngine;

// Plays the sound effects in Resources/Audio (Kenney CC0 packs). Usage: Sfx.Play("coin");
public class Sfx : MonoBehaviour
{
    static float volume => GameSettings.SfxVolume;

    static Sfx instance;
    // A sound can have variants (shoot, shoot_1, shoot_2...) so repeats don't sound identical
    readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    AudioSource[] voices;
    int next;

    public static void Play(string name, float vol = 1f, float pitchJitter = 0.05f)
    {
        if (instance == null)
        {
            instance = new GameObject("Sfx").AddComponent<Sfx>();
            DontDestroyOnLoad(instance.gameObject);
        }
        instance.PlayClip(name, vol, pitchJitter);
    }

    void Awake()
    {
        voices = new AudioSource[10];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = gameObject.AddComponent<AudioSource>();
            voices[i].playOnAwake = false;
            voices[i].spatialBlend = 0f;
        }
    }

    void PlayClip(string name, float vol, float pitchJitter)
    {
        // The same sound many times in one instant only gets louder, so skip repeats
        if (lastPlayed.TryGetValue(name, out float t) && Time.unscaledTime - t < 0.04f) return;
        lastPlayed[name] = Time.unscaledTime;

        if (!clips.TryGetValue(name, out var set))
        {
            var found = new List<AudioClip>();
            var first = Resources.Load<AudioClip>("Audio/" + name);
            if (first != null) found.Add(first);
            for (int i = 1; first != null; i++)
            {
                var v = Resources.Load<AudioClip>($"Audio/{name}_{i}");
                if (v == null) break;
                found.Add(v);
            }
            if (found.Count == 0) Debug.LogWarning("[Sfx] Missing Resources/Audio/" + name);
            clips[name] = set = found.ToArray();
        }
        if (set.Length == 0) return;
        var clip = set[Random.Range(0, set.Length)];

        var src = voices[next];
        next = (next + 1) % voices.Length;
        src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        src.PlayOneShot(clip, vol * volume);
    }
}
