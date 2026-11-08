using System;
using System.IO;
using System.Text;
using UnityEngine;

using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Управляет четырьмя (или более) World Space Canvas.
/// Открытие выполняется UI-кнопками на сцене через Button.onClick,
/// а не клавишами клавиатуры.
/// </summary>
public class VRCanvasManager : MonoBehaviour
{
    public enum CanvasFollowMode
    {
        FixedOnOpen, // Позиция фиксируется в момент открытия.
        FollowCamera // Canvas постоянно следует перед камерой.
    }

    [Serializable]
    public class CanvasEntry
    {
        [Tooltip("Canvas, который нужно открыть.")]
        public GameObject canvas;

        [Tooltip("Дистанция от камеры для этого Canvas, если не используется общая.")]
        [Min(0.1f)]
        public float distance = 2f;

        [Tooltip("Дополнительное смещение: X — вправо, Y — вверх, Z — вперёд.")]
        public Vector3 offset = Vector3.zero;

        [Tooltip("Использовать Global Distance вместо индивидуальной дистанции.")]
        public bool useGlobalDistance = true;
    }

    [Header("Камера VR")]
    [SerializeField] private Transform playerCamera;

    [Header("Canvas")]
    [SerializeField] private CanvasEntry[] canvases = new CanvasEntry[4];

    [Tooltip("При открытии одного интерфейса автоматически закрывать остальные.")]
    [SerializeField] private bool closeOtherCanvases = true;

    [Header("Расположение")]
    [Min(0.1f)]
    [SerializeField] private float globalDistance = 2f;

    [SerializeField] private Vector3 globalOffset = Vector3.zero;

    [SerializeField]
    private CanvasFollowMode followMode =
        CanvasFollowMode.FixedOnOpen;

    [Tooltip("Убирает наклон Canvas вверх/вниз, сохраняя его вертикальным.")]
    [SerializeField] private bool keepCanvasUpright = true;

    [Tooltip("Автоматически устанавливать Canvas в режим World Space.")]
    [SerializeField] private bool forceWorldSpace = true;

    private int activeCanvasIndex = -1;

    private void Awake()
    {
        FindCameraIfNeeded();

        if (canvases == null)
            return;

        foreach (CanvasEntry entry in canvases)
        {
            if (entry == null || entry.canvas == null)
                continue;

            Canvas canvasComponent = entry.canvas.GetComponent<Canvas>();

            if (forceWorldSpace && canvasComponent != null)
                canvasComponent.renderMode = RenderMode.WorldSpace;

            entry.canvas.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (followMode != CanvasFollowMode.FollowCamera)
            return;

        if (activeCanvasIndex < 0 || canvases == null ||
            activeCanvasIndex >= canvases.Length)
            return;

        CanvasEntry entry = canvases[activeCanvasIndex];

        if (entry != null && entry.canvas != null &&
            entry.canvas.activeSelf)
        {
            PlaceCanvas(entry);
        }
    }

    private void FindCameraIfNeeded()
    {
        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;
    }

    /// <summary>
    /// Открыть интерфейс по индексу.
    /// Для первой UI-кнопки передать 0, для второй — 1 и т.д.
    /// </summary>
    public void OpenCanvas(int index)
    {
        if (canvases == null || index < 0 || index >= canvases.Length)
        {
            Debug.LogWarning("[VRCanvasManager] Неверный индекс Canvas: " + index);
            return;
        }

        CanvasEntry entry = canvases[index];

        if (entry == null || entry.canvas == null)
        {
            Debug.LogWarning("[VRCanvasManager] Canvas не назначен для индекса " + index);
            return;
        }

        FindCameraIfNeeded();

        if (playerCamera == null)
        {
            Debug.LogError("[VRCanvasManager] Назначь VR-камеру в поле Player Camera.");
            return;
        }

        if (closeOtherCanvases)
            CloseAll();

        activeCanvasIndex = index;

        // Сначала активируем Canvas, затем размещаем перед камерой.
        entry.canvas.SetActive(true);
        PlaceCanvas(entry);
    }

    /// <summary>Закрывает все управляемые этим скриптом интерфейсы.</summary>
    public void CloseAll()
    {
        if (canvases != null)
        {
            foreach (CanvasEntry entry in canvases)
            {
                if (entry != null && entry.canvas != null)
                    entry.canvas.SetActive(false);
            }
        }

        activeCanvasIndex = -1;
    }

    /// <summary>Закрывает интерфейс с указанным индексом.</summary>
    public void CloseCanvas(int index)
    {
        if (canvases == null || index < 0 || index >= canvases.Length)
            return;

        CanvasEntry entry = canvases[index];

        if (entry != null && entry.canvas != null)
            entry.canvas.SetActive(false);

        if (activeCanvasIndex == index)
            activeCanvasIndex = -1;
    }

    /// <summary>Переключает видимость интерфейса с указанным индексом.</summary>
    public void ToggleCanvas(int index)
    {
        if (canvases == null || index < 0 || index >= canvases.Length)
            return;

        CanvasEntry entry = canvases[index];

        if (entry == null || entry.canvas == null)
            return;

        if (entry.canvas.activeSelf)
            CloseCanvas(index);
        else
            OpenCanvas(index);
    }

    private void PlaceCanvas(CanvasEntry entry)
    {
        if (playerCamera == null || entry == null || entry.canvas == null)
            return;

        Transform cam = playerCamera;

        Vector3 forward = cam.forward;

        if (keepCanvasUpright)
        {
            forward.y = 0f;

            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
        }

        forward.Normalize();

        Vector3 right = keepCanvasUpright
            ? Vector3.Cross(Vector3.up, forward).normalized
            : cam.right;

        Vector3 up = keepCanvasUpright ? Vector3.up : cam.up;

        float distance = entry.useGlobalDistance
            ? globalDistance
            : entry.distance;

        Vector3 offset = globalOffset + entry.offset;

        Transform canvasTransform = entry.canvas.transform;

        canvasTransform.position =
            cam.position +
            forward * distance +
            right * offset.x +
            up * offset.y +
            forward * offset.z;

        // Лицевая сторона Canvas направлена к камере.
        Vector3 lookDirection = cam.position - canvasTransform.position;

        if (keepCanvasUpright)
            lookDirection.y = 0f;

        if (lookDirection.sqrMagnitude > 0.0001f)
        {
            canvasTransform.rotation =
                Quaternion.LookRotation(-lookDirection.normalized, Vector3.up);
        }
    }

    // Эти методы удобно назначать напрямую в Button -> On Click().
    public void OpenCanvas0() { OpenCanvas(0); }
    public void OpenCanvas1() { OpenCanvas(1); }
    public void OpenCanvas2() { OpenCanvas(2); }
    public void OpenCanvas3() { OpenCanvas(3); }

    public void CloseAllCanvases() { CloseAll(); }
}
