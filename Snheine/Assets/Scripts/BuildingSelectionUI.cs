
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingSelectionUI : MonoBehaviour
{
    [Header("Canvas действий")]
    public GameObject actionCanvas;
    public TextMeshProUGUI selectedBuildingName;
    public Image selectedBuildingImage;

    public void SelectBuilding(GameObject button)
    {
        if (button == null)
        {
            Debug.LogWarning("[BuildingSelectionUI] Кнопка не назначена!");
            return;
        }

        // Получаем название здания с кнопки
        TextMeshProUGUI buttonText =
            button.GetComponentInChildren<TextMeshProUGUI>();

        string buildingName = button.name;

        if (buttonText != null)
            buildingName = buttonText.text;

        // Передаём название во второй Canvas
        if (selectedBuildingName != null)
            selectedBuildingName.text = buildingName;

        // Получаем изображение из дочернего Image кнопки
        Image[] images = button.GetComponentsInChildren<Image>(true);

        Image buttonImage = null;

        foreach (Image img in images)
        {
            if (img.gameObject != button)
            {
                buttonImage = img;
                break;
            }
        }

        // Передаём изображение во второй Canvas
        if (selectedBuildingImage != null)
        {
            if (buttonImage != null && buttonImage.sprite != null)
            {
                selectedBuildingImage.sprite = buttonImage.sprite;
                selectedBuildingImage.enabled = true;
            }
            else
            {
                selectedBuildingImage.sprite = null;
                selectedBuildingImage.enabled = false;

                Debug.LogWarning(
                    "[BuildingSelectionUI] У кнопки нет спрайта!"
                );
            }
        }

        // Показываем второй Canvas, не скрывая первый
        if (actionCanvas != null)
            actionCanvas.SetActive(true);
    }
}
