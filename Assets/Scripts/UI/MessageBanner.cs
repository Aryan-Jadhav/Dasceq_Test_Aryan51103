using System.Collections;
using TMPro;
using UnityEngine;

namespace VRAssessment.UI
{
    /// <summary>Shows a message for a fixed time, then fades it out. A new message restarts the timer.</summary>
    [DisallowMultipleComponent]
    public sealed class MessageBanner : MonoBehaviour
    {
        [SerializeField] private TMP_Text _text;
        [SerializeField] private UIFader _fader;
        [SerializeField, Min(0.1f)] private float _displayDuration = 2.5f;

        private WaitForSecondsRealtime _wait;
        private Coroutine _hideRoutine;

        private void Awake()
        {
            // One reusable yield instruction: no allocation per message.
            _wait = new WaitForSecondsRealtime(_displayDuration);
        }

        /// <summary>Show a message, then fade out after the display duration.</summary>
        public void Show(string message) => ShowInternal(message, autoHide: true);

        /// <summary>Show a message that stays until Hide() or another message replaces it.</summary>
        public void ShowPersistent(string message) => ShowInternal(message, autoHide: false);

        public void Hide()
        {
            StopHideTimer();
            if (_fader != null) _fader.Hide();
        }

        private void ShowInternal(string message, bool autoHide)
        {
            if (_text != null) _text.SetText(message);
            if (_fader != null) _fader.Show();
            StopHideTimer();
            if (autoHide && isActiveAndEnabled) _hideRoutine = StartCoroutine(HideAfterDelay());
        }

        private IEnumerator HideAfterDelay()
        {
            _wait.Reset();
            _wait.waitTime = _displayDuration;
            yield return _wait;
            _hideRoutine = null;
            if (_fader != null) _fader.Hide();
        }

        private void StopHideTimer()
        {
            if (_hideRoutine == null) return;
            StopCoroutine(_hideRoutine);
            _hideRoutine = null;
        }
    }
}
