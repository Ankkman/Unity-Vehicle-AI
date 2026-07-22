using UnityEngine;
using Barmetler.RoadSystem;
using FCG;
using System.Collections.Generic;
using System.Linq;

public class MaxiRoadIntersectionConnector : MonoBehaviour
{
    private class LaneNode
    {
        public Transform Node;
        public RoadAnchor Anchor;
        public Vector3 Forward;
        public bool IsInner;
    }

    [ContextMenu("Generate Intersection Connections")]
    public void GenerateIntersectionConnections()
    {
        Intersection[] maxiIntersections = FindObjectsOfType<Intersection>();
        Transform generatedParent = transform.Find("Generated_FCG_Nodes");
        
        if (generatedParent == null)
        {
            Debug.LogError("You must run 'Generate Straight Road Nodes' first!");
            return;
        }

        // Clean up old connections to prevent overlapping duplicates
        List<GameObject> toDestroy = new List<GameObject>();
        foreach (Transform child in generatedParent)
            if (child.name.StartsWith("Intersection_Connection_"))
                toDestroy.Add(child.gameObject);
        toDestroy.ForEach(DestroyImmediate);

        foreach (var intersection in maxiIntersections)
        {
            ConnectIntersection(intersection, generatedParent);
        }

        TrafficSystem ts = FindObjectOfType<TrafficSystem>();
        if (ts) ts.UpdateAllWayPoints();

        ForceCustomHandshake();
        
        Debug.Log("LHT Intersection Grid Generated Successfully!");
    }

    private void ConnectIntersection(Intersection intersection, Transform parent)
    {
        GameObject interObj = new GameObject($"Intersection_Connection_{intersection.name}");
        interObj.transform.position = intersection.transform.position;
        interObj.transform.SetParent(parent);

        Vector3 center = intersection.transform.position;
        float searchRadius = 40f; 

        List<LaneNode> incomingLanes = new List<LaneNode>();
        List<LaneNode> outgoingLanes = new List<LaneNode>();

        FCGWaypointsContainer[] allLanes = parent.GetComponentsInChildren<FCGWaypointsContainer>();

        // 1. SPATIAL PROXIMITY MAPPING (Prevents Cross-Map Connections)
        foreach (var lane in allLanes)
        {
            if (lane.waypoints.Count == 0 || lane.name.Contains("Connection_")) continue;

            Transform firstNode = lane.waypoints[0];
            Transform lastNode = lane.waypoints[lane.waypoints.Count - 1];

            float d1 = Vector3.Distance(firstNode.position, center);
            float d2 = Vector3.Distance(lastNode.position, center);

            if (Mathf.Min(d1, d2) > searchRadius) continue; // Ignore nodes at other intersections

            Transform endNode = (d1 < d2) ? firstNode : lastNode;
            
            // Lock the node to its closest physical AnchorPoint
            RoadAnchor closestAnchor = null;
            float minAnchorDist = float.MaxValue;
            foreach (var anchor in intersection.AnchorPoints) 
            {
                float dist = Vector3.Distance(endNode.position, anchor.transform.position);
                if (dist < minAnchorDist) 
                {
                    minAnchorDist = dist;
                    closestAnchor = anchor;
                }
            }

            if (closestAnchor != null && minAnchorDist < 20f)
            {
                Vector3 dirToCenter = (center - endNode.position).normalized;
                bool isIncoming = Vector3.Dot(endNode.forward, dirToCenter) > 0f;

                var laneNode = new LaneNode { Node = endNode, Anchor = closestAnchor, Forward = endNode.forward };
                if (isIncoming) incomingLanes.Add(laneNode);
                else outgoingLanes.Add(laneNode);
            }
        }

        // 2. LHT INNER/OUTER SORTING (Using Physical Distance)
        var inGroups = incomingLanes.GroupBy(l => l.Anchor);
        List<LaneNode> sortedIn = new List<LaneNode>();
        foreach(var group in inGroups) 
        {
            // The lane closer to the Anchor (center) is ALWAYS the Inner lane
            var sorted = group.OrderBy(l => Vector3.Distance(l.Node.position, l.Anchor.transform.position)).ToList();
            if(sorted.Count >= 2) 
            {
                sorted[0].IsInner = true;  // Closer = Inner
                sorted[1].IsInner = false; // Further = Outer
                sortedIn.AddRange(sorted);
            }
        }

        var outGroups = outgoingLanes.GroupBy(l => l.Anchor);
        List<LaneNode> sortedOut = new List<LaneNode>();
        foreach(var group in outGroups) 
        {
            var sorted = group.OrderBy(l => Vector3.Distance(l.Node.position, l.Anchor.transform.position)).ToList();
            if(sorted.Count >= 2) 
            {
                sorted[0].IsInner = true;
                sorted[1].IsInner = false;
                sortedOut.AddRange(sorted);
            }
        }

        // 3. CONNECT BASED ON INDIAN ROAD LOGIC
        foreach (var inNode in sortedIn)
        {
            foreach (var outNode in sortedOut)
            {
                if (inNode.Anchor == outNode.Anchor) continue; // No U-Turns

                float angle = Vector3.SignedAngle(inNode.Forward, outNode.Forward, Vector3.up);
                float absAngle = Mathf.Abs(angle);

                bool isStraight = absAngle < 45f;
                bool isRightTurn = angle >= 45f && angle <= 135f;
                bool isLeftTurn = angle <= -45f && angle >= -135f;

                bool connect = false;
                if (isStraight && inNode.IsInner == outNode.IsInner) connect = true;
                else if (isRightTurn && inNode.IsInner && outNode.IsInner) connect = true;
                else if (isLeftTurn && !inNode.IsInner && !outNode.IsInner) connect = true;

                if (connect)
                {
                    CreateSmoothBezierNodes(interObj.transform, inNode.Node.position, outNode.Node.position, inNode.Forward, outNode.Forward);
                }
            }
        }
    }

    private void CreateSmoothBezierNodes(Transform parent, Vector3 startPos, Vector3 endPos, Vector3 startDir, Vector3 endDir)
    {
        float distance = Vector3.Distance(startPos, endPos);
        if (distance < 2f) return;

        GameObject pathObj = new GameObject("Connection_Path");
        pathObj.transform.SetParent(parent);
        FCGWaypointsContainer pathContainer = pathObj.AddComponent<FCGWaypointsContainer>();
        pathContainer.ResetWay();
        
        pathContainer.oneway = true;
        pathContainer.doubleLine = false;
        pathContainer.width = 0.5f;

        Vector3 p0 = startPos;
        Vector3 p3 = endPos;
        
        // FIX: Raised the minimum clamp value from 3f to 8f. 
        // This forces short inner turns to push their control points further into the intersection,
        // creating a safe, sweeping arc that easily clears the road boundaries.
        float controlLength = Mathf.Clamp(distance * 0.55f, 8f, 25f); 
        
        Vector3 p1 = startPos + startDir * controlLength;
        Vector3 p2 = endPos - endDir * controlLength; 

        // Kept the high-density rails for flawless AI steering precision
        int nodeCount = Mathf.Clamp(Mathf.RoundToInt(distance / 1.5f), 8, 30);
        
        for (int i = 0; i <= nodeCount; i++)
        {
            float t = (float)i / nodeCount;
            Vector3 pos = Mathf.Pow(1 - t, 3) * p0 + 
                          3 * Mathf.Pow(1 - t, 2) * t * p1 + 
                          3 * (1 - t) * Mathf.Pow(t, 2) * p2 + 
                          Mathf.Pow(t, 3) * p3;

            float nextT = Mathf.Min(1f, t + (1f / nodeCount));
            Vector3 nextPos = Mathf.Pow(1 - nextT, 3) * p0 + 
                              3 * Mathf.Pow(1 - nextT, 2) * nextT * p1 + 
                              3 * (1 - nextT) * Mathf.Pow(nextT, 2) * p2 + 
                              Mathf.Pow(nextT, 3) * p3;

            GameObject node = new GameObject("InterNode");
            node.transform.position = pos;
            
            if (i < nodeCount) node.transform.LookAt(nextPos);
            else node.transform.LookAt(p3 + endDir); 
            
            node.transform.SetParent(pathContainer.transform);
        }
        
        pathContainer.GetWaypoints();
    }

    private void ForceCustomHandshake()
    {
        FCGWaypointsContainer[] allLanes = FindObjectsOfType<FCGWaypointsContainer>();
        List<FCGWaypointsContainer> interPaths = new List<FCGWaypointsContainer>();
        List<FCGWaypointsContainer> straightPaths = new List<FCGWaypointsContainer>();

        // 1. Separate our custom intersection curves from the straight roads
        foreach (var lane in allLanes)
        {
            if (lane.waypoints == null || lane.waypoints.Count == 0) continue;
            if (lane.name.Contains("Connection_Path")) interPaths.Add(lane);
            else straightPaths.Add(lane);
        }

        // 2. Link Straight Roads INTO the Intersections
        foreach (var straight in straightPaths)
        {
            Transform endNode = straight.waypoints[straight.waypoints.Count - 1];
            List<FCGWaypointsContainer> nextWays = new List<FCGWaypointsContainer>();
            List<int> nextSides = new List<int>();

            foreach (var interPath in interPaths)
            {
                // If the start of a curve touches the end of this straight road
                if (Vector3.Distance(endNode.position, interPath.waypoints[0].position) < 1f)
                {
                    nextWays.Add(interPath);
                    nextSides.Add(0); // 0 means standard forward entry
                }
            }

            if (nextWays.Count > 0)
            {
                // Forcefully overwrite FCG's broken arrays
                straight.nextWay0 = nextWays.ToArray();
                straight.nextWaySide0 = nextSides.ToArray();
                straight.bloked = false; // Tell the car this lane is safe
            }
        }

        // 3. Link Intersections OUT to the Straight Roads
        foreach (var interPath in interPaths)
        {
            Transform endNode = interPath.waypoints[interPath.waypoints.Count - 1];
            List<FCGWaypointsContainer> nextWays = new List<FCGWaypointsContainer>();
            List<int> nextSides = new List<int>();

            foreach (var straight in straightPaths)
            {
                // If the start of the straight road touches the end of this curve
                if (Vector3.Distance(endNode.position, straight.waypoints[0].position) < 1f)
                {
                    nextWays.Add(straight);
                    nextSides.Add(0);
                }
            }

            if (nextWays.Count > 0)
            {
                interPath.nextWay0 = nextWays.ToArray();
                interPath.nextWaySide0 = nextSides.ToArray();
                interPath.bloked = false;
            }
        }
    }

}