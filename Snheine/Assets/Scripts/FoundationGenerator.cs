using UnityEngine;
using System.Collections.Generic;

public class FoundationGenerator : MonoBehaviour
{
    [Header("Настройки фундамента")]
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

    private GameObject cachedBuilding;
    private List<Vector3> cachedTopPointsLocal;
    private Terrain cachedTerrain;
    private Mesh foundationMesh;
    private MeshFilter meshFilter;
    private GameObject foundationObject;
    private MeshCollider meshCollider;
    private bool isGenerated = false;
    private bool isColliderEnabled = true;

    public void GenerateFoundation(GameObject building)
    {
        cachedBuilding = building;

        List<Vector3> localPoints = GetBoundsPointsLocal(building, boundsShrink);
        if (localPoints.Count < 3)
        {
            Debug.LogError("[FoundationGenerator] Недостаточно точек для фундамента.");
            return;
        }

        List<Vector3> orderedLocalPoints = OrderPointsOnPerimeter(localPoints);
        if (orderedLocalPoints.Count < 3) return;

        cachedTerrain = FindObjectOfType<Terrain>();
        if (cachedTerrain == null)
            Debug.LogWarning("[FoundationGenerator] Террейн не найден. Использую Raycast.");

        if (foundationObject != null)
            DestroyImmediate(foundationObject);

        foundationObject = new GameObject(building.name + "_Foundation");
        foundationObject.transform.SetParent(building.transform);
        foundationObject.transform.localPosition = Vector3.zero;
        foundationObject.transform.localRotation = Quaternion.identity;
        foundationObject.transform.localScale = Vector3.one;

        BuildAndAssignMesh(orderedLocalPoints, out cachedTopPointsLocal);

        meshFilter = foundationObject.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = foundationMesh;

        MeshRenderer mr = foundationObject.AddComponent<MeshRenderer>();
        if (foundationMaterial == null)
        {
            foundationMaterial = new Material(Shader.Find("Standard"));
            foundationMaterial.color = Color.gray;
        }
        mr.material = foundationMaterial;

        if (createCollider)
        {
            meshCollider = foundationObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = foundationMesh;
            meshCollider.convex = convexCollider;
            meshCollider.enabled = true;
            isColliderEnabled = true;
        }

        isGenerated = true;
        Debug.Log("[FoundationGenerator] Фундамент создан.");
    }

    public void RebuildFoundation()
    {
        if (!isGenerated || cachedBuilding == null || foundationObject == null)
        {
            Debug.LogWarning("[FoundationGenerator] Фундамент ещё не создан или объект удалён.");
            return;
        }

        if (cachedTopPointsLocal == null || cachedTopPointsLocal.Count < 3)
            return;

        Transform parent = foundationObject.transform.parent;
        List<Vector3> worldTopPoints = new List<Vector3>();
        foreach (var localPt in cachedTopPointsLocal)
            worldTopPoints.Add(parent.TransformPoint(localPt));

        RebuildMesh(worldTopPoints);

        if (meshCollider != null)
        {
            meshCollider.sharedMesh = foundationMesh;
            meshCollider.convex = convexCollider;
            meshCollider.enabled = isColliderEnabled;
        }

        Debug.Log("[FoundationGenerator] Фундамент перестроен.");
    }

    public void SetColliderEnabled(bool enabled)
    {
        isColliderEnabled = enabled;
        if (meshCollider != null)
            meshCollider.enabled = enabled;
    }

    // ---- Публичные методы для внешней сетки ----

    public Bounds GetWorldBounds()
    {
        if (foundationObject == null)
            return new Bounds(transform.position, Vector3.zero);

        MeshFilter mf = foundationObject.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
            return new Bounds(foundationObject.transform.position, Vector3.zero);

        Bounds lb = mf.sharedMesh.bounds;
        Matrix4x4 m = foundationObject.transform.localToWorldMatrix;
        Vector3 mn = lb.min, mx = lb.max;
        Vector3[] c = new Vector3[8];
        c[0] = m.MultiplyPoint3x4(new Vector3(mn.x, mn.y, mn.z));
        c[1] = m.MultiplyPoint3x4(new Vector3(mx.x, mn.y, mn.z));
        c[2] = m.MultiplyPoint3x4(new Vector3(mn.x, mx.y, mn.z));
        c[3] = m.MultiplyPoint3x4(new Vector3(mx.x, mx.y, mn.z));
        c[4] = m.MultiplyPoint3x4(new Vector3(mn.x, mn.y, mx.z));
        c[5] = m.MultiplyPoint3x4(new Vector3(mx.x, mn.y, mx.z));
        c[6] = m.MultiplyPoint3x4(new Vector3(mn.x, mx.y, mx.z));
        c[7] = m.MultiplyPoint3x4(new Vector3(mx.x, mx.y, mx.z));

        Bounds w = new Bounds(c[0], Vector3.zero);
        for (int i = 1; i < 8; i++) w.Encapsulate(c[i]);
        return w;
    }

    public float GetFoundationTopWorldY()
    {
        Bounds b = GetWorldBounds();
        if (b.size.sqrMagnitude < 0.0001f)
            return foundationObject != null ? foundationObject.transform.position.y : transform.position.y;
        return b.max.y;
    }

    // ---- Построение меша ----

    private void RebuildMesh(List<Vector3> worldTopPoints)
    {
        int pointCount = worldTopPoints.Count;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        float topY = float.MaxValue;
        foreach (var p in worldTopPoints)
            if (p.y < topY) topY = p.y;
        topY += overlapOffset;

        Vector3[] topWorld = new Vector3[pointCount];
        Vector3[] bottomWorld = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            topWorld[i] = new Vector3(worldTopPoints[i].x, topY, worldTopPoints[i].z);
            float groundHeight = GetGroundHeight(worldTopPoints[i]);
            groundHeight += heightOffset;
            float bottomY = Mathf.Clamp(groundHeight, topY - maxDepth, topY);
            bottomWorld[i] = new Vector3(worldTopPoints[i].x, bottomY, worldTopPoints[i].z);
        }

        Vector3[] localTop = new Vector3[pointCount];
        Vector3[] localBottom = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            localTop[i] = foundationObject.transform.InverseTransformPoint(topWorld[i]);
            localBottom[i] = foundationObject.transform.InverseTransformPoint(bottomWorld[i]);
        }

        Vector3 center = Vector3.zero;
        for (int i = 0; i < pointCount; i++)
            center += localTop[i];
        center /= pointCount;

        int startIndex = vertices.Count;
        for (int i = 0; i < pointCount; i++)
        {
            vertices.Add(localTop[i]);
            normals.Add(Vector3.up);
        }
        for (int i = 1; i < pointCount - 1; i++)
        {
            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + i + 1);
            triangles.Add(startIndex + i);
        }

        startIndex = vertices.Count;
        for (int i = 0; i < pointCount; i++)
        {
            vertices.Add(localBottom[i]);
            normals.Add(Vector3.down);
        }
        for (int i = 1; i < pointCount - 1; i++)
        {
            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + i);
            triangles.Add(startIndex + i + 1);
        }

        for (int i = 0; i < pointCount; i++)
        {
            int next = (i + 1) % pointCount;
            Vector3 p0 = localTop[i];
            Vector3 p1 = localBottom[i];
            Vector3 p2 = localBottom[next];
            Vector3 p3 = localTop[next];

            Vector3 edge = p3 - p0;
            Vector3 normal = Vector3.Cross(edge, Vector3.up).normalized;
            if (normal == Vector3.zero) normal = Vector3.forward;

            Vector3 mid = (p0 + p1 + p2 + p3) / 4f;
            if (Vector3.Dot(normal, mid - center) < 0f)
                normal = -normal;

            startIndex = vertices.Count;
            vertices.Add(p0);
            vertices.Add(p1);
            vertices.Add(p2);
            vertices.Add(p3);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);

            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + 2);
            triangles.Add(startIndex + 1);
            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + 3);
            triangles.Add(startIndex + 2);
        }

        if (flipNormals)
        {
            for (int i = 0; i < normals.Count; i++)
                normals[i] = -normals[i];
        }

        Mesh newMesh = new Mesh();
        newMesh.vertices = vertices.ToArray();
        newMesh.normals = normals.ToArray();
        newMesh.triangles = triangles.ToArray();
        newMesh.RecalculateBounds();

        if (foundationMesh != null)
            DestroyImmediate(foundationMesh);
        foundationMesh = newMesh;
        meshFilter.sharedMesh = foundationMesh;
    }

    private void BuildAndAssignMesh(List<Vector3> localTopPoints, out List<Vector3> topPointsLocal)
    {
        int pointCount = localTopPoints.Count;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<int> triangles = new List<int>();

        Transform modelTransform = cachedBuilding.transform;
        Vector3[] worldTop = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
            worldTop[i] = modelTransform.TransformPoint(localTopPoints[i]);

        float topY = float.MaxValue;
        foreach (var p in worldTop)
            if (p.y < topY) topY = p.y;
        topY += overlapOffset;

        Vector3[] topWorld = new Vector3[pointCount];
        Vector3[] bottomWorld = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            topWorld[i] = new Vector3(worldTop[i].x, topY, worldTop[i].z);
            float groundHeight = GetGroundHeight(worldTop[i]);
            groundHeight += heightOffset;
            float bottomY = Mathf.Clamp(groundHeight, topY - maxDepth, topY);
            bottomWorld[i] = new Vector3(worldTop[i].x, bottomY, worldTop[i].z);
        }

        topPointsLocal = new List<Vector3>();
        for (int i = 0; i < pointCount; i++)
            topPointsLocal.Add(foundationObject.transform.InverseTransformPoint(topWorld[i]));

        Vector3[] localTop = new Vector3[pointCount];
        Vector3[] localBottom = new Vector3[pointCount];
        for (int i = 0; i < pointCount; i++)
        {
            localTop[i] = foundationObject.transform.InverseTransformPoint(topWorld[i]);
            localBottom[i] = foundationObject.transform.InverseTransformPoint(bottomWorld[i]);
        }

        Vector3 center = Vector3.zero;
        for (int i = 0; i < pointCount; i++)
            center += localTop[i];
        center /= pointCount;

        int startIndex = vertices.Count;
        for (int i = 0; i < pointCount; i++)
        {
            vertices.Add(localTop[i]);
            normals.Add(Vector3.up);
        }
        for (int i = 1; i < pointCount - 1; i++)
        {
            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + i + 1);
            triangles.Add(startIndex + i);
        }

        startIndex = vertices.Count;
        for (int i = 0; i < pointCount; i++)
        {
            vertices.Add(localBottom[i]);
            normals.Add(Vector3.down);
        }
        for (int i = 1; i < pointCount - 1; i++)
        {
            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + i);
            triangles.Add(startIndex + i + 1);
        }

        for (int i = 0; i < pointCount; i++)
        {
            int next = (i + 1) % pointCount;
            Vector3 p0 = localTop[i];
            Vector3 p1 = localBottom[i];
            Vector3 p2 = localBottom[next];
            Vector3 p3 = localTop[next];

            Vector3 edge = p3 - p0;
            Vector3 normal = Vector3.Cross(edge, Vector3.up).normalized;
            if (normal == Vector3.zero) normal = Vector3.forward;

            Vector3 mid = (p0 + p1 + p2 + p3) / 4f;
            if (Vector3.Dot(normal, mid - center) < 0f)
                normal = -normal;

            startIndex = vertices.Count;
            vertices.Add(p0);
            vertices.Add(p1);
            vertices.Add(p2);
            vertices.Add(p3);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);

            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + 2);
            triangles.Add(startIndex + 1);
            triangles.Add(startIndex + 0);
            triangles.Add(startIndex + 3);
            triangles.Add(startIndex + 2);
        }

        if (flipNormals)
        {
            for (int i = 0; i < normals.Count; i++)
                normals[i] = -normals[i];
        }

        foundationMesh = new Mesh();
        foundationMesh.vertices = vertices.ToArray();
        foundationMesh.normals = normals.ToArray();
        foundationMesh.triangles = triangles.ToArray();
        foundationMesh.RecalculateBounds();
    }

    // ---- Вспомогательные методы ----

    private List<Vector3> GetBoundsPointsLocal(GameObject obj, float shrink)
    {
        Bounds localBounds = GetLocalBounds(obj);
        if (localBounds.size == Vector3.zero)
            return new List<Vector3>();

        Vector3 center = localBounds.center;
        Vector3 size = localBounds.size * (1f - shrink);
        if (size.x < 0.01f) size.x = 0.01f;
        if (size.z < 0.01f) size.z = 0.01f;

        float minX = center.x - size.x / 2;
        float maxX = center.x + size.x / 2;
        float minZ = center.z - size.z / 2;
        float maxZ = center.z + size.z / 2;
        float y = localBounds.min.y;

        List<Vector3> points = new List<Vector3>();
        float perimeter = 2 * (size.x + size.z);
        int segments = Mathf.Max(4, Mathf.CeilToInt(perimeter / resolution));

        for (int i = 0; i < segments; i++)
        {
            float t = (float)i / segments;
            float x, z;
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
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);

        Bounds localBounds = new Bounds();
        bool first = true;
        foreach (var r in renderers)
        {
            Vector3 localCenter = obj.transform.InverseTransformPoint(r.bounds.center);
            Vector3 localSize = obj.transform.InverseTransformVector(r.bounds.size);
            Bounds localB = new Bounds(localCenter, localSize);
            if (first)
            {
                localBounds = localB;
                first = false;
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
        if (useTerrainIfAvailable && cachedTerrain != null && (groundLayer & (1 << cachedTerrain.gameObject.layer)) != 0)
        {
            return cachedTerrain.SampleHeight(new Vector3(worldPos.x, 0, worldPos.z));
        }

        RaycastHit hit;
        if (Physics.Raycast(new Vector3(worldPos.x, 1000, worldPos.z), Vector3.down, out hit, Mathf.Infinity, groundLayer))
        {
            return hit.point.y;
        }
        else
        {
            return worldPos.y;
        }
    }

    private List<Vector3> OrderPointsOnPerimeter(List<Vector3> points)
    {
        if (points.Count < 3) return points;

        Vector3 center = Vector3.zero;
        foreach (var p in points) center += p;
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