#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

public class ImageIntersectionSpawner : EditorWindow
{
    private Texture2D mapData;
    private GameObject referencePlane;
    private GameObject prefab4Way;
    private GameObject prefab3Way;

    [MenuItem("Tools/Traffic & Road System/1. Spawn City from Image")]
    public static void ShowWindow()
    {
        GetWindow<ImageIntersectionSpawner>("Image City Spawner");
    }

    private void OnGUI()
    {
        GUILayout.Label("Texture-Based Intersection Spawner", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        mapData = (Texture2D)EditorGUILayout.ObjectField("Data Map (PNG)", mapData, typeof(Texture2D), false);
        referencePlane = (GameObject)EditorGUILayout.ObjectField("Map Reference Plane", referencePlane, typeof(GameObject), true);
        
        EditorGUILayout.Space();
        prefab4Way = (GameObject)EditorGUILayout.ObjectField("4-Way Prefab", prefab4Way, typeof(GameObject), false);
        prefab3Way = (GameObject)EditorGUILayout.ObjectField("3-Way Prefab", prefab3Way, typeof(GameObject), false);

        EditorGUILayout.Space();

        if (GUILayout.Button("Read Image & Spawn Intersections", GUILayout.Height(40)))
        {
            if (mapData == null || referencePlane == null || prefab4Way == null || prefab3Way == null)
            {
                EditorUtility.DisplayDialog("Error", "Please assign all fields!", "OK");
                return;
            }
            SpawnFromImage();
        }
    }

    private void SpawnFromImage()
    {
        GameObject roadSystem = GameObject.Find("RoadSystem") ?? new GameObject("RoadSystem");
        int count4 = 0;
        int count3 = 0;

        // Get the physical size and position of your Unity Plane
        Bounds planeBounds = referencePlane.GetComponent<MeshRenderer>().bounds;
        Vector3 planeMin = planeBounds.min;
        Vector3 planeMax = planeBounds.max;

        for (int x = 0; x < mapData.width; x++)
        {
            for (int y = 0; y < mapData.height; y++)
            {
                Color pixelColor = mapData.GetPixel(x, y);

                // Check for Pure Red (4-Way) or Pure Green (3-Way)
                bool is4Way = (pixelColor.r > 0.9f && pixelColor.g < 0.1f && pixelColor.b < 0.1f);
                bool is3Way = (pixelColor.r < 0.1f && pixelColor.g > 0.9f && pixelColor.b < 0.1f);

                if (is4Way || is3Way)
                {
                    // Map the 2D pixel coordinate to the 3D Plane coordinate
                    float normalizedX = (float)x / mapData.width;
                    float normalizedY = (float)y / mapData.height;

                    float worldX = Mathf.Lerp(planeMin.x, planeMax.x, normalizedX);
                    float worldZ = Mathf.Lerp(planeMin.z, planeMax.z, normalizedY);
                    
                    Vector3 spawnPos = new Vector3(worldX, planeBounds.center.y, worldZ);

                    GameObject prefabToSpawn = is4Way ? prefab4Way : prefab3Way;
                    GameObject newIntersection = (GameObject)PrefabUtility.InstantiatePrefab(prefabToSpawn, roadSystem.transform);
                    
                    newIntersection.transform.position = spawnPos;
                    Undo.RegisterCreatedObjectUndo(newIntersection, "Spawn Intersection from Image");

                    if (is4Way) count4++;
                    if (is3Way) count3++;
                }
            }
        }

        Debug.Log($"<b>Image Spawner:</b> Instant success. Spawned {count4} 4-Ways and {count3} 3-Ways.");
    }
}
#endif