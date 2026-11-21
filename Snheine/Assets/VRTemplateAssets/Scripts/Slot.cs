using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

public class Slot : MonoBehaviour
{
    public GameObject ItemInSlot;
    public Image slotImage;
    public Color originalColor;

    private GameObject currentInteractorInTrigger = null; // кто сейчас в триггере (рука)

    void Start()
    {
        slotImage = GetComponentInChildren<Image>();
        if (slotImage != null)
            originalColor = slotImage.color;
    }

    void Update()
    {
        // === ЛОГИКА ПОМЕЩЕНИЯ В СЛОТ ===
        if (ItemInSlot == null && currentInteractorInTrigger != null)
        {
            // Проверяем, держит ли игрок предмет
            UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor interactor = currentInteractorInTrigger.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>();
            if (interactor != null && interactor.hasSelection)
            {
                GameObject heldObject = interactor.interactablesSelected[0].transform.gameObject;
                if (IsItem(heldObject))
                {
                    // Проверяем нажатие кнопки захвата (Grip)
                    if (IsGripButtonPressed(interactor))
                    {
                        InsertItem(heldObject);
                        // После помещения предмет перестаёт быть выбранным – сбрасываем
                        currentInteractorInTrigger = null;
                    }
                }
            }
        }

        // === ЛОГИКА ИЗВЛЕЧЕНИЯ ИЗ СЛОТА ===
        if (ItemInSlot != null && currentInteractorInTrigger != null)
        {
            UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor interactor = currentInteractorInTrigger.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>();
            if (interactor != null && IsGripButtonPressed(interactor))
            {
                Item itemComponent = ItemInSlot.GetComponent<Item>();
                if (itemComponent != null)
                {
                    UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grab = ItemInSlot.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                    if (grab != null) grab.enabled = false;

                    itemComponent.RemoveFromSlot();

                    if (grab != null)
                    {
                        grab.enabled = true;
                        // ИСПРАВЛЕННАЯ СТРОКА:
                        interactor.StartManualInteraction((UnityEngine.XR.Interaction.Toolkit.Interactables.IXRSelectInteractable)grab);
                    }
                }
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        // Запоминаем, что в триггере находится объект (скорее всего рука)
        if (other.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>() != null)
        {
            currentInteractorInTrigger = other.gameObject;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject == currentInteractorInTrigger)
            currentInteractorInTrigger = null;
    }

    private bool IsGripButtonPressed(UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor interactor)
    {
        // Проверяем, нажата ли кнопка Select (Grip) на этом интеракторе
        if (interactor is UnityEngine.XR.Interaction.Toolkit.Interactors.XRDirectInteractor direct)
        {
            // Можно проверить через InputDevice
            var hand = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(
                direct.GetComponentInParent<XRController>()?.controllerNode ?? UnityEngine.XR.XRNode.RightHand
            );
            if (hand.isValid && hand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool pressed))
                return pressed;
        }
        return false;
    }

    private bool IsItem(GameObject obj)
    {
        return obj.GetComponent<Item>() != null || obj.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() != null;
    }

    private void InsertItem(GameObject obj)
    {
        Item item = obj.GetComponent<Item>();
        if (item != null)
        {
            item.PlaceInSlot(this);
        }
        else
        {
            // Если нет Item – просто отключаем граббер
            UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grab = obj.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null) grab.enabled = false;
            obj.transform.SetParent(transform);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;
        }

        ItemInSlot = obj;
        SetColor();
    }

    public void SetColor()
    {
        if (slotImage != null) slotImage.color = Color.gray;
    }

    public void ResetColor()
    {
        if (slotImage != null) slotImage.color = originalColor;
    }

    public void RemoveItemFromSlot()
    {
        ItemInSlot = null;
        ResetColor();
    }
}