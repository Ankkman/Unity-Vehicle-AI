#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Barmetler.RoadSystem;

public class Curve2WayIntersections : EditorWindow
{
    private GameObject roadPrefab;    // same 4-lane prefab you used in Phase 2
    private bool onlyConvertStraightsOffAxis = false; // true = skip 2-ways whose neighbours are already nearly straight
    private float straightnessThreshold = 8f;         // degrees; below this, don't bother curving

    [MenuItem("Tools/Traffic & Road System/2.5 Convert 2-Way Intersections To Curves")]
    public static void ShowWindow() => GetWindow<Curve2WayIntersections>("Curve 2-Ways");

    private void OnGUI()
    {
        GUILayout.Label("Phase 2.5: Replace 2-Way Prefabs with Curved Roads", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        roadPrefab = (GameObject)EditorGUILayout.ObjectField("Road Prefab (same as Phase 2)", roadPrefab, typeof(GameObject), false);
        onlyConvertStraightsOffAxis = EditorGUILayout.Toggle("Skip nearly-straight 2-ways", onlyConvertStraightsOffAxis);
        if (onlyConvertStraightsOffAxis)
            straightnessThreshold = EditorGUILayout.FloatField("Straight if bend below (°)", straightnessThreshold);

        EditorGUILayout.HelpBox(
            "Run this AFTER Phase 1 + Phase 2 have finished.\n" +
            "For every 2-way intersection: deletes it + both attached roads,\n" +
            "then rebuilds ONE road between the far ends with a Bezier\n" +
            "waypoint placed exactly where the 2-way used to be. Result:\n" +
            "the ~10-20m around the corner curves smoothly, the rest stays straight.",
            MessageType.Info);

        if (GUILayout.Button("Convert All 2-Way Intersections", GUILayout.Height(40)))
        {
            if (roadPrefab == null)
            { EditorUtility.DisplayDialog("Error", "Assign the road prefab first!", "OK"); return; }
            Convert();
        }
    }

    private void Convert()
    {
        // Snapshot: never iterate a list you're destroying from
        var twoWays = FindObjectsOfType<Intersection>()
            .Where(i => i != null && i.AnchorPoints != null && i.AnchorPoints.Length == 2)
            .ToList();

        var roadSystem = (RoadSystem)FindAnyObjectByType(typeof(RoadSystem));
        Transform parent = roadSystem != null ? roadSystem.transform : null;

        int converted = 0, skippedNoRoads = 0, skippedStraight = 0, skippedSameEnd = 0;
        HashSet<Intersection> touched = new HashSet<Intersection>();

        foreach (var inter in twoWays)
        {
            if (inter == null) continue;

            RoadAnchor anchor1 = inter.AnchorPoints[0];
            RoadAnchor anchor2 = inter.AnchorPoints[1];
            if (anchor1 == null || anchor2 == null) { skippedNoRoads++; continue; }

            Road road1 = anchor1.GetConnectedRoad();
            Road road2 = anchor2.GetConnectedRoad();
            if (road1 == null || road2 == null) { skippedNoRoads++; continue; }

            // The far anchor of each road (the one that is NOT on this 2-way)
            RoadAnchor farA = (road1.start == anchor1) ? road1.end : road1.start;
            RoadAnchor farB = (road2.start == anchor2) ? road2.end : road2.start;
            if (farA == null || farB == null) { skippedNoRoads++; continue; }
            if (farA == farB) { skippedSameEnd++; continue; }        // loop back to same anchor

            // Optional: skip corners that are already nearly straight
            if (onlyConvertStraightsOffAxis)
            {
                Vector3 v1 = (inter.transform.position - farA.transform.position).normalized;
                Vector3 v2 = (farB.transform.position - inter.transform.position).normalized;
                float bend = Vector3.Angle(v1, v2);
                if (bend < straightnessThreshold) { skippedStraight++; continue; }
            }

            Vector3 curvePoint = inter.transform.position;

            // Remember which real intersections to invalidate afterwards
            if (farA.Intersection != null) touched.Add(farA.Intersection);
            if (farB.Intersection != null) touched.Add(farB.Intersection);

            // Tear down: both short roads AND the 2-way intersection itself
            Undo.DestroyObjectImmediate(road1.gameObject);
            Undo.DestroyObjectImmediate(road2.gameObject);
            Undo.DestroyObjectImmediate(inter.gameObject);

            // Build ONE new road between the far anchors
            GameObject newRoadObj = (GameObject)PrefabUtility.InstantiatePrefab(roadPrefab, parent);
            Undo.RegisterCreatedObjectUndo(newRoadObj, "Curve 2-Way");

            Road newRoad = newRoadObj.GetComponent<Road>();
            farA.SetRoad(newRoad, true);
            farB.SetRoad(newRoad, false);
            newRoad.AutoSetControlPoints = true;
            newRoad.RefreshEndPoints(true);

            // Insert the curve waypoint at the former 2-way position (LOCAL space!)
#pragma warning disable 618
            newRoad.InsertSegment(newRoad.transform.InverseTransformPoint(curvePoint), 0);
#pragma warning restore 618

            converted++;
        }

        foreach (var inter in touched) if (inter != null) inter.Invalidate(false);
        if (roadSystem != null) roadSystem.RebuildAllRoads();

        string msg =
            $"Converted {converted} two-way intersections into curves.\n" +
            $"Skipped: {skippedNoRoads} (no roads attached), " +
            $"{skippedStraight} (nearly straight), {skippedSameEnd} (loop).";
        EditorUtility.DisplayDialog("Success", msg, "OK");
        Debug.Log($"<b>Curve2WayIntersections:</b> {msg}");
    }
}
#endif