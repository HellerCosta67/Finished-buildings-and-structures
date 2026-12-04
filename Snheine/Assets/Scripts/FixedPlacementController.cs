using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class FixedPlacementController : MonoBehaviour
{
    [Header("Настройки")]
    public ModelRegistry registry;

    [Header("Фундамент (шаблон)")]
    public FoundationGenerator foundationTemplate;

    [Header("Управление")]
    public string deleteButton = "XRI_Right_SecondaryButton";
    public string menuToggleButton = "XRI_Left_SecondaryButton";
    public string placeButton = "XRI_Right_PrimaryButton";
    public GameObject buildingMenuCanvas;
    public Transform canvasPositionTarget;

    [Header("Настройки отображения меню")]
    public float menuDistance = 2.5f;
    public Vector3 menuOffset = new Vector3(0, 0.3f, 0);

    [Header("Физика и слои")]
    public LayerMask groundLayer = ~0;
    public LayerMask playerLayer = 0;
    public int buildingLayer = 0;

    [Header("Вращение здания (шаг)")]
    public float rotationStepDegrees = 90f;
    public float rotationStepCooldown = 0.2f;
    [Range(0f, 1f)]
    public float rotationDeadZone = 0.15f;

    [Header("Сетка (превью до размещения)")]
    public bool snapToNeighborGrid = true;
    public float snapRadius = 1f;
    public bool snapRadiusScalesWithBuilding = true;

    [Tooltip("Шаг сетки в метрах. 1 = здание можно ставить каждые 1 м.")]
    public float gridStep = 1f;

    [Tooltip("Дополнительно притягивать к границе фундамента соседа (вплотную + зазор).")]
    public bool alsoSnapToFoundationEdge = true;

    [Tooltip("Зазор при примыкании к границе фундамента.")]
    public float gridGap = 0f;

    [Header("Выравнивание верха фундамента (мягкое)")]
    public bool alignFoundationTop = true;
    public float heightSnapThreshold = 0.4f;

    [Header("Внешний вид призрака")]
    public Color ghostColor = new Color(0.2f, 0.8f, 1f, 0.4f);

    [Header("Внешний вид сетки")]
    public bool showGrid = true;
    public Color gridColor = new Color(0.2f, 0.8f, 1f, 0.6f);
    public float gridLineWidth = 0.02f;
    public int gridLinesEachSide = 4;

    [Header("Непрерывное размещение")]
    public bool continuousPlacement = true;
    public bool inheritLastRotation = true;

    [Header("Редактор зданий")]
    public BuildingEditorManager buildingEditor;

    [Header("Принудительный захват в руку")]
    public XRInteractionManager interactionManager;
    public NearFarInteractor handInteractor;

    private List<GameObject> spawnedModels = new List<GameObject>();

    private GameObject currentGrabbedModel = null;
    private Rigidbody currentGrabbedRigidbody = null;
    private int selectedPrefabIndex = -1;

    private Vector3 originalCanvasScale;
    private Quaternion originalCanvasRotation;

    private GameObject snapGhost;
    private Material ghostMaterial;
    private float lastRotationTime = -10f;

    private GameObject gridRoot;
    private LineRenderer[] gridLines;
    private Material gridMaterial;

    private int lastSpawnedIndex = -1;
    private Quaternion lastSpawnedRotation = Quaternion.identity;
    private Coroutine respawnCoroutine;

    void Start()
    {
        if (registry == null) Debug.LogError("[FixedPlacementController] registry не назначен!");

        int terrainLayer = GetLayerFromMask(groundLayer);
        if (terrainLayer >= 0) Physics.IgnoreLayerCollision(buildingLayer, terrainLayer, false);
        Physics.IgnoreLayerCollision(buildingLayer, buildingLayer, false);

        int pLayer = GetLayerFromMask(playerLayer);
        if (pLayer >= 0) Physics.IgnoreLayerCollision(buildingLayer, pLayer, true);

        if (buildingMenuCanvas != null)
        {
            originalCanvasScale = buildingMenuCanvas.transform.localScale;
            originalCanvasRotation = buildingMenuCanvas.transform.rotation;
            buildingMenuCanvas.SetActive(false);

            Canvas canvas = buildingMenuCanvas.GetComponent<Canvas>();
            if (canvas != null) canvas.renderMode = RenderMode.WorldSpace;
        }

        ghostMaterial = CreateGhostMaterial();
        gridMaterial = CreateGridMaterial();
    }

    void Update()
    {
        if (currentGrabbedRigidbody != null)
        {
            currentGrabbedRigidbody.WakeUp();
            UpdateSnapPreview();
        }
        else
        {
            if (snapGhost != null && snapGhost.activeSelf) snapGhost.SetActive(false);
            if (gridRoot != null && gridRoot.activeSelf) gridRoot.SetActive(false);
        }

        if (Input.GetButtonDown(deleteButton) || Input.GetKeyDown(KeyCode.JoystickButton2))
            DeleteGrabbedModel();

        if (Input.GetButtonDown(menuToggleButton) || Input.GetKeyDown(KeyCode.JoystickButton3))
            ToggleMenu();

        if (Input.GetButtonDown(placeButton) || Input.GetKeyDown(KeyCode.JoystickButton0))
            OnPlaceButtonPressed();

        RotateGrabbedModel();
    }

    private void OnPlaceButtonPressed()
    {
        PlaceSelectedModel();
    }

    private void RotateGrabbedModel()
    {
        if (currentGrabbedModel == null || currentGrabbedRigidbody == null) return;
        if (Time.time - lastRotationTime < rotationStepCooldown) return;

        float input = Input.GetAxisRaw("XRI_Right_Primary2DAxis_Horizontal");
        if (Mathf.Abs(input) < rotationDeadZone)
            input = Input.GetAxisRaw("Horizontal");

        if (Mathf.Abs(input) < rotationDeadZone) return;

        float direction = Mathf.Sign(input);
        Quaternion deltaRotation = Quaternion.Euler(0f, rotationStepDegrees * direction, 0f);
        currentGrabbedRigidbody.MoveRotation(currentGrabbedRigidbody.rotation * deltaRotation);
        lastRotationTime = Time.time;
    }

    private void UpdateSnapPreview()
    {
        if (currentGrabbedModel == null) return;

        FoundationGenerator fg = currentGrabbedModel.GetComponent<FoundationGenerator>();
        if (fg == null) { HidePreview(); return; }

        float extraRadius = snapRadiusScalesWithBuilding ? GetFoundationDiagonal(fg) : 0f;
        FoundationGenerator neighbor = FindNearestPlacedNeighbor(currentGrabbedModel, extraRadius);

        if (neighbor == null) { HidePreview(); return; }

        Vector3 targetPos;
        Quaternion targetRot;
        if (ComputeSnapTarget(currentGrabbedModel, fg, neighbor, out targetPos, out targetRot))
        {
            if (snapGhost != null)
            {
                snapGhost.SetActive(true);
                snapGhost.transform.SetPositionAndRotation(targetPos, targetRot);
            }
            if (showGrid) UpdateGrid(neighbor, fg, targetPos.y);
        }
        else HidePreview();
    }

    private void HidePreview()
    {
        if (snapGhost != null && snapGhost.activeSelf) snapGhost.SetActive(false);
        if (gridRoot != null && gridRoot.activeSelf) gridRoot.SetActive(false);
    }

    private bool ComputeSnapTarget(GameObject model, FoundationGenerator fg, FoundationGenerator neighbor,
        out Vector3 targetPos, out Quaternion targetRot)
    {
        targetPos = model.transform.position;
        targetRot = model.transform.rotation;

        Bounds nb = neighbor.GetWorldBounds();
        Bounds fb = fg.GetWorldBounds();
        if (fb.size.x < 0.001f || fb.size.z < 0.001f) return false;

        float bestDistSq = float.MaxValue;
        Vector3 bestPos = targetPos;

        if (snapToNeighborGrid && gridStep > 0.001f)
        {
            float snappedMinX = nb.min.x + Mathf.Round((fb.min.x - nb.min.x) / gridStep) * gridStep;
            float snappedMinZ = nb.min.z + Mathf.Round((fb.min.z - nb.min.z) / gridStep) * gridStep;

            Vector3 p = targetPos;
            p.x += snappedMinX - fb.min.x;
            p.z += snappedMinZ - fb.min.z;

            float dx = p.x - targetPos.x;
            float dz = p.z - targetPos.z;
            float d = dx * dx + dz * dz;
            if (d < bestDistSq) { bestDistSq = d; bestPos = p; }
        }

        if (alsoSnapToFoundationEdge)
        {
            float stepX = Mathf.Max(0.01f, nb.size.x + gridGap);
            float stepZ = Mathf.Max(0.01f, nb.size.z + gridGap);
            float snappedMinX = nb.min.x + Mathf.Round((fb.min.x - nb.min.x) / stepX) * stepX;
            float snappedMinZ = nb.min.z + Mathf.Round((fb.min.z - nb.min.z) / stepZ) * stepZ;

            Vector3 p = targetPos;
            p.x += snappedMinX - fb.min.x;
            p.z += snappedMinZ - fb.min.z;

            float dx = p.x - targetPos.x;
            float dz = p.z - targetPos.z;
            float d = dx * dx + dz * dz;
            if (d < bestDistSq) { bestDistSq = d; bestPos = p; }
        }

        targetPos = bestPos;

        if (alignFoundationTop)
        {
            float neighborTopY = neighbor.GetFoundationTopWorldY();
            float currentTopY = fg.GetFoundationTopWorldY();
            if (Mathf.Abs(currentTopY - neighborTopY) <= heightSnapThreshold)
                targetPos.y += neighborTopY - currentTopY;
        }

        return true;
    }

    private FoundationGenerator FindNearestPlacedNeighbor(GameObject exclude, float extraRadius)
    {
        FoundationGenerator best = null;
        float bestDist = float.MaxValue;
        Vector3 p = exclude.transform.position;
        float radius = snapRadius + extraRadius;

        foreach (var m in spawnedModels)
        {
            if (m == null || m == exclude) continue;
            FoundationGenerator fg = m.GetComponent<FoundationGenerator>();
            if (fg == null) continue;

            Vector3 q = m.transform.position;
            float dx = p.x - q.x;
            float dz = p.z - q.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= radius && d < bestDist)
            {
                bestDist = d;
                best = fg;
            }
        }
        return best;
    }

    private float GetFoundationDiagonal(FoundationGenerator fg)
    {
        Bounds b = fg.GetWorldBounds();
        if (b.size.sqrMagnitude < 0.0001f) return 0f;
        return Mathf.Max(b.size.x, b.size.z);
    }

    private void UpdateGrid(FoundationGenerator neighbor, FoundationGenerator moving, float targetTopY)
    {
        Bounds nb = neighbor.GetWorldBounds();
        Bounds mb = moving.GetWorldBounds();

        float stepX = (snapToNeighborGrid && gridStep > 0.001f)
            ? gridStep
            : Mathf.Max(0.01f, nb.size.x + gridGap);
        float stepZ = (snapToNeighborGrid && gridStep > 0.001f)
            ? gridStep
            : Mathf.Max(0.01f, nb.size.z + gridGap);

        float originX = nb.min.x;
        float originZ = nb.min.z;

        int side = Mathf.Max(1, gridLinesEachSide);
        int linesX = side + 1 + Mathf.CeilToInt(mb.size.z / stepZ);
        int linesZ = side + 1 + Mathf.CeilToInt(mb.size.x / stepX);
        int total = (linesX + linesZ) * 2;

        EnsureGridCapacity(total);

        float gridY = Mathf.Max(targetTopY, nb.max.y) + 0.02f;

        int idx = 0;
        float xMin = originX - side * stepX;
        float xMax = originX + (side + Mathf.CeilToInt(mb.size.x / stepX) + 1) * stepX;
        float zMin = originZ - side * stepZ;
        float zMax = originZ + (side + Mathf.CeilToInt(mb.size.z / stepZ) + 1) * stepZ;

        for (int i = -side; i <= side + Mathf.CeilToInt(mb.size.x / stepX) + 1; i++)
        {
            float x = originX + i * stepX;
            DrawLine(ref idx, new Vector3(x, gridY, zMin), new Vector3(x, gridY, zMax));
        }
        for (int i = -side; i <= side + Mathf.CeilToInt(mb.size.z / stepZ) + 1; i++)
        {
            float z = originZ + i * stepZ;
            DrawLine(ref idx, new Vector3(xMin, gridY, z), new Vector3(xMax, gridY, z));
        }

        for (int i = idx; i < gridLines.Length; i++)
            if (gridLines[i] != null && gridLines[i].gameObject.activeSelf)
                gridLines[i].gameObject.SetActive(false);

        gridRoot.SetActive(true);
    }

    private void EnsureGridCapacity(int needed)
    {
        if (gridRoot == null)
        {
            gridRoot = new GameObject("PlacementGrid");
            gridRoot.transform.SetParent(transform, false);
            gridMaterial = CreateGridMaterial();
        }

        if (gridLines != null && gridLines.Length >= needed) return;

        if (gridLines != null)
            foreach (var lr in gridLines)
                if (lr != null) Destroy(lr.gameObject);

        gridLines = new LineRenderer[needed];
        for (int i = 0; i < needed; i++)
        {
            GameObject lineObj = new GameObject("GridLine_" + i);
            lineObj.transform.SetParent(gridRoot.transform, false);
            LineRenderer lr = lineObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.material = gridMaterial;
            lr.widthMultiplier = gridLineWidth;
            lr.positionCount = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 0;
            lr.numCornerVertices = 0;
            lr.alignment = LineAlignment.View;
            gridLines[i] = lr;
            lineObj.SetActive(false);
        }
    }

    private void DrawLine(ref int idx, Vector3 a, Vector3 b)
    {
        if (idx >= gridLines.Length) return;
        LineRenderer lr = gridLines[idx];
        if (lr == null) return;

        lr.gameObject.SetActive(true);
        lr.SetPosition(0, a);
        lr.SetPosition(1, b);
        lr.startColor = gridColor;
        lr.endColor = gridColor;
        lr.widthMultiplier = gridLineWidth;
        idx++;
    }

    private void CreateSnapGhost(GameObject source)
    {
        DestroySnapGhost();
        if (ghostMaterial == null) return;

        snapGhost = Instantiate(source, source.transform.position, source.transform.rotation);
        snapGhost.name = source.name + "_SnapGhost";

        var grab = snapGhost.GetComponent<XRGrabInteractable>();
        if (grab != null) Destroy(grab);
        var rb = snapGhost.GetComponent<Rigidbody>();
        if (rb != null) Destroy(rb);
        var fgc = snapGhost.GetComponent<FoundationGenerator>();
        if (fgc != null) fgc.SetColliderEnabled(false);

        foreach (var col in snapGhost.GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        foreach (var r in snapGhost.GetComponentsInChildren<Renderer>(true))
        {
            int n = Mathf.Max(1, r.sharedMaterials.Length);
            var arr = new Material[n];
            for (int i = 0; i < n; i++) arr[i] = ghostMaterial;
            r.sharedMaterials = arr;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        snapGhost.SetActive(false);
    }

    private void DestroySnapGhost()
    {
        if (snapGhost != null) Destroy(snapGhost);
        snapGhost = null;
    }

    private Material CreateGhostMaterial()
    {
        Shader shader = Shader.Find("Unlit/Transparent");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");

        if (shader == null)
        {
            Debug.LogWarning("[FixedPlacementController] Не найден шейдер для призрака.");
            return null;
        }

        var mat = new Material(shader);
        mat.color = ghostColor;

        if (shader.name == "Standard")
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = 3000;
        }
        return mat;
    }

    private Material CreateGridMaterial()
    {
        Shader shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");

        var mat = new Material(shader);
        mat.color = gridColor;
        return mat;
    }

    private void ToggleMenu()
    {
        if (buildingMenuCanvas == null) return;
        if (buildingMenuCanvas.activeSelf) buildingMenuCanvas.SetActive(false);
        else { PositionMenuBeforeCamera(); buildingMenuCanvas.SetActive(true); }
    }

    private void PositionMenuBeforeCamera()
    {
        if (canvasPositionTarget == null)
        {
            if (Camera.main != null) canvasPositionTarget = Camera.main.transform;
            else return;
        }

        Vector3 forward = canvasPositionTarget.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude > 0.001f) forward.Normalize();

        Vector3 position = canvasPositionTarget.position + forward * menuDistance + menuOffset;
        buildingMenuCanvas.transform.position = position;
        buildingMenuCanvas.transform.localScale = originalCanvasScale;

        Vector3 lookDirection = canvasPositionTarget.position - position;
        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            buildingMenuCanvas.transform.rotation = targetRotation * Quaternion.Euler(0f, 180f, 0f);
        }
        else buildingMenuCanvas.transform.rotation = originalCanvasRotation;
    }

    public void CloseMenu()
    {
        if (buildingMenuCanvas != null) buildingMenuCanvas.SetActive(false);
    }

    private void DeleteGrabbedModel()
    {
        if (respawnCoroutine != null)
        {
            StopCoroutine(respawnCoroutine);
            respawnCoroutine = null;
            return;
        }

        if (currentGrabbedModel == null) return;

        GameObject toDelete = currentGrabbedModel;

        spawnedModels.Remove(toDelete);

        if (interactionManager != null && handInteractor != null &&
            handInteractor.interactablesSelected.Count > 0)
        {
            var sel = handInteractor.interactablesSelected[0];
            interactionManager.SelectExit((IXRSelectInteractor)handInteractor, sel);
        }

        DestroySnapGhost();
        HidePreview();
        Destroy(toDelete);
        currentGrabbedModel = null;
        currentGrabbedRigidbody = null;
    }

    private void ScheduleRespawn(int index)
    {
        if (respawnCoroutine != null) StopCoroutine(respawnCoroutine);
        respawnCoroutine = StartCoroutine(RespawnNextFrame(index));
    }

    private IEnumerator RespawnNextFrame(int index)
    {
        yield return null;
        respawnCoroutine = null;
        if (currentGrabbedModel == null && continuousPlacement && lastSpawnedIndex == index)
        {
            SpawnModelAtFixedPoint(index);
        }
    }

    public void SpawnModelAtFixedPoint(int index)
    {
        GameObject prefab = registry.GetPrefab(index);
        if (prefab == null)
        {
            Debug.LogWarning("[FixedPlacementController] Нет префаба для индекса " + index);
            return;
        }

        lastSpawnedIndex = index;

        Vector3 spawnPosition = handInteractor != null
            ? handInteractor.transform.position + handInteractor.transform.forward * 2f
            : transform.position;
        Quaternion spawnRotation = inheritLastRotation ? lastSpawnedRotation : Quaternion.identity;

        GameObject newModel = Instantiate(prefab, spawnPosition, spawnRotation);
        newModel.SetActive(true);
        spawnedModels.Add(newModel);

        Collider[] colliders = newModel.GetComponentsInChildren<Collider>(true);
        bool hasCollider = false;
        foreach (Collider col in colliders)
        {
            col.enabled = true;
            col.isTrigger = false;
            hasCollider = true;
        }
        if (!hasCollider)
        {
            Bounds bounds = GetBounds(newModel);
            BoxCollider boxCollider = newModel.AddComponent<BoxCollider>();
            boxCollider.size = newModel.transform.InverseTransformVector(bounds.size);
            boxCollider.center = newModel.transform.InverseTransformPoint(bounds.center);
            boxCollider.isTrigger = false;
        }

        newModel.layer = buildingLayer;
        foreach (Transform child in newModel.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = buildingLayer;

        Rigidbody rb = newModel.GetComponent<Rigidbody>();
        if (rb == null) rb = newModel.AddComponent<Rigidbody>();

        rb.useGravity = false;
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxDepenetrationVelocity = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        XRGrabInteractable grab = newModel.GetComponent<XRGrabInteractable>();
        if (grab == null) grab = newModel.AddComponent<XRGrabInteractable>();

        grab.trackRotation = false;
        grab.trackPosition = true;
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.throwOnDetach = false;

        GameObject attachObj = new GameObject("GrabAttachPoint");
        attachObj.transform.SetParent(newModel.transform);
        attachObj.transform.localPosition = new Vector3(0, 0, -1.5f);
        grab.attachTransform = attachObj.transform;

        grab.selectEntered.RemoveAllListeners();
        grab.selectExited.RemoveAllListeners();

        grab.selectEntered.AddListener((args) =>
        {
            if (!(args.interactorObject is NearFarInteractor) && !(args.interactorObject is XRDirectInteractor))
            {
                interactionManager.SelectExit(args.interactorObject, grab);
                return;
            }

            currentGrabbedModel = newModel;
            currentGrabbedRigidbody = rb;

            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = false;
            rb.WakeUp();

            FoundationGenerator fg = newModel.GetComponent<FoundationGenerator>();
            if (fg != null) fg.SetColliderEnabled(false);

            CreateSnapGhost(newModel);
            lastRotationTime = -10f;
        });

        grab.selectExited.AddListener((args) =>
        {
            bool wasDeleted = !spawnedModels.Contains(newModel);

            if (wasDeleted)
            {
                if (currentGrabbedModel == newModel)
                {
                    DestroySnapGhost();
                    HidePreview();
                    currentGrabbedModel = null;
                    currentGrabbedRigidbody = null;
                }
                return;
            }

            if (snapGhost != null && snapGhost.activeSelf)
            {
                newModel.transform.position = snapGhost.transform.position;
                newModel.transform.rotation = snapGhost.transform.rotation;
            }
            DestroySnapGhost();
            HidePreview();

            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;

            currentGrabbedModel = null;
            currentGrabbedRigidbody = null;

            FoundationGenerator fg = newModel.GetComponent<FoundationGenerator>();
            if (fg != null)
            {
                fg.SetColliderEnabled(true);
                fg.RebuildFoundation();
            }

            lastSpawnedRotation = newModel.transform.rotation;

            if (continuousPlacement && lastSpawnedIndex >= 0)
                ScheduleRespawn(lastSpawnedIndex);
        });

        FoundationGenerator fgComponent = newModel.GetComponent<FoundationGenerator>();
        if (fgComponent == null)
        {
            fgComponent = newModel.AddComponent<FoundationGenerator>();
            if (foundationTemplate != null)
            {
                fgComponent.foundationMaterial = foundationTemplate.foundationMaterial;
                fgComponent.resolution = foundationTemplate.resolution;
                fgComponent.heightOffset = foundationTemplate.heightOffset;
                fgComponent.maxDepth = foundationTemplate.maxDepth;
                fgComponent.overlapOffset = foundationTemplate.overlapOffset;
                fgComponent.createCollider = foundationTemplate.createCollider;
                fgComponent.convexCollider = foundationTemplate.convexCollider;
                fgComponent.boundsShrink = foundationTemplate.boundsShrink;
                fgComponent.flipNormals = foundationTemplate.flipNormals;
                fgComponent.groundLayer = foundationTemplate.groundLayer;
                fgComponent.useTerrainIfAvailable = foundationTemplate.useTerrainIfAvailable;
            }
            else
            {
                fgComponent.maxDepth = 2f;
                fgComponent.groundLayer = groundLayer;
                fgComponent.useTerrainIfAvailable = false;
                fgComponent.resolution = 0.3f;
                fgComponent.convexCollider = true;
            }
        }

        fgComponent.GenerateFoundation(newModel);

        if (interactionManager != null && handInteractor != null)
        {
            if (handInteractor.interactablesSelected.Count > 0)
            {
                var currentSelection = handInteractor.interactablesSelected[0];
                interactionManager.SelectExit((IXRSelectInteractor)handInteractor, currentSelection);
            }
            interactionManager.SelectEnter((IXRSelectInteractor)handInteractor, (IXRSelectInteractable)grab);
        }
        else
        {
            Debug.LogError("[FixedPlacementController] Не назначены interactionManager или handInteractor!");
        }

        CloseMenu();
    }

    public void SelectModelForPlacement(int index)
    {
        if (registry == null) { Debug.LogError("Registry не назначен!"); return; }

        GameObject prefab = registry.GetPrefab(index);
        if (prefab == null) return;

        selectedPrefabIndex = index;
        Debug.Log("Выбрано здание: " + prefab.name);
    }

    public void PlaceSelectedModel()
    {
        if (selectedPrefabIndex < 0) { Debug.LogWarning("Сначала выберите здание!"); return; }
        int index = selectedPrefabIndex;
        selectedPrefabIndex = -1;
        SpawnModelAtFixedPoint(index);
    }

    public void PlaceSelectedModelContinuous()
    {
        continuousPlacement = true;
        PlaceSelectedModel();
    }

    public void PlaceSelectedModelSingle()
    {
        continuousPlacement = false;
        PlaceSelectedModel();
    }

    public void SetContinuousPlacement(bool value) { continuousPlacement = value; }
    public void ToggleContinuousPlacement() { continuousPlacement = !continuousPlacement; }

    public void EditSelectedModel()
    {
        if (selectedPrefabIndex < 0) return;
        if (buildingEditor == null) return;
        buildingEditor.BeginEdit(selectedPrefabIndex);
    }

    public void PlaceLastSavedModel()
    {
        if (buildingEditor == null || buildingEditor.LastSavedIndex < 0) return;
        SpawnModelAtFixedPoint(buildingEditor.LastSavedIndex);
    }

    private Bounds GetBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    public void ClearAllModels()
    {
        if (respawnCoroutine != null) { StopCoroutine(respawnCoroutine); respawnCoroutine = null; }
        DestroySnapGhost();
        HidePreview();
        foreach (GameObject model in spawnedModels)
            if (model != null) Destroy(model);
        spawnedModels.Clear();
        currentGrabbedModel = null;
        currentGrabbedRigidbody = null;
    }

    private int GetLayerFromMask(LayerMask mask)
    {
        for (int i = 0; i < 32; i++)
            if ((mask & (1 << i)) != 0) return i;
        return -1;
    }
}