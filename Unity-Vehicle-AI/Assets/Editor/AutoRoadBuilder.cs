#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Barmetler.RoadSystem;

public class AutoRoadBuilder : EditorWindow
{
    private GameObject roadPrefab;
    private float maxConnectDistance = 250f;
    private float maxAngleOffset = 45f; // Direction alignment tolerance

    [MenuItem("Tools/Traffic & Road System/Auto-Connect City Roads")]
    public static void ShowWindow()
    {
        GetWindow<AutoRoadBuilder>("Auto Road Builder");
    }

    private void OnGUI()
    {
        GUILayout.Label("City Road Network Automation", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        roadPrefab = (GameObject)EditorGUILayout.ObjectField("Road Prefab (4-Lane)", roadPrefab, typeof(GameObject), false);
        maxConnectDistance = EditorGUILayout.FloatField("Max Search Distance (m)", maxConnectDistance);
        maxAngleOffset = EditorGUILayout.FloatField("Facing Angle Tolerance (°)", maxAngleOffset);

        EditorGUILayout.Space();

        if (GUILayout.Button("1. Auto-Connect & Bake All Roads", GUILayout.Height(40)))
        {
            if (roadPrefab == null)
            {
                EditorUtility.DisplayDialog("Error", "Please assign a Road Prefab first!", "OK");
                return;
            }
            BuildRoadNetwork();
        }

        if (GUILayout.Button("2. Rebuild All Road Meshes", GUILayout.Height(30)))
        {
            RebuildAllMeshes();
        }
    }

    private void BuildRoadNetwork()
    {
        RoadSystem roadSystem = FindObjectOfType<RoadSystem>();
        if (!roadSystem)
        {
            Debug.LogError("No RoadSystem found in scene!");
            return;
        }

        Intersection[] intersections = FindObjectsOfType<Intersection>();
        List<RoadAnchor> openAnchors = new List<RoadAnchor>();

        // Collect all unconnected anchors
        foreach (var inter in intersections)
        {
            foreach (var anchor in inter.AnchorPoints)
            {
                if (anchor.GetConnectedRoad() == null)
                {
                    openAnchors.Add(anchor);
                }
            }
        }

        int roadsCreated = 0;
        Transform roadParent = roadSystem.transform;

        // Pair matching anchors
        for (int i = 0; i < openAnchors.Count; i++)
        {
            RoadAnchor anchorA = openAnchors[i];
            if (anchorA.GetConnectedRoad() != null) continue; // Skip if paired in an earlier iteration

            RoadAnchor bestMatch = null;
            float minDistance = maxConnectDistance;

            for (int j = 0; j < openAnchors.Count; j++)
            {
                if (i == j) continue;

                RoadAnchor anchorB = openAnchors[j];
                if (anchorB.GetConnectedRoad() != null) continue;
                if (anchorA.Intersection == anchorB.Intersection) continue; // Don't connect to same intersection

                float distance = Vector3.Distance(anchorA.transform.position, anchorB.transform.position);

                if (distance < minDistance)
                {
                    // Check if anchors face each other (Dot product near -1)
                    Vector3 dirAtoB = (anchorB.transform.position - anchorA.transform.position).normalized;
                    float dotA = Vector3.Dot(anchorA.transform.forward, dirAtoB);
                    float dotB = Vector3.Dot(anchorB.transform.forward, -dirAtoB);

                    float angleA = Vector3.Angle(anchorA.transform.forward, dirAtoB);
                    float angleB = Vector3.Angle(anchorB.transform.forward, -dirAtoB);

                    if (angleA <= maxAngleOffset && angleB <= maxAngleOffset)
                    {
                        minDistance = distance;
                        bestMatch = anchorB;
                    }
                }
            }

            // Spawn and connect road if match found
            if (bestMatch != null)
            {
                GameObject newRoadObj = (GameObject)PrefabUtility.InstantiatePrefab(roadPrefab, roadParent);
                Undo.RegisterCreatedObjectUndo(newRoadObj, "Auto Create Road");

                Road road = newRoadObj.GetComponent<Road>();
                RoadMeshGenerator generator = newRoadObj.GetComponent<RoadMeshGenerator>();

                // Programmatic Binding
                anchorA.SetRoad(road, true);
                bestMatch.SetRoad(road, false);

                road.AutoSetControlPoints = true;
                road.RefreshEndPoints(true);

                if (generator != null)
                {
                    generator.GenerateRoadMesh();
                }

                roadsCreated++;
            }
        }

        // Rebuild graph & FCG traffic connections
        roadSystem.RebuildAllRoads();

        MaxiRoadIntersectionConnector connector = FindObjectOfType<MaxiRoadIntersectionConnector>();
        if (connector != null)
        {
            connector.GenerateIntersectionConnections();
        }

        Debug.Log($"<b>Auto Road Builder:</b> Successfully created {roadsCreated} road connections and generated AI splines!");
    }

    private void RebuildAllMeshes()
    {
        RoadMeshGenerator[] generators = FindObjectsOfType<RoadMeshGenerator>();
        foreach (var gen in generators)
        {
            gen.GenerateRoadMesh();
        }
        Debug.Log($"<b>Auto Road Builder:</b> Rebuilt {generators.Length} road meshes.");
    }
}
#endif