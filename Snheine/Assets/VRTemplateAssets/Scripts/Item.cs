using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class Item : MonoBehaviour
{
    public bool inSlot = false;
    public Slot currentSlot = null;

    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable;
    private Rigidbody rb;
    private Vector3 originalScale; // запоминаем исходный размер

    void Start()
    {
        grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (grabInteractable == null)
            grabInteractable = gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

        rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.isKinematic = false;
        }

        originalScale = transform.localScale; // сохраняем масштаб

        // Подписываемся на захват (но он не сработает, пока граббер выключен – мы используем другой способ)
        grabInteractable.selectEntered.AddListener(OnGrabbed);
    }

    // Этот метод вызывается, когда предмет уже схвачен (но мы будем включать граббер заранее)
    private void OnGrabbed(SelectEnterEventArgs args)
    {
        // Если предмет в слоте – извлекаем его (но этот метод не сработает, если граббер выключен,
        // поэтому мы извлекаем в другом месте, а здесь просто страховка)
        if (inSlot && currentSlot != null)
        {
            RemoveFromSlot();
        }
    }

    // Метод для помещения в слот (вызывается из Slot)
    public void PlaceInSlot(Slot slot)
    {
        inSlot = true;
        currentSlot = slot;

        // Отключаем граббер
        if (grabInteractable != null)
            grabInteractable.enabled = false;

        // Отключаем физику
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        // Становимся дочерним объектом слота
        transform.SetParent(slot.transform);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one; // масштабируем относительно слота (если слот имеет масштаб 1)
    }

    // Метод для извлечения из слота (вызывается из Slot при попытке взять)
    public void RemoveFromSlot()
    {
        if (!inSlot || currentSlot == null) return;

        // Открепляем от слота
        transform.SetParent(null);
        transform.localScale = originalScale; // восстанавливаем исходный размер

        // Включаем физику
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }

        // Включаем граббер
        if (grabInteractable != null)
            grabInteractable.enabled = true;

        // Убираем ссылки
        currentSlot.RemoveItemFromSlot(); // очищаем слот
        inSlot = false;
        currentSlot = null;
    }

    private void OnDestroy()
    {
        if (grabInteractable != null)
            grabInteractable.selectEntered.RemoveListener(OnGrabbed);
    }
}