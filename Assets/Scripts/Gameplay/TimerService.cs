using System;
using System.Collections;
using UnityEngine;

namespace VRAssessment.Gameplay
{
    /// <summary>
    /// Elapsed-time stopwatch. Elapsed time is computed on demand from a clock, so there is no Update.
    /// A coroutine wakes once per whole second (re-aligned each tick, so it never drifts) to raise
    /// SecondTicked, which fires at most once per second. The yield instruction is reused, so ticking
    /// allocates nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TimerService : MonoBehaviour
    {
        [Tooltip("Start counting automatically in Start().")]
        [SerializeField] private bool _startAutomatically = false;

        /// <summary>Whole elapsed seconds. Raised at most once per second while running, and on reset/restore.</summary>
        public event Action<int> SecondTicked;

        public bool IsRunning => _running;
        public float ElapsedSeconds => (float)CurrentElapsed();
        public int WholeSeconds => (int)CurrentElapsed();

        private double _accumulated;
        private double _runStartedAt;
        private bool _running;
        private int _lastReportedSecond = -1;
        private Coroutine _tickRoutine;
        private WaitForSecondsRealtime _wait;

        private void Awake()
        {
            _wait = new WaitForSecondsRealtime(1f);
        }

        private void Start()
        {
            if (_startAutomatically) StartTimer();
        }

        private void OnDisable()
        {
            if (_running) Pause();
        }

        private void OnApplicationPause(bool paused)
        {
            // Headset removed / app backgrounded: stop the clock, resume when focus returns.
            if (paused && _running)
            {
                Pause();
                _resumeOnUnpause = true;
            }
            else if (!paused && _resumeOnUnpause)
            {
                _resumeOnUnpause = false;
                StartTimer();
            }
        }
        private bool _resumeOnUnpause;

        public void StartTimer()
        {
            if (_running) return;
            _running = true;
            _runStartedAt = Time.unscaledTimeAsDouble;
            if (isActiveAndEnabled) _tickRoutine = StartCoroutine(TickRoutine());
        }

        public void Pause()
        {
            if (!_running) return;
            _accumulated = CurrentElapsed();
            _running = false;
            if (_tickRoutine != null)
            {
                StopCoroutine(_tickRoutine);
                _tickRoutine = null;
            }
        }

        public void ResetTimer()
        {
            bool wasRunning = _running;
            Pause();
            _accumulated = 0d;
            Report(force: true);
            if (wasRunning) StartTimer();
        }

        /// <summary>Restore a saved elapsed value (does not change running state).</summary>
        public void SetElapsed(float seconds)
        {
            _accumulated = Math.Max(0d, seconds);
            if (_running) _runStartedAt = Time.unscaledTimeAsDouble;
            Report(force: true);
        }

        private double CurrentElapsed()
        {
            return _running ? _accumulated + (Time.unscaledTimeAsDouble - _runStartedAt) : _accumulated;
        }

        private IEnumerator TickRoutine()
        {
            Report(force: true);
            while (_running)
            {
                double elapsed = CurrentElapsed();
                // Sleep until the next whole-second boundary.
                float untilNextSecond = (float)(Math.Floor(elapsed) + 1d - elapsed);
                _wait.Reset();
                _wait.waitTime = Mathf.Max(0.01f, untilNextSecond);
                yield return _wait;
                Report(force: false);
            }
            _tickRoutine = null;
        }

        private void Report(bool force)
        {
            int whole = WholeSeconds;
            if (!force && whole == _lastReportedSecond) return;
            _lastReportedSecond = whole;
            SecondTicked?.Invoke(whole);
        }
    }
}
