using System.Collections.Generic;
using UnityEngine;

public class ModularBuildingConfig : MonoBehaviour
{
    [Header("Main Building Parts")]
    [Tooltip("Immutable ground floor.")]
    [SerializeField]
    private GameObject baseFloor;

    [Tooltip("Container for additional floor modules.")]
    [SerializeField]
    private Transform floorModulesRoot;

    [Tooltip("Additional floors ordered from bottom to top.")]
    [SerializeField]
    private GameObject[] floorModules;

    [Tooltip("Immutable roof moved vertically. " +
             "In the prefab it should sit above the top module (at MaxFloorCount height).")]
    [SerializeField]
    private Transform roof;

    [Header("Floor Settings")]
    [Tooltip("Height of a single floor in local units.")]
    [Min(0.01f)]
    public float floorHeight = 3f;

    [Tooltip("Local position of the second floor (first module in floorModules).")]
    public Vector3 firstAdditionalFloorPosition = new Vector3(0f, 3f, 0f);

    [Tooltip("Initial floor count (including BaseFloor).")]
    [Min(1)]
    [SerializeField]
    private int initialFloorCount = 1;

    [Header("Finish Settings")]
    [Tooltip("Materials available for this building.")]
    public Material[] availableFinishes;

    [Tooltip("Renderers allowed to change finish material.")]
    public Renderer[] finishRenderers;

    [Tooltip("-1 replaces all material slots. Otherwise replaces only the specified slot.")]
    public int finishMaterialSlot = -1;

    [Tooltip("Initial finish material index.")]
    [SerializeField]
    private int initialFinishIndex = 0;

    [Header("Runtime State (Do Not Edit Manually)")]
    [SerializeField]
    private Vector3 _roofOneFloorPosition;

    [SerializeField]
    private bool _isRoofPositionCaptured;

    public int CurrentFloorCount { get; private set; } = 1;
    public int CurrentFinishIndex { get; private set; } = -1;
    public int MinFloorCount => 1;
    public int MaxFloorCount => 1 + (floorModules == null ? 0 : floorModules.Length);

    public bool CanIncreaseFloors => CurrentFloorCount < MaxFloorCount;
    public bool CanDecreaseFloors => CurrentFloorCount > MinFloorCount;
    public int FinishCount => availableFinishes != null ? availableFinishes.Length : 0;

    private bool _isInitialized;

    private void Awake()
    {
        Initialize();
    }

    private void Initialize()
    {
        if (_isInitialized)
        {
            return;
        }

        _isInitialized = true;

        CaptureRoofOneFloorPosition();

        if (baseFloor != null)
        {
            baseFloor.SetActive(true);
        }

        AttachModulesToRoot();

        ApplyFloorCount(Mathf.Clamp(initialFloorCount, MinFloorCount, MaxFloorCount));

        if (availableFinishes != null &&
            initialFinishIndex >= 0 &&
            initialFinishIndex < availableFinishes.Length &&
            availableFinishes[initialFinishIndex] != null)
        {
            ApplyFinish(initialFinishIndex);
        }
    }

    /// <summary>
    /// Sets the active floor count (including BaseFloor).
    /// </summary>
    public void ApplyFloorCount(int floorCount)
    {
        EnsureInitialized();

        int clampedCount = Mathf.Clamp(floorCount, MinFloorCount, MaxFloorCount);
        CurrentFloorCount = clampedCount;

        if (baseFloor != null)
        {
            baseFloor.SetActive(true);
        }

        UpdateFloorModules(clampedCount);
        UpdateRoofPosition(clampedCount);
    }

    /// <summary>
    /// Applies a finish material by index to configured renderers.
    /// </summary>
    public void ApplyFinish(int finishIndex)
    {
        EnsureInitialized();

        if (availableFinishes == null || finishIndex < 0 || finishIndex >= availableFinishes.Length)
        {
            Debug.LogWarning("[ModularBuildingConfig] Invalid finish index.", this);
            return;
        }

        Material selectedMaterial = availableFinishes[finishIndex];
        if (selectedMaterial == null)
        {
            Debug.LogWarning("[ModularBuildingConfig] Finish material is not assigned.", this);
            return;
        }

        if (finishRenderers == null || finishRenderers.Length == 0)
        {
            Debug.LogWarning("[ModularBuildingConfig] Finish renderers are not assigned.", this);
            return;
        }

        foreach (Renderer target in finishRenderers)
        {
            if (target == null)
            {
                continue;
            }

            ApplyMaterialToRenderer(target, selectedMaterial);
        }

        CurrentFinishIndex = finishIndex;
    }

    // ---------- UI Helpers ----------

    public void IncrementFloors()
    {
        ApplyFloorCount(CurrentFloorCount + 1);
    }

    public void DecrementFloors()
    {
        ApplyFloorCount(CurrentFloorCount - 1);
    }

    public void NextFinish()
    {
        int count = FinishCount;
        if (count == 0)
        {
            return;
        }

        ApplyFinish((CurrentFinishIndex + 1) % count);
    }

    public void PrevFinish()
    {
        int count = FinishCount;
        if (count == 0)
        {
            return;
        }

        ApplyFinish((CurrentFinishIndex - 1 + count) % count);
    }

    // ---------- Collider ----------

    /// <summary>
    /// Rebuilds a single MeshCollider from all active MeshFilter components.
    /// Call before PrepareAsCatalogTemplate() when saving.
    /// </summary>
    public void RebuildCollider()
    {
        MeshCollider existingCollider = GetComponent<MeshCollider>();
        if (existingCollider != null)
        {
            DestroyImmediate(existingCollider);
        }

        Collider[] childColliders = GetComponentsInChildren<Collider>(true);
        foreach (Collider col in childColliders)
        {
            if (col.gameObject != gameObject)
            {
                DestroyImmediate(col);
            }
        }

        List<CombineInstance> combineInstances = CollectActiveMeshInstances();
        if (combineInstances.Count == 0)
        {
            return;
        }

        Mesh combinedMesh = new Mesh
        {
            name = gameObject.name + "_Collider",
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
        };
        combinedMesh.CombineMeshes(combineInstances.ToArray(), true, true);

        MeshCollider newCollider = gameObject.AddComponent<MeshCollider>();
        newCollider.sharedMesh = combinedMesh;
        newCollider.convex = true;
    }

    // ---------- Catalog Export ----------

    /// <summary>
    /// Stores current floor and finish values as initial values for future instantiations.
    /// </summary>
    public void PrepareAsCatalogTemplate()
    {
        EnsureInitialized();

        initialFloorCount = CurrentFloorCount;
        initialFinishIndex = CurrentFinishIndex;
    }

    // ---------- Internal Helpers ----------

    private void EnsureInitialized()
    {
        if (!_isInitialized)
        {
            Initialize();
        }
    }

    private void CaptureRoofOneFloorPosition()
    {
        if (_isRoofPositionCaptured || roof == null)
        {
            return;
        }

        int maxFloors = 1 + (floorModules != null ? floorModules.Length : 0);
        _roofOneFloorPosition = roof.localPosition - Vector3.up * ((maxFloors - 1) * floorHeight);
        _isRoofPositionCaptured = true;
    }

    private void AttachModulesToRoot()
    {
        if (floorModules == null || floorModulesRoot == null)
        {
            return;
        }

        foreach (GameObject module in floorModules)
        {
            if (module != null)
            {
                module.transform.SetParent(floorModulesRoot, false);
            }
        }
    }

    private void UpdateFloorModules(int activeFloorCount)
    {
        if (floorModules == null)
        {
            return;
        }

        for (int i = 0; i < floorModules.Length; i++)
        {
            GameObject module = floorModules[i];
            if (module == null)
            {
                continue;
            }

            if (floorModulesRoot != null && module.transform.parent != floorModulesRoot)
            {
                module.transform.SetParent(floorModulesRoot, false);
            }

            module.transform.localPosition = firstAdditionalFloorPosition + Vector3.up * (i * floorHeight);
            module.SetActive(i < activeFloorCount - 1);
        }
    }

    private void UpdateRoofPosition(int activeFloorCount)
    {
        if (roof == null)
        {
            return;
        }

        CaptureRoofOneFloorPosition();
        roof.localPosition = _roofOneFloorPosition + Vector3.up * ((activeFloorCount - 1) * floorHeight);
        roof.gameObject.SetActive(true);
    }

    private void ApplyMaterialToRenderer(Renderer target, Material selectedMaterial)
    {
        Material[] materials = target.sharedMaterials;

        if (finishMaterialSlot == -1)
        {
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i] = selectedMaterial;
            }
        }
        else if (finishMaterialSlot >= 0 && finishMaterialSlot < materials.Length)
        {
            materials[finishMaterialSlot] = selectedMaterial;
        }
        else
        {
            Debug.LogWarning(
                "[ModularBuildingConfig] Finish material slot index is out of range on " + target.name,
                target);
            return;
        }

        target.sharedMaterials = materials;
    }

    private List<CombineInstance> CollectActiveMeshInstances()
    {
        MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);
        List<CombineInstance> instances = new List<CombineInstance>();

        foreach (MeshFilter filter in filters)
        {
            if (filter.sharedMesh == null || !filter.gameObject.activeInHierarchy)
            {
                continue;
            }

            instances.Add(new CombineInstance
            {
                mesh = filter.sharedMesh,
                transform = transform.worldToLocalMatrix * filter.transform.localToWorldMatrix
            });
        }

        return instances;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying || !_isInitialized)
        {
            return;
        }

        ApplyFloorCount(CurrentFloorCount);
    }
#endif
}