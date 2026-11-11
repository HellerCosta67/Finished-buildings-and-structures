using System;
using UnityEngine;

/// <summary>
/// Постоянно размещает назначенные World Space Canvas перед VR-камерой.
/// Не открывает и не закрывает интерфейсы.
/// Позиция обновляется даже тогда, когда Canvas выключен.
/// </summary>
public class VRCanvasManager : MonoBehaviour
{
    [Serializable]
    public class CanvasEntry
    {
        [Tooltip("Canvas, который нужно размещать перед камерой.")]
        public GameObject canvas;

        [Min(0.1f)]
        [Tooltip("Расстояние от камеры до Canvas.")]
        public float distance = 2f;

        [Tooltip("Смещение: X — вправо, Y — вверх, Z — вперёд.")]
        public Vector3 offset = Vector3.zero;
    }

    [Header("VR-камера")]
    [Tooltip("Камера внутри XR Origin. Если не назначена, используется Camera.main.")]
    [SerializeField] private Transform playerCamera;

    [Header("Интерфейсы")]
    [Tooltip("Добавь сюда все Canvas. Скрипт не меняет их Active/Inactive состояние.")]
    [SerializeField] private CanvasEntry[] canvases;

    [Header("Настройки")]
    [Tooltip("Оставлять Canvas вертикальным, без наклона вверх/вниз.")]
    [SerializeField] private bool keepCanvasUpright = true;

    [Tooltip("Автоматически переводить Canvas в режим World Space.")]
    [SerializeField] private bool forceWorldSpace = true;

    private void Awake()
    {
        FindCamera();

        if (canvases == null) return;

        foreach (CanvasEntry entry in canvases)
        {
            if (entry == null || entry.canvas == null) continue;

            Canvas canvasComponent = entry.canvas.GetComponent<Canvas>();

            if (forceWorldSpace && canvasComponent != null)
                canvasComponent.renderMode = RenderMode.WorldSpace;
        }
    }

    private void LateUpdate()
    {
        FindCamera();

        if (playerCamera == null || canvases == null) return;

        // Обновляем ВСЕ Canvas, в том числе выключенные.
        foreach (CanvasEntry entry in canvases)
        {
            if (entry != null && entry.canvas != null)
                PositionCanvas(entry);
        }
    }

    private void FindCamera()
    {
        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;
    }

    private void PositionCanvas(CanvasEntry entry)
    {
        Transform cam = playerCamera;
        Transform canvasTransform = entry.canvas.transform;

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

        Vector3 targetPosition =
            cam.position +
            forward * Mathf.Max(0.1f, entry.distance) +
            right * entry.offset.x +
            up * entry.offset.y +
            forward * entry.offset.z;

        canvasTransform.position = targetPosition;

        // Лицевая сторона Canvas (+Z) должна быть обращена к камере.
        // Поэтому forward Canvas направляем ОТ камеры, иначе текст зеркалится.
        Vector3 directionToCamera = cam.position - targetPosition;

        if (keepCanvasUpright)
            directionToCamera.y = 0f;

        if (directionToCamera.sqrMagnitude > 0.0001f)
        {
            Vector3 upVector = keepCanvasUpright ? Vector3.up : cam.up;

            canvasTransform.rotation =
                Quaternion.LookRotation(-directionToCamera.normalized, upVector);
        }
    }
}