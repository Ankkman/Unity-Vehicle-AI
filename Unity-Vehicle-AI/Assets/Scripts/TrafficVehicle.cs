using UnityEngine;
using System.Collections.Generic;

public class TrafficVehicle : MonoBehaviour
{
    public enum LaneSelection { LeftLane, RightLane }

    [Header("Movement Settings")]
    public float movementSpeed = 15f;
    public float rotationSpeed = 8f;
    public float stoppingDistance = 3f;

    [Header("Lane & Ground Settings")]
    public LaneSelection chosenLane = LaneSelection.RightLane;
    public float laneWidthOffset = 2.5f; // Distance from center yellow line to lane middle
    public LayerMask roadLayer;        // Assign your RoadMesh layer here to snap accurately

    [Header("Crash Prevention")]
    public float detectionRange = 10f; 
    public LayerMask vehicleLayer; 

    [Header("Navigation System")]
    public List<Vector3> currentPathWaypoints = new List<Vector3>();
    
    private int currentTargetIndex = 0;
    private bool isBraking = false;

    void Update()
    {
        if (currentPathWaypoints == null || currentPathWaypoints.Count == 0) return;

        HandleProximityDetection();

        if (!isBraking)
        {
            DriveWithLaneSystem();
        }
    }

    void DriveWithLaneSystem()
    {
        // 1. Get raw node target positions
        Vector3 rawNodePos = currentPathWaypoints[currentTargetIndex];
        Vector3 previousNodePos = (currentTargetIndex == 0) ? transform.position : currentPathWaypoints[currentTargetIndex - 1];

        // 2. Calculate Road Forward Direction to deduce lane shifts
        Vector3 roadForward = (rawNodePos - previousNodePos).normalized;
        if (roadForward == Vector3.zero) roadForward = transform.forward;

        // 3. Shift the waypoint horizontally to create distinct lanes
        Vector3 roadRight = Vector3.Cross(Vector3.up, roadForward).normalized;
        Vector3 laneOffsetVector = (chosenLane == LaneSelection.RightLane) ? (roadRight * laneWidthOffset) : (-roadRight * laneWidthOffset);
        Vector3 targetLanePosition = rawNodePos + laneOffsetVector;

        // 4. Raycast Downward to completely eliminate floating above meshes
        Vector3 rayOrigin = targetLanePosition + (Vector3.up * 10f); // Drop down from 10 meters above node
        RaycastHit roadHit;
        
        if (Physics.Raycast(rayOrigin, Vector3.down, out roadHit, 30f, roadLayer))
        {
            targetLanePosition.y = roadHit.point.y; // Pin target directly onto asphalt mesh surface
        }

        // 5. Move towards the calculated lane position
        transform.position = Vector3.MoveTowards(transform.position, targetLanePosition, movementSpeed * Time.deltaTime);

        // 6. Smoothly Rotate towards the true direction vector
        Vector3 driveDirection = targetLanePosition - transform.position;
        if (driveDirection != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(driveDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        // 7. Track progression index bounds
        if (Vector3.Distance(transform.position, targetLanePosition) < stoppingDistance)
        {
            currentTargetIndex++;
            if (currentTargetIndex >= currentPathWaypoints.Count)
            {
                OnReachedPathEnd();
            }
        }
    }

    void HandleProximityDetection()
    {
        RaycastHit hit;
        Vector3 rayStartPoint = transform.position + (Vector3.up * 0.5f);
        Debug.DrawRay(rayStartPoint, transform.forward * detectionRange, Color.red);
        
        if (Physics.Raycast(rayStartPoint, transform.forward, out hit, detectionRange, vehicleLayer))
        {
            isBraking = true;
            return;
        }
        isBraking = false;
    }

    void OnReachedPathEnd()
    {
        currentTargetIndex = 0; 
        if (currentPathWaypoints.Count > 0)
        {
            transform.position = currentPathWaypoints[0];
        }
    }
}
