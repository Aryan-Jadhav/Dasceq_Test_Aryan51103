using System;
using UnityEngine;
using VRAssessment.Core;
using VRAssessment.Feedback;
using VRAssessment.Interaction;
using VRAssessment.UI;

namespace VRAssessment.Gameplay
{
    /// <summary>
    /// Owns task state. Listens to every socket; when all are filled it opens the door, shows the
    /// completion message, plays the completion cue and raises OnPuzzleComplete.
    ///
    /// ResetScene(): shapes home, sockets cleared, door closed, timer keeps its elapsed time.
    /// RestartTask(): everything in ResetScene() plus the timer back to zero.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PuzzleManager : MonoBehaviour
    {
        [Header("Puzzle pieces")]
        [SerializeField] private ShapeSocket[] _sockets = Array.Empty<ShapeSocket>();
        [SerializeField] private ShapeObject[] _shapes = Array.Empty<ShapeObject>();

        [Header("Door")]
        [SerializeField] private Animator _doorAnimator;
        [Tooltip("Animator trigger parameter that opens the door.")]
        [SerializeField] private string _openTriggerName = "Open";

        [Header("Services")]
        [SerializeField] private TimerService _timer;
        [SerializeField] private FeedbackService _feedback;
        [SerializeField] private MessageBanner _banner;
        [Tooltip("Optional. Leave empty to disable persistence.")]
        [SerializeField] private SaveService _saveService;

        [Header("Messages")]
        [SerializeField] private string _completedMessage = "Task Completed";
        [SerializeField] private bool _startTimerOnStart = true;

        /// <summary>(remaining, total)</summary>
        public event Action<int, int> OnRemainingChanged;
        public event Action OnPuzzleComplete;

        public int TotalCount => _sockets.Length;
        public int RemainingCount { get; private set; }
        public bool IsComplete { get; private set; }

        private int _openTriggerHash;
        private Action<ShapeSocket, ShapeObject> _correctHandler;
        private Action<string> _wrongHandler;
        private readonly PuzzleSaveData _saveData = new PuzzleSaveData();
        private bool _suppressFeedback;

        private void Awake()
        {
            _openTriggerHash = Animator.StringToHash(_openTriggerName);
            _correctHandler = HandleCorrect;
            _wrongHandler = HandleWrong;
            RemainingCount = _sockets.Length;
        }

        private void OnEnable()
        {
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] == null) continue;
                _sockets[i].OnCorrect += _correctHandler;
                _sockets[i].OnWrong += _wrongHandler;
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] == null) continue;
                _sockets[i].OnCorrect -= _correctHandler;
                _sockets[i].OnWrong -= _wrongHandler;
            }
        }

        private void Start()
        {
            RestoreFromSave();
            RecountAndNotify();
            if (_startTimerOnStart && !IsComplete && _timer != null) _timer.StartTimer();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) PersistState();
        }

        private void OnApplicationQuit() => PersistState();

        // ---------------------------------------------------------------- events

        private void HandleCorrect(ShapeSocket socket, ShapeObject shape)
        {
            RecountAndNotify();
            if (RemainingCount == 0 && !IsComplete) Complete();
            PersistState();
        }

        private void HandleWrong(string message)
        {
            if (_banner != null) _banner.Show(message);
        }

        private void Complete()
        {
            IsComplete = true;
            if (_timer != null) _timer.Pause();
            if (_doorAnimator != null) _doorAnimator.SetTrigger(_openTriggerHash);
            if (_banner != null) _banner.ShowPersistent(_completedMessage);
            
            if (!_suppressFeedback && _feedback != null)
            {
                Vector3 cuePosition = _doorAnimator != null ? _doorAnimator.transform.position : transform.position;
                _feedback.Play(FeedbackEvent.Complete, cuePosition);
            }
            OnPuzzleComplete?.Invoke();
        }

        public void ResetScene()
        {
            ResetBoard();
            if (_timer != null && !_timer.IsRunning) _timer.StartTimer();
            PersistState();
        }

        public void RestartTask()
        {
            ResetBoard();
            if (_timer != null)
            {
                _timer.Pause();
                _timer.ResetTimer();
                _timer.StartTimer();
            }
            if (_saveService != null) _saveService.Delete();
        }

        private void ResetBoard()
        {
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] != null) _sockets[i].Clear();
            }
            for (int i = 0; i < _shapes.Length; i++)
            {
                ShapeObject shape = _shapes[i];
                if (shape != null && shape.ReturnToOrigin != null) shape.ReturnToOrigin.ReturnHome();
            }
            if (_doorAnimator != null)
            {
                _doorAnimator.Rebind();
                _doorAnimator.Update(0f);
            }
            if (_banner != null) _banner.Hide();
            IsComplete = false;
            RecountAndNotify();
        }

        private void RecountAndNotify()
        {
            int occupied = 0;
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] != null && _sockets[i].IsOccupied) occupied++;
            }
            RemainingCount = _sockets.Length - occupied;
            OnRemainingChanged?.Invoke(RemainingCount, _sockets.Length);
        }

        private void RestoreFromSave()
        {
            if (_saveService == null || !_saveService.TryLoad(_saveData)) return;

            float savedElapsed = _saveData.elapsedSeconds;
            if (_timer != null) _timer.SetElapsed(savedElapsed);

            ShapeType[] placed = _saveData.placedShapes.ToArray();

            _suppressFeedback = true;
            for (int p = 0; p < placed.Length; p++)
            {
                ShapeType type = placed[p];
                ShapeObject shape = FindShape(type);
                ShapeSocket socket = FindFreeSocket(type);
                if (shape != null && socket != null) socket.PlaceImmediate(shape, playFeedback: false);
            }
            _suppressFeedback = false;
        }

        private void PersistState()
        {
            if (_saveService == null || !_saveService.SaveEnabled) return;
            _saveData.Clear();
            for (int i = 0; i < _sockets.Length; i++)
            {
                ShapeSocket socket = _sockets[i];
                if (socket != null && socket.IsOccupied) _saveData.placedShapes.Add(socket.Occupant.ShapeType);
            }
            _saveData.elapsedSeconds = _timer != null ? _timer.ElapsedSeconds : 0f;
            _saveService.Save(_saveData);
        }

        private ShapeObject FindShape(ShapeType type)
        {
            for (int i = 0; i < _shapes.Length; i++)
            {
                if (_shapes[i] != null && _shapes[i].ShapeType == type && !_shapes[i].IsLocked) return _shapes[i];
            }
            return null;
        }

        private ShapeSocket FindFreeSocket(ShapeType type)
        {
            for (int i = 0; i < _sockets.Length; i++)
            {
                if (_sockets[i] != null && !_sockets[i].IsOccupied && _sockets[i].AcceptedShape == type) return _sockets[i];
            }
            return null;
        }
    }
}
