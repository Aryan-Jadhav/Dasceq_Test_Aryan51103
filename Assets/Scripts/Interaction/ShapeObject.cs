using System;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEngine;
using VRAssessment.Core;

namespace VRAssessment.Interaction
{
    /// <summary>
    /// A grabbable puzzle shape. Translates the Interaction SDK's pointer events into plain C# events
    /// and owns the shape's lock state and material.
    ///
    /// Hover/select are counted per pointer: two hands hovering produce one Hovered and one Unhovered,
    /// and Released fires only when the last grabbing pointer lets go.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShapeObject : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private ShapeType _shapeType = ShapeType.Cube;

        [Header("Interaction SDK (same GameObject)")]
        [Tooltip("The Grabbable on this object. Grabbable derives from PointableElement.")]
        [SerializeField] private PointableElement _pointableElement;
        [SerializeField] private HandGrabInteractable _handGrabInteractable;
        [SerializeField] private GrabInteractable _grabInteractable;
        [SerializeField] private DistanceGrabInteractable _distanceGrabInteractable;

        [Tooltip("Optional: the left-hand HandGrabInteractable created by 'Create Mirrored HandGrabInteractable' " +
                 "(child '<shape>_mirror'). One HandGrabInteractable serves one hand once it has poses, so Lock() must disable both.")]
        [SerializeField] private HandGrabInteractable _mirrorHandGrabInteractable;

        [Tooltip("Optional: the extra child 'HandGrabInteractable' on the shape. Lock() disables it too, " +
                 "so a placed shape cannot be pulled out of its socket.")]
        [SerializeField] private HandGrabInteractable _extraHandGrabInteractable;

        [Header("Physics & visuals")]
        [SerializeField] private Rigidbody _rigidbody;
        [SerializeField] private Renderer _renderer;

        [Header("Optional")]
        [SerializeField] private ReturnToOrigin _returnToOrigin;

        public event Action<ShapeObject> Hovered;
        public event Action<ShapeObject> Unhovered;
        public event Action<ShapeObject> Selected;
        public event Action<ShapeObject> Released;

        public ShapeType ShapeType => _shapeType;
        public Rigidbody Rigidbody => _rigidbody;
        public ReturnToOrigin ReturnToOrigin => _returnToOrigin;
        public bool IsLocked => _isLocked;
        public bool IsHeld => _selectCount > 0;
        public bool IsHovered => _hoverCount > 0;
        public Vector3 OriginPosition => _originPosition;
        public Quaternion OriginRotation => _originRotation;
        public Material BaseMaterial => _baseMaterial;

        /// <summary>Hand that most recently grabbed this shape (None when unknown).</summary>
        public Handedness LastHandedness => _lastHandedness;
        public bool HasHandedness => _hasHandedness;

        private Vector3 _originPosition;
        private Quaternion _originRotation;
        private Material _baseMaterial;
        private int _hoverCount;
        private int _selectCount;
        private bool _isLocked;
        private bool _kinematicLockHeld;
        private Handedness _lastHandedness;
        private bool _hasHandedness;
        private Action<PointerEvent> _pointerHandler;

        private void Awake()
        {
            _originPosition = transform.position;
            _originRotation = transform.rotation;
            if (_renderer != null)
            {
                // sharedMaterial: never instantiate a per-object material.
                _baseMaterial = _renderer.sharedMaterial;
            }
            _pointerHandler = HandlePointerEvent;
        }

        private void OnEnable()
        {
            if (_pointableElement != null)
            {
                _pointableElement.WhenPointerEventRaised += _pointerHandler;
            }
        }

        private void OnDisable()
        {
            if (_pointableElement != null)
            {
                _pointableElement.WhenPointerEventRaised -= _pointerHandler;
            }
            _hoverCount = 0;
            _selectCount = 0;
        }

        // WhenPointerEventRaised fires after the PointableElement has updated its own point lists,
        // so mirroring PointsCount / SelectingPointsCount stays correct for every event type,
        // including Cancel (which may or may not remove a selecting point).
        private void HandlePointerEvent(PointerEvent evt)
        {
            if (evt.Type == PointerEventType.Move) return;

            if (evt.Type == PointerEventType.Select)
            {
                ResolveHandedness(evt.Data);
            }

            int hoverCount = _pointableElement.PointsCount;
            int selectCount = _pointableElement.SelectingPointsCount;

            bool wasHovered = _hoverCount > 0;
            bool wasHeld = _selectCount > 0;
            _hoverCount = hoverCount;
            _selectCount = selectCount;

            if (!wasHeld && selectCount > 0) Selected?.Invoke(this);
            else if (wasHeld && selectCount == 0) Released?.Invoke(this);

            if (!wasHovered && hoverCount > 0) Hovered?.Invoke(this);
            else if (wasHovered && hoverCount == 0) Unhovered?.Invoke(this);
        }

        // Runs on Select only (not per frame). PointerEvent.Data is the interactor that selected.
        private void ResolveHandedness(object pointerData)
        {
            _hasHandedness = InteractorHandedness.TryResolve(pointerData, out _lastHandedness);
        }

        /// <summary>
        /// Stops the shape from being grabbed again: disables both interactables and holds the
        /// Rigidbody kinematic through the SDK's reference-counted kinematic locker, so the
        /// Grabbable's own lock/unlock cannot undo it.
        /// </summary>
        public void Lock()
        {
            if (_isLocked) return;
            _isLocked = true;
            if (_handGrabInteractable != null) _handGrabInteractable.enabled = false;
            if (_mirrorHandGrabInteractable != null) _mirrorHandGrabInteractable.enabled = false;
            if (_extraHandGrabInteractable != null) _extraHandGrabInteractable.enabled = false;
            if (_grabInteractable != null) _grabInteractable.enabled = false;
            if (_distanceGrabInteractable != null) _distanceGrabInteractable.enabled = false;
            AcquireKinematic();
        }

        public void Unlock()
        {
            if (!_isLocked) return;
            _isLocked = false;
            ReleaseKinematic();
            if (_handGrabInteractable != null) _handGrabInteractable.enabled = true;
            if (_mirrorHandGrabInteractable != null) _mirrorHandGrabInteractable.enabled = true;
            if (_extraHandGrabInteractable != null) _extraHandGrabInteractable.enabled = true;
            if (_grabInteractable != null) _grabInteractable.enabled = true;
            if (_distanceGrabInteractable != null) _distanceGrabInteractable.enabled = true;
        }
        private void AcquireKinematic()
        {
            if (_rigidbody == null || _kinematicLockHeld) return;
            if (!_rigidbody.isKinematic)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }
            _rigidbody.LockKinematic();
            _kinematicLockHeld = true;
        }

        private void ReleaseKinematic()
        {
            if (_rigidbody == null || !_kinematicLockHeld) return;
            _kinematicLockHeld = false;
            _rigidbody.UnlockKinematic();
        }

        /// <summary>Swaps the renderer to a shared material asset. Never creates an instance.</summary>
        public void ApplyMaterial(Material material)
        {
            if (_renderer != null && material != null && _renderer.sharedMaterial != material)
            {
                _renderer.sharedMaterial = material;
            }
        }

        public void ApplyBaseMaterial() => ApplyMaterial(_baseMaterial);

        /// <summary>Instantly moves the shape (used by restore/snap). Uses the Rigidbody when kinematic.</summary>
        public void SetPose(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            if (_rigidbody != null)
            {
                _rigidbody.position = position;
                _rigidbody.rotation = rotation;
            }
        }
    }
}
