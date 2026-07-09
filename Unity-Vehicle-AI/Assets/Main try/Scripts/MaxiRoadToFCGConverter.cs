using UnityEngine;
using Barmetler.RoadSystem;
using FCG;
using System.Collections.Generic;

public class MaxiRoadToFCGConverter : MonoBehaviour
{
    [Header("Road Sampling Settings")]
    public float waypointSpacing = 5f;      
    public float laneWidth = 3.5f;          

    [ContextMenu("Generate Straight Road Nodes")]
    public void GenerateStraightRoadNodes()
    {
        Road[] maxiRoads = FindObjectsOfType<Road>();
        Transform oldContainer = transform.Find("Generated_FCG_Nodes");
        if (oldContainer) DestroyImmediate(oldContainer.gameObject);

        GameObject masterContainer = new GameObject("Generated_FCG_Nodes");
        masterContainer.transform.SetParent(this.transform);

        foreach (var road in maxiRoads)
        {
            var orientedPoints = road.GetEvenlySpacedPoints(waypointSpacing);

            // CRITICAL FIX: Force exactly 4 lanes (0, 1, 2, 3)
            int totalLanes = 4; 
            for (int lane = 0; lane < totalLanes; lane++)
            {
                // Clean math: Gives offsets of 5.25, 1.75, -1.75, -5.25
                float offset = (lane - 1.5f) * laneWidth * -1f;

                GameObject laneContainerObj = new GameObject($"{road.name}_Lane_{lane}");
                laneContainerObj.transform.SetParent(masterContainer.transform);
                
                FCGWaypointsContainer container = laneContainerObj.AddComponent<FCGWaypointsContainer>();
                container.oneway = true;
                container.doubleLine = false;
                container.ResetWay();

                foreach (var point in orientedPoints)
                {
                    Vector3 worldPos = road.transform.TransformPoint(point.position);
                    Vector3 worldForward = road.transform.TransformDirection(point.forward);
                    Vector3 worldNormal = road.transform.TransformDirection(point.normal);

                    Vector3 right = Vector3.Cross(worldForward, worldNormal).normalized;
                    Vector3 pos = worldPos + (right * offset);

                    GameObject node = new GameObject("Node");
                    node.transform.position = pos;
                    node.transform.rotation = Quaternion.LookRotation(worldForward, worldNormal);
                    node.transform.SetParent(laneContainerObj.transform);
                }

                container.GetWaypoints();

                // For lanes 2 and 3, simply reverse the nodes list. 
                // WaypointsSetAngle() will automatically point them the correct way.
                if (lane >= 2)
                {
                    container.waypoints.Reverse();
                    container.WaypointsSetAngle();
                }
            }
        }
        Debug.Log($"Successfully generated 4 lanes for {maxiRoads.Length} Maxi roads!");
    }
}