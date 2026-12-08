using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Управляет пошаговым обучением, привязанным к появлению конкретных Canvas.
/// </summary>
public class TutorialManager : MonoBehaviour
{
    #region Data Types

    [Serializable]
    public class TutorialStep
    {
        [Header("Содержание подсказки")]
        public string title;

        [TextArea(3, 6)]
        public string description;

        [Header("Положение окна подсказки")]
        public Vector2 panelPosition;

        [Header("Поворот окна подсказки")]
        public Vector3 panelRotation;

        [Header("Элементы, которые не затемняются")]
        public Canvas[] elementsAboveDimmer;
    }

    [Serializable]
    public class CanvasSequence
    {
        [Header("Рабочий Canvas")]
        public GameObject canvas;

        [Header("Блокировка рабочего Canvas")]
        public CanvasGroup canvasGroup;

        [Header("Панель затемнения")]
        public GameObject dimmer;

        [Header("Название последовательности")]
        public string sequenceName;

        [Header("Подсказки")]
        public TutorialStep[] steps;
    }

    private sealed class CanvasSortingState
    {
        public bool overrideSorting;
        public int sortingOrder;
    }

    #endregion

    #region Serialized Fields

    [Header("Основные панели")]
    [SerializeField] private GameObject welcomePanel;
    [SerializeField] private GameObject tutorialOverlay;
    [SerializeField] private GameObject tutorialPanel;

    [Header("Кнопки приветственного окна")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button skipButton;

    [Header("Тексты обучающего окна")]
    [SerializeField] private TextMeshProUGUI tutorialTitle;
    [SerializeField] private TextMeshProUGUI tutorialDescription;
    [SerializeField] private TextMeshProUGUI stepCounter;

    [Header("Кнопка закрытия подсказки")]
    [SerializeField] private Button closeButton;

    [Header("Настройки порядка отображения")]
    [SerializeField] private int highlightedSortingOrder = 95;

    [Header("Последовательности обучения")]
    [SerializeField] private CanvasSequence[] sequences;

    #endregion

    #region Runtime State

    private readonly Queue<int> sequenceQueue = new Queue<int>();
    private readonly Dictionary<Canvas, CanvasSortingState> originalSortingStates =
        new Dictionary<Canvas, CanvasSortingState>();

    private bool[] previousCanvasStates;
    private bool[] sequenceWasQueued;

    private bool tutorialStarted;
    private bool tutorialSkipped;
    private bool showingStep;

    private int currentSequenceIndex = -1;
    private int currentStepIndex = -1;
    private CanvasGroup currentCanvasGroup;

    public bool IsTutorialActive => tutorialStarted && !tutorialSkipped;

    private int SequenceCount => sequences?.Length ?? 0;

    private RectTransform TutorialPanelRect =>
        tutorialPanel != null ? tutorialPanel.GetComponent<RectTransform>() : null;

    #endregion

    #region Unity Lifecycle

    private void Awake()
    {
        ValidateConfiguration();
        InitializeRuntimeState();
        RegisterButtonHandlers();
        ShowWelcomePanel();
    }

    private void OnDestroy()
    {
        UnregisterButtonHandlers();
        EndCurrentSequence();
    }

    private void Update()
    {
        if (!IsTutorialActive) return;

        TrackCanvasTransitions();
        AdvanceTutorialState();
    }

    #endregion

    #region Public API

    public void StartTutorial()
    {
        if (tutorialStarted || tutorialSkipped) return;

        tutorialStarted = true;

        HideWelcomePanel();
        HideOverlay();
        HideAllDimmers();
        SnapshotCurrentCanvasStates();

        Debug.Log("[TutorialManager] Обучение активировано.");
    }

    public void SkipTutorial()
    {
        tutorialSkipped = true;
        tutorialStarted = false;

        sequenceQueue.Clear();
        EndCurrentSequence();
        HideOverlay();
        HideAllDimmers();
        HideWelcomePanel();

        Debug.Log("[TutorialManager] Обучение пропущено.");
    }

    public void NextStep()
    {
        if (!showingStep) return;

        currentStepIndex++;
        ShowCurrentStep();
    }

    #endregion

    #region Canvas Tracking

    private void InitializeRuntimeState()
    {
        int count = SequenceCount;
        previousCanvasStates = new bool[count];
        sequenceWasQueued = new bool[count];
    }

    /// <summary>
    /// Фиксирует текущее состояние всех Canvas в момент старта обучения.
    /// </summary>
    private void SnapshotCurrentCanvasStates()
    {
        for (int i = 0; i < SequenceCount; i++)
        {
            if (sequences[i]?.canvas != null)
                previousCanvasStates[i] = sequences[i].canvas.activeInHierarchy;
        }
    }

    private void TrackCanvasTransitions()
    {
        for (int i = 0; i < SequenceCount; i++)
        {
            CanvasSequence sequence = sequences[i];
            if (sequence?.canvas == null) continue;

            bool isActive = sequence.canvas.activeInHierarchy;
            bool wasActive = previousCanvasStates[i];

            if (isActive && !wasActive && !sequenceWasQueued[i])
            {
                sequenceWasQueued[i] = true;
                sequenceQueue.Enqueue(i);
                Debug.Log($"[TutorialManager] Открыт Canvas: {sequence.sequenceName}");
            }

            previousCanvasStates[i] = isActive;
        }
    }

    private bool IsSequenceCanvasActive(int index)
    {
        if (index < 0 || index >= SequenceCount) return false;

        CanvasSequence sequence = sequences[index];
        return sequence?.canvas != null && sequence.canvas.activeInHierarchy;
    }

    private bool IsCurrentSequenceCanvasActive() =>
        IsSequenceCanvasActive(currentSequenceIndex);

    #endregion

    #region Sequence Flow

    private void AdvanceTutorialState()
    {
        if (showingStep && !IsCurrentSequenceCanvasActive())
            FinishCurrentSequence();

        if (!showingStep && sequenceQueue.Count > 0)
            TryStartNextQueuedSequence();
    }

    private void TryStartNextQueuedSequence()
    {
        int index = sequenceQueue.Dequeue();

        if (!IsSequenceCanvasActive(index))
        {
            // Canvas закрылся до старта — разрешаем постановку в очередь при повторном открытии.
            if (index >= 0 && index < sequenceWasQueued.Length)
                sequenceWasQueued[index] = false;
            return;
        }

        StartSequence(index);
    }

    private void StartSequence(int index)
    {
        CanvasSequence sequence = sequences[index];

        if (sequence?.steps == null || sequence.steps.Length == 0)
        {
            Debug.LogWarning(
                $"[TutorialManager] Пустая последовательность: {sequence?.sequenceName}");
            sequenceWasQueued[index] = false;
            return;
        }

        if (sequence.canvasGroup == null)
        {
            Debug.LogError(
                $"[TutorialManager] Не назначен CanvasGroup: {sequence.sequenceName}");
            sequenceWasQueued[index] = false;
            return;
        }

        currentSequenceIndex = index;
        currentStepIndex = 0;
        currentCanvasGroup = sequence.canvasGroup;

        // Блокируем весь рабочий Canvas.
        currentCanvasGroup.interactable = false;
        currentCanvasGroup.blocksRaycasts = false;

        if (sequence.dimmer != null)
            sequence.dimmer.SetActive(true);

        ShowCurrentStep();

        Debug.Log($"[TutorialManager] Начато обучение: {sequence.sequenceName}");
    }

    private void FinishCurrentSequence()
    {
        EndCurrentSequence();
        HideOverlay();

        Debug.Log("[TutorialManager] Обучение Canvas завершено.");
    }

    /// <summary>
    /// Полная очистка текущей последовательности: разблокировка, скрытие затемнения,
    /// восстановление Sorting Order, сброс индексов.
    /// </summary>
    private void EndCurrentSequence()
    {
        RestoreSortingStates();
        RestoreCurrentCanvasGroup();
        HideCurrentDimmer();
        ResetSequenceState();
    }

    private void RestoreCurrentCanvasGroup()
    {
        if (currentCanvasGroup == null) return;

        currentCanvasGroup.interactable = true;
        currentCanvasGroup.blocksRaycasts = true;
        currentCanvasGroup = null;
    }

    private void HideCurrentDimmer()
    {
        if (currentSequenceIndex < 0 || currentSequenceIndex >= SequenceCount) return;

        CanvasSequence sequence = sequences[currentSequenceIndex];
        if (sequence?.dimmer != null)
            sequence.dimmer.SetActive(false);
    }

    private void ResetSequenceState()
    {
        showingStep = false;
        currentSequenceIndex = -1;
        currentStepIndex = -1;
        currentCanvasGroup = null;
    }

    #endregion

    #region Step Display

    private void ShowCurrentStep()
    {
        if (currentSequenceIndex < 0 || currentSequenceIndex >= SequenceCount)
            return;

        CanvasSequence sequence = sequences[currentSequenceIndex];
        if (sequence?.steps == null) return;

        SkipNullSteps(sequence);

        if (currentStepIndex >= sequence.steps.Length)
        {
            FinishCurrentSequence();
            return;
        }

        TutorialStep step = sequence.steps[currentStepIndex];

        RestoreSortingStates();
        ApplySortingExceptions(step);

        ApplyStepContent(step, sequence.steps.Length);
        ApplyPanelTransform(step);

        ShowOverlay();
        showingStep = true;

        Debug.Log($"[TutorialManager] Подсказка: {step.title}");
    }

    private void SkipNullSteps(CanvasSequence sequence)
    {
        while (currentStepIndex < sequence.steps.Length &&
               sequence.steps[currentStepIndex] == null)
        {
            currentStepIndex++;
        }
    }

    private void ApplyStepContent(TutorialStep step, int totalSteps)
    {
        if (tutorialTitle != null)
            tutorialTitle.text = step.title;

        if (tutorialDescription != null)
            tutorialDescription.text = step.description;

        if (stepCounter != null)
            stepCounter.text = $"{currentStepIndex + 1} / {totalSteps}";
    }

    private void ApplyPanelTransform(TutorialStep step)
    {
        RectTransform panelRect = TutorialPanelRect;
        if (panelRect == null) return;

        panelRect.anchoredPosition = step.panelPosition;
        panelRect.localRotation = Quaternion.Euler(step.panelRotation);
    }

    #endregion

    #region Sorting Management

    private void ApplySortingExceptions(TutorialStep step)
    {
        if (step.elementsAboveDimmer == null) return;

        foreach (Canvas exceptionCanvas in step.elementsAboveDimmer)
        {
            if (exceptionCanvas == null) continue;

            if (!originalSortingStates.ContainsKey(exceptionCanvas))
            {
                originalSortingStates[exceptionCanvas] = new CanvasSortingState
                {
                    overrideSorting = exceptionCanvas.overrideSorting,
                    sortingOrder = exceptionCanvas.sortingOrder
                };
            }

            exceptionCanvas.overrideSorting = true;
            exceptionCanvas.sortingOrder = highlightedSortingOrder;
        }
    }

    private void RestoreSortingStates()
    {
        foreach (var pair in originalSortingStates)
        {
            Canvas canvas = pair.Key;
            if (canvas == null) continue;

            CanvasSortingState state = pair.Value;
            canvas.overrideSorting = state.overrideSorting;
            canvas.sortingOrder = state.sortingOrder;
        }

        originalSortingStates.Clear();
    }

    #endregion

    #region UI Helpers

    private void ValidateConfiguration()
    {
        if (SequenceCount == 0)
            Debug.LogWarning("[TutorialManager] Не настроены последовательности обучения.");
    }

    private void ShowWelcomePanel()
    {
        if (welcomePanel != null) welcomePanel.SetActive(true);
        HideOverlay();
        HideAllDimmers();
    }

    private void HideWelcomePanel()
    {
        if (welcomePanel != null) welcomePanel.SetActive(false);
    }

    private void ShowOverlay()
    {
        if (tutorialOverlay != null) tutorialOverlay.SetActive(true);
        if (tutorialPanel != null) tutorialPanel.SetActive(true);
    }

    private void HideOverlay()
    {
        if (tutorialOverlay != null) tutorialOverlay.SetActive(false);
    }

    private void HideAllDimmers()
    {
        if (sequences == null) return;

        foreach (CanvasSequence sequence in sequences)
        {
            if (sequence?.dimmer != null)
                sequence.dimmer.SetActive(false);
        }
    }

    #endregion

    #region Button Handlers

    private void RegisterButtonHandlers()
    {
        if (startButton != null) startButton.onClick.AddListener(StartTutorial);
        if (skipButton != null) skipButton.onClick.AddListener(SkipTutorial);
        if (closeButton != null) closeButton.onClick.AddListener(NextStep);
    }

    private void UnregisterButtonHandlers()
    {
        if (startButton != null) startButton.onClick.RemoveListener(StartTutorial);
        if (skipButton != null) skipButton.onClick.RemoveListener(SkipTutorial);
        if (closeButton != null) closeButton.onClick.RemoveListener(NextStep);
    }

    #endregion
}