using Oculus.Haptics;
using UnityEngine;
using Handedness = Oculus.Interaction.Input.Handedness;

namespace VRAssessment.Feedback
{
    /// <summary>
    /// Single entry point for audio + haptic feedback. One AudioSource is reused for every sound
    /// (moved to the event position, then PlayOneShot), so nothing is spawned or allocated per event.
    /// Any clip left empty simply plays nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FeedbackService : MonoBehaviour
    {
        [Header("Pooled audio source")]
        [SerializeField] private AudioSource _audioSource;

        [Header("Audio clips (one per event)")]
        [SerializeField] private AudioClip _hoverClip;
        [SerializeField] private AudioClip _grabClip;
        [SerializeField] private AudioClip _placeClip;
        [SerializeField] private AudioClip _wrongClip;
        [SerializeField] private AudioClip _completeClip;
        [SerializeField] private AudioClip _pressClip;
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;

        [Header("Haptic clips (.haptic, one per event, optional)")]
        [SerializeField] private HapticClip _hoverHaptic;
        [SerializeField] private HapticClip _grabHaptic;
        [SerializeField] private HapticClip _placeHaptic;
        [SerializeField] private HapticClip _wrongHaptic;
        [SerializeField] private HapticClip _completeHaptic;
        [SerializeField] private HapticClip _pressHaptic;

        private AudioClip[] _clips;
        private HapticsPlayer _haptics;
        private Transform _audioTransform;

        private void Awake()
        {
            // Indexed by (int)FeedbackEvent.
            _clips = new[] { _hoverClip, _grabClip, _placeClip, _wrongClip, _completeClip, _pressClip };
            _haptics = new HapticsPlayer(new[] { _hoverHaptic, _grabHaptic, _placeHaptic, _wrongHaptic, _completeHaptic, _pressHaptic });
            if (_audioSource != null)
            {
                _audioTransform = _audioSource.transform;
                _audioSource.playOnAwake = false;
            }
        }

        private void OnDestroy()
        {
            _haptics?.Dispose();
            _haptics = null;
        }

        /// <summary>Sound at a world position, haptics on the given hand (or both if unknown).</summary>
        public void Play(FeedbackEvent feedbackEvent, Vector3 worldPosition, Handedness hand, bool handKnown)
        {
            PlayAudio(feedbackEvent, worldPosition);
            _haptics?.Play(feedbackEvent, hand, handKnown);
        }

        /// <summary>Sound at a world position, haptics on both controllers.</summary>
        public void Play(FeedbackEvent feedbackEvent, Vector3 worldPosition)
        {
            Play(feedbackEvent, worldPosition, Handedness.Left, false);
        }

        private void PlayAudio(FeedbackEvent feedbackEvent, Vector3 worldPosition)
        {
            if (_audioSource == null || _clips == null) return;
            int index = (int)feedbackEvent;
            if (index < 0 || index >= _clips.Length) return;
            AudioClip clip = _clips[index];
            if (clip == null) return;

            _audioTransform.position = worldPosition;
            _audioSource.PlayOneShot(clip, _volume);
        }
    }
}
