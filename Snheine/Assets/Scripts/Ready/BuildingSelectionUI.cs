using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingSelectionUI : MonoBehaviour
{
    [Header("Action Canvas")]
    public TextMeshProUGUI selectedBuildingName;
    public Image selectedBuildingImage;

    public void SelectBuilding(GameObject button)
    {
        if (button == null)
        {
            Debug.LogWarning("[BuildingSelectionUI] Button is not assigned.");
            return;
        }

        string buildingName = ResolveBuildingName(button);
        if (selectedBuildingName != null)
        {
            selectedBuildingName.text = buildingName;
        }

        ApplyBuildingSprite(FindChildImage(button));
    }

    private string ResolveBuildingName(GameObject button)
    {
        TextMeshProUGUI buttonText = button.GetComponentInChildren<TextMeshProUGUI>();
        if (buttonText != null && !string.IsNullOrEmpty(buttonText.text))
        {
            return buttonText.text;
        }

        return button.name;
    }

    private Image FindChildImage(GameObject button)
    {
        Image[] images = button.GetComponentsInChildren<Image>(true);
        foreach (Image img in images)
        {
            if (img != null && img.gameObject != button)
            {
                return img;
            }
        }

        return null;
    }

    private void ApplyBuildingSprite(Image buttonImage)
    {
        if (selectedBuildingImage == null)
        {
            return;
        }

        if (buttonImage != null && buttonImage.sprite != null)
        {
            selectedBuildingImage.sprite = buttonImage.sprite;
            selectedBuildingImage.enabled = true;
            return;
        }

        selectedBuildingImage.sprite = null;
        selectedBuildingImage.enabled = false;
        Debug.LogWarning("[BuildingSelectionUI] Button does not have a sprite.");
    }
}