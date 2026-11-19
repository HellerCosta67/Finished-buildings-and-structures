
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

        [Header("Кнопка для подсветки")]
        public RectTransform target;
    }

    [Serializable]
    public class CanvasSequence
    {
        [Header("Рабочий Canvas")]
        public GameObject canvas;

        [Header("Название последовательности")]
        public string sequenceName;

        [Header("Подсказки")]
        public TutorialStep[] steps;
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

    [Header("Скрипт подсветки")]
    [SerializeField] private TutorialHighlighter highlighter;

    [Header("Последовательности обучения")]
    [SerializeField] private CanvasSequence[] sequences;

    private readonly Queue<int> sequenceQueue = new Queue<int>();

    private bool[] previousCanvasStates;
    private bool[] sequenceWasQueued;

    private bool tutorialStarted;
    private bool tutorialSkipped;
    private bool showingStep;

    private int currentSequenceIndex = -1;
    private int currentStepIndex = -1;

    public RectTransform CurrentTarget { get; private set; }

    public bool IsTutorialActive => tutorialStarted && !tutorialSkipped;

    private void Awake()
    {
        InitializeStates();

        // При каждом запуске показываем приветственное окно.
        if (welcomePanel != null)
            welcomePanel.SetActive(true);

        // Обучающие подсказки пока скрыты.
        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        if (startButton != null)
            startButton.onClick.AddListener(StartTutorial);

        if (skipButton != null)
            skipButton.onClick.AddListener(SkipTutorial);

        if (closeButton != null)
            closeButton.onClick.AddListener(NextStep);
    }

    private void InitializeStates()
    {
        int count = sequences != null ? sequences.Length : 0;

        previousCanvasStates = new bool[count];
        sequenceWasQueued = new bool[count];

        for (int i = 0; i < count; i++)
        {
            if (sequences[i] != null && sequences[i].canvas != null)
                previousCanvasStates[i] =
                    sequences[i].canvas.activeInHierarchy;
        }
    }

    private void Update()
    {
        if (!IsTutorialActive)
            return;

        CheckOpenedCanvases();

        // Если пользователь закрыл Canvas,
        // пока отображалась подсказка, завершаем его обучение.
        if (showingStep && !IsCurrentCanvasActive())
        {
            FinishCurrentSequence();
        }

        // Запускаем следующую последовательность,
        // если предыдущая завершена.
        if (!showingStep && sequenceQueue.Count > 0)
        {
            int nextSequence = sequenceQueue.Dequeue();

            if (IsSequenceCanvasActive(nextSequence))
                StartSequence(nextSequence);
        }
    }

    // Начало обучения
    public void StartTutorial()
    {
        if (tutorialStarted || tutorialSkipped)
            return;

        tutorialStarted = true;

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        // Запоминаем текущее состояние Canvas.
        // Обучение начнётся при следующем открытии Canvas,
        // а не автоматически после нажатия "Начать".
        for (int i = 0; i < sequences.Length; i++)
        {
            if (sequences[i] != null && sequences[i].canvas != null)
                previousCanvasStates[i] =
                    sequences[i].canvas.activeInHierarchy;
        }

        Debug.Log("[TutorialManager] Обучение активировано.");
    }

    // Полный пропуск обучения до перезапуска
    public void SkipTutorial()
    {
        tutorialSkipped = true;
        tutorialStarted = false;

        sequenceQueue.Clear();

        showingStep = false;
        CurrentTarget = null;

        currentSequenceIndex = -1;
        currentStepIndex = -1;

        if (welcomePanel != null)
            welcomePanel.SetActive(false);

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        if (highlighter != null)
            highlighter.Hide();

        Debug.Log("[TutorialManager] Обучение пропущено.");
    }

    // Отслеживание открытия рабочих Canvas
    private void CheckOpenedCanvases()
    {
        if (sequences == null)
            return;

        for (int i = 0; i < sequences.Length; i++)
        {
            CanvasSequence sequence = sequences[i];

            if (sequence == null || sequence.canvas == null)
                continue;

            bool isActive = sequence.canvas.activeInHierarchy;

            if (isActive && !previousCanvasStates[i])
            {
                if (!sequenceWasQueued[i])
                {
                    sequenceWasQueued[i] = true;
                    sequenceQueue.Enqueue(i);

                    Debug.Log(
                        "[TutorialManager] Обнаружено открытие: " +
                        sequence.sequenceName
                    );
                }
            }

            previousCanvasStates[i] = isActive;
        }
    }

    private bool IsSequenceCanvasActive(int index)
    {
        if (index < 0 || index >= sequences.Length)
            return false;

        return sequences[index] != null &&
               sequences[index].canvas != null &&
               sequences[index].canvas.activeInHierarchy;
    }

    private bool IsCurrentCanvasActive()
    {
        return IsSequenceCanvasActive(currentSequenceIndex);
    }

    // Запуск последовательности Canvas
    private void StartSequence(int sequenceIndex)
    {
        if (sequenceIndex < 0 || sequenceIndex >= sequences.Length)
            return;

        CanvasSequence sequence = sequences[sequenceIndex];

        if (sequence.steps == null || sequence.steps.Length == 0)
        {
            Debug.LogWarning(
                "[TutorialManager] Нет подсказок: " +
                sequence.sequenceName
            );
            return;
        }

        currentSequenceIndex = sequenceIndex;
        currentStepIndex = 0;

        ShowCurrentStep();
    }

    // Отображение подсказки
    private void ShowCurrentStep()
    {
        CanvasSequence sequence = sequences[currentSequenceIndex];

        if (currentStepIndex >= sequence.steps.Length)
        {
            FinishCurrentSequence();
            return;
        }

        TutorialStep step = sequence.steps[currentStepIndex];

        if (step == null)
        {
            NextStep();
            return;
        }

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

        CurrentTarget = step.target;

        if (tutorialPanel != null)
            tutorialPanel.SetActive(true);

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(true);

        showingStep = true;

        if (highlighter != null)
            highlighter.Show(CurrentTarget);

        Debug.Log(
            "[TutorialManager] Подсказка: " + step.title
        );
    }

    // Переход к следующей подсказке
    public void NextStep()
    {
        if (!showingStep)
            return;

        currentStepIndex++;

        ShowCurrentStep();
    }

    // Завершение последовательности
    private void FinishCurrentSequence()
    {
        showingStep = false;

        CurrentTarget = null;

        currentSequenceIndex = -1;
        currentStepIndex = -1;

        if (highlighter != null)
            highlighter.Hide();

        if (tutorialOverlay != null)
            tutorialOverlay.SetActive(false);

        Debug.Log("[TutorialManager] Последовательность завершена.");
    }

    private void OnDestroy()
    {
        if (startButton != null)
            startButton.onClick.RemoveListener(StartTutorial);

        if (skipButton != null)
            skipButton.onClick.RemoveListener(SkipTutorial);

        if (closeButton != null)
            closeButton.onClick.RemoveListener(NextStep);
    }
}
