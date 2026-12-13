using UnityEngine;
using VRAssessment.Interaction;

namespace VRAssessment.Feedback
{
    /// <summary>
    /// Swaps the shape to the shared highlight material while hovered (and plays hover/grab feedback).
    /// The highlight is a single shared material asset: no material is ever instantiated per hover.
    /// Locked (correctly placed) shapes are ignored so the green "correct" material is never overwritten.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HighlightOnHover : MonoBehaviour
    {
        [SerializeField] private ShapeObject _shape;
        [Tooltip("Shared material asset (Assets/Materials/ShapeHighlight.mat).")]
        [SerializeField] private Material _highlightMaterial;
        [Header("Optional")]
        [SerializeField] private FeedbackService _feedback;

        private void OnEnable()
        {
            if (_shape == null) return;
            _shape.Hovered += HandleHovered;
            _shape.Unhovered += HandleUnhovered;
            _shape.Selected += HandleSelected;
        }

        private void OnDisable()
        {
            if (_shape == null) return;
            _shape.Hovered -= HandleHovered;
            _shape.Unhovered -= HandleUnhovered;
            _shape.Selected -= HandleSelected;
        }

        private void HandleHovered(ShapeObject shape)
        {
            if (shape.IsLocked) return;
            shape.ApplyMaterial(_highlightMaterial);
            if (_feedback != null) _feedback.Play(FeedbackEvent.Hover, shape.transform.position);
        }

        private void HandleUnhovered(ShapeObject shape)
        {
            if (shape.IsLocked) return;
            shape.ApplyBaseMaterial();
        }

        private void HandleSelected(ShapeObject shape)
        {
            if (_feedback != null)
            {
                _feedback.Play(FeedbackEvent.Grab, shape.transform.position, shape.LastHandedness, shape.HasHandedness);
            }
        }
    }
}
