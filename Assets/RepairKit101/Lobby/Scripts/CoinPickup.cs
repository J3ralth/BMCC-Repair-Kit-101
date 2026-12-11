using UnityEngine;

// Money dropped by robots. Floats toward the player when close and is collected on touch.
public class CoinPickup : MonoBehaviour
{
    public int value = 10;
    public float magnetRange = 1.5f;
    public float collectRange = 0.45f;

    SpriteRenderer sr;
    Vector3 basePos;
    float born;

    public static void Spawn(Vector3 pos, int value)
    {
        var go = new GameObject("Coin");
        go.transform.position = pos;
        var c = go.AddComponent<CoinPickup>();
        c.value = value;
    }

    void Start()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = Resources.Load<Sprite>("coin");
        basePos = transform.position;
        born = Time.time;
    }

    void Update()
    {
        var player = PlayerCombat.Instance;
        if (player == null) return;
        Vector2 target = player.Feet;
        float d = Vector2.Distance(basePos, target);
        if (Time.time - born > 0.4f && d < magnetRange)
            basePos = Vector3.MoveTowards(basePos, target, 5f * Time.deltaTime);
        if (d < collectRange)
        {
            MoneyManager.Get().Add(value);
            Sfx.Play("coin", 0.7f, 0.03f);
            Destroy(gameObject);
            return;
        }
        transform.position = basePos + Vector3.up * (0.1f + Mathf.Abs(Mathf.Sin((Time.time - born) * 4f)) * 0.12f);
        sr.sortingOrder = Mathf.RoundToInt(-basePos.y * 10f) + 1;
    }
}
