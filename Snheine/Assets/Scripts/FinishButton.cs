using UnityEngine;
using UnityEngine.UI;

public class FinishButton : MonoBehaviour
{
    [Tooltip("Material index (0, 1, 2...).")]
    public int materialIndex;

    [Header("Selection Visuals")]
    public GameObject selectionHighlight;

    [Tooltip("RawImage on the button instead of a standard Image.")]
    public RawImage buttonImage;

    private BuildingEditorUI _uiManager;

    public void Setup(int index, BuildingEditorUI manager)
    {
        gameObject.SetActive(true);

        materialIndex = index;
        _uiManager = manager;

        Button button = GetComponent<Button>();
        if (button != null)
        {
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(HandleClick);
        }

        SetSelected(false);
    }

    private void HandleClick()
    {
        if (_uiManager != null)
        {
            _uiManager.SelectFinishByIndex(materialIndex);
        }
    }

    public void SetSelected(bool isSelected)
    {
        if (selectionHighlight != null)
        {
            selectionHighlight.SetActive(isSelected);
        }

        transform.localScale = isSelected ? Vector3.one * 1.1f : Vector3.one;
    }

    public void SetPreviewColor(Material material)
    {
        if (buttonImage == null || material == null)
        {
            return;
        }

        ApplyPreviewTexture(material);
        ApplyPreviewTint(material);
    }

    public void HideButton()
    {
        gameObject.SetActive(false);
    }

    private void ApplyPreviewTexture(Material material)
    {
        Texture previewTexture = null;
        if (material.HasProperty("_BaseMap"))
        {
            previewTexture = material.GetTexture("_BaseMap");
        }
        else if (material.HasProperty("_MainTex"))
        {
            previewTexture = material.GetTexture("_MainTex");
        }

        if (previewTexture != null)
        {
            buttonImage.texture = previewTexture;
        }
    }

    private void ApplyPreviewTint(Material material)
    {
        if (material.HasProperty("_Color"))
        {
            buttonImage.color = material.color;
        }
        else if (material.HasProperty("_BaseColor"))
        {
            buttonImage.color = material.GetColor("_BaseColor");
        }
    }
}
