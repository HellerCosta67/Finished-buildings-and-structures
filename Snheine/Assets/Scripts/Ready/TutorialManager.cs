using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manages step-by-step tutorials tied to specific active Canvas objects.
/// </summary>
public class TutorialManager : MonoBehaviour
{
    [Serializable]
    public class TutorialStep
    {
        [Header("Hint Content")]
        public string title;

        [TextArea(3, 6)]
        public string description;

        [Header("Hint Window Position")]
        public Vector2 panelPosition;

        [Header("Hint Window Rotation")]
        public Vector3 panelRotation;

        [Header("Elements Above Dimmer")]
        public Canvas[] elementsAboveDimmer;
    }

    [Serializable]
    public class CanvasSequence
    {
        [Header("Target Canvas")]
        public GameObject canvas;

        [Header("Target Canvas Lock")]
        public CanvasGroup canvasGroup;

        [Header("Dimmer Panel")]
        public GameObject dimmer;

        [Header("Sequence Name")]
        public string sequenceName;

        [Header("Tutorial Steps")]
        public TutorialStep[] steps;
    }

    private sealed class CanvasSortingState
    {
        public bool overrideSorting;
        public int sortingOrder;
    }

    [Header("Main Panels")]
    [SerializeField]
    private GameObject welcomePanel;

    [SerializeField]
    private GameObject tutorialOverlay;

    [SerializeField]
    private GameObject tutorialPanel;

    [Header("Welcome Buttons")]
    [SerializeField]
    private Button startButton;

    [SerializeField]
    private Button skipButton;

    [Header("Tutorial Texts")]
    [SerializeField]
    private TextMeshProUGUI tutorialTitle;

    [SerializeField]
    private TextMeshProUGUI tutorialDescription;

    [SerializeField]
    private TextMeshProUGUI stepCounter;

    [Header("Close Step Button")]
    [SerializeField]
    private Button closeButton;

    [Header("Display Order Settings")]
    [SerializeField]
    private int highlightedSortingOrder = 95;

    [Header("Tutorial Sequences")]
    [SerializeField]
    private CanvasSequence[] sequences;

    private readonly Queue<int> _sequenceQueue = new Queue<int>();
    private readonly Dictionary<Canvas, CanvasSortingState> _originalSortingStates =
        new Dictionary<Canvas, CanvasSortingState>();

    private bool[] _previousCanvasStates;
    private bool[] _sequenceWasQueued;

    private bool _isTutorialStarted;
    private bool _isTutorialSkipped;
    private bool _isShowingStep;

    private int _currentSequenceIndex = -1;
    private int _currentStepIndex = -1;
    private CanvasGroup _currentCanvasGroup;

    public bool IsTutorialActive => _isTutorialStarted && !_isTutorialSkipped;

    private int SequenceCount => sequences != null ? sequences.Length : 0;

    private RectTransform TutorialPanelRect =>
        tutorialPanel != null ? tutorialPanel.GetComponent<RectTransform>() : null;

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
        if (!IsTutorialActive)
        {
            return;
        }

        TrackCanvasTransitions();
        AdvanceTutorialState();
    }

    // ---------------- Public API ----------------

    public void StartTutorial()
    {
        if (_isTutorialStarted || _isTutorialSkipped)
        {
            return;
        }

        _isTutorialStarted = true;

        HideWelcomePanel();
        HideOverlay();
        HideAllDimmers();
        SnapshotCurrentCanvasStates();

        Debug.Log("[TutorialManager] Tutorial activated.");
    }

    public void SkipTutorial()
    {
        _isTutorialSkipped = true;
        _isTutorialStarted = false;

        _sequenceQueue.Clear();
        EndCurrentSequence();
        HideOverlay();
        HideAllDimmers();
        HideWelcomePanel();

        Debug.Log("[TutorialManager] Tutorial skipped.");
    }

    public void NextStep()
    {
        if (!_isShowingStep)
        {
            return;
        }

        _currentStepIndex++;
        ShowCurrentStep();
    }

    // ---------------- Canvas Tracking ----------------

    private void InitializeRuntimeState()
    {
        int count = SequenceCount;
        _previousCanvasStates = new bool[count];
        _sequenceWasQueued = new bool[count];
    }

    private void SnapshotCurrentCanvasStates()
    {
        for (int i = 0; i < SequenceCount; i++)
        {
            if (sequences[i] != null && sequences[i].canvas != null)
            {
                _previousCanvasStates[i] = sequences[i].canvas.activeInHierarchy;
            }
        }
    }

    private void TrackCanvasTransitions()
    {
        for (int i = 0; i < SequenceCount; i++)
        {
            CanvasSequence sequence = sequences[i];
            if (sequence == null || sequence.canvas == null)
            {
                continue;
            }

            bool isActive = sequence.canvas.activeInHierarchy;
            bool wasActive = _previousCanvasStates[i];

            if (isActive && !wasActive && !_sequenceWasQueued[i])
            {
                _sequenceWasQueued[i] = true;
                _sequenceQueue.Enqueue(i);
                Debug.Log($"[TutorialManager] Canvas opened: {sequence.sequenceName}");
            }

            _previousCanvasStates[i] = isActive;
        }
    }

    private bool IsSequenceCanvasActive(int index)
    {
        if (index < 0 || index >= SequenceCount)
        {
            return false;
        }

        CanvasSequence sequence = sequences[index];
        return sequence != null && sequence.canvas != null && sequence.canvas.activeInHierarchy;
    }

    private bool IsCurrentSequenceCanvasActive()
    {
        return IsSequenceCanvasActive(_currentSequenceIndex);
    }

    // ---------------- Sequence Flow ----------------

    private void AdvanceTutorialState()
    {
        if (_isShowingStep && !IsCurrentSequenceCanvasActive())
        {
            FinishCurrentSequence();
        }

        if (!_isShowingStep && _sequenceQueue.Count > 0)
        {
            TryStartNextQueuedSequence();
        }
    }

    private void TryStartNextQueuedSequence()
    {
        int index = _sequenceQueue.Dequeue();

        if (!IsSequenceCanvasActive(index))
        {
            if (index >= 0 && index < _sequenceWasQueued.Length)
            {
                _sequenceWasQueued[index] = false;
            }

            return;
        }

        StartSequence(index);
    }

    private void StartSequence(int index)
    {
        CanvasSequence sequence = sequences[index];

        if (sequence == null || sequence.steps == null || sequence.steps.Length == 0)
        {
            Debug.LogWarning($"[TutorialManager] Empty sequence: {sequence?.sequenceName}");
            ResetQueuedFlag(index);
            return;
        }

        if (sequence.canvasGroup == null)
        {
            Debug.LogError($"[TutorialManager] CanvasGroup is not assigned for sequence: {sequence.sequenceName}");
            ResetQueuedFlag(index);
            return;
        }

        _currentSequenceIndex = index;
        _currentStepIndex = 0;
        _currentCanvasGroup = sequence.canvasGroup;

        _currentCanvasGroup.interactable = false;
        _currentCanvasGroup.blocksRaycasts = false;

        if (sequence.dimmer != null)
        {
            sequence.dimmer.SetActive(true);
        }

        ShowCurrentStep();
        Debug.Log($"[TutorialManager] Tutorial started for sequence: {sequence.sequenceName}");
    }

    private void ResetQueuedFlag(int index)
    {
        if (index >= 0 && index < _sequenceWasQueued.Length)
        {
            _sequenceWasQueued[index] = false;
        }
    }

    private void FinishCurrentSequence()
    {
        EndCurrentSequence();
        HideOverlay();
        Debug.Log("[TutorialManager] Canvas tutorial completed.");
    }

    private void EndCurrentSequence()
    {
        RestoreSortingStates();
        RestoreCurrentCanvasGroup();
        HideCurrentDimmer();
        ResetSequenceState();
    }

    private void RestoreCurrentCanvasGroup()
    {
        if (_currentCanvasGroup == null)
        {
            return;
        }

        _currentCanvasGroup.interactable = true;
        _currentCanvasGroup.blocksRaycasts = true;
        _currentCanvasGroup = null;
    }

    private void HideCurrentDimmer()
    {
        if (_currentSequenceIndex < 0 || _currentSequenceIndex >= SequenceCount)
        {
            return;
        }

        CanvasSequence sequence = sequences[_currentSequenceIndex];
        if (sequence != null && sequence.dimmer != null)
        {
            sequence.dimmer.SetActive(false);
        }
    }

    private void ResetSequenceState()
    {
        _isShowingStep = false;
        _currentSequenceIndex = -1;
        _currentStepIndex = -1;
        _currentCanvasGroup = null;
    }

    // ---------------- Step Display ----------------

    private void ShowCurrentStep()
    {
        if (_currentSequenceIndex < 0 || _currentSequenceIndex >= SequenceCount)
        {
            return;
        }

        CanvasSequence sequence = sequences[_currentSequenceIndex];
        if (sequence == null || sequence.steps == null)
        {
            return;
        }

        SkipNullSteps(sequence);

        if (_currentStepIndex >= sequence.steps.Length)
        {
            FinishCurrentSequence();
            return;
        }

        TutorialStep step = sequence.steps[_currentStepIndex];

        RestoreSortingStates();
        ApplySortingExceptions(step);
        ApplyStepContent(step, sequence.steps.Length);
        ApplyPanelTransform(step);

        ShowOverlay();
        _isShowingStep = true;

        Debug.Log($"[TutorialManager] Showing step: {step.title}");
    }

    private void SkipNullSteps(CanvasSequence sequence)
    {
        while (_currentStepIndex < sequence.steps.Length &&
               sequence.steps[_currentStepIndex] == null)
        {
            _currentStepIndex++;
        }
    }

    private void ApplyStepContent(TutorialStep step, int totalSteps)
    {
        if (tutorialTitle != null)
        {
            tutorialTitle.text = step.title;
        }

        if (tutorialDescription != null)
        {
            tutorialDescription.text = step.description;
        }

        if (stepCounter != null)
        {
            stepCounter.text = $"{_currentStepIndex + 1} / {totalSteps}";
        }
    }

    private void ApplyPanelTransform(TutorialStep step)
    {
        RectTransform panelRect = TutorialPanelRect;
        if (panelRect == null)
        {
            return;
        }

        panelRect.anchoredPosition = step.panelPosition;
        panelRect.localRotation = Quaternion.Euler(step.panelRotation);
    }

    // ---------------- Sorting Management ----------------

    private void ApplySortingExceptions(TutorialStep step)
    {
        if (step.elementsAboveDimmer == null)
        {
            return;
        }

        foreach (Canvas exceptionCanvas in step.elementsAboveDimmer)
        {
            if (exceptionCanvas == null)
            {
                continue;
            }

            if (!_originalSortingStates.ContainsKey(exceptionCanvas))
            {
                _originalSortingStates[exceptionCanvas] = new CanvasSortingState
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
        foreach (KeyValuePair<Canvas, CanvasSortingState> pair in _originalSortingStates)
        {
            Canvas canvas = pair.Key;
            if (canvas == null)
            {
                continue;
            }

            CanvasSortingState state = pair.Value;
            canvas.overrideSorting = state.overrideSorting;
            canvas.sortingOrder = state.sortingOrder;
        }

        _originalSortingStates.Clear();
    }

    // ---------------- UI Helpers ----------------

    private void ValidateConfiguration()
    {
        if (SequenceCount == 0)
        {
            Debug.LogWarning("[TutorialManager] No tutorial sequences configured.");
        }
    }

    private void ShowWelcomePanel()
    {
        if (welcomePanel != null)
        {
            welcomePanel.SetActive(true);
        }

        HideOverlay();
        HideAllDimmers();
    }

    private void HideWelcomePanel()
    {
        if (welcomePanel != null)
        {
            welcomePanel.SetActive(false);
        }
    }

    private void ShowOverlay()
    {
        if (tutorialOverlay != null)
        {
            tutorialOverlay.SetActive(true);
        }

        if (tutorialPanel != null)
        {
            tutorialPanel.SetActive(true);
        }
    }

    private void HideOverlay()
    {
        if (tutorialOverlay != null)
        {
            tutorialOverlay.SetActive(false);
        }
    }

    private void HideAllDimmers()
    {
        if (sequences == null)
        {
            return;
        }

        foreach (CanvasSequence sequence in sequences)
        {
            if (sequence != null && sequence.dimmer != null)
            {
                sequence.dimmer.SetActive(false);
            }
        }
    }

    // ---------------- Button Handlers ----------------

    private void RegisterButtonHandlers()
    {
        if (startButton != null)
        {
            startButton.onClick.AddListener(StartTutorial);
        }

        if (skipButton != null)
        {
            skipButton.onClick.AddListener(SkipTutorial);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(NextStep);
        }
    }

    private void UnregisterButtonHandlers()
    {
        if (startButton != null)
        {
            startButton.onClick.RemoveListener(StartTutorial);
        }

        if (skipButton != null)
        {
            skipButton.onClick.RemoveListener(SkipTutorial);
        }

        if (closeButton != null)
        {
            closeButton.onClick.RemoveListener(NextStep);
        }
    }
}