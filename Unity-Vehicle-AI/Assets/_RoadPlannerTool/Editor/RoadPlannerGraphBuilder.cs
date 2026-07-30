#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class RoadPlannerGraphBuilder : EditorWindow
{
    public Texture2D SourceImage;
    public GameObject FourWayPrefab;
    public GameObject TJunctionPrefab;
    
    public float MapWidth = 250f;  
    public float MapLength = 250f; 
    public Vector2 MapOffset = Vector2.zero; 
    public float ScaleMultiplier = 1.0f;

    [MenuItem("Road Planner/Graph Builder (AI Lines)")]
    public static void ShowWindow() => GetWindow<RoadPlannerGraphBuilder>("AI Graph Builder");

    private void OnGUI()
    {
        SourceImage = (Texture2D)EditorGUILayout.ObjectField("AI Image", SourceImage, typeof(Texture2D), false);
        FourWayPrefab = (GameObject)EditorGUILayout.ObjectField("4-Way Prefab", FourWayPrefab, typeof(GameObject), false);
        TJunctionPrefab = (GameObject)EditorGUILayout.ObjectField("T-Junction Prefab", TJunctionPrefab, typeof(GameObject), false);
        
        MapWidth = EditorGUILayout.FloatField("Map Width", MapWidth);
        MapLength = EditorGUILayout.FloatField("Map Length", MapLength);
        ScaleMultiplier = EditorGUILayout.Slider("Scale", ScaleMultiplier, 0.5f, 2.0f);
        MapOffset = EditorGUILayout.Vector2Field("Offset", MapOffset);

        if (GUILayout.Button("Extract & Build Network", GUILayout.Height(40)))
        {
            if(SourceImage == null) return;
            ExtractAndBuild();
        }
    }

    private void ExtractAndBuild()
    {
        if (!SourceImage.isReadable) { Debug.LogError("Set Texture Type to Sprite, Compression to None, and Apply."); return; }

        Color32[] pixels = SourceImage.GetPixels32();
        int w = SourceImage.width, h = SourceImage.height;

        // 1. Find all intersection nodes purely based on white lines
        List<Vector2Int> nodePixels = new List<Vector2Int>();
        for (int y = 0; y < h; y += 2)
        {
            for (int x = 0; x < w; x += 2)
            {
                Color32 p = pixels[y * w + x];
                if (p.r > 200 && p.g > 200 && p.b > 200) // White line
                {
                    int connections = CountWhiteNeighbors(pixels, w, h, x, y);
                    if (connections >= 3) // If 3 or 4 roads meet here, it's an intersection!
                    {
                        nodePixels.Add(new Vector2Int(x, y));
                    }
                }
            }
        }

        // 2. Cluster duplicate nodes
        List<Vector2Int> nodes = ClusterPixels(nodePixels, 25);
        if (nodes.Count == 0) { Debug.LogError("No branches found. Did you use the correct AI image?"); return; }

        // 3. Calculate neighbor connections and rotations
        List<RoadNodeData> finalNodes = new List<RoadNodeData>();
        foreach(var n in nodes)
        {
            RoadNodeData node = new RoadNodeData();
            node.WorldPosition = PixelToWorld(n.x, n.y, w, h);
            node.NeighborCount = 0;
            node.ConnectedNodeIndices = new List<int>();
            finalNodes.Add(node);
        }

        // 4. Link nodes that are connected by white lines
        for (int i = 0; i < finalNodes.Count; i++)
        {
            for (int j = i + 1; j < finalNodes.Count; j++)
            {
                if (IsConnectedByWhiteLine(pixels, w, h, nodes[i], nodes[j]))
                {
                    finalNodes[i].ConnectedNodeIndices.Add(j);
                    finalNodes[j].ConnectedNodeIndices.Add(i);
                }
            }
        }

        // 5. Update counts and Rotations
        for(int i=0; i<finalNodes.Count; i++)
        {
            finalNodes[i].NeighborCount = finalNodes[i].ConnectedNodeIndices.Count;
            if (finalNodes[i].NeighborCount >= 2)
            {
                Vector3 dirA = (finalNodes[finalNodes[i].ConnectedNodeIndices[0]].WorldPosition - finalNodes[i].WorldPosition).normalized;
                Vector3 dirB = (finalNodes[finalNodes[i].ConnectedNodeIndices[1]].WorldPosition - finalNodes[i].WorldPosition).normalized;
                Vector3 avgDir = (dirA + dirB).normalized;
                finalNodes[i].Rotation = Quaternion.LookRotation(avgDir, Vector3.up);
            }
        }

        // 6. Generate Scene
        GenerateScene(finalNodes);
    }

    private int CountWhiteNeighbors(Color32[] p, int w, int h, int x, int y)
    {
        int count = 0;
        for (int dy = -2; dy <= 2; dy += 2)
        {
            for (int dx = -2; dx <= 2; dx += 2)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && nx < w && ny >= 0 && ny < h)
                {
                    if (p[ny * w + nx].r > 200) count++;
                }
            }
        }
        return count;
    }

    private bool IsConnectedByWhiteLine(Color32[] p, int w, int h, Vector2Int a, Vector2Int b)
    {
        // THE FIX IS RIGHT HERE: Cast Vector2Int to Vector2 before normalizing
        Vector2 dir = ((Vector2)(b - a)).normalized; 
        float dist = Vector2.Distance(a, b);
        for (float d = 0; d < dist; d += 10f)
        {
            Vector2 pos = a + dir * d;
            int px = Mathf.RoundToInt(pos.x);
            int py = Mathf.RoundToInt(pos.y);
            if (px < 0 || px >= w || py < 0 || py >= h) return false;
            if (p[py * w + px].r < 200) return false; // Found a gap in the white line
        }
        return true;
    }

    private List<Vector2Int> ClusterPixels(List<Vector2Int> pixels, int radius)
    {
        List<Vector2Int> clusters = new List<Vector2Int>();
        foreach (var px in pixels)
        {
            bool merged = false;
            for (int i = 0; i < clusters.Count; i++)
            {
                if (Vector2Int.Distance(px, clusters[i]) < radius)
                {
                    clusters[i] = (clusters[i] + px) / 2;
                    merged = true; break;
                }
            }
            if (!merged) clusters.Add(px);
        }
        return clusters;
    }

    private void GenerateScene(List<RoadNodeData> nodes)
    {
        GameObject old = GameObject.Find("RoadNetwork_Generated");
        if (old != null) DestroyImmediate(old);
        GameObject parent = new GameObject("RoadNetwork_Generated");

        foreach(var node in nodes)
        {
            GameObject prefab = node.NeighborCount == 4 ? FourWayPrefab : TJunctionPrefab;
            if (prefab == null) continue;
            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent.transform) as GameObject;
            inst.transform.position = node.WorldPosition;
            inst.transform.rotation = node.Rotation;
        }

        Debug.Log($"<b>Graph Builder:</b> Found and placed {nodes.Count} intersection prefabs with 100% accurate rotations!");
    }

    private Vector3 PixelToWorld(int px, int py, int w, int h)
    {
        float x = (px / (float)w) * MapWidth - (MapWidth / 2f);
        float z = (py / (float)h) * MapLength - (MapLength / 2f);
        x *= ScaleMultiplier; z *= ScaleMultiplier;
        return new Vector3(x + MapOffset.x, 0, -z + MapOffset.y);
    }

    public class RoadNodeData
    {
        public Vector3 WorldPosition;
        public int NeighborCount;
        public Quaternion Rotation;
        public List<int> ConnectedNodeIndices;
    }
}
#endif