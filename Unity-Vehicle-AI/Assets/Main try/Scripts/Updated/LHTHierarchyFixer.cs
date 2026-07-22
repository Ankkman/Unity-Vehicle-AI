using UnityEngine;
using FCG;

public class LHTHierarchyFixer : MonoBehaviour
{
    [ContextMenu("1. Fix Hierarchy Lane Directions")]
    public void FixLaneDirections()
    {
        FCGWaypointsContainer[] allLanes = FindObjectsOfType<FCGWaypointsContainer>();
        foreach (var container in allLanes)
        {
            // Target only the right-side lanes to invert their flow
            if (container.name.EndsWith("_Lane_2") || container.name.EndsWith("_Lane_3"))
            {
                int childCount = container.transform.childCount;
                Transform[] children = new Transform[childCount];
                
                // Gather current nodes
                for (int i = 0; i < childCount; i++) 
                    children[i] = container.transform.GetChild(i);
                
                // Physically reverse their order in the Unity Hierarchy
                for (int i = 0; i < childCount; i++) 
                    children[i].SetAsFirstSibling();
                
                container.GetWaypoints();
            }
        }
        Debug.Log("Lanes 2 and 3 have been physically reversed! LHT restored.");
    }
}