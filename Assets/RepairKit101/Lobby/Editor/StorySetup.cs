using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// MVP2 story: Financial Aid / FAFSA / TAP NPCs, the hidden guide at the INFO desk and the QuestManager.
public static class StorySetup
{
    const string Menu = "Tools/Repair Kit 101/Setup Story (Financial Aid + Missions)";

    [MenuItem(Menu)]
    static void Setup()
    {
        var advisor = Npc("NPC1");
        var fafsa = Npc("NPC2");
        var tap = Npc("NPC3");
        if (advisor == null || fafsa == null || tap == null) { Debug.LogWarning("[Story] NPC1, NPC2 or NPC3 not found"); return; }

        Set(advisor, "Financial Aid", new[]
        {
            "Welcome to Financial Aid! We help BMCC students pay for college.",
            "There are two main applications: the FAFSA for federal aid and TAP for New York State aid.",
            "Talk to my coworkers FAFSA and TAP, then come back to me for a Repair Kit!"
        });
        Set(fafsa, "FAFSA", new[]
        {
            "FAFSA means Free Application for Federal Student Aid. It is free at studentaid.gov.",
            "It can get you a Pell Grant, which you don't pay back, plus work-study and loans.",
            "Use BMCC's school code 002691, and apply again every school year!"
        });
        Set(tap, "TAP", new[]
        {
            "TAP is New York State's Tuition Assistance Program. It's a grant, so you don't pay it back.",
            "You must live in New York, take at least 12 credits for your degree and keep good grades.",
            "Apply right after your FAFSA. BMCC's TAP code is 1404."
        });

        var tracker = advisor.GetComponent<NPCInteractionTracker>();
        if (tracker == null) tracker = Undo.AddComponent<NPCInteractionTracker>(advisor.gameObject);
        Undo.RecordObject(tracker, "Story");
        tracker.requiredNPCs = new[] { fafsa, tap };
        EditorUtility.SetDirty(tracker);

        var guide = BuildGuide(advisor);
        var qm = Object.FindAnyObjectByType<QuestManager>(FindObjectsInactive.Include);
        if (qm == null)
        {
            var qmGo = new GameObject("QuestManager");
            Undo.RegisterCreatedObjectUndo(qmGo, "Story");
            qm = qmGo.AddComponent<QuestManager>();
        }
        Undo.RecordObject(qm, "Story");
        qm.guide = guide;
        EditorUtility.SetDirty(qm);

        var scene = advisor.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Story] Financial Aid, FAFSA, TAP, guide and QuestManager ready");
    }

    static NonPlayerCharacter Npc(string goName)
    {
        foreach (var n in Object.FindObjectsByType<NonPlayerCharacter>(FindObjectsInactive.Include))
            if (n.name == goName) return n;
        return null;
    }

    static void Set(NonPlayerCharacter npc, string name, string[] lines)
    {
        Undo.RecordObject(npc, "Story");
        npc.npcName = name;
        npc.dialogue = lines;
        EditorUtility.SetDirty(npc);
        SetLabel(npc.transform, name);
    }

    // Name labels are TextMesh objects (with a shadow child) under the NPC
    static void SetLabel(Transform npc, string text)
    {
        foreach (var tm in npc.GetComponentsInChildren<TextMesh>(true))
        {
            if (tm.text == "[X] Talk") continue;
            Undo.RecordObject(tm, "Story");
            tm.text = text;
            EditorUtility.SetDirty(tm);
            if (tm.name.StartsWith("Label_")) { Undo.RecordObject(tm.gameObject, "Story"); tm.gameObject.name = "Label_" + text; }
        }
    }

    // Lets the player talk to the guide from the front of the INFO desk, with an [X] Talk prompt
    static void AddTalkZone(NonPlayerCharacter npc)
    {
        var zone = new GameObject("Guide_Talk");
        zone.transform.SetParent(npc.transform, false);
        zone.transform.position = new Vector3(npc.transform.position.x + 0.2f, 18.4f, 0f);
        var bc = zone.AddComponent<BoxCollider2D>();
        bc.isTrigger = true;
        bc.size = new Vector2(3.2f, 1.2f);
        var talk = zone.AddComponent<NpcTalkZone>();
        talk.npc = npc;

        TextMesh nameLabel = null;
        foreach (var tm in npc.GetComponentsInChildren<TextMesh>(true)) if (tm.name.StartsWith("Label_")) { nameLabel = tm; break; }
        if (nameLabel == null) return;
        var prompt = Object.Instantiate(nameLabel.gameObject, npc.transform);
        prompt.name = "Label_[X] Talk";
        prompt.transform.position = nameLabel.transform.position + new Vector3(0f, 0.4f, 0f);
        foreach (var tm in prompt.GetComponentsInChildren<TextMesh>(true)) tm.text = "[X] Talk";
        prompt.GetComponent<TextMesh>().color = new Color(0.6f, 1f, 0.6f);
        prompt.SetActive(false);
        talk.prompt = prompt;
    }

    // Receptionist behind the INFO desk, hidden until the lobby robots are defeated
    static NonPlayerCharacter BuildGuide(NonPlayerCharacter template)
    {
        var existing = Npc("GuideNPC");
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var go = Object.Instantiate(template.gameObject, template.transform.parent);
        Undo.RegisterCreatedObjectUndo(go, "Story");
        go.name = "GuideNPC";
        var pos = new Vector3(4.2f, 20.15f, 0f);
        go.transform.position = pos;
        var copiedTracker = go.GetComponent<NPCInteractionTracker>();
        if (copiedTracker != null) Object.DestroyImmediate(copiedTracker);

        var sr = go.GetComponent<SpriteRenderer>();
        sr.color = new Color(1f, 0.87f, 0.6f);
        sr.sortingOrder = Mathf.RoundToInt(-pos.y * 10f);

        var npc = go.GetComponent<NonPlayerCharacter>();
        npc.npcName = "Guide";
        npc.dialogue = new[] { "..." };
        SetLabel(go.transform, "Guide");
        AddTalkZone(npc);
        go.SetActive(false);
        return npc;
    }
}
