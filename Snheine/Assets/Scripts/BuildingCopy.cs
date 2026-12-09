using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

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
    private bool _multiPlaceActive;
    private float _lastCloneTime = -10f;

    private bool _prevClonePressed;
    private bool _prevCancelPressed;

    private void Awake()
    {
        if (placementController == null)
            placementController = FindFirstObjectByType<FixedPlacementController>();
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
        if (placementController == null)
            placementController = FindFirstObjectByType<FixedPlacementController>();

        GameObject heldNow = DetectAnyHeldBuilding();

        if (heldNow != null && heldNow != _activeHeldBuilding)
        {
            _activeHeldBuilding = heldNow;
            _multiPlaceActive = true;
        }
        else if (heldNow == null && !_multiPlaceActive)
        {
            _activeHeldBuilding = null;
        }

        ReadButtonEdges(out bool clonePressedThisFrame, out bool cancelPressedThisFrame);

        if (cancelPressedThisFrame)
        {
            _multiPlaceActive = false;
            _activeHeldBuilding = null;
            return;
        }

        if (_multiPlaceActive && _activeHeldBuilding != null && clonePressedThisFrame)
        {
            if (Time.time - _lastCloneTime >= cloneCooldown)
            {
                SpawnViaCanvasFlow(_activeHeldBuilding);
                _lastCloneTime = Time.time;
            }
        }
    }

    private GameObject DetectAnyHeldBuilding()
    {
        XRBaseInteractor[] interactors = FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None);
        foreach (var interactor in interactors)
        {
            if (interactor == null || interactor.interactablesSelected == null)
                continue;

            foreach (var interactable in interactor.interactablesSelected)
            {
                if (interactable is Component comp && comp != null)
                    return comp.gameObject;
            }
        }

        XRGrabInteractable[] grabbables = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var grab in grabbables)
        {
            if (grab != null && grab.isSelected)
                return grab.gameObject;
        }

        return null;
    }

    /// <summary>
    /// Находит индекс здания в ModelRegistry и вызывает тот же метод FixedPlacementController.SpawnModelAtFixedPoint,
    /// что используется при спавне из канваса.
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

        placementController.SpawnModelAtFixedPoint(prefabIndex);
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

            string candClean = NormalizeBuildingName(candidate.name);
            if (!string.IsNullOrEmpty(candClean) &&
                (cleanName.Contains(candClean) || candClean.Contains(cleanName)))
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
            return string.Empty;

        return rawName
            .Replace("(Clone)", "")
            .Replace("_Copy", "")
            .Replace("_Template", "")
            .Replace("_Draft", "")
            .Trim();
    }

    private void ReadButtonEdges(out bool cloneDown, out bool cancelDown)
    {
        bool cloneNow = IsLeftXPressed();
        bool cancelNow = IsCancelPressed();

        cloneDown = cloneNow && !_prevClonePressed;
        cancelDown = cancelNow && !_prevCancelPressed;

        _prevClonePressed = cloneNow;
        _prevCancelPressed = cancelNow;
    }

    private bool IsLeftXPressed()
    {
        bool pressed = false;

#if ENABLE_INPUT_SYSTEM
        if (leftXButtonAction.action != null && leftXButtonAction.action.enabled)
            pressed |= leftXButtonAction.action.IsPressed();
#endif

        if (cloneFallbackKey != KeyCode.None && Input.GetKey(cloneFallbackKey))
            pressed = true;

        if (cloneKeyboardKey != KeyCode.None && Input.GetKey(cloneKeyboardKey))
            pressed = true;

        if (!string.IsNullOrEmpty(cloneInputAxisButton) && Input.GetButton(cloneInputAxisButton))
            pressed = true;

        UnityEngine.XR.InputDevice leftDev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (leftDev.isValid && leftDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool xPressed) && xPressed)
            pressed = true;

        return pressed;
    }

    private bool IsCancelPressed()
    {
        bool pressed = false;

#if ENABLE_INPUT_SYSTEM
        if (buttonBAction.action != null && buttonBAction.action.enabled)
            pressed |= buttonBAction.action.IsPressed();
#endif

        if (cancelFallbackKey != KeyCode.None && Input.GetKey(cancelFallbackKey))
            pressed = true;

        if (!string.IsNullOrEmpty(cancelInputAxisButton) && Input.GetButton(cancelInputAxisButton))
            pressed = true;

        UnityEngine.XR.InputDevice leftDev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        if (leftDev.isValid && leftDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool lb) && lb)
            pressed = true;

        UnityEngine.XR.InputDevice rightDev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (rightDev.isValid && rightDev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool rb) && rb)
            pressed = true;

        return pressed;
    }
}