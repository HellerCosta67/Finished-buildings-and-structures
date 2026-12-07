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

        Wire(floorPlus, () => { editor.IncrementFloors(); RefreshUI(); });
        Wire(floorMinus, () => { editor.DecrementFloors(); RefreshUI(); });
        Wire(cancelButton, () => editor.CancelEdit());
        Wire(saveButton, () => StartCoroutine(SaveWithDelay()));

        StartCoroutine(InitialRefreshUI());
    }

    void OnDisable()
    {
        if (editor != null) editor.onEditOpened.RemoveListener(RefreshUI);
    }

    // ---------- Тестовые обёртки ----------
    public void SaveNow() { if (editor != null) editor.SaveEdit(); }
    public void RefreshUINow() => RefreshUI();
    public void CallAwakeForTest() => Awake();
    // --------------------------------------

    private IEnumerator InitialRefreshUI()
    {
        yield return null;
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (editor == null || editor.CurrentConfig == null) return;
        var cfg = editor.CurrentConfig;

        if (nameInput != null)
            nameInput.text = cfg.gameObject.name.Replace("_Draft", "").Replace("_Template", "");

        if (floorLabel != null)
            floorLabel.text = $"{cfg.CurrentFloorCount} / {cfg.MaxFloorCount}";

        if (floorPlus) floorPlus.interactable = cfg.CanIncreaseFloors;
        if (floorMinus) floorMinus.interactable = cfg.CanDecreaseFloors;

        int currentIdx = cfg.CurrentFinishIndex;
        int availableCount = cfg.FinishCount;

        for (int i = 0; i < finishButtons.Length; i++)
        {
            var btn = finishButtons[i];
            if (btn == null) continue;

            if (i >= availableCount)
            {
                btn.HideButton();
                continue;
            }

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

    private IEnumerator SaveWithDelay()
    {
        yield return null;
        yield return null;
        if (editor != null) editor.SaveEdit();
    }
}