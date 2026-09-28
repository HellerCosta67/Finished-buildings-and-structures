using UnityEngine;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class FixedPlacementController : MonoBehaviour
{
    [Header("Настройки")]
    public ModelRegistry registry;
    public Transform spawnPoint;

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
    public int buildingLayer = 0;
    public float buildingMass = 10f;

    private List<GameObject> spawnedModels = new List<GameObject>();
    private GameObject currentGrabbedModel = null;
    private Vector3 originalCanvasScale;
    private Quaternion originalCanvasRotation;

    void Start()
    {
        if (spawnPoint == null)
            Debug.LogError("[FixedPlacementController] spawnPoint не назначен!");
        if (registry == null)
            Debug.LogError("[FixedPlacementController] registry не назначен!");

        int terrainLayer = GetLayerFromMask(groundLayer);
        if (terrainLayer >= 0)
        {
            Physics.IgnoreLayerCollision(buildingLayer, terrainLayer, false);
            Debug.Log($"[FixedPlacementController] Разрешены столкновения между слоем {buildingLayer} (здания) и {terrainLayer} (террейн)");
        }
        Physics.IgnoreLayerCollision(buildingLayer, buildingLayer, false);

        if (buildingMenuCanvas != null)
        {
            originalCanvasScale = buildingMenuCanvas.transform.localScale;
            originalCanvasRotation = buildingMenuCanvas.transform.rotation;
            buildingMenuCanvas.SetActive(false);
            Canvas canvas = buildingMenuCanvas.GetComponent<Canvas>();
            if (canvas != null)
                canvas.renderMode = RenderMode.WorldSpace;
        }
    }

    private int GetLayerFromMask(LayerMask mask)
    {
        for (int i = 0; i < 32; i++)
            if ((mask & (1 << i)) != 0)
                return i;
        return -1;
    }

    void Update()
    {
        // Принудительный сброс вращения по X/Z (оставляем только Y) 
        // и обновление фундамента больше не делаем здесь – теперь фундамент перестраивается только при отпускании.
        if (currentGrabbedModel != null)
        {
            Vector3 euler = currentGrabbedModel.transform.rotation.eulerAngles;
            currentGrabbedModel.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
        }

        if (Input.GetButtonDown(deleteButton) || Input.GetKeyDown(KeyCode.JoystickButton2))
            DeleteGrabbedModel();

        if (Input.GetButtonDown(menuToggleButton) || Input.GetKeyDown(KeyCode.JoystickButton3))
            ToggleMenu();
    }

    private void ToggleMenu()
    {
        if (buildingMenuCanvas == null) return;
        if (buildingMenuCanvas.activeSelf)
            buildingMenuCanvas.SetActive(false);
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
                canvasPositionTarget = Camera.main.transform;
            else
                return;
        }

        Vector3 forward = canvasPositionTarget.forward;
        forward.y = 0;
        forward.Normalize();
        Vector3 position = canvasPositionTarget.position + forward * menuDistance + menuOffset;
        buildingMenuCanvas.transform.position = position;

        buildingMenuCanvas.transform.localScale = originalCanvasScale;
        Vector3 lookDirection = canvasPositionTarget.position - position;
        lookDirection.y = 0;
        if (lookDirection.magnitude > 0.01f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(lookDirection, Vector3.up);
            buildingMenuCanvas.transform.rotation = targetRotation * Quaternion.Euler(0, 180, 0);
        }
        else
        {
            buildingMenuCanvas.transform.rotation = originalCanvasRotation;
        }
    }

    public void CloseMenu() => buildingMenuCanvas?.SetActive(false);

    private void DeleteGrabbedModel()
    {
        if (currentGrabbedModel == null) return;
        spawnedModels.Remove(currentGrabbedModel);
        Destroy(currentGrabbedModel);
        currentGrabbedModel = null;
        Debug.Log("[FixedPlacementController] Захваченная модель удалена.");
    }

    public void SpawnModelAtFixedPoint(int index)
    {
        GameObject prefab = registry.GetPrefab(index);
        if (prefab == null)
        {
            Debug.LogWarning($"[FixedPlacementController] Нет префаба для индекса {index}");
            return;
        }

        GameObject newModel = Instantiate(prefab, spawnPoint.position, Quaternion.identity);
        spawnedModels.Add(newModel);

        // --- 1. Коллайдеры ---
        Collider[] colliders = newModel.GetComponentsInChildren<Collider>(true);
        bool hasCollider = false;
        foreach (var col in colliders)
        {
            col.enabled = true;
            col.isTrigger = false;
            hasCollider = true;
        }
        if (!hasCollider)
        {
            Bounds bounds = GetBounds(newModel);
            BoxCollider bc = newModel.AddComponent<BoxCollider>();
            bc.size = bounds.size;
            bc.center = bounds.center;
            bc.isTrigger = false;
        }

        // --- 2. Слой ---
        newModel.layer = buildingLayer;
        foreach (Transform child in newModel.GetComponentsInChildren<Transform>())
            child.gameObject.layer = buildingLayer;

        // --- 3. Rigidbody ---
        Rigidbody rb = newModel.GetComponent<Rigidbody>();
        if (rb == null) rb = newModel.AddComponent<Rigidbody>();
        rb.mass = buildingMass;
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // --- 4. XRGrabInteractable ---
        XRGrabInteractable grab = newModel.GetComponent<XRGrabInteractable>();
        if (grab == null) grab = newModel.AddComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.trackRotation = true;

        grab.selectEntered.RemoveAllListeners();
        grab.selectExited.RemoveAllListeners();

        grab.selectEntered.AddListener((args) =>
        {
            rb.isKinematic = false;
            currentGrabbedModel = newModel;

            // Отключаем коллайдер фундамента, чтобы физика не тормозила перемещение
            FoundationGenerator fg = newModel.GetComponent<FoundationGenerator>();
            if (fg != null)
                fg.SetColliderEnabled(false);

            Debug.Log("[FixedPlacementController] Захват: модель взята, коллайдер фундамента отключён");
        });

        grab.selectExited.AddListener((args) =>
        {
            rb.isKinematic = true;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            Vector3 euler = newModel.transform.rotation.eulerAngles;
            newModel.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            currentGrabbedModel = null;

            // Включаем коллайдер и перестраиваем фундамент под новым положением модели
            FoundationGenerator fg = newModel.GetComponent<FoundationGenerator>();
            if (fg != null)
            {
                fg.SetColliderEnabled(true);
                fg.RebuildFoundation();
            }

            Debug.Log("[FixedPlacementController] Отпускание: объект зафиксирован, фундамент перестроен");
        });

        // --- 5. Фундамент ---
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
        // Первоначальное создание фундамента (коллайдер активен)
        fgComponent.GenerateFoundation(newModel);

        Debug.Log($"[FixedPlacementController] Модель {newModel.name} создана. Всего моделей: {spawnedModels.Count}");
        CloseMenu();
    }

    private Bounds GetBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers)
            bounds.Encapsulate(r.bounds);
        return bounds;
    }

    public void ClearAllModels()
    {
        foreach (var model in spawnedModels)
            if (model != null) Destroy(model);
        spawnedModels.Clear();
        currentGrabbedModel = null;
    }
}