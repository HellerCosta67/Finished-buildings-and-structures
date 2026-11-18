using System;
using UnityEngine;

public class VRCanvasManager : MonoBehaviour
{
    [Serializable]
    public class CanvasEntry
    {
        public GameObject canvas;
        [Min(0.1f)] public float distance = 2f;
        public Vector3 offset = Vector3.zero;
    }

    [Header("VR-камера")]
    [SerializeField] private Transform playerCamera;

    [Header("Интерфейсы")]
    [SerializeField] private CanvasEntry[] canvases;

    [Header("Настройки")]
    [SerializeField] private bool keepCanvasUpright = true;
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

        foreach (CanvasEntry entry in canvases)
        {
            if (entry != null && entry.canvas != null)
                PositionCanvas(entry); // Теперь Canvas_redakt снова летает за камерой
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
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        }
        forward.Normalize();

        Vector3 right = keepCanvasUpright ? Vector3.Cross(Vector3.up, forward).normalized : cam.right;
        Vector3 up = keepCanvasUpright ? Vector3.up : cam.up;

        Vector3 targetPosition = cam.position +
                                 forward * Mathf.Max(0.1f, entry.distance) +
                                 right * entry.offset.x +
                                 up * entry.offset.y +
                                 forward * entry.offset.z;

        canvasTransform.position = targetPosition;

        Vector3 directionToCamera = cam.position - targetPosition;
        if (keepCanvasUpright) directionToCamera.y = 0f;

        if (directionToCamera.sqrMagnitude > 0.0001f)
        {
            Vector3 upVector = keepCanvasUpright ? Vector3.up : cam.up;
            canvasTransform.rotation = Quaternion.LookRotation(-directionToCamera.normalized, upVector);
        }
    }
}