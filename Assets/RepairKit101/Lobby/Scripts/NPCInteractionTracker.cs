using UnityEngine;
using System.Collections.Generic;

public class NPCInteractionTracker : MonoBehaviour
{
    public RepairKitManager repairKitManager;
    public NonPlayerCharacter[] requiredNPCs;

    private List<NonPlayerCharacter> visitedNPCs =
        new List<NonPlayerCharacter>();

    private bool taskStarted = false;
    private bool taskCompleted = false;

    public void StartTask()
    {
        if (!taskStarted && !taskCompleted)
        {
            taskStarted = true;
            Debug.Log("Second office task started!");
        }
    }

    public void RegisterInteraction(NonPlayerCharacter npc)
    {
        if (!taskStarted || taskCompleted || npc == null)
        {
            return;
        }

        foreach (NonPlayerCharacter requiredNPC in requiredNPCs)
        {
            if (npc == requiredNPC && !visitedNPCs.Contains(npc))
            {
                visitedNPCs.Add(npc);

                Debug.Log("NPCs visited: " + visitedNPCs.Count
                    + "/" + requiredNPCs.Length);

                break;
            }
        }
    }

    public bool AllNPCsVisited()
    {
        return requiredNPCs != null &&
               requiredNPCs.Length > 0 &&
               visitedNPCs.Count == requiredNPCs.Length;
    }

    public void CompleteTask()
    {
        if (taskStarted && !taskCompleted && AllNPCsVisited()
            && repairKitManager != null)
        {
            repairKitManager.CompleteSecondOffice();
            taskCompleted = true;

            Debug.Log("Second office task completed!");
        }
    }

    public bool Visited(NonPlayerCharacter npc) => visitedNPCs.Contains(npc);
    public bool IsStarted => taskStarted;

    public int GetVisitedCount()
    {
        return visitedNPCs.Count;
    }
}