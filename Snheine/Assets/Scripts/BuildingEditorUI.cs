using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingEditorUI : MonoBehaviour
{
    [Header("ћенеджер")]
    public BuildingEditorManager editor;

    [Header("Ётажи")]
    public TMP_Text floorLabel;
    public Button floorPlus;
    public Button floorMinus;

    [Header("ќтделка")]
    public TMP_Text materialLabel;
    public Image materialPreview;      // Image на канвасе Ч покажет выбранный материал
    public Button materialNext;
    public Button materialPrev;

    [Header(" нопки")]
    public Button saveButton;
    public Button cancelButton;

    void Awake()
    {
        if (editor == null) editor = FindObjectOfType<BuildingEditorManager>();
    }

    void OnEnable()
    {
        if (editor != null)
            editor.onEditOpened.AddListener(RefreshUI);

        Wire(floorPlus, () => { editor.IncrementFloors(); RefreshUI(); });
        Wire(floorMinus, () => { editor.DecrementFloors(); RefreshUI(); });
        Wire(materialNext, () => { editor.NextFinish(); RefreshUI(); });
        Wire(materialPrev, () => { editor.PrevFinish(); RefreshUI(); });
        Wire(saveButton, () => editor.SaveEdit());
        Wire(cancelButton, () => editor.CancelEdit());
    }

    void OnDisable()
    {
        if (editor != null)
            editor.onEditOpened.RemoveListener(RefreshUI);
    }

    /// <summary>
    /// ќбновл€ет тексты, превью и доступность кнопок по текущему состо€нию черновика.
    /// </summary>
    public void RefreshUI()
    {
        if (editor == null || editor.CurrentConfig == null) return;
        var cfg = editor.CurrentConfig;

        // ---- Ётажи ----
        if (floorLabel != null)
            floorLabel.text = $"{cfg.CurrentFloorCount} / {cfg.MaxFloorCount}";

        if (floorPlus) floorPlus.interactable = cfg.CanIncreaseFloors;
        if (floorMinus) floorMinus.interactable = cfg.CanDecreaseFloors;

        // ---- ќтделка ----
        int count = cfg.FinishCount;
        if (count > 0)
        {
            int idx = Mathf.Clamp(cfg.CurrentFinishIndex, 0, count - 1);
            Material m = cfg.availableFinishes[idx];

            if (materialLabel)
                materialLabel.text = (m != null) ? m.name : "-";

            if (materialPreview)
                materialPreview.material = m;
        }
        else
        {
            if (materialLabel) materialLabel.text = "-";
        }

        if (materialNext) materialNext.interactable = count > 1;
        if (materialPrev) materialPrev.interactable = count > 1;
    }

    private void Wire(Button b, UnityEngine.Events.UnityAction a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(a);
    }
}