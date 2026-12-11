using UnityEngine;
using UnityEngine.Events;

// Buys from a VendingMachine with money: snacks heal, drinks lower tiredness. Press X next to the machine.
[RequireComponent(typeof(VendingMachine))]
public class VendingShop : MonoBehaviour
{
    public enum Kind { Snack, Drink }
    public Kind kind = Kind.Snack;
    public int price = 8;
    public float useDistance = 1.1f;

    VendingMachine machine;
    bool near, dispensed;
    string message;
    float messageUntil;
    GUIStyle style, shadow, small;
    static bool explained;
    static readonly System.Collections.Generic.List<VendingShop> all = new System.Collections.Generic.List<VendingShop>();

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    // Only the closest machine reacts, so two machines side by side don't both show
    bool IsClosest(Vector2 feet)
    {
        float d = Vector2.Distance(feet, transform.position);
        foreach (var o in all)
            if (o != this && Vector2.Distance(feet, o.transform.position) < d) return false;
        return true;
    }

    void Awake()
    {
        machine = GetComponent<VendingMachine>();
        if (kind == Kind.Drink) machine.recoveryAmount = 25f;
        if (machine.onDispense == null) machine.onDispense = new UnityEvent<float>();
        machine.onDispense.AddListener(OnDispense);
    }

    void Update()
    {
        var player = PlayerCombat.Instance;
        near = player != null && !UIHandler.DialogueOpen
            && Vector2.Distance(player.Feet, transform.position) < useDistance && IsClosest(player.Feet);
        if (near && !explained)
        {
            explained = true;
            QuestManager.Instance?.ShowBanner("Vending machines", "Snacks restore Health (H). Drinks lower Tiredness (E)", true);
        }
        if (near && RK_InputUtil.InteractPressed()) TryBuy();
    }

    void TryBuy()
    {
        var stats = PlayerStats.Instance;
        if (stats == null) return;
        if (MoneyManager.Get().Money < price) { Say($"Not enough money (${price})"); Sfx.Play("error", 0.6f, 0f); return; }
        if (machine.stock <= 0) { Say("Sold out!"); Sfx.Play("error", 0.6f, 0f); return; }
        if (kind == Kind.Snack && stats.Health >= stats.maxHealth) { Say("Your health is full"); Sfx.Play("error", 0.6f, 0f); return; }
        if (kind == Kind.Drink && stats.Tiredness <= 0f) { Say("You are not tired"); Sfx.Play("error", 0.6f, 0f); return; }
        dispensed = false;
        machine.Interact();
        if (!dispensed) Say("Please wait...");
    }

    void OnDispense(float amount)
    {
        dispensed = true;
        MoneyManager.Get().Spend(price);
        Sfx.Play("buy", 0.8f, 0f);
        var stats = PlayerStats.Instance;
        if (kind == Kind.Snack) { stats.Heal(amount); Say($"+{amount:0} Health"); }
        else { stats.ReduceTiredness(amount); Say($"-{amount:0} Tiredness"); }
    }

    void Say(string text) { message = text; messageUntil = Time.time + 1.6f; }

    void OnGUI()
    {
        UIFont.Use();
        if (UIHandler.DialogueOpen || Camera.main == null) return;
        bool showMsg = Time.time < messageUntil;
        if (!near && !showMsg) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            shadow = new GUIStyle(style);
            small = new GUIStyle(style) { fontStyle = FontStyle.Normal };
        }
        int px = UIFont.Px;
        style.fontSize = shadow.fontSize = 6 * px;
        shadow.normal.textColor = new Color(0.1f, 0.08f, 0.07f);

        string text = showMsg ? message : (kind == Kind.Snack ? $"[X] Snack ${price}" : $"[X] Drink ${price}");
        style.normal.textColor = showMsg ? new Color(0.91f, 0.76f, 0.25f) : Color.white;
        Vector3 top = transform.position + Vector3.up * 1.9f;
        Vector3 sp = Camera.main.WorldToScreenPoint(top);
        var r = new Rect(sp.x - 150, Screen.height - sp.y - 20, 300, 40);
        GUI.Label(new Rect(r.x + px * 0.5f, r.y + px * 0.5f, r.width, r.height), text, shadow);
        GUI.Label(r, text, style);
        if (showMsg) return;

        // What the item does, under the price
        string what = kind == Kind.Snack ? $"+{machine.recoveryAmount:0} Health" : $"-{machine.recoveryAmount:0} Tiredness";
        small.fontSize = 5 * px;
        small.normal.textColor = kind == Kind.Snack ? new Color(0.55f, 0.9f, 0.5f) : new Color(0.5f, 0.8f, 1f);
        var r2 = new Rect(r.x, r.y + 7 * px, r.width, r.height);
        GUI.Label(new Rect(r2.x + px * 0.5f, r2.y + px * 0.5f, r2.width, r2.height), what, shadow);
        GUI.Label(r2, what, small);
    }
}
