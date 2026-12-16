using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

public class FixedPlacementController : MonoBehaviour
{
    [Header("Settings")]
    public ModelRegistry registry;

    [Header("Foundation Template")]
    public FoundationGenerator foundationTemplate;

    [Header("Controls")]
    public string deleteButton = "XRI_Right_SecondaryButton";
    public string menuToggleButton = "XRI_Left_SecondaryButton";
    public GameObject buildingMenuCanvas;
    public Transform canvasPositionTarget;

    [Header("Menu Display")]
    public float menuDistance = 2.5f;
    public Vector3 menuOffset = new Vector3(0f, 0.3f, 0f);

    [Header("Physics and Layers")]
    public LayerMask groundLayer = ~0;
    public LayerMask playerLayer = 0;
    public int buildingLayer = 0;

    [Header("Stepped Rotation")]
    public float rotationStepDegrees = 90f;
    public float rotationStepCooldown = 0.2f;
    [Range(0f, 1f)]
    public float rotationDeadZone = 0.15f;

    [Header("Placement Grid")]
    public bool snapToNeighborGrid = true;
    public float snapRadius = 1f;
    public bool snapRadiusScalesWithBuilding = true;

    [Tooltip("Grid step in meters. 1 = building can be placed every 1 m.")]
    public float gridStep = 1f;

    [Tooltip("Also snap to neighbor foundation edge (+ gap).")]
    public bool alsoSnapToFoundationEdge = true;

    [Tooltip("Gap when snapping to a neighbor foundation edge.")]
    public float gridGap = 0f;

    [Header("Foundation Top Alignment")]
    public bool alignFoundationTop = true;
    public float heightSnapThreshold = 0.4f;

    [Header("Grid Appearance")]
    public bool showGrid = true;
    public Color gridColor = new Color(0.2f, 0.8f, 1f, 0.6f);
    public float gridLineWidth = 0.02f;
    public int gridLinesEachSide = 4;

    [Header("Building Editor")]
    public BuildingEditorManager buildingEditor;

    [Header("Forced Hand Grab")]
    public XRInteractionManager interactionManager;
    public NearFarInteractor handInteractor;

    [Header("Запрет телепортации при взятом здании")]
    [Tooltip("Провайдеры телепортации, которые отключаются, пока здание в руке")]
    public TeleportationProvider[] teleportationProviders;

    [Tooltip("Лучи телепортации (XRRayInteractor), которые отключаются, пока здание в руке")]
    public XRRayInteractor[] teleportRayInteractors;

    private readonly List<GameObject> _spawnedModels = new List<GameObject>();

    private GameObject _currentGrabbedModel;
    private Rigidbody _currentGrabbedRigidbody;
    private int _selectedPrefabIndex = -1;

    private Vector3 _originalCanvasScale;
    private Quaternion _originalCanvasRotation;

    private float _lastRotationTime = -10f;

    private GameObject _gridRoot;
    private LineRenderer[] _gridLines;
    private Material _gridMaterial;

    private bool _teleportLocked;
    private bool[] _providerState;
    private bool[] _rayState;

    private void Start()
    {
        if (registry == null)
        {
            Debug.LogError("[FixedPlacementController] Registry is not assigned.");
        }

        ConfigureLayerCollisions();
        InitializeMenuCanvas();
        _gridMaterial = CreateGridMaterial();
    }

    private void Update()
    {
        if (_currentGrabbedRigidbody != null)
        {
            _currentGrabbedRigidbody.WakeUp();
            UpdateSnapPreview();
        }
        else
        {
            HidePreview();
        }

        if (Input.GetButtonDown(deleteButton) || Input.GetKeyDown(KeyCode.JoystickButton2))
        {
            DeleteGrabbedModel();
        }

        if (Input.GetButtonDown(menuToggleButton) || Input.GetKeyDown(KeyCode.JoystickButton3))
        {
            ToggleMenu();
        }

        RotateGrabbedModel();
    }

    // ---------------- Блокировка телепортации ----------------

    private void SetTeleportationEnabled(bool enabled)
    {
        if (enabled && !_teleportLocked) return;
        if (!enabled && _teleportLocked) return;

        _teleportLocked = !enabled;

        if (teleportationProviders != null)
        {
            if (_providerState == null || _providerState.Length != teleportationProviders.Length)
            {
                _providerState = new bool[teleportationProviders.Length];
            }

            for (int i = 0; i < teleportationProviders.Length; i++)
            {
                TeleportationProvider p = teleportationProviders[i];
                if (p == null) continue;

                if (!enabled) { _providerState[i] = p.enabled; p.enabled = false; }
                else p.enabled = _providerState[i];
            }
        }

        if (teleportRayInteractors != null)
        {
            if (_rayState == null || _rayState.Length != teleportRayInteractors.Length)
            {
                _rayState = new bool[teleportRayInteractors.Length];
            }

            for (int i = 0; i < teleportRayInteractors.Length; i++)
            {
                XRRayInteractor ray = teleportRayInteractors[i];
                if (ray == null) continue;

                if (!enabled) { _rayState[i] = ray.enabled; ray.enabled = false; }
                else ray.enabled = _rayState[i];
            }
        }
    }

    // ---------------- Initialization ----------------

    private void ConfigureLayerCollisions()
    {
        int terrainLayer = GetLayerFromMask(groundLayer);
        if (terrainLayer >= 0)
        {
            Physics.IgnoreLayerCollision(buildingLayer, terrainLayer, false);
        }

        Physics.IgnoreLayerCollision(buildingLayer, buildingLayer, false);

        int pLayer = GetLayerFromMask(playerLayer);
        if (pLayer >= 0)
        {
            Physics.IgnoreLayerCollision(buildingLayer, pLayer, true);
        }
    }

    private void InitializeMenuCanvas()
    {
        if (buildingMenuCanvas == null)
        {
            return;
        }

        _originalCanvasScale = buildingMenuCanvas.transform.localScale;
        _originalCanvasRotation = buildingMenuCanvas.transform.rotation;
        buildingMenuCanvas.SetActive(false);

        Canvas canvas = buildingMenuCanvas.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.WorldSpace;
        }
    }

    // ---------------- Stepped Rotation ----------------

    private void RotateGrabbedModel()
    {
        if (_currentGrabbedModel == null || _currentGrabbedRigidbody == null)
        {
            return;
        }

        if (Time.time - _lastRotationTime < rotationStepCooldown)
        {
            return;
        }

        float input = Input.GetAxisRaw("XRI_Right_Primary2DAxis_Horizontal");
        if (Mathf.Abs(input) < rotationDeadZone)
        {
            input = Input.GetAxisRaw("Horizontal");
        }

        if (Mathf.Abs(input) < rotationDeadZone)
        {
            return;
        }

        float direction = Mathf.Sign(input);
        Quaternion deltaRotation = Quaternion.Euler(0f, rotationStepDegrees * direction, 0f);
        _currentGrabbedRigidbody.MoveRotation(_currentGrabbedRigidbody.rotation * deltaRotation);
        _lastRotationTime = Time.time;
    }

    // ---------------- Direct Snapping ----------------

    private void UpdateSnapPreview()
    {
        if (_currentGrabbedModel == null)
        {
            return;
        }

        FoundationGenerator foundation = _currentGrabbedModel.GetComponent<FoundationGenerator>();
        if (foundation == null)
        {
            HidePreview();
            return;
        }

        float extraRadius = snapRadiusScalesWithBuilding ? GetFoundationDiagonal(foundation) : 0f;
        FoundationGenerator neighbor = FindNearestPlacedNeighbor(_currentGrabbedModel, extraRadius);

        if (neighbor == null)
        {
            HidePreview();
            return;
        }

        if (TryComputeSnapTarget(_currentGrabbedModel, foundation, neighbor, out Vector3 targetPos, out Quaternion targetRot))
        {
            _currentGrabbedModel.transform.position = targetPos;
            _currentGrabbedModel.transform.rotation = targetRot;

            if (showGrid)
            {
                UpdateGrid(neighbor, foundation, targetPos.y);
            }
        }
        else
        {
            HidePreview();
        }
    }

    private void HidePreview()
    {
        if (_gridRoot != null && _gridRoot.activeSelf)
        {
            _gridRoot.SetActive(false);
        }
    }

    private bool TryComputeSnapTarget(
        GameObject model,
        FoundationGenerator foundation,
        FoundationGenerator neighbor,
        out Vector3 targetPos,
        out Quaternion targetRot)
    {
        targetPos = model.transform.position;
        targetRot = model.transform.rotation;

        Bounds neighborBounds = neighbor.GetWorldBounds();
        Bounds foundationBounds = foundation.GetWorldBounds();
        if (foundationBounds.size.x < 0.001f || foundationBounds.size.z < 0.001f)
        {
            return false;
        }

        float bestDistSq = float.MaxValue;
        Vector3 bestPos = targetPos;

        if (snapToNeighborGrid && gridStep > 0.001f)
        {
            Vector3 gridCandidate = SnapToStep(targetPos, foundationBounds, neighborBounds, gridStep, gridStep);
            float distSq = GetHorizontalDistanceSq(gridCandidate, targetPos);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestPos = gridCandidate;
            }
        }

        if (alsoSnapToFoundationEdge)
        {
            float stepX = Mathf.Max(0.01f, neighborBounds.size.x + gridGap);
            float stepZ = Mathf.Max(0.01f, neighborBounds.size.z + gridGap);
            Vector3 edgeCandidate = SnapToStep(targetPos, foundationBounds, neighborBounds, stepX, stepZ);
            float distSq = GetHorizontalDistanceSq(edgeCandidate, targetPos);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestPos = edgeCandidate;
            }
        }

        targetPos = bestPos;

        if (alignFoundationTop)
        {
            float neighborTopY = neighbor.GetFoundationTopWorldY();
            float currentTopY = foundation.GetFoundationTopWorldY();
            if (Mathf.Abs(currentTopY - neighborTopY) <= heightSnapThreshold)
            {
                targetPos.y += neighborTopY - currentTopY;
            }
        }

        return true;
    }

    private Vector3 SnapToStep(
        Vector3 currentPos,
        Bounds foundationBounds,
        Bounds neighborBounds,
        float stepX,
        float stepZ)
    {
        float snappedMinX = neighborBounds.min.x + Mathf.Round((foundationBounds.min.x - neighborBounds.min.x) / stepX) * stepX;
        float snappedMinZ = neighborBounds.min.z + Mathf.Round((foundationBounds.min.z - neighborBounds.min.z) / stepZ) * stepZ;

        Vector3 snappedPos = currentPos;
        snappedPos.x += snappedMinX - foundationBounds.min.x;
        snappedPos.z += snappedMinZ - foundationBounds.min.z;
        return snappedPos;
    }

    private float GetHorizontalDistanceSq(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private FoundationGenerator FindNearestPlacedNeighbor(GameObject exclude, float extraRadius)
    {
        FoundationGenerator best = null;
        float bestDist = float.MaxValue;
        Vector3 currentPos = exclude.transform.position;
        float radius = snapRadius + extraRadius;

        foreach (GameObject model in _spawnedModels)
        {
            if (model == null || model == exclude)
            {
                continue;
            }

            FoundationGenerator foundation = model.GetComponent<FoundationGenerator>();
            if (foundation == null)
            {
                continue;
            }

            Vector3 candidatePos = model.transform.position;
            float dx = currentPos.x - candidatePos.x;
            float dz = currentPos.z - candidatePos.z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);

            if (distance <= radius && distance < bestDist)
            {
                bestDist = distance;
                best = foundation;
            }
        }

        return best;
    }

    private float GetFoundationDiagonal(FoundationGenerator foundation)
    {
        Bounds bounds = foundation.GetWorldBounds();
        if (bounds.size.sqrMagnitude < 0.0001f)
        {
            return 0f;
        }

        return Mathf.Max(bounds.size.x, bounds.size.z);
    }

    // ---------------- Visual Grid ----------------

    private void UpdateGrid(FoundationGenerator neighbor, FoundationGenerator moving, float targetTopY)
    {
        Bounds neighborBounds = neighbor.GetWorldBounds();
        Bounds movingBounds = moving.GetWorldBounds();

        float stepX = (snapToNeighborGrid && gridStep > 0.001f)
            ? gridStep
            : Mathf.Max(0.01f, neighborBounds.size.x + gridGap);
        float stepZ = (snapToNeighborGrid && gridStep > 0.001f)
            ? gridStep
            : Mathf.Max(0.01f, neighborBounds.size.z + gridGap);

        float originX = neighborBounds.min.x;
        float originZ = neighborBounds.min.z;

        int side = Mathf.Max(1, gridLinesEachSide);
        int countX = Mathf.CeilToInt(movingBounds.size.x / stepX);
        int countZ = Mathf.CeilToInt(movingBounds.size.z / stepZ);

        int linesAlongZ = side + 1 + countX;
        int linesAlongX = side + 1 + countZ;
        int totalLines = (linesAlongZ + linesAlongX) * 2;

        EnsureGridCapacity(totalLines);

        float gridY = Mathf.Max(targetTopY, neighborBounds.max.y) + 0.02f;
        float xMin = originX - side * stepX;
        float xMax = originX + (side + countX + 1) * stepX;
        float zMin = originZ - side * stepZ;
        float zMax = originZ + (side + countZ + 1) * stepZ;

        int lineIndex = 0;

        for (int i = -side; i <= side + countX + 1; i++)
        {
            float x = originX + i * stepX;
            DrawLine(ref lineIndex, new Vector3(x, gridY, zMin), new Vector3(x, gridY, zMax));
        }

        for (int i = -side; i <= side + countZ + 1; i++)
        {
            float z = originZ + i * stepZ;
            DrawLine(ref lineIndex, new Vector3(xMin, gridY, z), new Vector3(xMax, gridY, z));
        }

        for (int i = lineIndex; i < _gridLines.Length; i++)
        {
            if (_gridLines[i] != null && _gridLines[i].gameObject.activeSelf)
            {
                _gridLines[i].gameObject.SetActive(false);
            }
        }

        _gridRoot.SetActive(true);
    }

    private void EnsureGridCapacity(int needed)
    {
        if (_gridRoot == null)
        {
            _gridRoot = new GameObject("PlacementGrid");
            _gridRoot.transform.SetParent(transform, false);
        }

        if (_gridMaterial == null)
        {
            _gridMaterial = CreateGridMaterial();
        }

        if (_gridLines != null && _gridLines.Length >= needed)
        {
            return;
        }

        if (_gridLines != null)
        {
            foreach (LineRenderer lr in _gridLines)
            {
                if (lr != null)
                {
                    Destroy(lr.gameObject);
                }
            }
        }

        _gridLines = new LineRenderer[needed];
        for (int i = 0; i < needed; i++)
        {
            GameObject lineObj = new GameObject("GridLine_" + i);
            lineObj.transform.SetParent(_gridRoot.transform, false);

            LineRenderer lr = lineObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.material = _gridMaterial;
            lr.widthMultiplier = gridLineWidth;
            lr.positionCount = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.alignment = LineAlignment.View;

            _gridLines[i] = lr;
            lineObj.SetActive(false);
        }
    }

    private void DrawLine(ref int lineIndex, Vector3 start, Vector3 end)
    {
        if (lineIndex >= _gridLines.Length)
        {
            return;
        }

        LineRenderer lr = _gridLines[lineIndex];
        if (lr == null)
        {
            return;
        }

        lr.gameObject.SetActive(true);
        lr.SetPosition(0, start);
        lr.SetPosition(1, end);
        lr.startColor = gridColor;
        lr.endColor = gridColor;
        lr.widthMultiplier = gridLineWidth;
        lineIndex++;
    }

    // ---------------- Menu ----------------

    private void ToggleMenu()
    {
        if (buildingMenuCanvas == null)
        {
            return;
        }

        if (buildingMenuCanvas.activeSelf)
        {
            buildingMenuCanvas.SetActive(false);
        }
        else
        {
            PositionMenuBeforeCamera();
            buildingMenuCanvas.SetActive(true);
        }
    }

    private void PositionMenuBeforeCamera()
    {
        if (canvasPositionTarget == null)
        {
            if (Camera.main != null)
            {
                canvasPositionTarget = Camera.main.transform;
            }
            else
            {
                return;
            }
        }

        Vector3 forward = canvasPositionTarget.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f)
        {
            forward.Normalize();
        }

        Vector3 position = canvasPositionTarget.position + forward * menuDistance + menuOffset;
        buildingMenuCanvas.transform.position = position;
        buildingMenuCanvas.transform.localScale = _originalCanvasScale;

        Vector3 lookDirection = canvasPositionTarget.position - position;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            buildingMenuCanvas.transform.rotation = targetRotation * Quaternion.Euler(0f, 180f, 0f);
        }
        else
        {
            buildingMenuCanvas.transform.rotation = _originalCanvasRotation;
        }
    }

    public void CloseMenu()
    {
        if (buildingMenuCanvas != null)
        {
            buildingMenuCanvas.SetActive(false);
        }
    }

    private void DeleteGrabbedModel()
    {
        if (_currentGrabbedModel == null)
        {
            return;
        }

        HidePreview();
        _spawnedModels.Remove(_currentGrabbedModel);
        Destroy(_currentGrabbedModel);
        _currentGrabbedModel = null;
        _currentGrabbedRigidbody = null;
        SetTeleportationEnabled(true);
    }

    // ---------------- Spawning ----------------

    public void SpawnModelAtFixedPoint(int index)
    {
        GameObject prefab = registry.GetPrefab(index);
        if (prefab == null)
        {
            Debug.LogWarning("[FixedPlacementController] No prefab found for index: " + index);
            return;
        }

        Vector3 spawnPosition = handInteractor != null
            ? handInteractor.transform.position + handInteractor.transform.forward * 2f
            : transform.position;

        GameObject newModel = Instantiate(prefab, spawnPosition, Quaternion.identity);
        newModel.SetActive(true);
        _spawnedModels.Add(newModel);

        ConfigureCollidersAndLayer(newModel);
        Rigidbody rb = ConfigureRigidbody(newModel);
        XRGrabInteractable grab = ConfigureGrabInteractable(newModel, rb);
        FoundationGenerator foundation = ConfigureFoundation(newModel);

        foundation.GenerateFoundation(newModel);
        ForceSelectInHand(grab);
        CloseMenu();
    }

    private void ConfigureCollidersAndLayer(GameObject model)
    {
        Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
        bool hasCollider = false;

        foreach (Collider col in colliders)
        {
            col.enabled = true;
            col.isTrigger = false;
            hasCollider = true;
        }

        if (!hasCollider)
        {
            Bounds bounds = GetBounds(model);
            BoxCollider boxCollider = model.AddComponent<BoxCollider>();
            boxCollider.size = model.transform.InverseTransformVector(bounds.size);
            boxCollider.center = model.transform.InverseTransformPoint(bounds.center);
            boxCollider.isTrigger = false;
        }

        model.layer = buildingLayer;
        foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = buildingLayer;
        }
    }

    private Rigidbody ConfigureRigidbody(GameObject model)
    {
        Rigidbody rb = model.GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = model.AddComponent<Rigidbody>();
        }

        rb.useGravity = false;
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxDepenetrationVelocity = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        return rb;
    }

    private XRGrabInteractable ConfigureGrabInteractable(GameObject model, Rigidbody rb)
    {
        XRGrabInteractable grab = model.GetComponent<XRGrabInteractable>();
        if (grab == null)
        {
            grab = model.AddComponent<XRGrabInteractable>();
        }

        grab.trackRotation = false;
        grab.trackPosition = true;
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.throwOnDetach = false;

        GameObject attachObj = new GameObject("GrabAttachPoint");
        attachObj.transform.SetParent(model.transform);
        attachObj.transform.localPosition = new Vector3(0f, 0f, -1.5f);
        grab.attachTransform = attachObj.transform;

        grab.selectEntered.RemoveAllListeners();
        grab.selectExited.RemoveAllListeners();

        grab.selectEntered.AddListener((args) => HandleSelectEntered(args, model, rb, grab));
        grab.selectExited.AddListener((args) => HandleSelectExited(args, model, rb));

        return grab;
    }

    private void HandleSelectEntered(
        SelectEnterEventArgs args,
        GameObject model,
        Rigidbody rb,
        XRGrabInteractable grab)
    {
        if (!(args.interactorObject is NearFarInteractor) && !(args.interactorObject is XRDirectInteractor))
        {
            interactionManager.SelectExit(args.interactorObject, grab);
            return;
        }

        _currentGrabbedModel = model;
        _currentGrabbedRigidbody = rb;

        SetTeleportationEnabled(false);

        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = false;
        rb.WakeUp();

        FoundationGenerator foundation = model.GetComponent<FoundationGenerator>();
        if (foundation != null)
        {
            foundation.SetColliderEnabled(false);
        }

        _lastRotationTime = -10f;
    }

    private void HandleSelectExited(SelectExitEventArgs args, GameObject model, Rigidbody rb)
    {
        HidePreview();

        rb.velocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;

        _currentGrabbedModel = null;
        _currentGrabbedRigidbody = null;

        SetTeleportationEnabled(true);

        FoundationGenerator foundation = model.GetComponent<FoundationGenerator>();
        if (foundation != null)
        {
            foundation.SetColliderEnabled(true);
            foundation.RebuildFoundation();
        }
    }

    private FoundationGenerator ConfigureFoundation(GameObject model)
    {
        FoundationGenerator foundation = model.GetComponent<FoundationGenerator>();
        if (foundation != null)
        {
            return foundation;
        }

        foundation = model.AddComponent<FoundationGenerator>();
        if (foundationTemplate != null)
        {
            foundation.foundationMaterial = foundationTemplate.foundationMaterial;
            foundation.resolution = foundationTemplate.resolution;
            foundation.heightOffset = foundationTemplate.heightOffset;
            foundation.maxDepth = foundationTemplate.maxDepth;
            foundation.overlapOffset = foundationTemplate.overlapOffset;
            foundation.createCollider = foundationTemplate.createCollider;
            foundation.convexCollider = foundationTemplate.convexCollider;
            foundation.boundsShrink = foundationTemplate.boundsShrink;
            foundation.flipNormals = foundationTemplate.flipNormals;
            foundation.groundLayer = foundationTemplate.groundLayer;
            foundation.useTerrainIfAvailable = foundationTemplate.useTerrainIfAvailable;
        }
        else
        {
            foundation.maxDepth = 2f;
            foundation.groundLayer = groundLayer;
            foundation.useTerrainIfAvailable = false;
            foundation.resolution = 0.3f;
            foundation.convexCollider = true;
        }

        return foundation;
    }

    private void ForceSelectInHand(XRGrabInteractable grab)
    {
        if (interactionManager != null && handInteractor != null)
        {
            if (handInteractor.interactablesSelected.Count > 0)
            {
                IXRSelectInteractable currentSelection = handInteractor.interactablesSelected[0];
                interactionManager.SelectExit((IXRSelectInteractor)handInteractor, currentSelection);
            }

            interactionManager.SelectEnter((IXRSelectInteractor)handInteractor, (IXRSelectInteractable)grab);
        }
        else
        {
            Debug.LogError("[FixedPlacementController] InteractionManager or HandInteractor is not assigned.");
        }
    }

    // ---------------- Selection & Editor ----------------

    public void SelectModelForPlacement(int index)
    {
        if (registry == null)
        {
            Debug.LogError("Registry is not assigned.");
            return;
        }

        GameObject prefab = registry.GetPrefab(index);
        if (prefab == null)
        {
            return;
        }

        _selectedPrefabIndex = index;
        Debug.Log("Selected building: " + prefab.name);
    }

    public void PlaceSelectedModel()
    {
        if (_selectedPrefabIndex < 0)
        {
            Debug.LogWarning("Select a building first.");
            return;
        }

        int index = _selectedPrefabIndex;
        _selectedPrefabIndex = -1;
        SpawnModelAtFixedPoint(index);
    }

    public void EditSelectedModel()
    {
        if (_selectedPrefabIndex < 0)
        {
            return;
        }

        if (buildingEditor == null)
        {
            return;
        }

        buildingEditor.BeginEdit(_selectedPrefabIndex);
    }

    public void PlaceLastSavedModel()
    {
        if (buildingEditor == null || buildingEditor.LastSavedIndex < 0)
        {
            return;
        }

        SpawnModelAtFixedPoint(buildingEditor.LastSavedIndex);
    }

    public void ClearAllModels()
    {
        HidePreview();
        foreach (GameObject model in _spawnedModels)
        {
            if (model != null)
            {
                Destroy(model);
            }
        }

        _spawnedModels.Clear();
        _currentGrabbedModel = null;
        _currentGrabbedRigidbody = null;
        SetTeleportationEnabled(true);
    }

    // ---------------- Helpers ----------------

    private Bounds GetBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(Vector3.zero, Vector3.one);
        }

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers)
        {
            bounds.Encapsulate(r.bounds);
        }

        return bounds;
    }

    private int GetLayerFromMask(LayerMask mask)
    {
        for (int i = 0; i < 32; i++)
        {
            if ((mask & (1 << i)) != 0)
            {
                return i;
            }
        }

        return -1;
    }

    private Material CreateGridMaterial()
    {
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            shader = Shader.Find("Sprites/Default");
        }

        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        Material mat = new Material(shader);
        mat.color = gridColor;
        return mat;
    }
}