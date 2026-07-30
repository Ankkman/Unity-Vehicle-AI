// #if UNITY_EDITOR

// using System.Collections.Generic;
// using UnityEditor;
// using UnityEngine;
// using Barmetler.RoadSystem;

// public class AutoRoadBuilder : EditorWindow
// {
//     private GameObject roadPrefab;
//     private float maxConnectDistance = 250f;
//     private float maxAngleOffset = 45f; 

//     [MenuItem("Tools/Traffic & Road System/2. Auto-Connect Placed Roads")]
//     public static void ShowWindow()
//     {
//         GetWindow<AutoRoadBuilder>("Auto Road Builder");
//     }

//     private void OnGUI()
//     {
//         GUILayout.Label("Phase 2: Connect & Bake Placed Node Network", EditorStyles.boldLabel);
//         EditorGUILayout.Space();

//         roadPrefab = (GameObject)EditorGUILayout.ObjectField("Road Prefab (4-Lane)", roadPrefab, typeof(GameObject), false);
//         maxConnectDistance = EditorGUILayout.FloatField("Max Search Distance (m)", maxConnectDistance);
//         maxAngleOffset = EditorGUILayout.FloatField("Facing Angle Tolerance (°)", maxAngleOffset);

//         EditorGUILayout.Space();

//         if (GUILayout.Button("Connect & Bake All Roads", GUILayout.Height(40)))
//         {
//             if (roadPrefab == null)
//             {
//                 EditorUtility.DisplayDialog("Error", "Please assign a Road Prefab first!", "OK");
//                 return;
//             }
//             BuildRoadNetwork();
//         }

//         if (GUILayout.Button("Rebuild All Road Meshes", GUILayout.Height(30)))
//         {
//             RebuildAllMeshes();
//         }
//     }

//     private void BuildRoadNetwork()
//     {
//         // Updated to remove warnings in newer Unity versions
//         RoadSystem roadSystem = (RoadSystem)FindAnyObjectByType(typeof(RoadSystem));
//         if (!roadSystem)
//         {
//             Debug.LogError("No RoadSystem found in scene!");
//             return;
//         }

//         Intersection[] intersections = FindObjectsOfType<Intersection>();
//         List<RoadAnchor> openAnchors = new List<RoadAnchor>();

//         foreach (var inter in intersections)
//         {
//             foreach (var anchor in inter.AnchorPoints)
//             {
//                 if (anchor.GetConnectedRoad() == null)
//                 {
//                     openAnchors.Add(anchor);
//                 }
//             }
//         }

//         int roadsCreated = 0;
//         Transform roadParent = roadSystem.transform;

//         for (int i = 0; i < openAnchors.Count; i++)
//         {
//             RoadAnchor anchorA = openAnchors[i];
//             if (anchorA.GetConnectedRoad() != null) continue; 

//             RoadAnchor bestMatch = null;
//             float minDistance = maxConnectDistance;

//             for (int j = 0; j < openAnchors.Count; j++)
//             {
//                 if (i == j) continue;

//                 RoadAnchor anchorB = openAnchors[j];
//                 if (anchorB.GetConnectedRoad() != null) continue;
//                 if (anchorA.Intersection == anchorB.Intersection) continue; 

//                 float distance = Vector3.Distance(anchorA.transform.position, anchorB.transform.position);

//                 if (distance < minDistance)
//                 {
//                     Vector3 dirAtoB = (anchorB.transform.position - anchorA.transform.position).normalized;
//                     float angleA = Vector3.Angle(anchorA.transform.forward, dirAtoB);
//                     float angleB = Vector3.Angle(anchorB.transform.forward, -dirAtoB);

//                     if (angleA <= maxAngleOffset && angleB <= maxAngleOffset)
//                     {
//                         minDistance = distance;
//                         bestMatch = anchorB;
//                     }
//                 }
//             }

//             if (bestMatch != null)
//             {
//                 GameObject newRoadObj = (GameObject)PrefabUtility.InstantiatePrefab(roadPrefab, roadParent);
//                 Undo.RegisterCreatedObjectUndo(newRoadObj, "Auto Create Road");

//                 Road road = newRoadObj.GetComponent<Road>();
//                 RoadMeshGenerator generator = newRoadObj.GetComponent<RoadMeshGenerator>();

//                 anchorA.SetRoad(road, true);
//                 bestMatch.SetRoad(road, false);

//                 road.AutoSetControlPoints = true;
//                 road.RefreshEndPoints(true);

//                 if (generator != null)
//                 {
//                     generator.GenerateRoadMesh();
//                 }

//                 roadsCreated++;
//             }
//         }

//         roadSystem.RebuildAllRoads();

//         // Note: MaxiRoadIntersectionConnector is optional. 
//         // If you don't have this script in your project, you can safely delete the lines below.
//         MaxiRoadIntersectionConnector connector = FindObjectOfType<MaxiRoadIntersectionConnector>();
//         if (connector != null)
//         {
//             connector.GenerateIntersectionConnections();
//         }

//         Debug.Log($"<b>Auto Road Builder:</b> Successfully created {roadsCreated} road connections!");
//     }

//     private void RebuildAllMeshes()
//     {
//         RoadMeshGenerator[] generators = FindObjectsOfType<RoadMeshGenerator>();
//         foreach (var gen in generators)
//         {
//             gen.GenerateRoadMesh();
//         }
//         Debug.Log($"<b>Auto Road Builder:</b> Rebuilt {generators.Length} road meshes.");
//     }
// }

// #endif






#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Barmetler.RoadSystem;

public class AutoRoadBuilder : EditorWindow
{
    private GameObject roadPrefab;
    private float maxConnectDistance = 400f;  // was 3500 -> world is only ~1000u wide
    private float maxAngleOffset = 15f;      // was 50 -> correct pairs sit at ~0°

    [MenuItem("Tools/Traffic & Road System/2. Auto-Connect Placed Roads")]
    public static void ShowWindow() => GetWindow<AutoRoadBuilder>("Auto Road Builder");

    private void OnGUI()
    {
        GUILayout.Label("Phase 2: Connect & Bake Placed Node Network", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        roadPrefab = (GameObject)EditorGUILayout.ObjectField("Road Prefab (4-Lane)", roadPrefab, typeof(GameObject), false);
        maxConnectDistance = EditorGUILayout.FloatField("Max Search Distance (m)", maxConnectDistance);
        maxAngleOffset = EditorGUILayout.FloatField("Facing Angle Tolerance (°)", maxAngleOffset);

        EditorGUILayout.HelpBox(
            "Distance ~1.5x longest edge (300-500 here). Anchors face their\n" +
            "neighbour exactly, so keep the cone tight (10-20°). Matching is\n" +
            "global shortest-first: partners can no longer be stolen.",
            MessageType.Info);
        EditorGUILayout.Space();

        if (GUILayout.Button("Connect & Bake All Roads", GUILayout.Height(40)))
        {
            if (roadPrefab == null)
            {
                EditorUtility.DisplayDialog("Error", "Please assign a Road Prefab first!", "OK");
                return;
            }
            BuildRoadNetwork();
        }

        if (GUILayout.Button("Rebuild All Road Meshes", GUILayout.Height(30)))
            RebuildAllMeshes();
    }

    private struct Candidate { public float dist; public int a; public int b; }

    private void BuildRoadNetwork()
    {
        RoadSystem roadSystem = (RoadSystem)FindAnyObjectByType(typeof(RoadSystem));
        if (!roadSystem) { Debug.LogError("No RoadSystem found in scene!"); return; }

        Intersection[] intersections = FindObjectsOfType<Intersection>();
        List<RoadAnchor> openAnchors = new List<RoadAnchor>();
        foreach (var inter in intersections)
            foreach (var anchor in inter.AnchorPoints)
                if (anchor.GetConnectedRoad() == null)
                    openAnchors.Add(anchor);

        // 1) Collect every valid pair.
        List<Candidate> candidates = new List<Candidate>();
        for (int i = 0; i < openAnchors.Count; i++)
        {
            RoadAnchor a = openAnchors[i];
            for (int j = i + 1; j < openAnchors.Count; j++)
            {
                RoadAnchor b = openAnchors[j];
                if (a.Intersection == b.Intersection) continue;

                float dist = Vector3.Distance(a.transform.position, b.transform.position);
                if (dist > maxConnectDistance || dist < 0.001f) continue;

                Vector3 dir = (b.transform.position - a.transform.position).normalized;
                if (Vector3.Angle(a.transform.forward, dir) > maxAngleOffset) continue;
                if (Vector3.Angle(b.transform.forward, -dir) > maxAngleOffset) continue;

                candidates.Add(new Candidate { dist = dist, a = i, b = j });
            }
        }

        // 2) Match globally, shortest first.
        candidates.Sort((p, q) => p.dist.CompareTo(q.dist));

        HashSet<int> used = new HashSet<int>();
        HashSet<Intersection> touched = new HashSet<Intersection>();
        Transform roadParent = roadSystem.transform;
        int roadsCreated = 0;

        foreach (var c in candidates)
        {
            if (used.Contains(c.a) || used.Contains(c.b)) continue;
            RoadAnchor a = openAnchors[c.a], b = openAnchors[c.b];
            if (a.GetConnectedRoad() != null || b.GetConnectedRoad() != null) continue;

            GameObject newRoadObj = (GameObject)PrefabUtility.InstantiatePrefab(roadPrefab, roadParent);
            Undo.RegisterCreatedObjectUndo(newRoadObj, "Auto Create Road");

            Road road = newRoadObj.GetComponent<Road>();
            a.SetRoad(road, true);
            b.SetRoad(road, false);
            road.AutoSetControlPoints = true;
            road.RefreshEndPoints(true);

            touched.Add(a.Intersection);
            touched.Add(b.Intersection);
            used.Add(c.a); used.Add(c.b);
            roadsCreated++;
        }

        // 3) Re-weld junctions, then bake.
        foreach (var inter in touched) inter.Invalidate(false);
        roadSystem.RebuildAllRoads();

        MaxiRoadIntersectionConnector connector = FindObjectOfType<MaxiRoadIntersectionConnector>();
        if (connector != null) connector.GenerateIntersectionConnections();

        // 4) Report leftovers with positions for fast manual fixes.
        int open = 0;
        foreach (var anchor in openAnchors)
            if (anchor.GetConnectedRoad() == null)
            {
                open++;
                Debug.LogWarning($"[AutoRoadBuilder] Open anchor on {anchor.Intersection.name} at {anchor.transform.position} facing {anchor.transform.forward}");
            }

        Debug.Log($"<b>Auto Road Builder:</b> {roadsCreated} roads created, {open} anchors left open.");
    }

    private void RebuildAllMeshes()
    {
        RoadMeshGenerator[] generators = FindObjectsOfType<RoadMeshGenerator>();
        foreach (var gen in generators) gen.GenerateRoadMesh();
        Debug.Log($"<b>Auto Road Builder:</b> Rebuilt {generators.Length} road meshes.");
    }
}
#endif