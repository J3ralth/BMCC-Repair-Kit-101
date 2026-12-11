using UnityEngine;

// Needs a Collider2D so the player's raycast can find it
public class NonPlayerCharacter : MonoBehaviour
{
    public string npcName = "NPC";
    [TextArea(2, 4)]
    public string[] dialogue = new string[0];
}
