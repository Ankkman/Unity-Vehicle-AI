#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Barmetler.RoadSystem;
using System.Linq;

public class AutoBuildingPlacerAlongRoads : EditorWindow
{
    [System.Serializable]
    public class Palette { public string name = "Residential"; public List<GameObject> prefabs = new List<GameObject>(); public float weight = 1f; }

    public List<Palette> palettes = new List<Palette> { new Palette() };
    private float scaleFactor = 0.5f; // MUST match Phase 1

    [Header("Layout")]
    public float intersectionClearance = 18f; // leave empty at crossings
    public float roadOffset = 14f; // distance from centerline to building
    public float offsetJitter = 2.5f;
    public float spacing = 18f;
    public float spacingJitter = 4f;
    public float shortRoadDiscard = 22f;
    
    [Header("Both Sides")]
    public bool bothSides = true;
    public bool invertOneSide = false; // use only right side

    [Header("Randomization")]
    public int seed = 12345;
    [Range(0f,1f)] public float density = 0.85f; // 1 = every slot filled
    public Vector2 scaleRange = new Vector2(0.9f, 1.25f);
    public float rotationJitter = 15f;
    public bool faceRoad = true;

    [Header("Avoidance")]
    public float minSeparation = 6f; // no two buildings closer than this
    public LayerMask groundMask = ~0;
    public bool snapToGround = true;

    private GameObject _root;

    [MenuItem("Tools/Traffic & Road System/3. Place Buildings Along Roads")]
    public static void ShowWindow() => GetWindow<AutoBuildingPlacerAlongRoads>("Buildings Along Roads");

    void OnGUI()
    {
        GUILayout.Label("Phase 3: Procedural Buildings Along Roads", EditorStyles.boldLabel);
        scaleFactor = EditorGUILayout.FloatField("Scale Factor - same as Phase 1", scaleFactor);
        EditorGUILayout.Space();

        SerializedObject so = new SerializedObject(this);
        EditorGUILayout.PropertyField(so.FindProperty("palettes"), true);
        so.ApplyModifiedProperties();

        EditorGUILayout.Space();
        GUILayout.Label("Road Sampling", EditorStyles.boldLabel);
        intersectionClearance = EditorGUILayout.FloatField("Intersection Clearance (m)", intersectionClearance);
        roadOffset = EditorGUILayout.FloatField("Offset From Center (m)", roadOffset);
        offsetJitter = EditorGUILayout.FloatField("Offset Jitter (m)", offsetJitter);
        spacing = EditorGUILayout.FloatField("Spacing (m)", spacing);
        spacingJitter = EditorGUILayout.FloatField("Spacing Jitter (m)", spacingJitter);
        shortRoadDiscard = EditorGUILayout.FloatField("Discard Roads < (m)", shortRoadDiscard);
        bothSides = EditorGUILayout.Toggle("Both Sides", bothSides);

        EditorGUILayout.Space();
        GUILayout.Label("Randomization / Scale", EditorStyles.boldLabel);
        seed = EditorGUILayout.IntField("Seed", seed);
        density = EditorGUILayout.Slider("Density", density, 0f, 1f);
        scaleRange = EditorGUILayout.Vector2Field("Scale Range", scaleRange);
        rotationJitter = EditorGUILayout.FloatField("Rotation Jitter", rotationJitter);
        faceRoad = EditorGUILayout.Toggle("Face Road", faceRoad);
        minSeparation = EditorGUILayout.FloatField("Min Separation", minSeparation);
        snapToGround = EditorGUILayout.Toggle("Snap To Ground", snapToGround);
        groundMask = EditorGUILayout.MaskField("Ground Mask", groundMask.value, UnityEditorInternal.InternalEditorUtility.layers);

        EditorGUILayout.Space();
        if (GUILayout.Button("Generate Buildings", GUILayout.Height(40))) Generate();
        if (GUILayout.Button("Clear Buildings", GUILayout.Height(25))) Clear();
    }

    void Clear()
    {
        var old = GameObject.Find("Buildings Along Roads");
        if (old) DestroyImmediate(old);
    }

    struct Sample { public Vector3 pos; public Vector3 tan; public float cumLen; }

    void Generate()
    {
        Random.InitState(seed);
        Clear();

        // road -> its 2 anchors
        var roadToAnchors = new Dictionary<Road, List<RoadAnchor>>();
        var allInters = FindObjectsByType<Intersection>(FindObjectsSortMode.None);
        foreach (var inter in allInters)
        {
            foreach (var a in inter.AnchorPoints)
            {
                if (a == null) continue;
                var r = a.GetConnectedRoad();
                if (r == null) continue;
                if (!roadToAnchors.ContainsKey(r)) roadToAnchors[r] = new List<RoadAnchor>();
                roadToAnchors[r].Add(a);
            }
        }

        _root = new GameObject("Buildings Along Roads");
        var placedPositions = new List<Vector3>();
        int spawned = 0;

        foreach (var kv in roadToAnchors)
        {
            Road road = kv.Key;
            var anchors = kv.Value;
            if (anchors.Count != 2) continue;

            var a0 = anchors[0]; var a1 = anchors[1];
            Vector3 p0 = a0.transform.position;
            Vector3 p3 = a1.transform.position;
            float baseDist = Vector3.Distance(p0, p3);
            if (baseDist < shortRoadDiscard) continue;

            // --- build bezier centerline using anchor forwards ---
            float handleLen = baseDist * 0.35f;
            Vector3 p1 = p0 + a0.transform.forward * handleLen;
            Vector3 p2 = p3 + a1.transform.forward * handleLen; // a1.forward already points to a0

            // dense samples
            int dense = 100;
            var samples = new List<Sample>(dense + 1);
            float cum = 0f;
            Vector3 prev = GetBezier(p0, p1, p2, p3, 0f);
            samples.Add(new Sample { pos = prev, tan = (GetBezier(p0,p1,p2,p3,0.001f)-prev).normalized, cumLen = 0f });
            for (int i = 1; i <= dense; i++)
            {
                float t = i / (float)dense;
                Vector3 pt = GetBezier(p0, p1, p2, p3, t);
                Vector3 tan = GetBezierDeriv(p0, p1, p2, p3, t).normalized;
                cum += Vector3.Distance(prev, pt);
                samples.Add(new Sample { pos = pt, tan = tan, cumLen = cum });
                prev = pt;
            }
            float totalLen = cum;
            if (totalLen < intersectionClearance * 2 + 5f) continue;

            // auto road width if possible
            float autoOffset = roadOffset;
            var gen = road.GetComponent<RoadMeshGenerator>();
            if (gen != null)
            {
                try {
                    // try common field names via reflection
                    var f = gen.GetType().GetField("laneWidth") ?? gen.GetType().GetField("m_laneWidth");
                    if (f != null) { float lw = (float)f.GetValue(gen); autoOffset = Mathf.Max(autoOffset, lw * 2f + 8f); }
                } catch {}
            }

            // sides: +1 and -1
            int[] sides = bothSides ? new int[] { -1, 1 } : new int[] { 1 };
            if (invertOneSide) sides = new int[] { -1 };

            foreach (int side in sides)
            {
                float d = intersectionClearance + Random.Range(0f, spacingJitter);
                // stagger opposite side a bit so buildings aren't exactly mirrored
                if (side == 1 && bothSides) d += spacing * 0.5f;

                while (d < totalLen - intersectionClearance)
                {
                    if (Random.value > density) { d += spacing + Random.Range(-spacingJitter, spacingJitter); continue; }

                    Sample s = GetSampleAtDistance(samples, d);
                    Vector3 tangent = s.tan; tangent.y = 0; tangent.Normalize();
                    if (tangent.sqrMagnitude < 0.001f) tangent = (p3 - p0).normalized;

                    Vector3 perp = Vector3.Cross(Vector3.up, tangent).normalized; // left of road
                    float off = autoOffset + Random.Range(-offsetJitter, offsetJitter);
                    Vector3 worldPos = s.pos + perp * side * off;

                    // separation check
                    bool tooClose = false;
                    for (int i=0;i<placedPositions.Count;i++) if (Vector3.Distance(placedPositions[i], worldPos) < minSeparation) { tooClose = true; break; }
                    if (tooClose) { d += spacing + Random.Range(-spacingJitter, spacingJitter); continue; }

                    if (snapToGround)
                    {
                        RaycastHit hit;
                        if (Physics.Raycast(worldPos + Vector3.up * 200f, Vector3.down, out hit, 500f, groundMask))
                            worldPos.y = hit.point.y;
                    }

                    Quaternion rot;
                    if (faceRoad)
                    {
                        // building looks at road: forward = -perp*side
                        Vector3 look = -perp * side;
                        look.y = 0;
                        rot = Quaternion.LookRotation(look, Vector3.up);
                    }
                    else rot = Quaternion.identity;

                    rot *= Quaternion.Euler(0, Random.Range(-rotationJitter, rotationJitter), 0);

                    // pick prefab
                    var palette = palettes[Random.Range(0, palettes.Count)];
                    if (palette.prefabs.Count == 0) continue;
                    GameObject prefab = palette.prefabs[Random.Range(0, palette.prefabs.Count)];

                    var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _root.transform);
                    go.transform.position = worldPos;
                    go.transform.rotation = rot;
                    float sc = Random.Range(scaleRange.x, scaleRange.y);
                    go.transform.localScale = Vector3.one * sc;
                    placedPositions.Add(worldPos);
                    spawned++;

                    d += spacing + Random.Range(-spacingJitter, spacingJitter);
                }
            }
        }
        Debug.Log($"[Buildings Along Roads] Spawned {spawned} buildings on {roadToAnchors.Count} roads. Clearance={intersectionClearance}m Offset={roadOffset}m Spacing={spacing}m");
    }

    // cubic bezier
    Vector3 GetBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = 1f - t;
        return u*u*u*p0 + 3f*u*u*t*p1 + 3f*u*t*t*p2 + t*t*t*p3;
    }
    Vector3 GetBezierDeriv(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = 1f - t;
        return 3f*u*u*(p1-p0) + 6f*u*t*(p2-p1) + 3f*t*t*(p3-p2);
    }
    Sample GetSampleAtDistance(List<Sample> samples, float dist)
    {
        for (int i=1;i<samples.Count;i++)
            if (samples[i].cumLen >= dist)
            {
                float seg = samples[i].cumLen - samples[i-1].cumLen;
                float lerp = seg > 0.001f ? (dist - samples[i-1].cumLen)/ seg : 0f;
                Vector3 p = Vector3.Lerp(samples[i-1].pos, samples[i].pos, lerp);
                Vector3 t = Vector3.Lerp(samples[i-1].tan, samples[i].tan, lerp).normalized;
                return new Sample { pos = p, tan = t, cumLen = dist };
            }
        return samples[samples.Count-1];
    }
}
#endif