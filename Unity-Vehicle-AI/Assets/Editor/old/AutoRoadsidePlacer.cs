#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Barmetler.RoadSystem;

public class AutoRoadsidePlacer : EditorWindow
{
    public enum FrontAxis { PosZ, NegZ, PosX, NegX }

    public List<GameObject> buildingPrefabs = new List<GameObject>();

    private float curbDistance = 14f;          // Centerline to the FRONT face of the building
    private float verticalOffset = 0f;         // Nudge up/down if road mesh has thickness
    private float gapBetweenBuildings = 1f;    // Empty space between adjacent buildings
    private float intersectionClearance = 25f; // Empty zone around each intersection
    private float minRoadLength = 10f;
    
    private FrontAxis frontAxis = FrontAxis.PosZ;
    private float scaleMin = 1f;
    private float scaleMax = 1f;
    private float yawJitter = 0f;
    private float offsetJitter = 0f;
    private bool preventOverlap = true;
    private int seed = 1234;

    [MenuItem("Tools/Traffic & Road System/4. Place Roadside Buildings")]
    public static void ShowWindow() => GetWindow<AutoRoadsidePlacer>("Roadside Buildings");

    private void OnGUI()
    {
        GUILayout.Label("Phase 4: Scene-Based Curved Roadside Placer", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        GUILayout.Label("Prefabs (random pick per slot)", EditorStyles.boldLabel);
        for (int i = 0; i < buildingPrefabs.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            buildingPrefabs[i] = (GameObject)EditorGUILayout.ObjectField(buildingPrefabs[i], typeof(GameObject), false);
            if (GUILayout.Button("X", GUILayout.Width(24))) buildingPrefabs.RemoveAt(i);
            EditorGUILayout.EndHorizontal();
        }
        if (GUILayout.Button("Add Prefab")) buildingPrefabs.Add(null);

        EditorGUILayout.Space();
        GUILayout.Label("Layout & Packing", EditorStyles.boldLabel);
        curbDistance = EditorGUILayout.FloatField("Distance to Curb (m)", curbDistance);
        gapBetweenBuildings = EditorGUILayout.FloatField("Gap Between Buildings (m)", gapBetweenBuildings);
        intersectionClearance = EditorGUILayout.FloatField("Intersection Clearance (m)", intersectionClearance);
        minRoadLength = EditorGUILayout.FloatField("Skip Roads Shorter Than (m)", minRoadLength);
        verticalOffset = EditorGUILayout.FloatField("Vertical Offset (m)", verticalOffset);
        preventOverlap = EditorGUILayout.Toggle("Prevent Overlap & Crashes", preventOverlap);

        EditorGUILayout.Space();
        GUILayout.Label("Appearance", EditorStyles.boldLabel);
        frontAxis = (FrontAxis)EditorGUILayout.EnumPopup("Street-Facing Front Axis", frontAxis);
        scaleMin = EditorGUILayout.FloatField("Scale Min", scaleMin);
        scaleMax = EditorGUILayout.FloatField("Scale Max", scaleMax);
        yawJitter = EditorGUILayout.FloatField("Yaw Jitter (±°)", yawJitter);
        offsetJitter = EditorGUILayout.FloatField("Offset Jitter (±m)", offsetJitter);
        seed = EditorGUILayout.IntField("Random Seed", seed);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "World Space Correction applied! This script maps directly to the live road meshes " +
            "in your scene. It measures the absolute bottom and front face of your prefabs " +
            "to ensure they never sink into the ground and perfectly hug the curb.", MessageType.Info);

        if (GUILayout.Button("Place Roadside Buildings", GUILayout.Height(40))) Place();
        if (GUILayout.Button("Clear Roadside Buildings", GUILayout.Height(26))) Clear();
    }

    private struct PrefabMetrics
    {
        public float width;
        public float frontOffset;
        public float bottomOffset;
        public float nativeYawCorrection;
        public float boundingRadius;
    }

    private struct PlacedBuilding
    {
        public Vector2 pos;
        public float radius;
        public int roadIndex;
    }

    private struct SplinePoint
    {
        public Vector3 pos;
        public Vector3 forward;
        public Vector3 right;
        public float dist;
    }

    private void Place()
    {
        buildingPrefabs.RemoveAll(p => p == null);
        if (buildingPrefabs.Count == 0)
        { EditorUtility.DisplayDialog("Error", "Add at least one valid building prefab!", "OK"); return; }

        Road[] allRoads = FindObjectsOfType<Road>();
        if (allRoads.Length == 0)
        { EditorUtility.DisplayDialog("Error", "No Barmetler Roads found in the Scene!", "OK"); return; }

        Clear();
        GameObject root = new GameObject("Imported Roadside Buildings");
        Undo.RegisterCreatedObjectUndo(root, "Create Roadside Buildings");

        System.Random rng = new System.Random(seed);
        List<PlacedBuilding> placedBuildings = new List<PlacedBuilding>();

        // 1. Measure Prefabs with Absolute Precision
        Dictionary<GameObject, PrefabMetrics> metricsCache = new Dictionary<GameObject, PrefabMetrics>();
        foreach (var prefab in buildingPrefabs)
            metricsCache[prefab] = MeasurePrefab(prefab, frontAxis);

        int created = 0;
        int overlapsPrevented = 0;

        // 2. Iterate Actual Road Splines
        for (int rIndex = 0; rIndex < allRoads.Length; rIndex++)
        {
            Road road = allRoads[rIndex];
            
            // Extract the spline path (converted to TRUE WORLD SPACE)
            List<SplinePoint> path = GenerateWorldSplinePath(road, 0.5f);
            if (path.Count < 2) continue;

            float totalLength = path.Last().dist;
            if (totalLength < minRoadLength) continue;

            for (int side = 0; side < 2; side++)
            {
                float t = intersectionClearance;
                
                while (t < totalLength - intersectionClearance)
                {
                    GameObject prefab = buildingPrefabs[rng.Next(buildingPrefabs.Count)];
                    float s = Mathf.Lerp(scaleMin, scaleMax, (float)rng.NextDouble());
                    PrefabMetrics pm = metricsCache[prefab];

                    float scaledWidth = pm.width * s;
                    
                    if (t + scaledWidth > totalLength - intersectionClearance) break;

                    // Find the exact curved point on the road in World Space
                    float centerT = t + scaledWidth / 2f;
                    SplinePoint pt = EvaluatePath(path, centerT);

                    // Direction pushing AWAY from the road centerline
                    // side 0 = Left (-right), side 1 = Right (+right)
                    Vector3 pushAwayDir = (side == 0) ? -pt.right : pt.right;
                    
                    // The building must look TOWARD the road
                    Vector3 lookDir = -pushAwayDir;

                    float currentCurbDist = curbDistance + (float)(rng.NextDouble() * 2 - 1) * offsetJitter;

                    // Calculate where the Curb is
                    Vector3 curbPos = pt.pos + pushAwayDir * currentCurbDist;
                    curbPos.y += verticalOffset;

                    // Calculate Final Rotation (Keeps building perfectly upright)
                    Vector3 flatLookDir = new Vector3(lookDir.x, 0, lookDir.z).normalized;
                    Quaternion baseLook = Quaternion.LookRotation(flatLookDir, Vector3.up);
                    Quaternion finalRot = baseLook * Quaternion.Euler(0, pm.nativeYawCorrection + (float)(rng.NextDouble() * 2 - 1) * yawJitter, 0);

                    // --- THE PERFECT PLACEMENT MATH ---
                    // 1. Start at the curb.
                    // 2. Push AWAY from the curb by the exact depth of the building's front wall.
                    Vector3 finalPos = curbPos + pushAwayDir * (pm.frontOffset * s);
                    
                    // 3. Push UP so the bottom-most pixel of the mesh rests exactly on the curb's height.
                    finalPos.y += (pm.bottomOffset * s);

                    // Overlap Preventer (checks against buildings from OTHER roads)
                    float currentRadius = pm.boundingRadius * s;
                    bool overlap = false;
                    if (preventOverlap)
                    {
                        Vector2 p2D = new Vector2(finalPos.x, finalPos.z);
                        foreach (var pb in placedBuildings)
                        {
                            if (pb.roadIndex != rIndex && (p2D - pb.pos).sqrMagnitude < (currentRadius + pb.radius) * (currentRadius + pb.radius))
                            {
                                overlap = true;
                                break;
                            }
                        }
                    }

                    if (overlap)
                    {
                        overlapsPrevented++;
                        t += scaledWidth + gapBetweenBuildings;
                        continue;
                    }

                    // Instantiate
                    GameObject obj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                    Undo.RegisterCreatedObjectUndo(obj, "Place Roadside Building");
                    
                    obj.name = $"Roadside_{rIndex}_{side}_{created}";
                    obj.transform.position = finalPos; 
                    obj.transform.rotation = finalRot;
                    obj.transform.localScale = Vector3.one * s;

                    placedBuildings.Add(new PlacedBuilding { pos = new Vector2(finalPos.x, finalPos.z), radius = currentRadius, roadIndex = rIndex });
                    created++;

                    t += scaledWidth + gapBetweenBuildings;
                }
            }
        }

        EditorUtility.DisplayDialog("Success", $"Placed {created} perfectly aligned buildings.\nPrevented {overlapsPrevented} corner collisions.", "OK");
    }

    private List<SplinePoint> GenerateWorldSplinePath(Road road, float stepSize)
    {
        List<SplinePoint> path = new List<SplinePoint>();
        
        // Hooks into Barmetler's internal spline generator (which returns Local points)
        var rawPoints = road.GetEvenlySpacedPoints(stepSize);
        
        float dist = 0f;
        for (int i = 0; i < rawPoints.Length; i++)
        {
            var rp = rawPoints[i];
            
            // CONVERT TO TRUE WORLD SPACE
            Vector3 worldPos = road.transform.TransformPoint(rp.position);
            Vector3 worldForward = road.transform.TransformDirection(rp.forward).normalized;
            Vector3 worldUp = road.transform.TransformDirection(rp.normal).normalized;
            Vector3 worldRight = Vector3.Cross(worldUp, worldForward).normalized;

            if (i > 0) dist += Vector3.Distance(worldPos, path[path.Count - 1].pos);
            
            path.Add(new SplinePoint { pos = worldPos, forward = worldForward, right = worldRight, dist = dist });
        }
        return path;
    }

    private SplinePoint EvaluatePath(List<SplinePoint> path, float targetDist)
    {
        if (targetDist <= 0f) return path[0];
        if (targetDist >= path.Last().dist) return path.Last();

        for (int i = 0; i < path.Count - 1; i++)
        {
            if (targetDist >= path[i].dist && targetDist <= path[i + 1].dist)
            {
                float t = (targetDist - path[i].dist) / (path[i + 1].dist - path[i].dist);
                return new SplinePoint
                {
                    pos = Vector3.Lerp(path[i].pos, path[i + 1].pos, t),
                    forward = Vector3.Slerp(path[i].forward, path[i + 1].forward, t).normalized,
                    right = Vector3.Slerp(path[i].right, path[i + 1].right, t).normalized,
                    dist = targetDist
                };
            }
        }
        return path.Last();
    }

    private PrefabMetrics MeasurePrefab(GameObject prefab, FrontAxis axis)
    {
        float yaw = 0f;
        switch (axis)
        {
            case FrontAxis.PosZ: yaw = 0f; break;
            case FrontAxis.NegZ: yaw = 180f; break;
            case FrontAxis.PosX: yaw = -90f; break;
            case FrontAxis.NegX: yaw = 90f; break;
        }

        // Spawn temporarily at absolute zero to measure exact physical dimensions
        GameObject temp = Instantiate(prefab);
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = Quaternion.Euler(0, yaw, 0);
        temp.transform.localScale = Vector3.one;

        Bounds b = new Bounds(temp.transform.position, Vector3.zero);
        Renderer[] rs = temp.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        }
        DestroyImmediate(temp);

        return new PrefabMetrics
        {
            width = Mathf.Max(0.5f, b.max.x - b.min.x),
            frontOffset = b.max.z - 0f,   // Exact distance from pivot to front face
            bottomOffset = 0f - b.min.y,  // Exact distance from pivot to bottom face
            nativeYawCorrection = yaw,
            boundingRadius = Mathf.Max(b.size.x, b.size.z) * 0.5f
        };
    }

    private void Clear()
    {
        Transform old = GameObject.Find("Imported Roadside Buildings")?.transform;
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
    }
}
#endif