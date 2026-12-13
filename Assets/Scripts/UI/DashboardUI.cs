using System;
using Oculus.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using VRAssessment.Gameplay;

namespace VRAssessment.UI
{
    /// <summary>
    /// Wall dashboard: objects remaining, timer, Reset / Restart poke buttons.
    /// Text updates use TMP SetText(string format, float, float), which writes into TMP's internal
    /// char buffer and does not allocate strings. The explicit float casts matter: with int arguments
    /// the compiler would pick SetText(ReadOnlySpan&lt;char&gt;, int start, int length), a substring overload.
    /// Buttons are Interaction SDK PokeInteractables exposed through InteractableUnityEventWrapper.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DashboardUI : MonoBehaviour
    {
        [Header("Sources")]
        [SerializeField] private PuzzleManager _puzzle;
        [SerializeField] private TimerService _timer;

        [Header("Text")]
        [SerializeField] private TMP_Text _remainingText;
        [Tooltip("TMP SetText format. {0} = remaining, {1} = total.")]
        [SerializeField] private string _remainingFormat = "Objects remaining: {0} / {1}";
        [SerializeField] private TMP_Text _timerText;
        [Tooltip("TMP SetText format. {0} = minutes, {1} = seconds. {0:00} pads to two digits.")]
        [SerializeField] private string _timerFormat = "Time {0:00}:{1:00}";

        [Header("Poke buttons")]
        [SerializeField] private InteractableUnityEventWrapper _resetButton;
        [SerializeField] private InteractableUnityEventWrapper _restartButton;

        [Header("Ray buttons (uGUI Button on the same objects, clicked via PointableCanvas)")]
        [SerializeField] private Button _resetRayButton;
        [SerializeField] private Button _restartRayButton;

        [Header("Presentation")]
        [SerializeField] private UIFader _fader;

        private Action<int, int> _remainingHandler;
        private Action<int> _timerHandler;
        private UnityAction _resetAction;
        private UnityAction _restartAction;

        private void Awake()
        {
            _remainingHandler = UpdateRemaining;
            _timerHandler = UpdateTimer;
            _resetAction = HandleReset;
            _restartAction = HandleRestart;
        }

        private void OnEnable()
        {
            if (_puzzle != null) _puzzle.OnRemainingChanged += _remainingHandler;
            if (_timer != null) _timer.SecondTicked += _timerHandler;
            if (_resetButton != null) _resetButton.WhenSelect.AddListener(_resetAction);
            if (_restartButton != null) _restartButton.WhenSelect.AddListener(_restartAction);
            if (_resetRayButton != null) _resetRayButton.onClick.AddListener(_resetAction);
            if (_restartRayButton != null) _restartRayButton.onClick.AddListener(_restartAction);
        }

        private void OnDisable()
        {
            if (_puzzle != null) _puzzle.OnRemainingChanged -= _remainingHandler;
            if (_timer != null) _timer.SecondTicked -= _timerHandler;
            if (_resetButton != null) _resetButton.WhenSelect.RemoveListener(_resetAction);
            if (_restartButton != null) _restartButton.WhenSelect.RemoveListener(_restartAction);
            if (_resetRayButton != null) _resetRayButton.onClick.RemoveListener(_resetAction);
            if (_restartRayButton != null) _restartRayButton.onClick.RemoveListener(_restartAction);
        }

        private void Start()
        {
            if (_puzzle != null) UpdateRemaining(_puzzle.RemainingCount, _puzzle.TotalCount);
            if (_timer != null) UpdateTimer(_timer.WholeSeconds);
            if (_fader != null) _fader.Show();
        }

        private void UpdateRemaining(int remaining, int total)
        {
            if (_remainingText != null) _remainingText.SetText(_remainingFormat, (float)remaining, (float)total);
        }

        private void UpdateTimer(int wholeSeconds)
        {
            if (_timerText == null) return;
            int minutes = wholeSeconds / 60;
            int seconds = wholeSeconds - minutes * 60;
            _timerText.SetText(_timerFormat, (float)minutes, (float)seconds);
        }

        private void HandleReset()
        {
            if (_puzzle != null) _puzzle.ResetScene();
        }

        private void HandleRestart()
        {
            if (_puzzle != null) _puzzle.RestartTask();
        }
    }
}
