using UnityEngine;

// The player's money. Created automatically.
public class MoneyManager : MonoBehaviour
{
    static MoneyManager instance;

    public int Money { get; private set; }
    public event System.Action<int> OnChanged; // amount added (negative when spent)

    public static MoneyManager Get()
    {
        if (instance == null) instance = FindAnyObjectByType<MoneyManager>();
        if (instance == null) instance = new GameObject("MoneyManager").AddComponent<MoneyManager>();
        return instance;
    }

    public void Add(int amount)
    {
        if (amount <= 0) return;
        Money += amount;
        OnChanged?.Invoke(amount);
    }

    public bool Spend(int amount)
    {
        if (amount <= 0 || amount > Money) return false;
        Money -= amount;
        OnChanged?.Invoke(-amount);
        return true;
    }
}
