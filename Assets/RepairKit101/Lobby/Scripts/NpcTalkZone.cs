using UnityEngine;

// Trigger area that lets the player talk to an NPC from a distance (e.g. across a counter) and shows a prompt.
[RequireComponent(typeof(Collider2D))]
public class NpcTalkZone : MonoBehaviour
{
    public NonPlayerCharacter npc;
    public GameObject prompt;

    bool inside;

    void Start() { if (prompt) prompt.SetActive(false); }

    void Update()
    {
        if (prompt) prompt.SetActive(inside && !UIHandler.DialogueOpen);
        if (inside && npc != null && RK_InputUtil.InteractPressed()) UIHandler.instance.DisplayDialogue(npc);
    }

    void OnTriggerEnter2D(Collider2D other) { if (IsPlayer(other)) inside = true; }
    void OnTriggerExit2D(Collider2D other) { if (IsPlayer(other)) inside = false; }
    void OnDisable() { inside = false; if (prompt) prompt.SetActive(false); }

    static bool IsPlayer(Collider2D other)
    {
        var who = other.attachedRigidbody ? other.attachedRigidbody.gameObject : other.gameObject;
        return who.CompareTag("Player");
    }
}
