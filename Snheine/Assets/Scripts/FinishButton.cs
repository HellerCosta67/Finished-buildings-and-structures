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

    public void Setup(int index, BuildingEditorUI manager)
    {
        // ВАЖНО: Включаем кнопку обратно, если она была скрыта
        gameObject.SetActive(true);

        materialIndex = index;
        uiManager = manager;

        Button btn = GetComponent<Button>();
        if (btn != null)
        {
            btn.interactable = true; // На всякий случай делаем кликабельной
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(OnClick);
        }

        // Сбрасываем выделение
        SetSelected(false);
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

    // --- НОВЫЙ МЕТОД ДЛЯ СКРЫТИЯ КНОПКИ ---

    /// <summary>
    /// Полностью скрывает кнопку с экрана. 
    /// Если используется Layout Group, остальные кнопки сдвинутся на её место.
    /// </summary>
    public void HideButton()
    {
        gameObject.SetActive(false);
    }
}