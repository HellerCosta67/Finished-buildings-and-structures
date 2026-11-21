using UnityEngine;
using UnityEngine.UI;

public class FinishButton : MonoBehaviour
{
    [Tooltip("Индекс материала (0, 1, 2...)")]
    public int materialIndex;

    [Header("Визуализация выбора")]
    public GameObject selectionHighlight;

    [Tooltip("RawImage самой кнопки (вместо обычного Image)")]
    public RawImage buttonImage;

    private BuildingEditorUI uiManager;

    // ЭТОТ МЕТОД БЫЛ УДАЛЕН - возвращаем его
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

    // ЭТОТ МЕТОД ТОЖЕ БЫЛ УДАЛЕН - возвращаем
    private void OnClick()
    {
        if (uiManager != null)
        {
            uiManager.SelectFinishByIndex(materialIndex);
        }
    }

    // И ЭТОТ МЕТОД БЫЛ УДАЛЕН - возвращаем
    public void SetSelected(bool isSelected)
    {
        if (selectionHighlight != null)
            selectionHighlight.SetActive(isSelected);

        transform.localScale = isSelected ? Vector3.one * 1.1f : Vector3.one;
    }

    // Этот метод у вас остался, он работает с текстурой
    public void SetPreviewColor(Material mat)
    {
        if (buttonImage != null && mat != null)
        {
            Texture tex = null;
            if (mat.HasProperty("_BaseMap"))
                tex = mat.GetTexture("_BaseMap"); // URP
            else if (mat.HasProperty("_MainTex"))
                tex = mat.GetTexture("_MainTex"); // Built-in

            if (tex != null)
                buttonImage.texture = tex;

            if (mat.HasProperty("_Color"))
                buttonImage.color = mat.color;
            else if (mat.HasProperty("_BaseColor"))
                buttonImage.color = mat.GetColor("_BaseColor");
        }
    }
}