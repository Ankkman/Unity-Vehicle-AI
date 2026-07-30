using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class IntersectionNode
{
    public int id;
    public float x; // X position from image
    public float y; // Y position from image (will be mapped to Unity's Z)
    public List<int> neighbors;
}

[System.Serializable]
public class GraphData
{
    public List<IntersectionNode> nodes;
}