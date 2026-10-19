using UnityEngine;
using UnityEngine.UI;

public class FinishButton : MonoBehaviour
{
    [Tooltip("Индекс материала (0, 1, 2...)")]
    public int materialIndex;

    [Header("Визуализация выбора")]
    public GameObject selectionHighlight;

    [Tooltip("Картинка самой кнопки (Image)")]
    public UnityEngine.UI.Image buttonImage;

    private BuildingEditorUI uiManager;

    public void Setup(int index, BuildingEditorUI manager)
    {
        materialIndex = index;
        uiManager = manager;

        Button btn = GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(OnClick);
        }
    }

    private void OnClick()
    {
        if (uiManager != null)
        {
            uiManager.SelectFinishByIndex(materialIndex);
        }
    }

    public void SetSelected(bool isSelected)
    {
        if (selectionHighlight != null)
            selectionHighlight.SetActive(isSelected);

        transform.localScale = isSelected ? Vector3.one * 1.1f : Vector3.one;
    }

    public void SetPreviewColor(Material mat)
    {
        if (buttonImage != null && mat != null)
        {
            if (mat.HasProperty("_Color")) buttonImage.color = mat.color;
            else if (mat.HasProperty("_BaseColor")) buttonImage.color = mat.GetColor("_BaseColor");
        }
    }
}