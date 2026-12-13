using System;
using System.Collections;
using UnityEngine;
using VRAssessment.Core;
using VRAssessment.Feedback;

namespace VRAssessment.Interaction
{
    /// <summary>
    /// A socket that accepts one ShapeType.
    ///
    /// Snap attempt: a shape is released while its collider is inside this socket's trigger.
    /// The trigger only records the candidate (enter/exit), and the attempt itself is driven by the
    /// shape's Released event, so nothing runs per frame.
    ///  - Match: lerp into SnapPose, Lock() the shape, swap to the shared green material,
    ///    raise OnCorrect, play Place feedback, fire the optional particle hook.
    ///  - Mismatch: raise OnWrong(message), play Wrong feedback, send the shape home via ReturnToOrigin.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShapeSocket : MonoBehaviour
    {
        [Header("Rules")]
        [SerializeField] private ShapeType _acceptedShape = ShapeType.Cube;
        [Tooltip("{0} = shape that was offered, {1} = shape this socket accepts.")]
        [SerializeField] private string _wrongMessageFormat = "That's a {0}. This socket needs a {1}.";

        [Header("Snap")]
        [SerializeField] private Transform _snapPose;
        [SerializeField, Min(0.01f)] private float _snapDuration = 0.25f;
        [SerializeField] private AnimationCurve _snapCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Visuals & feedback")]
        [Tooltip("Shared material asset (Assets/Materials/ShapeCorrect.mat). Never instanced.")]
        [SerializeField] private Material _correctMaterial;
        [SerializeField] private FeedbackService _feedback;
        [Tooltip("Optional particle hook played on a correct placement.")]
        [SerializeField] private ParticleSystem _successParticles;

        /// <summary>Raised when a matching shape has finished snapping in.</summary>
        public event Action<ShapeSocket, ShapeObject> OnCorrect;
        /// <summary>Raised with a player-facing message when the wrong shape is offered.</summary>
        public event Action<string> OnWrong;

        public ShapeType AcceptedShape => _acceptedShape;
        public bool IsOccupied => _occupant != null;
        public ShapeObject Occupant => _occupant;

        private ShapeObject _candidate;
        private ShapeObject _occupant;
        private Coroutine _snapRoutine;
        private Action<ShapeObject> _candidateReleasedHandler;

        private void Awake()
        {
            _candidateReleasedHandler = HandleCandidateReleased;
        }

        private void OnDisable()
        {
            SetCandidate(null);
            if (_snapRoutine != null)
            {
                StopCoroutine(_snapRoutine);
                _snapRoutine = null;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_occupant != null) return;
            Rigidbody body = other.attachedRigidbody;
            if (body != null && body.TryGetComponent(out ShapeObject shape) && !shape.IsLocked)
            {
                SetCandidate(shape);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (_candidate == null) return;
            Rigidbody body = other.attachedRigidbody;
            if (body != null && body.gameObject == _candidate.gameObject)
            {
                SetCandidate(null);
            }
        }

        private void SetCandidate(ShapeObject shape)
        {
            if (_candidate == shape) return;
            if (_candidate != null) _candidate.Released -= _candidateReleasedHandler;
            _candidate = shape;
            if (_candidate != null) _candidate.Released += _candidateReleasedHandler;
        }

        private void HandleCandidateReleased(ShapeObject shape)
        {
            if (_occupant != null || shape.IsLocked) return;

            if (shape.ShapeType == _acceptedShape)
            {
                SetCandidate(null);
                _occupant = shape;
                _snapRoutine = StartCoroutine(SnapRoutine(shape));
            }
            else
            {
                OnWrong?.Invoke(string.Format(_wrongMessageFormat, shape.ShapeType, _acceptedShape));
                if (_feedback != null)
                {
                    _feedback.Play(FeedbackEvent.Wrong, shape.transform.position, shape.LastHandedness, shape.HasHandedness);
                }
                if (shape.ReturnToOrigin != null) shape.ReturnToOrigin.ReturnHome();
            }
        }

        private IEnumerator SnapRoutine(ShapeObject shape)
        {
            // Let the Interaction SDK finish processing the release before disabling its interactables.
            yield return null;
            shape.Lock();

            Vector3 fromPos = shape.transform.position;
            Quaternion fromRot = shape.transform.rotation;
            Vector3 toPos = _snapPose.position;
            Quaternion toRot = _snapPose.rotation;

            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / _snapDuration;
                float k = _snapCurve.Evaluate(Mathf.Clamp01(t));
                shape.SetPose(Vector3.LerpUnclamped(fromPos, toPos, k), Quaternion.SlerpUnclamped(fromRot, toRot, k));
                yield return null;
            }

            _snapRoutine = null;
            CompletePlacement(shape, playFeedback: true);
        }

        /// <summary>Place the accepted shape instantly with no animation (save-game restore).</summary>
        public bool PlaceImmediate(ShapeObject shape, bool playFeedback)
        {
            if (shape == null || _occupant != null || shape.ShapeType != _acceptedShape) return false;
            SetCandidate(null);
            _occupant = shape;
            shape.Lock();
            CompletePlacement(shape, playFeedback);
            return true;
        }

        private void CompletePlacement(ShapeObject shape, bool playFeedback)
        {
            shape.SetPose(_snapPose.position, _snapPose.rotation);
            shape.ApplyMaterial(_correctMaterial);
            OnCorrect?.Invoke(this, shape);

            if (!playFeedback) return;
            if (_feedback != null)
            {
                _feedback.Play(FeedbackEvent.Place, _snapPose.position, shape.LastHandedness, shape.HasHandedness);
            }
            if (_successParticles != null) _successParticles.Play(true);
        }

        /// <summary>Empty the socket: unlock the shape and restore its base material.
        /// Returns the shape that was released (or null).</summary>
        public ShapeObject Clear()
        {
            if (_snapRoutine != null)
            {
                StopCoroutine(_snapRoutine);
                _snapRoutine = null;
            }
            SetCandidate(null);

            ShapeObject released = _occupant;
            _occupant = null;
            if (released != null)
            {
                released.Unlock();
                released.ApplyBaseMaterial();
            }
            return released;
        }
    }
}
