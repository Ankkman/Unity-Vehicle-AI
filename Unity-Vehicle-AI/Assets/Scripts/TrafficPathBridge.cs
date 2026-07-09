using UnityEngine;
using System.Collections.Generic;

public class TrafficPathBridge : MonoBehaviour
{
    [Header("Setup Connections")]
    public RoadArchitect.Road masterRoad; 
    public TrafficVehicle testVehicle;

    void Start()
    {
        if (masterRoad == null || testVehicle == null) return;
        SetupPath();
    }

    void SetupPath()
    {
        List<Vector3> roadPoints = new List<Vector3>();
        Transform splineContainer = masterRoad.spline.transform;

        for (int i = 0; i < splineContainer.childCount; i++)
        {
            Transform childNode = splineContainer.GetChild(i);
            if (childNode.name.Contains("Node"))
            {
                roadPoints.Add(childNode.position);
            }
        }

        if (roadPoints.Count > 0)
        {
            testVehicle.currentPathWaypoints = roadPoints;
            Debug.Log($"[Traffic System] Linked {roadPoints.Count} nodes smoothly to the multi-lane AI controller.");
        }
    }
}
