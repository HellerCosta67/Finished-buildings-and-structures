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

    // ---------- Тестовые обёртки ----------
    public Transform PlayerCamera => playerCamera;
    public CanvasEntry[] Canvases => canvases;
    public bool KeepCanvasUpright => keepCanvasUpright;
    public bool ForceWorldSpace => forceWorldSpace;

    public void SetCanvasesForTest(CanvasEntry[] entries) => canvases = entries;
    public void SetCameraForTest(Transform cam) => playerCamera = cam;
    public void SetKeepUprightForTest(bool value) => keepCanvasUpright = value;
    public void SetForceWorldSpaceForTest(bool value) => forceWorldSpace = value;
    public void CallAwakeForTest() => Awake();
    public void CallLateUpdateForTest() => LateUpdate();
    // --------------------------------------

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

        Vector3 targetPosition = ComputeTargetPosition(
            cam.position, cam.forward, cam.right, cam.up, entry, keepCanvasUpright);

        canvasTransform.position = targetPosition;

        canvasTransform.rotation = ComputeTargetRotation(
            cam.position, targetPosition, cam.up, keepCanvasUpright);
    }

    // ---------- Чистые функции (тестируются отдельно) ----------
    public static Vector3 ComputeTargetPosition(
        Vector3 camPos, Vector3 camForward, Vector3 camRight, Vector3 camUp,
        CanvasEntry entry, bool keepUpright)
    {
        Vector3 forward = camForward;
        if (keepUpright)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        }
        forward.Normalize();

        Vector3 right = keepUpright
            ? Vector3.Cross(Vector3.up, forward).normalized
            : camRight;
        Vector3 up = keepUpright ? Vector3.up : camUp;

        return camPos
             + forward * Mathf.Max(0.1f, entry.distance)
             + right * entry.offset.x
             + up * entry.offset.y
             + forward * entry.offset.z;
    }

    public static Quaternion ComputeTargetRotation(
        Vector3 camPos, Vector3 targetPos, Vector3 camUp, bool keepUpright)
    {
        Vector3 directionToCamera = camPos - targetPos;
        if (keepUpright) directionToCamera.y = 0f;

        if (directionToCamera.sqrMagnitude <= 0.0001f)
            return Quaternion.identity;

        Vector3 upVector = keepUpright ? Vector3.up : camUp;
        return Quaternion.LookRotation(-directionToCamera.normalized, upVector);
    }
    // --------------------------------------------------------------
}