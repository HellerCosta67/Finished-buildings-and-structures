using System.Collections.Generic;
using UnityEngine;

public class FoundationGenerator : MonoBehaviour
{
    [Header("Foundation Settings")]
    public Material foundationMaterial;
    public float resolution = 0.3f;
    public float heightOffset = 0.02f;
    public float maxDepth = 2f;
    public float overlapOffset = 0.02f;
    public bool createCollider = false;
    public bool convexCollider = true;
    public float boundsShrink = 0f;
    public bool flipNormals = false;
    public LayerMask groundLayer = ~0;
    public bool useTerrainIfAvailable = false;

    private GameObject _cachedBuilding;
    private List<Vector3> _cachedTopPointsLocal;
    private Terrain _cachedTerrain;
    private Mesh _foundationMesh;
    private MeshFilter _meshFilter;
    private GameObject _foundationObject;
    private MeshCollider _meshCollider;
    private bool _isGenerated = false;
    private bool _isColliderEnabled = true;

    public void GenerateFoundation(GameObject building)
    {
        _cachedBuilding = building;

        List<Vector3> localPoints = GetBoundsPointsLocal(building, boundsShrink);
        if (localPoints.Count < 3)
        {
            Debug.LogError("[FoundationGenerator] Not enough points to generate foundation.");
            return;
        }

        List<Vector3> orderedLocalPoints = OrderPointsOnPerimeter(localPoints);
        if (orderedLocalPoints.Count < 3)
        {
            return;
        }

        _cachedTerrain = FindObjectOfType<Terrain>();
        if (_cachedTerrain == null)
        {
            Debug.LogWarning("[FoundationGenerator] Terrain not found. Using Raycast.");
        }

        if (_foundationObject != null)
        {
            DestroyImmediate(_foundationObject);
        }

        _foundationObject = new GameObject(building.name + "_Foundation");
        _foundationObject.transform.SetParent(building.transform);
        _foundationObject.transform.localPosition = Vector3.zero;
        _foundationObject.transform.localRotation = Quaternion.identity;
        _foundationObject.transform.localScale = Vector3.one;

        BuildAndAssignMesh(orderedLocalPoints, out _cachedTopPointsLocal);

        _meshFilter = _foundationObject.AddComponent<MeshFilter>();
        _meshFilter.sharedMesh = _foundationMesh;

        MeshRenderer meshRenderer = _foundationObject.AddComponent<MeshRenderer>();
        if (foundationMaterial == null)
        {
            foundationMaterial = new Material(Shader.Find("Standard"));
            foundationMaterial.color = Color.gray;
        }

        meshRenderer.material = foundationMaterial;

        if (createCollider)
        {
            _meshCollider = _foundationObject.AddComponent<MeshCollider>();
            _meshCollider.sharedMesh = _foundationMesh;
            _meshCollider.convex = convexCollider;
            _meshCollider.enabled = true;
            _isColliderEnabled = true;
        }

        _isGenerated = true;
        Debug.Log("[FoundationGenerator] Foundation created.");
    }

    public void RebuildFoundation()
    {
        if (!_isGenerated || _cachedBuilding == null || _foundationObject == null)
        {
            Debug.LogWarning("[FoundationGenerator] Foundation is not generated or target object was destroyed.");
            return;
        }

        if (_cachedTopPointsLocal == null || _cachedTopPointsLocal.Count < 3)
        {
            return;
        }

        Transform parent = _foundationObject.transform.parent;
        List<Vector3> worldTopPoints = new List<Vector3>();
        foreach (Vector3 localPt in _cachedTopPointsLocal)
        {
            worldTopPoints.Add(parent.TransformPoint(localPt));
        }

        RebuildMesh(worldTopPoints);

        if (_meshCollider != null)
        {
            _meshCollider.sharedMesh = _foundationMesh;
            _meshCollider.convex = convexCollider;
            _meshCollider.enabled = _isColliderEnabled;
        }

        Debug.Log("[FoundationGenerator] Foundation rebuilt.");
    }

    public void SetColliderEnabled(bool isEnabled)
    {
        _isColliderEnabled = isEnabled;
        if (_meshCollider != null)
        {
            _meshCollider.enabled = isEnabled;
        }
    }

    // ---- External Grid Methods ----

    public Bounds GetWorldBounds()
    {
        if (_foundationObject == null)
        {
            return new Bounds(transform.position, Vector3.zero);
        }

        MeshFilter mf = _foundationObject.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
        {
            return new Bounds(_foundationObject.transform.position, Vector3.zero);
        }

        Bounds localBounds = mf.sharedMesh.bounds;
        Matrix4x4 matrix = _foundationObject.transform.localToWorldMatrix;
        Vector3 minBound = localBounds.min;
        Vector3 maxBound = localBounds.max;

        Vector3[] corners = new Vector3[8];
        corners[0] = matrix.MultiplyPoint3x4(new Vector3(minBound.x, minBound.y, minBound.z));
        corners[1] = matrix.MultiplyPoint3x4(new Vector3(maxBound.x, minBound.y, minBound.z));
        corners[2] = matrix.MultiplyPoint3x4(new Vector3(minBound.x, maxBound.y, minBound.z));
        corners[3] = matrix.MultiplyPoint3x4(new Vector3(maxBound.x, maxBound.y, minBound.z));
        corners[4] = matrix.MultiplyPoint3x4(new Vector3(minBound.x, minBound.y, maxBound.z));
        corners[5] = matrix.MultiplyPoint3x4(new Vector3(maxBound.x, minBound.y, maxBound.z));
        corners[6] = matrix.MultiplyPoint3x4(new Vector3(minBound.x, maxBound.y, maxBound.z));
        corners[7] = matrix.MultiplyPoint3x4(new Vector3(maxBound.x, maxBound.y, maxBound.z));

        Bounds worldBounds = new Bounds(corners[0], Vector3.zero);
        for (int i = 1; i < 8; i++)
        {
            worldBounds.Encapsulate(corners[i]);
        }

        return worldBounds;
    }

    public float GetFoundationTopWorldY()
    {
        Bounds bounds = GetWorldBounds();
        if (bounds.size.sqrMagnitude < 0.0001f)
        {
            return _foundationObject != null ? _foundationObject.transform.position.y : transform.position.y;
        }

        return bounds.max.y;
    }

    // ---- Mesh Construction ----

    private void RebuildMesh(List<Vector3> worldTopPoints)
    {
        Mesh newMesh = CreateFoundationMesh(worldTopPoints, out _);

        if (_foundationMesh != null)
        {
            DestroyImmediate(_foundationMesh);
        }

        _foundationMesh = newMesh;
        if (_meshFilter != null)
        {
            _meshFilter.sharedMesh = _foundationMesh;
        }
    }

    private void BuildAndAssignMesh(List<Vector3> localTopPoints, out List<Vector3> topPointsLocal)
    {
        int pointCount = localTopPoints.Count;
        Transform modelTransform = _cachedBuilding.transform;
        List<Vector3> worldTopPoints = new List<Vector3>(pointCount);

        for (int i = 0; i < pointCount; i++)
        {
            worldTopPoints.Add(modelTransform.TransformPoint(localTopPoints[i]));
        }

        _foundationMesh = CreateFoundationMesh(worldTopPoints, out topPointsLocal);
    }

    private Mesh CreateFoundationMesh(List<Vector3> worldTopPoints, out List<Vector3> topPointsLocal)
    {
        int pointCount = worldTopPoints.Count;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        float topY = float.MaxValue;
        foreach (Vector3 point in worldTopPoints)
        {
            if (point.y < topY)
            {
                topY = point.y;
            }
        }

        topY += overlapOffset;

        Vector3[] topWorld = new Vector3[pointCount];
        Vector3[] bottomWorld = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            topWorld[i] = new Vector3(worldTopPoints[i].x, topY, worldTopPoints[i].z);
            float groundHeight = GetGroundHeight(worldTopPoints[i]) + heightOffset;
            float bottomY = Mathf.Clamp(groundHeight, topY - maxDepth, topY);
            bottomWorld[i] = new Vector3(worldTopPoints[i].x, bottomY, worldTopPoints[i].z);
        }

        topPointsLocal = new List<Vector3>(pointCount);
        Vector3[] localTop = new Vector3[pointCount];
        Vector3[] localBottom = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            localTop[i] = _foundationObject.transform.InverseTransformPoint(topWorld[i]);
            localBottom[i] = _foundationObject.transform.InverseTransformPoint(bottomWorld[i]);
            topPointsLocal.Add(localTop[i]);
        }

        Vector3 center = Vector3.zero;
        for (int i = 0; i < pointCount; i++)
        {
            center += localTop[i];
        }

        center /= pointCount;

        AddCapGeometry(vertices, normals, triangles, localTop, Vector3.up, true);
        AddCapGeometry(vertices, normals, triangles, localBottom, Vector3.down, false);
        AddSideWallsGeometry(vertices, normals, triangles, localTop, localBottom, center);

        if (flipNormals)
        {
            for (int i = 0; i < normals.Count; i++)
            {
                normals[i] = -normals[i];
            }
        }

        Mesh mesh = new Mesh();
        mesh.vertices = vertices.ToArray();
        mesh.normals = normals.ToArray();
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void AddCapGeometry(
        List<Vector3> vertices,
        List<Vector3> normals,
        List<int> triangles,
        Vector3[] capPoints,
        Vector3 normal,
        bool isTopCap)
    {
        int pointCount = capPoints.Length;
        int startIndex = vertices.Count;

        for (int i = 0; i < pointCount; i++)
        {
            vertices.Add(capPoints[i]);
            normals.Add(normal);
        }

        for (int i = 1; i < pointCount - 1; i++)
        {
            triangles.Add(startIndex);
            if (isTopCap)
            {
                triangles.Add(startIndex + i + 1);
                triangles.Add(startIndex + i);
            }
            else
            {
                triangles.Add(startIndex + i);
                triangles.Add(startIndex + i + 1);
            }
        }
    }

    private void AddSideWallsGeometry(
        List<Vector3> vertices,
        List<Vector3> normals,
        List<int> triangles,
        Vector3[] localTop,
        Vector3[] localBottom,
        Vector3 center)
    {
        int pointCount = localTop.Length;

        for (int i = 0; i < pointCount; i++)
        {
            int next = (i + 1) % pointCount;
            Vector3 p0 = localTop[i];
            Vector3 p1 = localBottom[i];
            Vector3 p2 = localBottom[next];
            Vector3 p3 = localTop[next];

            Vector3 edge = p3 - p0;
            Vector3 wallNormal = Vector3.Cross(edge, Vector3.up).normalized;
            if (wallNormal == Vector3.zero)
            {
                wallNormal = Vector3.forward;
            }

            Vector3 mid = (p0 + p1 + p2 + p3) / 4f;
            if (Vector3.Dot(wallNormal, mid - center) < 0f)
            {
                wallNormal = -wallNormal;
            }

            int startIndex = vertices.Count;
            vertices.Add(p0);
            vertices.Add(p1);
            vertices.Add(p2);
            vertices.Add(p3);

            for (int n = 0; n < 4; n++)
            {
                normals.Add(wallNormal);
            }

            triangles.Add(startIndex);
            triangles.Add(startIndex + 2);
            triangles.Add(startIndex + 1);
            triangles.Add(startIndex);
            triangles.Add(startIndex + 3);
            triangles.Add(startIndex + 2);
        }
    }

    // ---- Helpers ----

    private List<Vector3> GetBoundsPointsLocal(GameObject obj, float shrink)
    {
        Bounds localBounds = GetLocalBounds(obj);
        if (localBounds.size == Vector3.zero)
        {
            return new List<Vector3>();
        }

        Vector3 center = localBounds.center;
        Vector3 size = localBounds.size * (1f - shrink);
        if (size.x < 0.01f)
        {
            size.x = 0.01f;
        }

        if (size.z < 0.01f)
        {
            size.z = 0.01f;
        }

        float minX = center.x - size.x / 2f;
        float maxX = center.x + size.x / 2f;
        float minZ = center.z - size.z / 2f;
        float maxZ = center.z + size.z / 2f;
        float y = localBounds.min.y;

        List<Vector3> points = new List<Vector3>();
        float perimeter = 2f * (size.x + size.z);
        int segments = Mathf.Max(4, Mathf.CeilToInt(perimeter / resolution));

        for (int i = 0; i < segments; i++)
        {
            float t = (float)i / segments;
            float x;
            float z;

            if (t < 0.25f)
            {
                float localT = t / 0.25f;
                x = Mathf.Lerp(minX, maxX, localT);
                z = minZ;
            }
            else if (t < 0.5f)
            {
                float localT = (t - 0.25f) / 0.25f;
                x = maxX;
                z = Mathf.Lerp(minZ, maxZ, localT);
            }
            else if (t < 0.75f)
            {
                float localT = (t - 0.5f) / 0.25f;
                x = Mathf.Lerp(maxX, minX, localT);
                z = maxZ;
            }
            else
            {
                float localT = (t - 0.75f) / 0.25f;
                x = minX;
                z = Mathf.Lerp(maxZ, minZ, localT);
            }

            points.Add(new Vector3(x, y, z));
        }

        return points;
    }

    private Bounds GetLocalBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(Vector3.zero, Vector3.one);
        }

        Bounds localBounds = new Bounds();
        bool isFirst = true;

        foreach (Renderer r in renderers)
        {
            Vector3 localCenter = obj.transform.InverseTransformPoint(r.bounds.center);
            Vector3 localSize = obj.transform.InverseTransformVector(r.bounds.size);
            Bounds localB = new Bounds(localCenter, localSize);

            if (isFirst)
            {
                localBounds = localB;
                isFirst = false;
            }
            else
            {
                localBounds.Encapsulate(localB);
            }
        }

        return localBounds;
    }

    private float GetGroundHeight(Vector3 worldPos)
    {
        if (useTerrainIfAvailable && _cachedTerrain != null && (groundLayer & (1 << _cachedTerrain.gameObject.layer)) != 0)
        {
            return _cachedTerrain.SampleHeight(new Vector3(worldPos.x, 0f, worldPos.z));
        }

        if (Physics.Raycast(new Vector3(worldPos.x, 1000f, worldPos.z), Vector3.down, out RaycastHit hit, Mathf.Infinity, groundLayer))
        {
            return hit.point.y;
        }

        return worldPos.y;
    }

    private List<Vector3> OrderPointsOnPerimeter(List<Vector3> points)
    {
        if (points.Count < 3)
        {
            return points;
        }

        Vector3 center = Vector3.zero;
        foreach (Vector3 point in points)
        {
            center += point;
        }

        center /= points.Count;

        points.Sort((a, b) =>
        {
            float angleA = Mathf.Atan2(a.z - center.z, a.x - center.x);
            float angleB = Mathf.Atan2(b.z - center.z, b.x - center.x);
            return angleA.CompareTo(angleB);
        });

        return points;
    }
}