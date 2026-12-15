using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Контроллер клонирования удерживаемого здания по нажатию кнопки на VR-контроллере или клавиатуре.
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

    [Tooltip("Задержка между спавнами (сек), чтобы не вызвать SpawnModelAtFixedPoint несколько раз за одно нажатие")]
    public float cloneCooldown = 0.25f;

    private GameObject _activeHeldBuilding;
    private bool _isMultiPlaceActive;
    private float _lastCloneTime = -10f;

    private bool _wasClonePressed;
    private bool _wasCancelPressed;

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
        UpdateHeldBuildingState();

        ReadButtonEdges(out bool isCloneDown, out bool isCancelDown);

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

        placementController.SpawnModelAtFixedPoint(prefabIndex);
    }

    private int ResolvePrefabIndex(GameObject heldBuilding, ModelRegistry registry)
    {
        string cleanName = NormalizeBuildingName(heldBuilding.name);

        int exactMatchIndex = FindExactMatchIndex(cleanName, registry);
        if (exactMatchIndex >= 0)
        {
            return exactMatchIndex;
        }

        int partialMatchIndex = FindPartialMatchIndex(cleanName, registry);
        if (partialMatchIndex >= 0)
        {
            return partialMatchIndex;
        }

        return GetFallbackSavedIndex(registry);
    }

    private int FindExactMatchIndex(string cleanName, ModelRegistry registry)
    {
        for (int i = 0; i < registry.buildingPrefabs.Count; i++)
        {
            GameObject candidate = registry.GetPrefab(i);
            if (candidate == null)
            {
                continue;
            }

            if (NormalizeBuildingName(candidate.name) == cleanName)
            {
                return i;
            }
        }

        return -1;
    }

    private int FindPartialMatchIndex(string cleanName, ModelRegistry registry)
    {
        for (int i = 0; i < registry.buildingPrefabs.Count; i++)
        {
            GameObject candidate = registry.GetPrefab(i);
            if (candidate == null)
            {
                continue;
            }

            string candidateCleanName = NormalizeBuildingName(candidate.name);
            if (!string.IsNullOrEmpty(candidateCleanName) &&
                (cleanName.Contains(candidateCleanName) || candidateCleanName.Contains(cleanName)))
            {
                return i;
            }
        }

        return -1;
    }

    private int GetFallbackSavedIndex(ModelRegistry registry)
    {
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