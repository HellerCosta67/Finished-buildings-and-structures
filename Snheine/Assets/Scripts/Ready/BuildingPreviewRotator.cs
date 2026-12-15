using UnityEngine;

public class BuildingPreviewRotator : MonoBehaviour
{
    [Header("Rotation")]
    public float rotationSpeed = 20f;

    [Header("Model Scale")]
    public float previewScale = 0.1f;

    private GameObject _currentBuilding;

    public void Setup(GameObject building)
    {
        _currentBuilding = building;

        if (_currentBuilding == null)
        {
            return;
        }

        _currentBuilding.transform.localScale *= previewScale;
    }

    private void Update()
    {
        if (_currentBuilding == null)
        {
            return;
        }

        _currentBuilding.transform.Rotate(
            Vector3.up,
            rotationSpeed * Time.deltaTime,
            Space.World
        );
    }

    public void ClearPreview()
    {
        _currentBuilding = null;
    }
}