using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts the second office task (NPCInteractionTracker) on npc1: visit npc2 and npc3, then return to npc1.
public static class SecondOfficeSetup
{
    [MenuItem("Tools/Repair Kit 101/Setup Second Office Task (npc1)")]
    static void Setup()
    {
        var npcs = Object.FindObjectsByType<NonPlayerCharacter>(FindObjectsInactive.Include);
        NonPlayerCharacter Get(string n) => npcs.FirstOrDefault(x => x.npcName == n);
        var giver = Get("npc1");
        if (giver == null) { Debug.LogWarning("[Second Office] npc1 not found"); return; }

        var tracker = giver.GetComponent<NPCInteractionTracker>();
        if (tracker == null) tracker = Undo.AddComponent<NPCInteractionTracker>(giver.gameObject);
        Undo.RecordObject(tracker, "Setup Second Office");
        tracker.requiredNPCs = new[] { Get("npc2"), Get("npc3") }.Where(x => x != null).ToArray();

        Undo.RecordObject(giver, "Setup Second Office");
        giver.dialogue = new[]
        {
            "Hi! I work at the second office. I need your help.",
            "Talk to npc2 and npc3, then come back to me for a Repair Kit."
        };

        EditorUtility.SetDirty(tracker);
        EditorUtility.SetDirty(giver);
        EditorSceneManager.MarkSceneDirty(giver.gameObject.scene);
        EditorSceneManager.SaveScene(giver.gameObject.scene);
        Debug.Log($"[Second Office] npc1 set up with {tracker.requiredNPCs.Length} required NPCs");
    }
}
