using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class SimpleButtonBuildingClonerVR : MonoBehaviour
{
    public enum VrButtonChoice
    {
        GripButton,
        TriggerButton,
        PrimaryButtonA,
        SecondaryButtonB
    }

    [Header("Кнопки для действий (просто выбери или введи)")]
    [Tooltip("Какая XR-кнопка копирует здание")]
    public VrButtonChoice cloneVrButton = VrButtonChoice.GripButton;

    [Tooltip("Дополнительная кнопка геймпада/клавиатуры для копирования (например, JoystickButton1 или Space)")]
    public KeyCode cloneFallbackKey = KeyCode.JoystickButton1;

    [Tooltip("Имя кнопки в Input Manager для копирования (если используешь его, можно оставить пустым)")]
    public string cloneInputAxisButton = "";

    [Space(6)]
    [Tooltip("Какая XR-кнопка выключает режим копирования для текущей модели")]
    public VrButtonChoice cancelVrButton = VrButtonChoice.SecondaryButtonB;

    [Tooltip("Дополнительная кнопка для отмены/сброса (например, JoystickButton2 или B)")]
    public KeyCode cancelFallbackKey = KeyCode.JoystickButton2;

    [Tooltip("Имя кнопки в Input Manager для сброса (можно оставить пустым)")]
    public string cancelInputAxisButton = "";

    [Header("Куда ставить копию")]
    [Tooltip("Если не задано — копия ставится перед камерой")]
    public Transform spawnTarget;

    [Tooltip("Дистанция перед точкой спавна (м)")]
    public float spawnForwardDistance = 1.5f;

    [Tooltip("Задержка между копиями (сек)")]
    public float cloneCooldown = 0.2f;

    private GameObject _activeHeldBuilding;
    private bool _multiPlaceActive;
    private float _lastCloneTime = -10f;

    private bool _prevClonePressed;
    private bool _prevCancelPressed;

    private readonly List<GameObject> _createdCopies = new List<GameObject>();

    private void Update()
    {
        GameObject heldNow = DetectAnyHeldBuilding();

        // Если в руке появился объект — начинаем отслеживать его для многоразового копирования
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

        // Кнопка B (или выбранная кнопка отмены) останавливает многоразовое копирование
        if (cancelPressedThisFrame)
        {
            _multiPlaceActive = false;
            _activeHeldBuilding = null;
            return;
        }

        // По кнопке копирования создаём копию модели из руки, не сбрасывая её из руки
        if (_multiPlaceActive && _activeHeldBuilding != null && clonePressedThisFrame)
        {
            if (Time.time - _lastCloneTime >= cloneCooldown)
            {
                CloneHeldBuilding(_activeHeldBuilding);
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
                {
                    if (_createdCopies.Contains(comp.gameObject))
                        continue;

                    return comp.gameObject;
                }
            }
        }

        XRGrabInteractable[] grabbables = FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None);
        foreach (var grab in grabbables)
        {
            if (grab != null && grab.isSelected && !_createdCopies.Contains(grab.gameObject))
                return grab.gameObject;
        }

        return null;
    }

    private void CloneHeldBuilding(GameObject source)
    {
        if (source == null)
            return;

        Vector3 pos;
        Quaternion rot;

        if (spawnTarget != null)
        {
            pos = spawnTarget.position + spawnTarget.forward * spawnForwardDistance;
            rot = Quaternion.Euler(0f, spawnTarget.eulerAngles.y, 0f);
        }
        else if (Camera.main != null)
        {
            Transform cam = Camera.main.transform;
            pos = cam.position + cam.forward * spawnForwardDistance;
            rot = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);
        }
        else
        {
            pos = source.transform.position + Vector3.right * 1.5f;
            rot = source.transform.rotation;
        }

        GameObject copy = Instantiate(source, pos, rot);
        copy.name = source.name.Replace("(Clone)", "") + "_Copy";
        copy.transform.SetParent(null);
        copy.SetActive(true);

        XRGrabInteractable copyGrab = copy.GetComponent<XRGrabInteractable>();
        if (copyGrab != null && copyGrab.interactionManager != null)
        {
            var interactorsCopy = new List<IXRSelectInteractor>(copyGrab.interactorsSelecting);
            foreach (var sel in interactorsCopy)
            {
                copyGrab.interactionManager.SelectExit(sel, copyGrab);
            }
        }

        _createdCopies.Add(copy);
    }

    private void ReadButtonEdges(out bool cloneDown, out bool cancelDown)
    {
        bool cloneNow = IsButtonHeld(cloneVrButton, cloneFallbackKey, cloneInputAxisButton);
        bool cancelNow = IsButtonHeld(cancelVrButton, cancelFallbackKey, cancelInputAxisButton);

        cloneDown = cloneNow && !_prevClonePressed;
        cancelDown = cancelNow && !_prevCancelPressed;

        _prevClonePressed = cloneNow;
        _prevCancelPressed = cancelNow;
    }

    private bool IsButtonHeld(VrButtonChoice vrChoice, KeyCode fallbackKey, string axisButtonName)
    {
        bool pressed = false;

        if (fallbackKey != KeyCode.None && Input.GetKey(fallbackKey))
            pressed = true;

        if (!string.IsNullOrEmpty(axisButtonName) && Input.GetButton(axisButtonName))
            pressed = true;

        if (CheckHandDeviceButton(XRNode.LeftHand, vrChoice) || CheckHandDeviceButton(XRNode.RightHand, vrChoice))
            pressed = true;

        return pressed;
    }

    private bool CheckHandDeviceButton(XRNode node, VrButtonChoice choice)
    {
        UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid)
            return false;

        bool value = false;
        switch (choice)
        {
            case VrButtonChoice.GripButton:
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out value);
                break;
            case VrButtonChoice.TriggerButton:
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.triggerButton, out value);
                break;
            case VrButtonChoice.PrimaryButtonA:
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out value);
                break;
            case VrButtonChoice.SecondaryButtonB:
                device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out value);
                break;
        }

        return value;
    }
}