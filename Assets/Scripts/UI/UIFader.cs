using System.Collections;
using UnityEngine;

namespace VRAssessment.UI
{
    /// <summary>
    /// Coroutine-based CanvasGroup fade. Runs only while a fade is in progress (no Update).
    /// When hidden, the CanvasGroup stops blocking/interacting and the optional content root is
    /// deactivated, which also disables any poke buttons inside it so hidden UI cannot be pressed.
    /// The content root must be a CHILD of this GameObject: this object stays active to run the coroutine.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIFader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField, Min(0f)] private float _duration = 0.25f;
        [SerializeField] private AnimationCurve _curve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Hide immediately on Awake.")]
        [SerializeField] private bool _startHidden = true;
        [Tooltip("Optional child deactivated while hidden (disables poke buttons inside it).")]
        [SerializeField] private GameObject _contentRoot;

        public bool IsVisible => _targetVisible;

        private bool _targetVisible;
        private Coroutine _fadeRoutine;

        private void Awake()
        {
            SetVisibleImmediate(!_startHidden);
        }

        public void Show() => FadeTo(true);
        public void Hide() => FadeTo(false);
        public void Toggle() => FadeTo(!_targetVisible);

        public void SetVisibleImmediate(bool visible)
        {
            StopFade();
            _targetVisible = visible;
            ApplyAlpha(visible ? 1f : 0f);
            ApplyInteractivity(visible);
        }

        private void FadeTo(bool visible)
        {
            _targetVisible = visible;
            if (!isActiveAndEnabled || _duration <= 0f)
            {
                SetVisibleImmediate(visible);
                return;
            }
            StopFade();
            if (visible) ApplyInteractivity(true);
            _fadeRoutine = StartCoroutine(FadeRoutine(visible));
        }

        private IEnumerator FadeRoutine(bool visible)
        {
            float from = _canvasGroup != null ? _canvasGroup.alpha : (visible ? 0f : 1f);
            float to = visible ? 1f : 0f;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / _duration;
                ApplyAlpha(Mathf.LerpUnclamped(from, to, _curve.Evaluate(Mathf.Clamp01(t))));
                yield return null;
            }
            ApplyAlpha(to);
            if (!visible) ApplyInteractivity(false);
            _fadeRoutine = null;
        }

        private void StopFade()
        {
            if (_fadeRoutine == null) return;
            StopCoroutine(_fadeRoutine);
            _fadeRoutine = null;
        }

        private void ApplyAlpha(float alpha)
        {
            if (_canvasGroup != null) _canvasGroup.alpha = alpha;
        }

        private void ApplyInteractivity(bool visible)
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = visible;
                _canvasGroup.blocksRaycasts = visible;
            }
            if (_contentRoot != null && _contentRoot.activeSelf != visible)
            {
                _contentRoot.SetActive(visible);
            }
        }
    }
}
