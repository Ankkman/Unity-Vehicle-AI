// #if UNITY_EDITOR
// using System.Collections.Generic;
// using System.IO;
// using UnityEditor;
// using UnityEngine;
// using Barmetler.RoadSystem;

// public class AutoNodeImporter : EditorWindow
// {
//     private float scaleFactor = 0.1f;
//     public GameObject intersection2Prefab;
//     public GameObject intersection3Prefab;
//     public GameObject intersection4Prefab;

//     public enum ClosedSideAxis { NegativeZ, PositiveZ, NegativeX, PositiveX }
//     public enum LocalAxis { PosZ, NegZ, PosX, NegX }

//     [Header("3-Way Prefab")]
//     private ClosedSideAxis closedSideAxis = ClosedSideAxis.NegativeZ;
//     private float fineTuneOffset3Way = 0f;

//     [Header("2-Way Prefab")]
//     [Tooltip("Local axes of the TWO open mouths of your 2-way prefab.")]
//     private LocalAxis openAxisA = LocalAxis.PosZ;
//     private LocalAxis openAxisB = LocalAxis.NegZ;
//     private float fineTuneOffset2Way = 0f;

//     private float fineTuneOffset4Way = 0f;

//     [MenuItem("Tools/Traffic & Road System/1. Import Image Nodes")]
//     public static void ShowWindow() => GetWindow<AutoNodeImporter>("Import Nodes");

//     private void OnGUI()
//     {
//         GUILayout.Label("Phase 1: Generate Intersections from JSON", EditorStyles.boldLabel);
//         EditorGUILayout.Space();

//         scaleFactor = EditorGUILayout.FloatField("Unity Scale Factor", scaleFactor);
//         intersection2Prefab = (GameObject)EditorGUILayout.ObjectField("2-Way Prefab", intersection2Prefab, typeof(GameObject), false);
//         intersection3Prefab = (GameObject)EditorGUILayout.ObjectField("3-Way Prefab", intersection3Prefab, typeof(GameObject), false);
//         intersection4Prefab = (GameObject)EditorGUILayout.ObjectField("4-Way Prefab", intersection4Prefab, typeof(GameObject), false);

//         EditorGUILayout.Space();
//         GUILayout.Label("Rotation Setup", EditorStyles.boldLabel);
//         closedSideAxis = (ClosedSideAxis)EditorGUILayout.EnumPopup("3-Way Closed Side", closedSideAxis);
//         fineTuneOffset3Way = EditorGUILayout.FloatField("3-Way Fine-Tune (°)", fineTuneOffset3Way);
//         openAxisA = (LocalAxis)EditorGUILayout.EnumPopup("2-Way Open Mouth A", openAxisA);
//         openAxisB = (LocalAxis)EditorGUILayout.EnumPopup("2-Way Open Mouth B", openAxisB);
//         fineTuneOffset2Way = EditorGUILayout.FloatField("2-Way Fine-Tune (°)", fineTuneOffset2Way);
//         fineTuneOffset4Way = EditorGUILayout.FloatField("4-Way Fine-Tune (°)", fineTuneOffset4Way);

//         EditorGUILayout.Space();
//         EditorGUILayout.HelpBox(
//             "2-Way: set the two local axes where the prefab's mouths are\n" +
//             "(+Z/-Z = straight piece, +Z/+X = corner piece, etc).\n" +
//             "3-Way: closed side is rotated toward the neighbour gap.\n" +
//             "1-Way dead ends reuse the 2-Way prefab (one mouth faces the road).\n" +
//             "Ensure FLIP_Z = True in the Python script.",
//             MessageType.Info);

//         if (GUILayout.Button("Import JSON and Spawn Intersections", GUILayout.Height(40)))
//         {
//             if (intersection3Prefab == null || intersection4Prefab == null)
//             {
//                 EditorUtility.DisplayDialog("Error", "Assign at least the 3-Way and 4-Way prefabs!", "OK");
//                 return;
//             }
//             ImportAndBuildNodes();
//         }
//     }

//     private float GetClosedSideOffset()
//     {
//         switch (closedSideAxis)
//         {
//             case ClosedSideAxis.NegativeZ: return 0f;
//             case ClosedSideAxis.PositiveZ: return 180f;
//             case ClosedSideAxis.PositiveX: return 90f;
//             case ClosedSideAxis.NegativeX: return -90f;
//             default: return 0f;
//         }
//     }

//     private static Vector3 AxisToVec(LocalAxis a)
//     {
//         switch (a)
//         {
//             case LocalAxis.PosZ: return Vector3.forward;
//             case LocalAxis.NegZ: return Vector3.back;
//             case LocalAxis.PosX: return Vector3.right;
//             case LocalAxis.NegX: return Vector3.left;
//         }
//         return Vector3.forward;
//     }

//     // Angle from +Z (Unity forward), clockwise seen from above.
//     private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

//     private void ImportAndBuildNodes()
//     {
//         string path = Application.streamingAssetsPath + "/road_data.json";
//         if (!File.Exists(path))
//         {
//             EditorUtility.DisplayDialog("Error", "road_data.json not found in Assets/StreamingAssets!", "OK");
//             return;
//         }

//         GraphData data = JsonUtility.FromJson<GraphData>(File.ReadAllText(path));
//         if (data.nodes == null || data.nodes.Count == 0)
//         {
//             EditorUtility.DisplayDialog("Error", "No intersections found in the JSON!", "OK");
//             return;
//         }

//         Dictionary<int, IntersectionNode> nodeMap = new Dictionary<int, IntersectionNode>(data.nodes.Count);
//         foreach (var n in data.nodes) nodeMap[n.id] = n;

//         Transform oldRoot = GameObject.Find("Imported Intersections")?.transform;
//         if (oldRoot != null) DestroyImmediate(oldRoot.gameObject);

//         GameObject rootParent = new GameObject("Imported Intersections");
//         Undo.RegisterCreatedObjectUndo(rootParent, "Create Import Parent");

//         int c1 = 0, c2 = 0, c3 = 0, c4 = 0;

//         foreach (var node in data.nodes)
//         {
//             GameObject interObj = new GameObject($"Intersection_{node.id}");
//             Undo.RegisterCreatedObjectUndo(interObj, "Create Intersection");
//             interObj.transform.parent = rootParent.transform;
//             interObj.transform.position = new Vector3(node.x * scaleFactor, 0, node.z * scaleFactor);

//             Intersection intersection = interObj.AddComponent<Intersection>();

//             int anchorCount = node.neighbors.Count;
//             GameObject prefabToUse;
//             switch (anchorCount)
//             {
//                 case 4:  prefabToUse = intersection4Prefab; c4++; break;
//                 case 3:  prefabToUse = intersection3Prefab; c3++; break;
//                 case 2:  prefabToUse = intersection2Prefab != null ? intersection2Prefab : intersection3Prefab; c2++; break;
//                 default: prefabToUse = intersection2Prefab != null ? intersection2Prefab : intersection3Prefab; c1++; break;
//             }

//             // Neighbour directions + angles
//             Vector3 myPos = interObj.transform.position;
//             List<Vector3> dirs = new List<Vector3>();
//             List<float> angles = new List<float>();
//             for (int i = 0; i < anchorCount; i++)
//             {
//                 if (nodeMap.TryGetValue(node.neighbors[i], out IntersectionNode nb))
//                 {
//                     Vector3 dir = (new Vector3(nb.x * scaleFactor, 0, nb.z * scaleFactor) - myPos).normalized;
//                     dirs.Add(dir);
//                     angles.Add(YawOf(dir));
//                 }
//             }

//             Quaternion meshRot = ComputeMeshRotation(anchorCount, dirs, angles);

//             GameObject meshObj = (GameObject)PrefabUtility.InstantiatePrefab(prefabToUse, interObj.transform);
//             meshObj.transform.localPosition = Vector3.zero;
//             meshObj.transform.localRotation = meshRot;

//             for (int i = 0; i < anchorCount; i++)
//             {
//                 GameObject anchorObj = new GameObject($"RoadAnchor_{i}");
//                 anchorObj.transform.parent = interObj.transform;
//                 Undo.RegisterCreatedObjectUndo(anchorObj, "Create Anchor");
//                 anchorObj.AddComponent<RoadAnchor>();

//                 if (nodeMap.TryGetValue(node.neighbors[i], out IntersectionNode nb))
//                 {
//                     Vector3 dir = (new Vector3(nb.x * scaleFactor, 0, nb.z * scaleFactor) - myPos).normalized;
//                     if (dir.sqrMagnitude > 0.001f)
//                         anchorObj.transform.localRotation = Quaternion.LookRotation(dir);
//                 }
//             }

//             intersection.Invalidate(false);
//         }

//         string summary = $"Imported {data.nodes.Count} intersections\n\n4-way: {c4}\n3-way: {c3}\n2-way: {c2}\n1-way (dead end): {c1}";
//         EditorUtility.DisplayDialog("Success", summary, "OK");
//         Debug.Log($"[AutoNodeImporter] {summary}");
//     }

//     private Quaternion ComputeMeshRotation(int anchorCount, List<Vector3> dirs, List<float> angles)
//     {
//         if (dirs.Count == 0) return Quaternion.identity;

//         // 4-way: all sides open, snap +Z to first neighbour.
//         if (anchorCount == 4)
//         {
//             Quaternion rot = Quaternion.LookRotation(dirs[0]);
//             if (fineTuneOffset4Way != 0f) rot *= Quaternion.Euler(0, fineTuneOffset4Way, 0);
//             return rot;
//         }

//         // 2-way (and 1-way fallback): map the two open axes onto the neighbours.
//         if (anchorCount <= 2)
//         {
//             Vector3 la = AxisToVec(openAxisA);
//             Vector3 lb = AxisToVec(openAxisB);
//             float yaw;

//             if (dirs.Count == 1)
//             {
//                 yaw = YawOf(dirs[0]) - YawOf(la);
//             }
//             else
//             {
//                 // Try both assignments, keep the one with less conflict,
//                 // then split the residual error evenly between the two mouths.
//                 float yaw1 = SolveYaw(la, lb, dirs[0], dirs[1], out float err1);
//                 float yaw2 = SolveYaw(la, lb, dirs[1], dirs[0], out float err2);
//                 yaw = err1 <= err2 ? yaw1 : yaw2;
//             }

//             return Quaternion.Euler(0, yaw + fineTuneOffset2Way, 0);
//         }

//         // 3-way: face the closed side into the largest angular gap.
//         List<float> sorted = new List<float>(angles);
//         sorted.Sort();
//         float maxGap = 0f; int gapIdx = 0;
//         for (int i = 0; i < sorted.Count; i++)
//         {
//             float nxt = (i + 1 < sorted.Count) ? sorted[i + 1] : sorted[0] + 360f;
//             float gap = nxt - sorted[i];
//             if (gap > maxGap) { maxGap = gap; gapIdx = i; }
//         }
//         float gapCenter = sorted[gapIdx] + maxGap * 0.5f;
//         float yRot = gapCenter + 180f + GetClosedSideOffset() + fineTuneOffset3Way;
//         return Quaternion.Euler(0, yRot, 0);
//     }

//     // Yaw that best maps local open axes (la,lb) onto world dirs (wa,wb).
//     private static float SolveYaw(Vector3 la, Vector3 lb, Vector3 wa, Vector3 wb, out float error)
//     {
//         float yawA = YawOf(wa) - YawOf(la);
//         float yawB = YawOf(wb) - YawOf(lb);
//         float d = Mathf.DeltaAngle(yawA, yawB);
//         error = Mathf.Abs(d);
//         return yawA + d * 0.5f;   // midpoint: symmetric kink on non-90° corners
//     }
// }

// [System.Serializable]
// public class IntersectionNode
// {
//     public int id;
//     public float x;
//     public float z;
//     public List<int> neighbors;
// }

// [System.Serializable]
// public class GraphData
// {
//     public List<IntersectionNode> nodes;
// }
// #endif



#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Barmetler.RoadSystem;

public class AutoNodeImporter : EditorWindow
{
    private float scaleFactor = 0.1f;
    public GameObject intersection2Prefab;
    public GameObject intersection3Prefab;
    public GameObject intersection4Prefab;

    public enum ClosedSideAxis { NegativeZ, PositiveZ, NegativeX, PositiveX }
    public enum LocalAxis { PosZ, NegZ, PosX, NegX }

    [Header("3-Way Prefab")]
    private ClosedSideAxis closedSideAxis = ClosedSideAxis.NegativeZ;
    private float fineTuneOffset3Way = 0f;

    [Header("2-Way Prefab (used for 1-way dead ends only now)")]
    [Tooltip("Local axes of the TWO open mouths of your 2-way prefab.")]
    private LocalAxis openAxisA = LocalAxis.PosZ;
    private LocalAxis openAxisB = LocalAxis.NegZ;
    private float fineTuneOffset2Way = 0f;

    private float fineTuneOffset4Way = 0f;

    [MenuItem("Tools/Traffic & Road System/1. Import Image Nodes")]
    public static void ShowWindow() => GetWindow<AutoNodeImporter>("Import Nodes");

    private void OnGUI()
    {
        GUILayout.Label("Phase 1: Generate Intersections from JSON", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        scaleFactor = EditorGUILayout.FloatField("Unity Scale Factor", scaleFactor);
        intersection2Prefab = (GameObject)EditorGUILayout.ObjectField("2-Way Prefab (dead ends)", intersection2Prefab, typeof(GameObject), false);
        intersection3Prefab = (GameObject)EditorGUILayout.ObjectField("3-Way Prefab", intersection3Prefab, typeof(GameObject), false);
        intersection4Prefab = (GameObject)EditorGUILayout.ObjectField("4-Way Prefab", intersection4Prefab, typeof(GameObject), false);

        EditorGUILayout.Space();
        GUILayout.Label("Rotation Setup", EditorStyles.boldLabel);
        closedSideAxis = (ClosedSideAxis)EditorGUILayout.EnumPopup("3-Way Closed Side", closedSideAxis);
        fineTuneOffset3Way = EditorGUILayout.FloatField("3-Way Fine-Tune (°)", fineTuneOffset3Way);
        openAxisA = (LocalAxis)EditorGUILayout.EnumPopup("2-Way Open Mouth A", openAxisA);
        openAxisB = (LocalAxis)EditorGUILayout.EnumPopup("2-Way Open Mouth B", openAxisB);
        fineTuneOffset2Way = EditorGUILayout.FloatField("2-Way Fine-Tune (°)", fineTuneOffset2Way);
        fineTuneOffset4Way = EditorGUILayout.FloatField("4-Way Fine-Tune (°)", fineTuneOffset4Way);

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "2-way nodes are now invisible WAYPOINTS (no prefab).\n" +
            "Phase 2 bends ONE curved road through them.\n" +
            "1-way dead ends still use the 2-Way prefab.\n" +
            "Ensure FLIP_Z = True in the Python script.",
            MessageType.Info);

        if (GUILayout.Button("Import JSON and Spawn Intersections", GUILayout.Height(40)))
        {
            if (intersection3Prefab == null || intersection4Prefab == null)
            {
                EditorUtility.DisplayDialog("Error", "Assign at least the 3-Way and 4-Way prefabs!", "OK");
                return;
            }
            ImportAndBuildNodes();
        }
    }

    private float GetClosedSideOffset()
    {
        switch (closedSideAxis)
        {
            case ClosedSideAxis.NegativeZ: return 0f;
            case ClosedSideAxis.PositiveZ: return 180f;
            case ClosedSideAxis.PositiveX: return 90f;
            case ClosedSideAxis.NegativeX: return -90f;
            default: return 0f;
        }
    }

    private static Vector3 AxisToVec(LocalAxis a)
    {
        switch (a)
        {
            case LocalAxis.PosZ: return Vector3.forward;
            case LocalAxis.NegZ: return Vector3.back;
            case LocalAxis.PosX: return Vector3.right;
            case LocalAxis.NegX: return Vector3.left;
        }
        return Vector3.forward;
    }

    private static float YawOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

    private void ImportAndBuildNodes()
    {
        string path = Application.streamingAssetsPath + "/road_data.json";
        if (!File.Exists(path))
        {
            EditorUtility.DisplayDialog("Error", "road_data.json not found in Assets/StreamingAssets!", "OK");
            return;
        }

        GraphData data = JsonUtility.FromJson<GraphData>(File.ReadAllText(path));
        if (data.nodes == null || data.nodes.Count == 0)
        {
            EditorUtility.DisplayDialog("Error", "No intersections found in the JSON!", "OK");
            return;
        }

        Dictionary<int, IntersectionNode> nodeMap = new Dictionary<int, IntersectionNode>(data.nodes.Count);
        foreach (var n in data.nodes) nodeMap[n.id] = n;

        Transform oldRoot = GameObject.Find("Imported Intersections")?.transform;
        if (oldRoot != null) DestroyImmediate(oldRoot.gameObject);

        GameObject rootParent = new GameObject("Imported Intersections");
        Undo.RegisterCreatedObjectUndo(rootParent, "Create Import Parent");

        int c1 = 0, c2 = 0, c3 = 0, c4 = 0;

        foreach (var node in data.nodes)
        {
            Vector3 myPos = new Vector3(node.x * scaleFactor, 0, node.z * scaleFactor);
            int anchorCount = node.neighbors.Count;

            // ── 2-WAY: invisible waypoint. Phase 2 curves a road through it. ──
            if (anchorCount == 2)
            {
                GameObject wp = new GameObject($"Waypoint_{node.id}");
                Undo.RegisterCreatedObjectUndo(wp, "Create Waypoint");
                wp.transform.parent = rootParent.transform;
                wp.transform.position = myPos;
                c2++;
                continue;
            }

            // ── 1 / 3 / 4-WAY: real intersection object ──
            GameObject interObj = new GameObject($"Intersection_{node.id}");
            Undo.RegisterCreatedObjectUndo(interObj, "Create Intersection");
            interObj.transform.parent = rootParent.transform;
            interObj.transform.position = myPos;

            Intersection intersection = interObj.AddComponent<Intersection>();

            GameObject prefabToUse;
            switch (anchorCount)
            {
                case 4:  prefabToUse = intersection4Prefab; c4++; break;
                case 3:  prefabToUse = intersection3Prefab; c3++; break;
                default: prefabToUse = intersection2Prefab != null ? intersection2Prefab : intersection3Prefab; c1++; break;
            }

            List<Vector3> dirs = new List<Vector3>();
            List<float> angles = new List<float>();
            for (int i = 0; i < anchorCount; i++)
            {
                if (nodeMap.TryGetValue(node.neighbors[i], out IntersectionNode nb))
                {
                    Vector3 dir = (new Vector3(nb.x * scaleFactor, 0, nb.z * scaleFactor) - myPos).normalized;
                    dirs.Add(dir);
                    angles.Add(YawOf(dir));
                }
            }

            Quaternion meshRot = ComputeMeshRotation(anchorCount, dirs, angles);

            GameObject meshObj = (GameObject)PrefabUtility.InstantiatePrefab(prefabToUse, interObj.transform);
            meshObj.transform.localPosition = Vector3.zero;
            meshObj.transform.localRotation = meshRot;

            for (int i = 0; i < anchorCount; i++)
            {
                // Name encodes the target node id -> Phase 2 matches exactly.
                GameObject anchorObj = new GameObject($"RoadAnchor_{i}_to_{node.neighbors[i]}");
                anchorObj.transform.parent = interObj.transform;
                Undo.RegisterCreatedObjectUndo(anchorObj, "Create Anchor");
                anchorObj.AddComponent<RoadAnchor>();

                if (nodeMap.TryGetValue(node.neighbors[i], out IntersectionNode nb))
                {
                    Vector3 dir = (new Vector3(nb.x * scaleFactor, 0, nb.z * scaleFactor) - myPos).normalized;
                    if (dir.sqrMagnitude > 0.001f)
                        anchorObj.transform.localRotation = Quaternion.LookRotation(dir);
                }
            }

            intersection.Invalidate(false);
        }

        string summary = $"Imported {data.nodes.Count} nodes\n\n4-way: {c4}\n3-way: {c3}\n2-way waypoints (will curve): {c2}\n1-way dead ends: {c1}";
        EditorUtility.DisplayDialog("Success", summary, "OK");
        Debug.Log($"[AutoNodeImporter] {summary}");
    }

    private Quaternion ComputeMeshRotation(int anchorCount, List<Vector3> dirs, List<float> angles)
    {
        if (dirs.Count == 0) return Quaternion.identity;

        if (anchorCount == 4)
        {
            Quaternion rot = Quaternion.LookRotation(dirs[0]);
            if (fineTuneOffset4Way != 0f) rot *= Quaternion.Euler(0, fineTuneOffset4Way, 0);
            return rot;
        }

        if (anchorCount <= 2)
        {
            Vector3 la = AxisToVec(openAxisA);
            Vector3 lb = AxisToVec(openAxisB);
            float yaw;

            if (dirs.Count == 1)
            {
                yaw = YawOf(dirs[0]) - YawOf(la);
            }
            else
            {
                float yaw1 = SolveYaw(la, lb, dirs[0], dirs[1], out float err1);
                float yaw2 = SolveYaw(la, lb, dirs[1], dirs[0], out float err2);
                yaw = err1 <= err2 ? yaw1 : yaw2;
            }

            return Quaternion.Euler(0, yaw + fineTuneOffset2Way, 0);
        }

        List<float> sorted = new List<float>(angles);
        sorted.Sort();
        float maxGap = 0f; int gapIdx = 0;
        for (int i = 0; i < sorted.Count; i++)
        {
            float nxt = (i + 1 < sorted.Count) ? sorted[i + 1] : sorted[0] + 360f;
            float gap = nxt - sorted[i];
            if (gap > maxGap) { maxGap = gap; gapIdx = i; }
        }
        float gapCenter = sorted[gapIdx] + maxGap * 0.5f;
        float yRot = gapCenter + 180f + GetClosedSideOffset() + fineTuneOffset3Way;
        return Quaternion.Euler(0, yRot, 0);
    }

    private static float SolveYaw(Vector3 la, Vector3 lb, Vector3 wa, Vector3 wb, out float error)
    {
        float yawA = YawOf(wa) - YawOf(la);
        float yawB = YawOf(wb) - YawOf(lb);
        float d = Mathf.DeltaAngle(yawA, yawB);
        error = Mathf.Abs(d);
        return yawA + d * 0.5f;
    }
}

[System.Serializable]
public class IntersectionNode
{
    public int id;
    public float x;
    public float z;
    public List<int> neighbors;
}

[System.Serializable]
public class GraphData
{
    public List<IntersectionNode> nodes;
}
#endif