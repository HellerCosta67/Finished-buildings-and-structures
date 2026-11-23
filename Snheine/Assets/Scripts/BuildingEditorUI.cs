using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingEditorUI : MonoBehaviour
{
    [Header("Менеджер")]
    public BuildingEditorManager editor;

    [Header("Название")]
    public TMP_InputField nameInput;

    [Header("Этажи")]
    public TMP_Text floorLabel;
    public Button floorPlus;
    public Button floorMinus;

    [Header("Отделка (Массив кнопок)")]
    public FinishButton[] finishButtons;

    [Header("Основные кнопки")]
    public Button saveButton;
    public Button cancelButton;

    void Awake()
    {
        if (editor == null) editor = FindObjectOfType<BuildingEditorManager>();
    }

    void OnEnable()
    {
        if (editor != null) editor.onEditOpened.AddListener(RefreshUI);

        // Для кнопок этажей и отмены оставляем прямой вызов
        Wire(floorPlus, () => { editor.IncrementFloors(); RefreshUI(); });
        Wire(floorMinus, () => { editor.DecrementFloors(); RefreshUI(); });
        Wire(cancelButton, () => editor.CancelEdit());

        // Для кнопки сохранения используем корутину с задержкой
        Wire(saveButton, () => StartCoroutine(SaveWithDelay()));

        // Запускаем первичное обновление интерфейса при открытии
        StartCoroutine(InitialRefreshUI());
    }

    void OnDisable()
    {
        if (editor != null) editor.onEditOpened.RemoveListener(RefreshUI);
    }

    // Корутина для безопасного первичного обновления
    private IEnumerator InitialRefreshUI()
    {
        // Ждем один кадр, чтобы BuildingEditorManager успел 
        // назначить CurrentConfig и все данные инициализировались
        yield return null;
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (editor == null || editor.CurrentConfig == null) return;
        var cfg = editor.CurrentConfig;

        // --- Название ---
        if (nameInput != null)
            nameInput.text = cfg.gameObject.name.Replace("_Draft", "").Replace("_Template", "");

        // --- Этажи ---
        if (floorLabel != null)
            floorLabel.text = $"{cfg.CurrentFloorCount} / {cfg.MaxFloorCount}";

        if (floorPlus) floorPlus.interactable = cfg.CanIncreaseFloors;
        if (floorMinus) floorMinus.interactable = cfg.CanDecreaseFloors;

        // --- Отделка ---
        int currentIdx = cfg.CurrentFinishIndex;
        int availableCount = cfg.FinishCount;

        for (int i = 0; i < finishButtons.Length; i++)
        {
            var btn = finishButtons[i];
            if (btn == null) continue;

            // Если индекс превышает количество доступных материалов — скрываем кнопку
            if (i >= availableCount)
            {
                btn.HideButton();
                continue;
            }

            // Если материал есть — настраиваем и показываем кнопку
            // Метод Setup() сам вызовет gameObject.SetActive(true)
            btn.Setup(i, this);

            Material mat = cfg.availableFinishes[i];
            btn.SetPreviewColor(mat);
            btn.SetSelected(i == currentIdx);
        }
    }

    public void SelectFinishByIndex(int index)
    {
        if (editor == null || editor.CurrentConfig == null) return;

        editor.CurrentConfig.ApplyFinish(index);
        RefreshUI();
    }

    private void Wire(Button b, UnityEngine.Events.UnityAction a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(a);
    }

    // =========================================================
    // Корутина для безопасного сохранения в VR
    // =========================================================
    private IEnumerator SaveWithDelay()
    {
        yield return null;
        yield return null;

        if (editor != null)
            editor.SaveEdit();
    }
}