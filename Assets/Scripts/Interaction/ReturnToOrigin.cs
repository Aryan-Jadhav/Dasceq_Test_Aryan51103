using System.Collections;
using Oculus.Interaction;
using UnityEngine;

namespace VRAssessment.Interaction
{
    /// <summary>
    /// Sends a released shape back to where it started if it was dropped outside the placement zone.
    ///
    /// Containment is a flag kept by OnTriggerEnter/OnTriggerExit against the serialized zone collider:
    /// there is no per-frame overlap test. Trigger messages reach this script because the shape has a
    /// Rigidbody (kinematic while held, dynamic otherwise; both report trigger contacts with a static trigger).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReturnToOrigin : MonoBehaviour
    {
        [SerializeField] private ShapeObject _shape;
        [Tooltip("The PlacementZone trigger BoxCollider on the plinth.")]
        [SerializeField] private Collider _placementZone;
        [SerializeField, Min(0.01f)] private float _returnDuration = 0.6f;
        [SerializeField] private AnimationCurve _returnCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField] private Collider _fallZone;

        public bool IsInsideZone => _insideZone;
        public bool IsReturning => _routine != null;

        private Vector3 _startPosition;
        private Quaternion _startRotation;
        private bool _insideZone;
        private bool _held;
        private bool _kinematicHeld;
        private Coroutine _routine;

        private void Awake()
        {
            _startPosition = transform.position;
            _startRotation = transform.rotation;
        }

        private void OnEnable()
        {
            if (_shape == null) return;
            _shape.Released += HandleReleased;
            _shape.Selected += HandleSelected;
        }

        private void OnDisable()
        {
            if (_shape != null)
            {
                _shape.Released -= HandleReleased;
                _shape.Selected -= HandleSelected;
            }
            StopReturn();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == _placementZone) _insideZone = true;
            if (other == _fallZone) HandleFell();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == _placementZone) _insideZone = false;
        }

        private void HandleFell()
        {
            if (_held || _shape == null || _shape.IsLocked || IsReturning) return;
            _insideZone = false;
            ReturnHome();
        }

        private void HandleReleased(ShapeObject shape)
        {
            _held = false;
            if (shape.IsLocked || _insideZone) return;
            ReturnHome();
        }

        // Grabbing the shape mid-flight cancels the return and hands control back to the hand.
        private void HandleSelected(ShapeObject shape)
        {
            _held = true;
            StopReturn(); 
        }

        /// <summary>Animate back to the cached start pose, then restore physics.</summary>
        public void ReturnHome()
        {
            if (!isActiveAndEnabled) return;
            StopReturn();
            _routine = StartCoroutine(ReturnRoutine());
        }

        /// <summary>Teleport home with no animation (used when restoring or resetting instantly).</summary>
        public void SnapHome()
        {
            StopReturn();
            HoldKinematic();
            _shape.SetPose(_startPosition, _startRotation);
            DropKinematic();
        }

        private void StopReturn()
        {
            if (_routine == null) return;
            StopCoroutine(_routine);
            _routine = null;
            DropKinematic();
        }

        // Independent reference on the SDK's RigidbodyKinematicLocker, so this never fights
        // ShapeObject.Lock() or the Grabbable's own lock.
        private void HoldKinematic()
        {
            Rigidbody body = _shape.Rigidbody;
            if (_kinematicHeld || body == null) return;
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.LockKinematic();
            _kinematicHeld = true;
        }

        private void DropKinematic()
        {
            Rigidbody body = _shape != null ? _shape.Rigidbody : null;
            if (!_kinematicHeld || body == null) return;
            _kinematicHeld = false;
            body.UnlockKinematic();
        }



        private IEnumerator ReturnRoutine()
        {
            HoldKinematic();

            Vector3 fromPos = transform.position;
            Quaternion fromRot = transform.rotation;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / _returnDuration;
                float k = _returnCurve.Evaluate(Mathf.Clamp01(t));
                _shape.SetPose(Vector3.LerpUnclamped(fromPos, _startPosition, k),
                               Quaternion.SlerpUnclamped(fromRot, _startRotation, k));
                yield return null;
            }
            _shape.SetPose(_startPosition, _startRotation);

            _routine = null;
            DropKinematic();
        }

    }
}
