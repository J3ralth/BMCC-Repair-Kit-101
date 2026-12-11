using UnityEngine;

// Player health (starts at 100) and tiredness (starts at 0), both 0-100. Added to the player automatically.
public class PlayerStats : MonoBehaviour
{
    // Health and tiredness are MVP2: set to true to turn them back on
    public const bool FeatureEnabled = true;

    public static PlayerStats Instance { get; private set; }

    public float maxHealth = 100f;
    public float maxTiredness = 100f;

    public float Health { get; private set; }
    public float Tiredness { get; private set; }

    public event System.Action OnChanged;

    // Tiredness balance: rises slowly while playing and when hit; drinks lower it
    public const float TirednessPerSecond = 1f / 6f;
    public const float TirednessPerHit = 3f;
    public const float TiredWarning = 70f;
    public bool IsTired => Tiredness >= TiredWarning;
    bool warned;

    void Awake()
    {
        Instance = this;
        Health = maxHealth;
        Tiredness = 0f;
        if (FindAnyObjectByType<StatusBarsHUD>() == null)
            new GameObject("StatusBarsHUD").AddComponent<StatusBarsHUD>();
        if (FindAnyObjectByType<TiredVignette>() == null)
            new GameObject("TiredVignette").AddComponent<TiredVignette>();
    }

    void Update()
    {
        // Only while actually playing (not in menus, dialogues, quizzes or after the game ends)
        if (UIHandler.DialogueOpen || Time.timeScale <= 0f) return;
        float rate = TirednessPerSecond * (GameSettings.HardMode ? 1.5f : 1f);
        AddTiredness(rate * Time.deltaTime);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void TakeDamage(float amount) { SetHealth(Health - Mathf.Abs(amount)); }
    public void Heal(float amount) { SetHealth(Health + Mathf.Abs(amount)); }
    public void AddTiredness(float amount) { SetTiredness(Tiredness + Mathf.Abs(amount)); }
    public void ReduceTiredness(float amount) { SetTiredness(Tiredness - Mathf.Abs(amount)); }

    void SetHealth(float v) { Health = Mathf.Clamp(v, 0f, maxHealth); OnChanged?.Invoke(); }
    void SetTiredness(float v)
    {
        Tiredness = Mathf.Clamp(v, 0f, maxTiredness);
        OnChanged?.Invoke();
        if (Tiredness >= TiredWarning && !warned)
        {
            warned = true;
            QuestManager.Instance?.ShowBanner("You're getting tired!", "Grab a drink from a vending machine", true);
        }
        else if (Tiredness < TiredWarning - 10f) warned = false;
        // Too tired to go on
        if (Tiredness >= maxTiredness) QuestManager.Instance?.PlayerDied("You got too tired to keep going");
    }
}
