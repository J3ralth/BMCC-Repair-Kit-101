using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(SortingGroup))]
// Lower on screen = drawn in front
public class SortByY : MonoBehaviour
{
    [Tooltip("Pivot to feet distance (world units)")]
    public float feetOffset = 0f;
    SortingGroup group;

    void Awake() { group = GetComponent<SortingGroup>(); }

    void LateUpdate()
    {
        group.sortingOrder = Mathf.RoundToInt(-(transform.position.y + feetOffset) * 10f);
    }
}
