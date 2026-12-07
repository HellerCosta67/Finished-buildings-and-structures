using UnityEngine;

public class BuildingPreviewRotator : MonoBehaviour
{
    [Header("Вращение")]
    public float rotationSpeed = 20f;

    [Header("Размер модели")]
    public float previewScale = 0.1f;

    private GameObject currentBuilding;

    // ---------- Тестовые обёртки ----------
    public GameObject CurrentBuilding => currentBuilding;
    // --------------------------------------

    public void Setup(GameObject building)
    {
        currentBuilding = building;
        if (currentBuilding == null) return;
        currentBuilding.transform.localScale *= previewScale;
    }

    public void TickRotation(float deltaTime)
    {
        if (currentBuilding == null) return;
        currentBuilding.transform.Rotate(Vector3.up, rotationSpeed * deltaTime, Space.World);
    }

    private void Update() => TickRotation(Time.deltaTime);

    public void ClearPreview()
    {
        currentBuilding = null;
    }
}