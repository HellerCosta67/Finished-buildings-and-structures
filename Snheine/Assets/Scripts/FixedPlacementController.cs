using UnityEngine;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit;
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

    [Header("Вращение здания")]
    public float rotationSpeed = 90f;
    [Range(0f, 1f)]
    public float rotationDeadZone = 0.15f;

    private List<GameObject> spawnedModels = new List<GameObject>();

    private GameObject currentGrabbedModel = null;
    private Rigidbody currentGrabbedRigidbody = null;
    // Индекс здания, выбранного в основном Canvas
    private int selectedPrefabIndex = -1;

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
            Physics.IgnoreLayerCollision(
                buildingLayer,
                terrainLayer,
                false
            );
        }

        Physics.IgnoreLayerCollision(
            buildingLayer,
            buildingLayer,
            false
        );

        if (buildingMenuCanvas != null)
        {
            originalCanvasScale =
                buildingMenuCanvas.transform.localScale;

            originalCanvasRotation =
                buildingMenuCanvas.transform.rotation;

            buildingMenuCanvas.SetActive(false);

            Canvas canvas =
                buildingMenuCanvas.GetComponent<Canvas>();

            if (canvas != null)
                canvas.renderMode = RenderMode.WorldSpace;
        }
    }

    void Update()
    {
        if (Input.GetButtonDown(deleteButton) ||
            Input.GetKeyDown(KeyCode.JoystickButton2))
        {
            DeleteGrabbedModel();
        }

        if (Input.GetButtonDown(menuToggleButton) ||
            Input.GetKeyDown(KeyCode.JoystickButton3))
        {
            ToggleMenu();
        }

        RotateGrabbedModel();
    }

    private void RotateGrabbedModel()
    {
        if (currentGrabbedModel == null)
            return;

        float input = Input.GetAxis("Horizontal");

        if (Mathf.Abs(input) < rotationDeadZone)
            return;

        float rotationAmount =
            input * rotationSpeed * Time.deltaTime;

        currentGrabbedModel.transform.Rotate(
            0f,
            rotationAmount,
            0f,
            Space.World
        );

        if (currentGrabbedRigidbody != null)
        {
            currentGrabbedRigidbody.angularVelocity =
                Vector3.zero;
        }
    }

    private void ToggleMenu()
    {
        if (buildingMenuCanvas == null)
            return;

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
                canvasPositionTarget = Camera.main.transform;
            else
                return;
        }

        Vector3 forward =
            canvasPositionTarget.forward;

        forward.y = 0f;

        if (forward.sqrMagnitude > 0.001f)
            forward.Normalize();

        Vector3 position =
            canvasPositionTarget.position +
            forward * menuDistance +
            menuOffset;

        buildingMenuCanvas.transform.position =
            position;

        buildingMenuCanvas.transform.localScale =
            originalCanvasScale;

        Vector3 lookDirection =
            canvasPositionTarget.position - position;

        lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation =
                Quaternion.LookRotation(
                    lookDirection,
                    Vector3.up
                );

            buildingMenuCanvas.transform.rotation =
                targetRotation *
                Quaternion.Euler(0f, 180f, 0f);
        }
        else
        {
            buildingMenuCanvas.transform.rotation =
                originalCanvasRotation;
        }
    }

    public void CloseMenu()
    {
        if (buildingMenuCanvas != null)
            buildingMenuCanvas.SetActive(false);
    }

    private void DeleteGrabbedModel()
    {
        if (currentGrabbedModel == null)
            return;

        spawnedModels.Remove(currentGrabbedModel);

        Destroy(currentGrabbedModel);

        currentGrabbedModel = null;
        currentGrabbedRigidbody = null;
    }

    public void SpawnModelAtFixedPoint(int index)
    {
        GameObject prefab =
            registry.GetPrefab(index);

        if (prefab == null)
        {
            Debug.LogWarning(
                "[FixedPlacementController] Нет префаба для индекса " +
                index
            );

            return;
        }

        GameObject newModel =
            Instantiate(
                prefab,
                spawnPoint.position,
                Quaternion.identity
            );

        spawnedModels.Add(newModel);

        Collider[] colliders =
            newModel.GetComponentsInChildren<Collider>(true);

        bool hasCollider = false;

        foreach (Collider col in colliders)
        {
            col.enabled = true;
            col.isTrigger = false;
            hasCollider = true;
        }

        if (!hasCollider)
        {
            Bounds bounds =
                GetBounds(newModel);

            BoxCollider boxCollider =
                newModel.AddComponent<BoxCollider>();

            boxCollider.size = bounds.size;
            boxCollider.center = bounds.center;
            boxCollider.isTrigger = false;
        }

        newModel.layer =
            buildingLayer;

        foreach (
            Transform child
            in newModel.GetComponentsInChildren<Transform>(true)
        )
        {
            child.gameObject.layer =
                buildingLayer;
        }

        Rigidbody rb =
            newModel.GetComponent<Rigidbody>();

        if (rb == null)
            rb = newModel.AddComponent<Rigidbody>();

        rb.mass =
            buildingMass;

        rb.useGravity =
            false;

        rb.isKinematic =
            true;

        rb.constraints =
            RigidbodyConstraints.FreezeRotationX |
            RigidbodyConstraints.FreezeRotationZ;

        rb.collisionDetectionMode =
            CollisionDetectionMode.ContinuousDynamic;

        rb.interpolation =
            RigidbodyInterpolation.Interpolate;

        XRGrabInteractable grab =
            newModel.GetComponent<XRGrabInteractable>();

        if (grab == null)
            grab =
                newModel.AddComponent<XRGrabInteractable>();

        /*
         * Вращение от положения руки отключено.
         * Здание сохраняет свой исходный поворот.
         */
        grab.trackRotation = false;

        /*
         * Положение здания продолжает следовать за рукой.
         */
        grab.trackPosition = true;

        grab.movementType =
            XRBaseInteractable.MovementType.VelocityTracking;

        grab.throwOnDetach =
            false;

        grab.selectEntered.RemoveAllListeners();
        grab.selectExited.RemoveAllListeners();

        grab.selectEntered.AddListener((args) =>
        {
            currentGrabbedModel =
                newModel;

            currentGrabbedRigidbody =
                rb;

            /*
             * Сохраняем текущий Y.
             * X и Z принудительно обнуляем.
             */
            Vector3 euler =
                newModel.transform.rotation.eulerAngles;

            newModel.transform.rotation =
                Quaternion.Euler(
                    0f,
                    euler.y,
                    0f
                );

            rb.isKinematic =
                false;

            rb.angularVelocity =
                Vector3.zero;

            FoundationGenerator fg =
                newModel.GetComponent<FoundationGenerator>();

            if (fg != null)
                fg.SetColliderEnabled(false);
        });

        grab.selectExited.AddListener((args) =>
        {
            rb.velocity =
                Vector3.zero;

            rb.angularVelocity =
                Vector3.zero;

            rb.isKinematic =
                true;

            Vector3 euler =
                newModel.transform.rotation.eulerAngles;

            newModel.transform.rotation =
                Quaternion.Euler(
                    0f,
                    euler.y,
                    0f
                );

            currentGrabbedModel = null;
            currentGrabbedRigidbody = null;

            FoundationGenerator fg =
                newModel.GetComponent<FoundationGenerator>();

            if (fg != null)
            {
                fg.SetColliderEnabled(true);
                fg.RebuildFoundation();
            }
        });

        FoundationGenerator fgComponent =
            newModel.GetComponent<FoundationGenerator>();

        if (fgComponent == null)
        {
            fgComponent =
                newModel.AddComponent<FoundationGenerator>();

            if (foundationTemplate != null)
            {
                fgComponent.foundationMaterial =
                    foundationTemplate.foundationMaterial;

                fgComponent.resolution =
                    foundationTemplate.resolution;

                fgComponent.heightOffset =
                    foundationTemplate.heightOffset;

                fgComponent.maxDepth =
                    foundationTemplate.maxDepth;

                fgComponent.overlapOffset =
                    foundationTemplate.overlapOffset;

                fgComponent.createCollider =
                    foundationTemplate.createCollider;

                fgComponent.convexCollider =
                    foundationTemplate.convexCollider;

                fgComponent.boundsShrink =
                    foundationTemplate.boundsShrink;

                fgComponent.flipNormals =
                    foundationTemplate.flipNormals;

                fgComponent.groundLayer =
                    foundationTemplate.groundLayer;

                fgComponent.useTerrainIfAvailable =
                    foundationTemplate.useTerrainIfAvailable;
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

        CloseMenu();
    }

    /// <summary>
    /// Вызывается при нажатии на кнопку здания
    /// в основном Canvas.
    /// Только запоминает выбранное здание.
    /// </summary>
    public void SelectModelForPlacement(int index)
    {
        if (registry == null)
        {
            Debug.LogError("[FixedPlacementController] Registry не назначен!");
            return;
        }

        if (spawnPoint == null)
        {
            Debug.LogError("[FixedPlacementController] SpawnPoint не назначен!");
            return;
        }

        GameObject prefab = registry.GetPrefab(index);

        if (prefab == null)
        {
            Debug.LogWarning(
                "[FixedPlacementController] Нет префаба для индекса " + index
            );
            return;
        }

        selectedPrefabIndex = index;

        Debug.Log("Выбрано здание: " + prefab.name);
    }

    /// <summary>
    /// Вызывается кнопкой «Разместить»
    /// в дополнительном Canvas.
    /// </summary>
    public void PlaceSelectedModel()
    {
        if (selectedPrefabIndex < 0)
        {
            Debug.LogWarning("Сначала выберите здание!");
            return;
        }

        int index = selectedPrefabIndex;

        // Сбрасываем выбор, чтобы исключить повторный спавн
        selectedPrefabIndex = -1;

        // Используем существующую логику создания здания
        SpawnModelAtFixedPoint(index);
    }

    private Bounds GetBounds(GameObject obj)
    {
        Renderer[] renderers =
            obj.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
        {
            return new Bounds(
                Vector3.zero,
                Vector3.one
            );
        }

        Bounds bounds =
            renderers[0].bounds;

        foreach (Renderer r in renderers)
        {
            bounds.Encapsulate(r.bounds);
        }

        return bounds;
    }

    public void ClearAllModels()
    {
        foreach (GameObject model in spawnedModels)
        {
            if (model != null)
                Destroy(model);
        }

        spawnedModels.Clear();

        currentGrabbedModel = null;
        currentGrabbedRigidbody = null;
    }

    private int GetLayerFromMask(LayerMask mask)
    {
        for (int i = 0; i < 32; i++)
        {
            if ((mask & (1 << i)) != 0)
                return i;
        }

        return -1;
    }
}