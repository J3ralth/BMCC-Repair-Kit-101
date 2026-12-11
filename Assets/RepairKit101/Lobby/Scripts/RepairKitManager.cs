using UnityEngine;

public class RepairKitManager : MonoBehaviour
{
    private int repairKits = 0;
    private bool openHouseCompleted = false;
    private bool secondOfficeCompleted = false;
    private bool guideCompleted = false;

    public const int TotalKits = 3;
    public bool OpenHouseDone => openHouseCompleted;
    public bool SecondOfficeDone => secondOfficeCompleted;
    public bool GuideDone => guideCompleted;

    // Kit from the guide NPC after the lobby robots are defeated
    public void CompleteGuide()
    {
        if (!guideCompleted)
        {
            guideCompleted = true;
            repairKits++;
            Debug.Log("Guide reward! Repair kits: " + repairKits);
        }
    }

    public void CompleteOpenHouse()
    {
        if (!openHouseCompleted)
        {
            openHouseCompleted = true;
            repairKits++;
            Debug.Log("Open House completed! Repair kits: " + repairKits);
        }
    }

    public void CompleteSecondOffice()
    {
        if (!secondOfficeCompleted)
        {
            secondOfficeCompleted = true;
            repairKits++;
            Debug.Log("Second office completed! Repair kits: " + repairKits);
        }
    }

    public int GetRepairKits()
    {
        return repairKits;
    }

    public bool CanRepairRobot()
    {
        return openHouseCompleted &&
               secondOfficeCompleted &&
               guideCompleted &&
               repairKits >= TotalKits;
    }
}
