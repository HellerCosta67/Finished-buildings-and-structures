
using UnityEngine;

public class TutorialHighlighter : MonoBehaviour
{
    [Header("Основной RectTransform")]
    [SerializeField] private RectTransform overlayRect;

    [Header("Панели затемнения")]
    [SerializeField] private RectTransform dimmerTop;
    [SerializeField] private RectTransform dimmerBottom;
    [SerializeField] private RectTransform dimmerLeft;
    [SerializeField] private RectTransform dimmerRight;

    [Header("Рамка подсветки")]
    [SerializeField] private RectTransform highlightFrame;

    [Header("Окно подсказки")]
    [SerializeField] private RectTransform tutorialPanel;

    [Header("Камера")]
    [SerializeField] private Camera eventCamera;

    [Header("Визуальные настройки")]
    [SerializeField] private float highlightPadding = 12f;
    [SerializeField] private float panelSpacing = 30f;

    private RectTransform currentTarget;
    private Vector2 customPanelPosition;

    private void Awake()
    {
        if (overlayRect == null)
            overlayRect = transform as RectTransform;

        if (eventCamera == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();

            if (canvas != null)
                eventCamera = canvas.worldCamera;
        }

        Hide();
    }

    private void LateUpdate()
    {
        if (currentTarget != null)
            UpdateHighlight();
    }

    // Получение кнопки для подсветки
    public void Show(RectTransform target, Vector2 panelPosition)
    {
        if (target == null)
        {
            Debug.LogWarning(
                "[TutorialHighlighter] Не назначена кнопка для подсветки."
            );

            Hide();
            return;
        }

        currentTarget = target;
        customPanelPosition = panelPosition;

        if (highlightFrame != null)
            highlightFrame.gameObject.SetActive(true);

        if (dimmerTop != null)
            dimmerTop.gameObject.SetActive(true);

        if (dimmerBottom != null)
            dimmerBottom.gameObject.SetActive(true);

        if (dimmerLeft != null)
            dimmerLeft.gameObject.SetActive(true);

        if (dimmerRight != null)
            dimmerRight.gameObject.SetActive(true);

        UpdateHighlight();
    }

    // Скрытие подсветки
    public void Hide()
    {
        currentTarget = null;

        if (highlightFrame != null)
            highlightFrame.gameObject.SetActive(false);

        if (dimmerTop != null)
            dimmerTop.gameObject.SetActive(false);

        if (dimmerBottom != null)
            dimmerBottom.gameObject.SetActive(false);

        if (dimmerLeft != null)
            dimmerLeft.gameObject.SetActive(false);

        if (dimmerRight != null)
            dimmerRight.gameObject.SetActive(false);
    }

    // Расчёт положения выделяемой кнопки
    private void UpdateHighlight()
    {
        if (overlayRect == null || currentTarget == null)
            return;

        Vector3[] corners = new Vector3[4];
        currentTarget.GetWorldCorners(corners);

        Vector2 min = new Vector2(
            float.MaxValue,
            float.MaxValue
        );

        Vector2 max = new Vector2(
            float.MinValue,
            float.MinValue
        );

        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPoint =
                RectTransformUtility.WorldToScreenPoint(
                    eventCamera,
                    corners[i]
                );

            Vector2 localPoint;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                overlayRect,
                screenPoint,
                eventCamera,
                out localPoint))
            {
                return;
            }

            min = Vector2.Min(min, localPoint);
            max = Vector2.Max(max, localPoint);
        }

        // Добавляем отступ вокруг кнопки
        min -= Vector2.one * highlightPadding;
        max += Vector2.one * highlightPadding;

        Rect bounds = overlayRect.rect;

        // Ограничиваем выделение размерами Canvas
        min.x = Mathf.Clamp(min.x, bounds.xMin, bounds.xMax);
        min.y = Mathf.Clamp(min.y, bounds.yMin, bounds.yMax);

        max.x = Mathf.Clamp(max.x, bounds.xMin, bounds.xMax);
        max.y = Mathf.Clamp(max.y, bounds.yMin, bounds.yMax);

        if (max.x <= min.x || max.y <= min.y)
            return;

        Vector2 size = max - min;
        Vector2 center = (min + max) * 0.5f;

        // Рамка вокруг кнопки
        SetRect(highlightFrame, center, size);

        // Верхняя область затемнения
        SetRect(
            dimmerTop,
            new Vector2(
                bounds.center.x,
                (max.y + bounds.yMax) * 0.5f
            ),
            new Vector2(
                bounds.width,
                bounds.yMax - max.y
            )
        );

        // Нижняя область затемнения
        SetRect(
            dimmerBottom,
            new Vector2(
                bounds.center.x,
                (bounds.yMin + min.y) * 0.5f
            ),
            new Vector2(
                bounds.width,
                min.y - bounds.yMin
            )
        );

        // Левая область затемнения
        SetRect(
            dimmerLeft,
            new Vector2(
                (bounds.xMin + min.x) * 0.5f,
                center.y
            ),
            new Vector2(
                min.x - bounds.xMin,
                size.y
            )
        );

        // Правая область затемнения
        SetRect(
            dimmerRight,
            new Vector2(
                (max.x + bounds.xMax) * 0.5f,
                center.y
            ),
            new Vector2(
                bounds.xMax - max.x,
                size.y
            )
        );

        
    }

    // Установка положения и размера панели
    private void SetRect(
        RectTransform rect,
        Vector2 position,
        Vector2 size)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

}
