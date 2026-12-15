using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Управляет позиционированием и ориентацией мировых UI-канвасов относительно VR-камеры игрока.
/// </summary>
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
    [FormerlySerializedAs("playerCamera")]
    [SerializeField] private Transform _playerCamera;

    [Header("Интерфейсы")]
    [FormerlySerializedAs("canvases")]
    [SerializeField] private CanvasEntry[] _canvases;

    [Header("Настройки")]
    [FormerlySerializedAs("keepCanvasUpright")]
    [SerializeField] private bool _isCanvasUpright = true;

    [FormerlySerializedAs("forceWorldSpace")]
    [SerializeField] private bool _isWorldSpaceForced = true;

    private void Awake()
    {
        FindCamera();
        InitializeCanvases();
    }

    private void LateUpdate()
    {
        FindCamera();
        if (_playerCamera == null || _canvases == null)
        {
            return;
        }

        foreach (CanvasEntry entry in _canvases)
        {
            if (entry != null && entry.canvas != null)
            {
                PositionCanvas(entry);
            }
        }
    }

    private void InitializeCanvases()
    {
        if (_canvases == null)
        {
            return;
        }

        foreach (CanvasEntry entry in _canvases)
        {
            if (entry == null || entry.canvas == null)
            {
                continue;
            }

            Canvas canvasComponent = entry.canvas.GetComponent<Canvas>();
            if (_isWorldSpaceForced && canvasComponent != null)
            {
                canvasComponent.renderMode = RenderMode.WorldSpace;
            }
        }
    }

    private void FindCamera()
    {
        if (_playerCamera == null && Camera.main != null)
        {
            _playerCamera = Camera.main.transform;
        }
    }

    private void PositionCanvas(CanvasEntry entry)
    {
        Transform canvasTransform = entry.canvas.transform;
        Vector3 forward = CalculateForwardDirection(_playerCamera);
        Vector3 right = _isCanvasUpright ? Vector3.Cross(Vector3.up, forward).normalized : _playerCamera.right;
        Vector3 up = _isCanvasUpright ? Vector3.up : _playerCamera.up;

        Vector3 targetPosition = CalculateTargetPosition(entry, forward, right, up);
        canvasTransform.position = targetPosition;

        UpdateCanvasRotation(canvasTransform, targetPosition);
    }

    private Vector3 CalculateForwardDirection(Transform cameraTransform)
    {
        Vector3 forward = cameraTransform.forward;

        if (_isCanvasUpright)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }
        }

        return forward.normalized;
    }

    private Vector3 CalculateTargetPosition(CanvasEntry entry, Vector3 forward, Vector3 right, Vector3 up)
    {
        float clampedDistance = Mathf.Max(0.1f, entry.distance);
        return _playerCamera.position
            + forward * clampedDistance
            + right * entry.offset.x
            + up * entry.offset.y
            + forward * entry.offset.z;
    }

    private void UpdateCanvasRotation(Transform canvasTransform, Vector3 targetPosition)
    {
        Vector3 directionToCamera = _playerCamera.position - targetPosition;
        if (_isCanvasUpright)
        {
            directionToCamera.y = 0f;
        }

        if (directionToCamera.sqrMagnitude > 0.0001f)
        {
            Vector3 upVector = _isCanvasUpright ? Vector3.up : _playerCamera.up;
            canvasTransform.rotation = Quaternion.LookRotation(-directionToCamera.normalized, upVector);
        }
    }
}