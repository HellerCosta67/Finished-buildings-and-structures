using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TutorialManager : MonoBehaviour
{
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

    private class CanvasSortingState
    {
        public Canvas canvas;
        public bool overrideSorting;
        public int sortingOrder;
    }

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

    private readonly Queue<int> sequenceQueue =
        new Queue<int>();

    private readonly Dictionary<Canvas, CanvasSortingState>
        originalSortingStates =
            new Dictionary<Canvas, CanvasSortingState>();

    private bool[] previousCanvasStates;
    private bool[] sequenceWasQueued;

    private bool tutorialStarted;
    private bool tutorialSkipped;
    private bool showingStep;

    private int currentSequenceIndex = -1;
    private int currentStepIndex = -1;

    private CanvasGroup currentCanvasGroup;

    private RectTransform TutorialPanelRect =>
        tutorialPanel != null
            ? tutorialPanel.GetComponent<RectTransform>()
            : null;


    private void Awake()
    {
        InitializeStates();

        if (welcomePanel != null)
            welcomePanel.SetActive(true);

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        SetAllDimmers(false);

        if (startButton != null)
            startButton.onClick.AddListener(StartTutorial);

        if (skipButton != null)
            skipButton.onClick.AddListener(SkipTutorial);

        if (closeButton != null)
            closeButton.onClick.AddListener(NextStep);
    }


    private void InitializeStates()
    {
        int count = sequences != null
            ? sequences.Length
            : 0;

        previousCanvasStates = new bool[count];
        sequenceWasQueued = new bool[count];

        for (int i = 0; i < count; i++)
        {
            CanvasSequence sequence = sequences[i];

            if (sequence == null)
                continue;

            if (sequence.canvas != null)
            {
                previousCanvasStates[i] =
                    sequence.canvas.activeInHierarchy;
            }
        }
    }


    private void Update()
    {
        if (!IsTutorialActive)
            return;

        CheckOpenedCanvases();

        if (showingStep && !IsCurrentCanvasActive())
            FinishCurrentSequence();

        if (!showingStep && sequenceQueue.Count > 0)
        {
            int nextSequence = sequenceQueue.Dequeue();

            if (IsSequenceCanvasActive(nextSequence))
                StartSequence(nextSequence);
        }
    }


    public bool IsTutorialActive =>
        tutorialStarted && !tutorialSkipped;


    public void StartTutorial()
    {
        if (tutorialStarted || tutorialSkipped)
            return;

        tutorialStarted = true;

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        SetAllDimmers(false);

        if (sequences != null)
        {
            for (int i = 0; i < sequences.Length; i++)
            {
                if (sequences[i] != null &&
                    sequences[i].canvas != null)
                {
                    previousCanvasStates[i] =
                        sequences[i].canvas.activeInHierarchy;
                }
            }
        }

        Debug.Log("[TutorialManager] Обучение активировано.");
    }


    public void SkipTutorial()
    {
        tutorialSkipped = true;
        tutorialStarted = false;

        sequenceQueue.Clear();

        RestoreCurrentSequence();

        showingStep = false;

        currentSequenceIndex = -1;
        currentStepIndex = -1;

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        SetAllDimmers(false);

        Debug.Log("[TutorialManager] Обучение пропущено.");
    }


    private void CheckOpenedCanvases()
    {
        if (sequences == null)
            return;

        for (int i = 0; i < sequences.Length; i++)
        {
            CanvasSequence sequence = sequences[i];

            if (sequence == null ||
                sequence.canvas == null)
                continue;

            bool isActive =
                sequence.canvas.activeInHierarchy;

            if (isActive && !previousCanvasStates[i])
            {
                if (!sequenceWasQueued[i])
                {
                    sequenceWasQueued[i] = true;
                    sequenceQueue.Enqueue(i);

                    Debug.Log(
                        "[TutorialManager] Открыт Canvas: " +
                        sequence.sequenceName
                    );
                }
            }

            previousCanvasStates[i] = isActive;
        }
    }


    private bool IsSequenceCanvasActive(int index)
    {
        if (sequences == null ||
            index < 0 ||
            index >= sequences.Length)
            return false;

        return sequences[index] != null &&
               sequences[index].canvas != null &&
               sequences[index].canvas.activeInHierarchy;
    }


    private bool IsCurrentCanvasActive()
    {
        return IsSequenceCanvasActive(currentSequenceIndex);
    }


    private void StartSequence(int sequenceIndex)
    {
        if (sequenceIndex < 0 ||
            sequenceIndex >= sequences.Length)
            return;

        CanvasSequence sequence = sequences[sequenceIndex];

        if (sequence == null ||
            sequence.steps == null ||
            sequence.steps.Length == 0)
            return;

        currentSequenceIndex = sequenceIndex;
        currentStepIndex = 0;

        currentCanvasGroup = sequence.canvasGroup;

        if (currentCanvasGroup == null)
        {
            Debug.LogError(
                "[TutorialManager] Не назначен CanvasGroup: " +
                sequence.sequenceName
            );

            currentSequenceIndex = -1;
            currentStepIndex = -1;
            return;
        }

        // Блокируем весь рабочий Canvas.
        currentCanvasGroup.interactable = false;
        currentCanvasGroup.blocksRaycasts = false;

        if (sequence.dimmer != null)
            sequence.dimmer.SetActive(true);

        ShowCurrentStep();

        Debug.Log(
            "[TutorialManager] Начато обучение: " +
            sequence.sequenceName
        );
    }


    private void ShowCurrentStep()
    {
        if (currentSequenceIndex < 0 ||
            currentSequenceIndex >= sequences.Length)
            return;

        CanvasSequence sequence =
            sequences[currentSequenceIndex];

        if (sequence == null ||
            sequence.steps == null)
            return;

        while (currentStepIndex < sequence.steps.Length &&
               sequence.steps[currentStepIndex] == null)
        {
            currentStepIndex++;
        }

        if (currentStepIndex >= sequence.steps.Length)
        {
            FinishCurrentSequence();
            return;
        }

        TutorialStep step =
            sequence.steps[currentStepIndex];

        // Восстанавливаем Sorting Order предыдущего шага.
        RestoreSortingStates();

        // Сохраняем исходные настройки и поднимаем
        // только элементы текущего шага.
        ApplySortingExceptions(step);

        if (tutorialTitle != null)
            tutorialTitle.text = step.title;

        if (tutorialDescription != null)
            tutorialDescription.text = step.description;

        if (stepCounter != null)
        {
            stepCounter.text =
                (currentStepIndex + 1) + " / " +
                sequence.steps.Length;
        }

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(true);

        if (tutorialPanel != null)
            tutorialPanel.SetActive(true);

        SetPanelPosition(step.panelPosition);
        SetPanelRotation(step.panelRotation);

        showingStep = true;

        Debug.Log(
            "[TutorialManager] Подсказка: " + step.title
        );
    }


    private void ApplySortingExceptions(TutorialStep step)
    {
        if (step.elementsAboveDimmer == null)
            return;

        foreach (Canvas exceptionCanvas
            in step.elementsAboveDimmer)
        {
            if (exceptionCanvas == null)
                continue;

            if (!originalSortingStates.ContainsKey(exceptionCanvas))
            {
                originalSortingStates.Add(
                    exceptionCanvas,
                    new CanvasSortingState
                    {
                        canvas = exceptionCanvas,
                        overrideSorting =
                            exceptionCanvas.overrideSorting,
                        sortingOrder =
                            exceptionCanvas.sortingOrder
                    }
                );
            }

            exceptionCanvas.overrideSorting = true;
            exceptionCanvas.sortingOrder =
                highlightedSortingOrder;
        }
    }


    private void RestoreSortingStates()
    {
        foreach (CanvasSortingState state
            in originalSortingStates.Values)
        {
            if (state.canvas == null)
                continue;

            state.canvas.overrideSorting =
                state.overrideSorting;

            state.canvas.sortingOrder =
                state.sortingOrder;
        }

        originalSortingStates.Clear();
    }


    private void SetPanelPosition(Vector2 position)
    {
        RectTransform panelRect = TutorialPanelRect;

        if (panelRect != null)
            panelRect.anchoredPosition = position;
    }


    private void SetPanelRotation(Vector3 rotation)
    {
        RectTransform panelRect = TutorialPanelRect;

        if (panelRect != null)
            panelRect.localRotation =
                Quaternion.Euler(rotation);
    }


    public void NextStep()
    {
        if (!showingStep)
            return;

        currentStepIndex++;

        ShowCurrentStep();
    }


    private void FinishCurrentSequence()
    {
        RestoreCurrentSequence();

        showingStep = false;

        currentSequenceIndex = -1;
        currentStepIndex = -1;

        currentCanvasGroup = null;

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        Debug.Log(
            "[TutorialManager] Обучение Canvas завершено."
        );
    }


    private void RestoreCurrentSequence()
    {
        RestoreSortingStates();

        if (currentCanvasGroup != null)
        {
            currentCanvasGroup.interactable = true;
            currentCanvasGroup.blocksRaycasts = true;
        }

        if (currentSequenceIndex >= 0 &&
            currentSequenceIndex < sequences.Length)
        {
            CanvasSequence sequence =
                sequences[currentSequenceIndex];

            if (sequence != null &&
                sequence.dimmer != null)
            {
                sequence.dimmer.SetActive(false);
            }
        }

        currentCanvasGroup = null;
    }


    private void SetAllDimmers(bool active)
    {
        if (sequences == null)
            return;

        foreach (CanvasSequence sequence in sequences)
        {
            if (sequence != null &&
                sequence.dimmer != null)
            {
                sequence.dimmer.SetActive(active);
            }
        }
    }


    private void OnDestroy()
    {
        RestoreCurrentSequence();

        if (startButton != null)
            startButton.onClick.RemoveListener(StartTutorial);

        if (skipButton != null)
            skipButton.onClick.RemoveListener(SkipTutorial);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(NextStep);
    }
}