using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewRoadPlanner", menuName = "Road Planner/Data")]
public class RoadPlannerData : ScriptableObject
{
    public Texture2D BackgroundImage;

    // The user draws these lines first
    public List<RoadSegment> Segments = new List<RoadSegment>();

    // The tool calculates these from the segments
    public List<RoadNodeData> Nodes = new List<RoadNodeData>();
}

[System.Serializable]
public class RoadSegment
{
    public Vector2 StartPoint;
    public Vector2 EndPoint;
}

[System.Serializable]
public class RoadNodeData
{
    public Vector2 Position;
    public int NeighborCount; // 3 (T-Junction) or 4 (Crossing)
    public List<int> ConnectedNodeIndices = new List<int>();
    public Quaternion Rotation; // Will be calculated automatically
}