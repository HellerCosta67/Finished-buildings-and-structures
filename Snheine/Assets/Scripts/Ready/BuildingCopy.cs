using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Контроллер клонирования удерживаемого здания по нажатию кнопки на VR-контроллере или клавиатуре.
/// Клон появляется перед камерой игрока, оригинал остаётся в руке (после force-release).
/// </summary>
public class SimpleButtonBuildingClonerVR : MonoBehaviour
{
    [Header("Связь с контроллером размещения")]
    [Tooltip("Если не назначено, найдётся автоматически на сцене")]
    public FixedPlacementController placementController;

    [Header("Кнопка копирования (X на левом джойстике)")]
    [Tooltip("Запасная клавиша/кнопка для копирования (X на левом контроллере обычно JoystickButton0)")]
    public KeyCode cloneFallbackKey = KeyCode.JoystickButton0;

    [Tooltip("Дополнительная клавиша с клавиатуры (по умолчанию X)")]
    public KeyCode cloneKeyboardKey = KeyCode.X;

    [Tooltip("Имя кнопки в старом Input Manager (если используется, можно оставить пустым)")]
    public string cloneInputAxisButton = "";

#if ENABLE_INPUT_SYSTEM
    [Tooltip("Опционально: Action кнопки X левого контроллера из Input System")]
    public InputActionProperty leftXButtonAction;
#endif

    [Header("Кнопка отмены / сброса (B)")]
    [Tooltip("Запасная кнопка для сброса режима (обычно B / JoystickButton2)")]
    public KeyCode cancelFallbackKey = KeyCode.JoystickButton2;

    [Tooltip("Имя кнопки в старом Input Manager для сброса (можно оставить пустым)")]
    public string cancelInputAxisButton = "";

#if ENABLE_INPUT_SYSTEM
    [Tooltip("Опционально: Action кнопки B из Input System")]
    public InputActionProperty buttonBAction;
#endif

    [Tooltip("Задержка между спавнами (сек)")]
    public float cloneCooldown = 0.25f;

    [Header("Позиция спавна (перед глазами)")]
    [Tooltip("Перемещать только что созданную модель перед камерой игрока")]
    public bool repositionInFrontOfCamera = true;

    [Tooltip("Расстояние от камеры по горизонтали (м). По умолчанию 2 м.")]
    [Min(0.5f)]
    public float spawnDistanceFromCamera = 2f;

    [Tooltip("Смещение по высоте относительно позиции камеры (м). 0 = на уровне глаз.")]
    public float spawnHeightOffset = 0f;

    [Header("Блокировка ввода после копирования")]
    [Tooltip("Сколько секунд после спавна игнорировать ввод (кнопки/триггер/грип не перехватят новый объект)")]
    public float inputLockDuration = 0.5f;

    [Tooltip("Принудительно отпустить все объекты из рук после спавна")]
    public bool forceReleaseAfterSpawn = true;

    [Tooltip("Временно отключать интеракторы (триггер/грип) на время карантина — самый надёжный способ")]
    public bool temporarilyDisableInteractors = true;

    private GameObject _activeHeldBuilding;
    private bool _isMultiPlaceActive;
    private float _lastCloneTime = -10f;

    private bool _wasClonePressed;
    private bool _wasCancelPressed;

    private float _inputLockedUntil = 0f;

    private void Awake()
    {
        EnsurePlacementController();
    }

    private void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        leftXButtonAction.action?.Enable();
        buttonBAction.action?.Enable();
#endif
    }

    private void OnDisable()
    {
#if ENABLE_INPUT_SYSTEM
        leftXButtonAction.action?.Disable();
        buttonBAction.action?.Disable();
#endif
    }

    private void Update()
    {
        EnsurePlacementController();

        bool inputLocked = Time.time < _inputLockedUntil;

        UpdateHeldBuildingState();

        ReadButtonEdges(out bool isCloneDown, out bool isCancelDown);

        if (inputLocked)
        {
            return;
        }

        if (isCancelDown)
        {
            ResetMultiPlaceState();
            return;
        }

        if (CanSpawnClone(isCloneDown))
        {
            SpawnViaCanvasFlow(_activeHeldBuilding);
            _lastCloneTime = Time.time;
        }
    }

    private void EnsurePlacementController()
    {
        if (placementController == null)
        {
            placementController = FindFirstObjectByType<FixedPlacementController>();
        }
    }

    private void UpdateHeldBuildingState()
    {
        GameObject heldNow = DetectAnyHeldBuilding();

        if (heldNow != null && heldNow != _activeHeldBuilding)
        {
            _activeHeldBuilding = heldNow;
            _isMultiPlaceActive = true;
        }
        else if (heldNow == null && !_isMultiPlaceActive)
        {
            _activeHeldBuilding = null;
        }
    }

    private void ResetMultiPlaceState()
    {
        _isMultiPlaceActive = false;
        _activeHeldBuilding = null;
    }

    private bool CanSpawnClone(bool isCloneDown)
    {
        return _isMultiPlaceActive
            && _activeHeldBuilding != null
            && isCloneDown
            && Time.time - _lastCloneTime >= cloneCooldown;
    }

    private GameObject DetectAnyHeldBuilding()
    {
        GameObject selectedByInteractor = FindSelectedFromInteractors();
        if (selectedByInteractor != null)
        {
            return selectedByInteractor;
        }

        return FindSelectedFromGrabbables();
    }

    private GameObject FindSelectedFromInteractors()
    {
        XRBaseInteractor[] interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);

        foreach (XRBaseInteractor interactor in interactors)
        {
            if (interactor == null || interactor.interactablesSelected == null)
            {
                continue;
            }

            foreach (IXRSelectInteractable interactable in interactor.interactablesSelected)
            {
                if (interactable is Component component && component != null)
                {
                    return component.gameObject;
                }
            }
        }

        return null;
    }

    private GameObject FindSelectedFromGrabbables()
    {
        XRGrabInteractable[] grabbables = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);

        foreach (XRGrabInteractable grab in grabbables)
        {
            if (grab != null && grab.isSelected)
            {
                return grab.gameObject;
            }
        }

        return null;
    }

    /// <summary>
    /// Находит индекс здания в ModelRegistry и вызывает штатный FixedPlacementController.SpawnModelAtFixedPoint,
    /// после чего принудительно отпускает объект и переносит его перед камерой (сохраняя rotation).
    /// </summary>
    private void SpawnViaCanvasFlow(GameObject heldBuilding)
    {
        if (placementController == null)
        {
            Debug.LogWarning("[SimpleButtonBuildingClonerVR] placementController не найден!");
            return;
        }

        ModelRegistry registry = placementController.registry;
        if (registry == null || registry.buildingPrefabs == null || registry.buildingPrefabs.Count == 0)
        {
            Debug.LogWarning("[SimpleButtonBuildingClonerVR] У placementController не назначен registry или список префабов пуст!");
            return;
        }

        int prefabIndex = ResolvePrefabIndex(heldBuilding, registry);
        if (prefabIndex < 0)
        {
            Debug.LogWarning("[SimpleButtonBuildingClonerVR] Не удалось сопоставить объект в руке с префабом в registry: " + heldBuilding.name);
            return;
        }

        GameObject prefab = registry.GetPrefab(prefabIndex);
        string prefabCleanName = prefab != null ? NormalizeBuildingName(prefab.name) : null;
        HashSet<int> beforeIds = prefabCleanName != null
            ? CollectInstanceIdsByName(prefabCleanName)
            : new HashSet<int>();

        // Спавним штатным методом — он сам задаёт правильный поворот (90°)
        placementController.SpawnModelAtFixedPoint(prefabIndex);

        _inputLockedUntil = Time.time + inputLockDuration;

        if (forceReleaseAfterSpawn)
        {
            StartCoroutine(ReleaseAndRepositionRoutine(beforeIds, prefabCleanName));
        }
    }

    private System.Collections.IEnumerator ReleaseAndRepositionRoutine(HashSet<int> beforeIds, string prefabCleanName)
    {
        if (temporarilyDisableInteractors)
        {
            SetInteractorsEnabled(false);
        }

        yield return null;

        ForceReleaseAllInteractors();
        yield return null;

        if (prefabCleanName != null && repositionInFrontOfCamera)
        {
            GameObject newObj = FindNewObjectByName(prefabCleanName, beforeIds);
            if (newObj != null)
            {
                ForceReleaseFromAllInteractors(newObj);
                // ВАЖНО: меняем ТОЛЬКО позицию. Rotation не трогаем —
                // поворот остаётся таким, каким его задал SpawnModelAtFixedPoint (90°).
                MoveInFrontOfCamera_KeepRotation(newObj);
            }
            else
            {
                Debug.LogWarning("[SimpleButtonBuildingClonerVR] Не удалось найти только что созданный объект для перестановки.");
            }
        }

        yield return null;
        ForceReleaseAllInteractors();

        if (temporarilyDisableInteractors)
        {
            SetInteractorsEnabled(true);
        }
    }

    private void SetInteractorsEnabled(bool value)
    {
        XRBaseInteractor[] interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);
        foreach (XRBaseInteractor i in interactors)
        {
            if (i != null) i.enabled = value;
        }
    }

    private void ForceReleaseAllInteractors()
    {
        XRInteractionManager manager = FindInteractionManager();
        if (manager == null) return;

        XRBaseInteractor[] interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);
        foreach (XRBaseInteractor interactor in interactors)
        {
            if (interactor == null || interactor.interactablesSelected == null) continue;

            List<IXRSelectInteractable> copy = new List<IXRSelectInteractable>(interactor.interactablesSelected);
            foreach (IXRSelectInteractable interactable in copy)
            {
                if (interactable == null) continue;
                manager.SelectExit(interactor, interactable);
            }
        }
    }

    private void ForceReleaseFromAllInteractors(GameObject obj)
    {
        if (obj == null) return;
        XRInteractionManager manager = FindInteractionManager();
        if (manager == null) return;

        XRBaseInteractor[] interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);
        foreach (XRBaseInteractor interactor in interactors)
        {
            if (interactor == null || interactor.interactablesSelected == null) continue;

            List<IXRSelectInteractable> copy = new List<IXRSelectInteractable>(interactor.interactablesSelected);
            foreach (IXRSelectInteractable interactable in copy)
            {
                if (interactable is Component comp && comp != null && comp.gameObject == obj)
                {
                    manager.SelectExit(interactor, interactable);
                }
            }
        }
    }

    private XRInteractionManager FindInteractionManager()
    {
        if (placementController != null)
        {
            XRInteractionManager m = placementController.GetComponentInParent<XRInteractionManager>();
            if (m != null) return m;
        }
        return FindFirstObjectByType<XRInteractionManager>();
    }

    private HashSet<int> CollectInstanceIdsByName(string cleanName)
    {
        HashSet<int> ids = new HashSet<int>();
        Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform t in all)
        {
            if (t == null) continue;
            if (NormalizeBuildingName(t.name) == cleanName)
            {
                ids.Add(t.gameObject.GetInstanceID());
            }
        }
        return ids;
    }

    private GameObject FindNewObjectByName(string cleanName, HashSet<int> beforeIds)
    {
        Transform[] all = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform t in all)
        {
            if (t == null) continue;
            if (NormalizeBuildingName(t.name) != cleanName) continue;
            if (beforeIds.Contains(t.gameObject.GetInstanceID())) continue;
            return t.gameObject;
        }
        return null;
    }

    /// <summary>
    /// Переносит объект перед камерой. Меняет ТОЛЬКО position, rotation не трогает.
    /// </summary>
    private void MoveInFrontOfCamera_KeepRotation(GameObject obj)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            Camera[] cameras = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera c in cameras)
            {
                if (c != null && c.stereoTargetEye != StereoTargetEyeMask.None)
                {
                    cam = c;
                    break;
                }
            }
            if (cam == null && cameras.Length > 0) cam = cameras[0];
            if (cam == null) return;
        }

        Vector3 camPos = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();

        Vector3 targetPos = camPos + forward * spawnDistanceFromCamera + Vector3.up * spawnHeightOffset;

        // Сохраняем rotation — только позицию меняем
        obj.transform.position = targetPos;
        // obj.transform.rotation НЕ трогаем!
    }

    private int ResolvePrefabIndex(GameObject heldBuilding, ModelRegistry registry)
    {
        string cleanName = NormalizeBuildingName(heldBuilding.name);

        // 1. Точное совпадение по имени (с учётом _Template / (Clone) / _Copy)
        for (int i = 0; i < registry.buildingPrefabs.Count; i++)
        {
            GameObject candidate = registry.GetPrefab(i);
            if (candidate == null) continue;

            if (NormalizeBuildingName(candidate.name) == cleanName)
                return i;
        }

        // 2. Частичное совпадение, если имя модели содержит имя префаба или наоборот
        for (int i = 0; i < registry.buildingPrefabs.Count; i++)
        {
            GameObject candidate = registry.GetPrefab(i);
            if (candidate == null) continue;

            string candidateCleanName = NormalizeBuildingName(candidate.name);
            if (!string.IsNullOrEmpty(candidateCleanName) &&
                (cleanName.Contains(candidateCleanName) || candidateCleanName.Contains(cleanName)))
            {
                return i;
            }
        }

        // 3. Запасной вариант: если недавно сохранялось здание в редакторе
        if (placementController.buildingEditor != null &&
            placementController.buildingEditor.LastSavedIndex >= 0 &&
            placementController.buildingEditor.LastSavedIndex < registry.buildingPrefabs.Count)
        {
            return placementController.buildingEditor.LastSavedIndex;
        }

        return -1;
    }

    private string NormalizeBuildingName(string rawName)
    {
        if (string.IsNullOrEmpty(rawName))
        {
            return string.Empty;
        }

        return rawName
            .Replace("(Clone)", "")
            .Replace("_Copy", "")
            .Replace("_Template", "")
            .Replace("_Draft", "")
            .Trim();
    }

    private void ReadButtonEdges(out bool isCloneDown, out bool isCancelDown)
    {
        bool isCloneNow = IsLeftXPressed();
        bool isCancelNow = IsCancelPressed();

        isCloneDown = isCloneNow && !_wasClonePressed;
        isCancelDown = isCancelNow && !_wasCancelPressed;

        _wasClonePressed = isCloneNow;
        _wasCancelPressed = isCancelNow;
    }

    private bool IsLeftXPressed()
    {
        bool isPressed = false;

#if ENABLE_INPUT_SYSTEM
        if (leftXButtonAction.action != null && leftXButtonAction.action.enabled)
        {
            isPressed |= leftXButtonAction.action.IsPressed();
        }
#endif

        if (cloneFallbackKey != KeyCode.None && Input.GetKey(cloneFallbackKey))
        {
            isPressed = true;
        }

        if (cloneKeyboardKey != KeyCode.None && Input.GetKey(cloneKeyboardKey))
        {
            isPressed = true;
        }

        if (!string.IsNullOrEmpty(cloneInputAxisButton) && Input.GetButton(cloneInputAxisButton))
        {
            isPressed = true;
        }

        if (IsXrNodeButtonPressed(XRNode.LeftHand, UnityEngine.XR.CommonUsages.primaryButton))
        {
            isPressed = true;
        }

        return isPressed;
    }

    private bool IsCancelPressed()
    {
        bool isPressed = false;

#if ENABLE_INPUT_SYSTEM
        if (buttonBAction.action != null && buttonBAction.action.enabled)
        {
            isPressed |= buttonBAction.action.IsPressed();
        }
#endif

        if (cancelFallbackKey != KeyCode.None && Input.GetKey(cancelFallbackKey))
        {
            isPressed = true;
        }

        if (!string.IsNullOrEmpty(cancelInputAxisButton) && Input.GetButton(cancelInputAxisButton))
        {
            isPressed = true;
        }

        if (IsXrNodeButtonPressed(XRNode.LeftHand, UnityEngine.XR.CommonUsages.secondaryButton) ||
            IsXrNodeButtonPressed(XRNode.RightHand, UnityEngine.XR.CommonUsages.secondaryButton))
        {
            isPressed = true;
        }

        return isPressed;
    }

    private bool IsXrNodeButtonPressed(XRNode node, InputFeatureUsage<bool> buttonUsage)
    {
        UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        return device.isValid && device.TryGetFeatureValue(buttonUsage, out bool isPressed) && isPressed;
    }
}