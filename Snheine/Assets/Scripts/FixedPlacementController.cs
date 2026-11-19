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
    public GameObject buildingMenuCanvas;
    public Transform canvasPositionTarget;

    [Header("Настройки отображения меню")]
    public float menuDistance = 2.5f;
    public Vector3 menuOffset = new Vector3(0, 0.3f, 0);

    [Header("Физика и слои")]
    public LayerMask groundLayer = ~0;
    public LayerMask playerLayer = 0; // НОВОЕ: Слой игрока, чтобы здание не цеплялось за тело
    public int buildingLayer = 0;

    [Header("Вращение здания")]
    public float rotationSpeed = 90f;
    [Range(0f, 1f)]
    public float rotationDeadZone = 0.15f;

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

    void Start()
    {
        if (registry == null) Debug.LogError("[FixedPlacementController] registry не назначен!");

        int terrainLayer = GetLayerFromMask(groundLayer);
        if (terrainLayer >= 0) Physics.IgnoreLayerCollision(buildingLayer, terrainLayer, false);
        Physics.IgnoreLayerCollision(buildingLayer, buildingLayer, false);

        // Игнорируем коллизии здания с игроком, чтобы оно не застревало за спиной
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
    }

    void Update()
    {
        if (currentGrabbedRigidbody != null)
        {
            // Предотвращаем засыпание физики, чтобы здание не отставало при поворотах
            currentGrabbedRigidbody.WakeUp();
        }

        if (Input.GetButtonDown(deleteButton) || Input.GetKeyDown(KeyCode.JoystickButton2))
            DeleteGrabbedModel();

        if (Input.GetButtonDown(menuToggleButton) || Input.GetKeyDown(KeyCode.JoystickButton3))
            ToggleMenu();

        RotateGrabbedModel();
    }

    private void RotateGrabbedModel()
    {
        if (currentGrabbedModel == null || currentGrabbedRigidbody == null) return;

        float input = Input.GetAxisRaw("XRI_Right_Primary2DAxis_Horizontal");
        if (Mathf.Abs(input) < rotationDeadZone)
            input = Input.GetAxisRaw("Horizontal");

        if (Mathf.Abs(input) < rotationDeadZone) return;

        float rotationAmount = input * rotationSpeed * Time.deltaTime;

        Quaternion deltaRotation = Quaternion.Euler(0f, rotationAmount, 0f);
        currentGrabbedRigidbody.MoveRotation(currentGrabbedRigidbody.rotation * deltaRotation);
    }

    private void ToggleMenu()
    {
        if (buildingMenuCanvas == null) return;
        if (buildingMenuCanvas.activeSelf) buildingMenuCanvas.SetActive(false);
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
        if (currentGrabbedModel == null) return;

        spawnedModels.Remove(currentGrabbedModel);
        Destroy(currentGrabbedModel);

        currentGrabbedModel = null;
        currentGrabbedRigidbody = null;
    }

    public void SpawnModelAtFixedPoint(int index)
    {
        GameObject prefab = registry.GetPrefab(index);
        if (prefab == null)
        {
            Debug.LogWarning("[FixedPlacementController] Нет префаба для индекса " + index);
            return;
        }

        // Спавним чуть дальше от руки, чтобы здание не появлялось в камере
        Vector3 spawnPosition = handInteractor != null
            ? handInteractor.transform.position + handInteractor.transform.forward * 2f
            : transform.position;
        Quaternion spawnRotation = Quaternion.identity;

        GameObject newModel = Instantiate(prefab, spawnPosition, spawnRotation);
        newModel.SetActive(true);
        spawnedModels.Add(newModel);

        // --- Настройка коллайдеров ---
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

        // --- Настройка Rigidbody ---
        Rigidbody rb = newModel.GetComponent<Rigidbody>();
        if (rb == null) rb = newModel.AddComponent<Rigidbody>();

        rb.useGravity = false;
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        // Защита от проваливания сквозь текстуру при сильных ударах
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.maxDepenetrationVelocity = 2f;

        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // --- Настройка Grab ---
        XRGrabInteractable grab = newModel.GetComponent<XRGrabInteractable>();
        if (grab == null) grab = newModel.AddComponent<XRGrabInteractable>();

        grab.trackRotation = false;
        grab.trackPosition = true;
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.throwOnDetach = false;

        // Фиксированное смещение (1.5 метра). Теперь здание не будет спавниться в вас.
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
            rb.WakeUp(); // Принудительно будим физику

            FoundationGenerator fg = newModel.GetComponent<FoundationGenerator>();
            if (fg != null) fg.SetColliderEnabled(false);
        });

        grab.selectExited.AddListener((args) =>
        {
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
        });

        // --- Настройка фундамента ---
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

        // --- Принудительный захват в руку ---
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