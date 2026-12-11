using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider2D))]
public class InteractableZone : MonoBehaviour
{
    public string playerTag = "Player";
    [Tooltip("Shown while the player is inside")]
    public GameObject prompt;
    public UnityEvent onInteract = new UnityEvent();

    bool playerInside;

    void Start() { if (prompt) prompt.SetActive(false); }

    void Update()
    {
        if (playerInside && RK_InputUtil.InteractPressed())
        {
            Debug.Log($"[Interact] {name}");
            onInteract.Invoke();
        }
    }

    void OnTriggerEnter2D(Collider2D other) { if (IsPlayer(other)) SetInside(true); }
    void OnTriggerExit2D(Collider2D other) { if (IsPlayer(other)) SetInside(false); }

    bool IsPlayer(Collider2D other)
    {
        GameObject who = other.attachedRigidbody ? other.attachedRigidbody.gameObject : other.gameObject;
        return who.CompareTag(playerTag);
    }

    void SetInside(bool inside)
    {
        playerInside = inside;
        if (prompt) prompt.SetActive(inside);
    }
}
