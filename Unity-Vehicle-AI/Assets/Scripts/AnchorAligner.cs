using UnityEngine;

[ExecuteInEditMode]
public class AnchorAligner : MonoBehaviour
{
    [Tooltip("Distance from the center of the intersection to the anchors")]
    public float anchorDistance = 5.5f; 

    [Header("Anchor Assignments")]
    [SerializeField] private Transform anchorNorth;
    [SerializeField] private Transform anchorSouth;
    [SerializeField] private Transform anchorEast;
    [SerializeField] private Transform anchorWest;

    void Update()
    {
        if (anchorNorth) anchorNorth.localPosition = new Vector3(0, 0, anchorDistance);
        if (anchorSouth) anchorSouth.localPosition = new Vector3(0, 0, -anchorDistance);
        if (anchorEast)  anchorEast.localPosition  = new Vector3(anchorDistance, 0, 0);
        if (anchorWest)  anchorWest.localPosition  = new Vector3(-anchorDistance, 0, 0);
    }
}
