
using UnityEngine;

public class BuildingPreviewRotator : MonoBehaviour
{
    [Header("Вращение")]
    public float rotationSpeed = 20f;

    [Header("Размер модели")]
    public float previewScale = 0.1f;

    private GameObject currentBuilding;

    public void Setup(GameObject building)
    {
        currentBuilding = building;

        if (currentBuilding == null) return;

        // Устанавливаем одинаковый коэффициент масштаба
        currentBuilding.transform.localScale *= previewScale;
    }

    private void Update()
    {
        if (currentBuilding == null) return;

        currentBuilding.transform.Rotate(
            Vector3.up,
            rotationSpeed * Time.deltaTime,
            Space.World
        );
    }

    public void ClearPreview()
    {
        currentBuilding = null;
    }
}
