using UnityEngine;
using System.Collections.Generic;

public class SimpleTrafficAI : MonoBehaviour
{
    [Header("Setup")]
    public GameObject roadObject; // Changed to GameObject so you can drag ANYTHING here!
    public bool driveInReverseLane = false;

    [Header("Settings")]
    public float speed = 10f;
    public float laneOffset = 2.0f; // Side-to-side distance from center road mesh

    private int currentWaypointIndex = 0;
    private List<Vector3> pathPoints = new List<Vector3>();

    void Start()
    {
        if (roadObject != null)
        {
            // Dynamically search for any transform/anchor points inside the road layout
            Transform[] allChildren = roadObject.GetComponentsInChildren<Transform>();
            
            foreach (Transform child in allChildren)
            {
                // Filter out the parent object itself, keeping only node anchors
                if (child != roadObject.transform && (child.name.Contains("Anchor") || child.name.Contains("Point") || child.name.Contains("Node")))
                {
                    pathPoints.Add(child.position);
                }
            }

            // Fallback: If no custom named anchors are found, use all direct child transforms
            if (pathPoints.Count == 0)
            {
                foreach (Transform child in roadObject.transform)
                {
                    pathPoints.Add(child.position);
                }
            }
        }
    }

    void Update()
    {
        if (pathPoints == null || pathPoints.Count == 0) return;

        // Determine target position on the path
        Vector3 targetPoint = pathPoints[currentWaypointIndex];

        // Calculate lane offset vector dynamically
        Vector3 roadDirection = (targetPoint - transform.position).normalized;
        Vector3 laneSideVector = Vector3.Cross(roadDirection, Vector3.up);
        
        float offsetSign = driveInReverseLane ? -1f : 1f;
        Vector3 offsetTarget = targetPoint + (laneSideVector * laneOffset * offsetSign);

        // Move the vehicle forward towards the lane target point
        transform.position = Vector3.MoveTowards(transform.position, offsetTarget, speed * Time.deltaTime);
        
        // Rotate smoothly to point in the direction of travel
        if (roadDirection != Vector3.zero)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(roadDirection), Time.deltaTime * 5f);
        }

        // Cycle through nodes to keep looping around continuously
        if (Vector3.Distance(transform.position, offsetTarget) < 2.0f)
        {
            if (driveInReverseLane)
            {
                currentWaypointIndex--;
                if (currentWaypointIndex < 0) currentWaypointIndex = pathPoints.Count - 1;
            }
            else
            {
                currentWaypointIndex++;
                if (currentWaypointIndex >= pathPoints.Count) currentWaypointIndex = 0;
            }
        }
    }
}
