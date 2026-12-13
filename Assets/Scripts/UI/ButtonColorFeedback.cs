using Oculus.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VRAssessment.Feedback;
using VRAssessment.Interaction;
using Handedness = Oculus.Interaction.Input.Handedness;

namespace VRAssessment.UI
{
    /// <summary>
    /// Colours a poke button the same way the shapes are coloured:
    /// base (blue) -> hover (ShapeHighlight yellow) -> pressed (ShapeCorrect green) -> back to hover on release.
    /// Driven by InteractableUnityEventWrapper events, so it does nothing between interactions.
    /// Graphic.color only changes vertex colour: no material is created.
    /// Optionally plays the Hover and Press feedback (audio + haptics on the poking hand/controller).
    ///
    /// Two input paths, tracked separately so one never cancels the other:
    ///  - Poke: InteractableUnityEventWrapper events from this button's PokeInteractable.
    ///  - Ray:  uGUI pointer events delivered by PointableCanvasModule (canvas RayInteractable ->
    ///          PointableCanvas -> EventSystem). eventData.pointerId is the RayInteractor's Identifier,
    ///          which is matched against the canvas RayInteractable's interactors to find the hand.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ButtonColorFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Button")]
        [SerializeField] private InteractableUnityEventWrapper _button;
        [Tooltip("Optional. Used to find which hand/controller pressed, so haptics go to that side.")]
        [SerializeField] private PokeInteractable _pokeInteractable;
        [Tooltip("Optional. The canvas-wide RayInteractable; used to find which hand/controller ray pressed.")]
        [SerializeField] private RayInteractable _rayInteractable;

        [Header("Graphics")]
        [SerializeField] private Graphic _background;
        [SerializeField] private TMP_Text _label;

        [Header("Background colours (match ShapeBase / ShapeHighlight / ShapeCorrect)")]
        [SerializeField] private Color _normalColor = new Color(0.20f, 0.45f, 0.90f, 1f);
        [SerializeField] private Color _hoverColor = new Color(1.00f, 0.80f, 0.20f, 1f);
        [SerializeField] private Color _pressedColor = new Color(0.20f, 0.80f, 0.30f, 1f);

        [Header("Label colours (keep text readable on the light hover colour)")]
        [SerializeField] private Color _labelNormalColor = Color.white;
        [SerializeField] private Color _labelHoverColor = new Color(0.10f, 0.08f, 0.05f, 1f);
        [SerializeField] private Color _labelPressedColor = Color.white;

        [Header("Feedback (optional)")]
        [SerializeField] private FeedbackService _feedback;
        [SerializeField] private bool _playHoverFeedback = true;
        [SerializeField] private bool _playPressFeedback = true;

        private bool _hovered;       // poke
        private bool _pressed;       // poke
        private bool _rayHovered;
        private bool _rayPressed;
        private UnityAction _onHover, _onUnhover, _onSelect, _onUnselect;

        private void Awake()
        {
            _onHover = HandleHover;
            _onUnhover = HandleUnhover;
            _onSelect = HandleSelect;
            _onUnselect = HandleUnselect;
        }

        private void OnEnable()
        {
            if (_button != null)
            {
                _button.WhenHover.AddListener(_onHover);
                _button.WhenUnhover.AddListener(_onUnhover);
                _button.WhenSelect.AddListener(_onSelect);
                _button.WhenUnselect.AddListener(_onUnselect);
            }
            _hovered = false;
            _pressed = false;
            _rayHovered = false;
            _rayPressed = false;
            Apply();
        }

        private void OnDisable()
        {
            if (_button != null)
            {
                _button.WhenHover.RemoveListener(_onHover);
                _button.WhenUnhover.RemoveListener(_onUnhover);
                _button.WhenSelect.RemoveListener(_onSelect);
                _button.WhenUnselect.RemoveListener(_onUnselect);
            }
            // A hidden menu must come back in its normal colour.
            _hovered = false;
            _pressed = false;
            _rayHovered = false;
            _rayPressed = false;
            Apply();
        }

        private void HandleHover()
        {
            _hovered = true;
            Apply();
            if (_playHoverFeedback && _feedback != null) _feedback.Play(FeedbackEvent.Hover, transform.position);
        }

        private void HandleUnhover()
        {
            _hovered = false;
            _pressed = false;
            Apply();
        }

        private void HandleSelect()
        {
            _pressed = true;
            Apply();
            if (_playPressFeedback && _feedback != null)
            {
                bool known = TryGetPressingHand(out Handedness hand);
                _feedback.Play(FeedbackEvent.Press, transform.position, hand, known);
            }
        }

        private void HandleUnselect()
        {
            _pressed = false;
            Apply();
        }

        // ---- Ray (uGUI events from PointableCanvasModule)

        public void OnPointerEnter(PointerEventData eventData)
        {
            bool wasHovered = _hovered || _rayHovered;
            _rayHovered = true;
            Apply();
            if (!wasHovered && _playHoverFeedback && _feedback != null) _feedback.Play(FeedbackEvent.Hover, transform.position);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _rayHovered = false;
            _rayPressed = false;
            Apply();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _rayPressed = true;
            Apply();
            if (_playPressFeedback && _feedback != null)
            {
                bool known = TryGetRayHand(eventData.pointerId, out Handedness hand);
                _feedback.Play(FeedbackEvent.Press, transform.position, hand, known);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _rayPressed = false;
            Apply();
        }

        private void Apply()
        {
            bool pressed = _pressed || _rayPressed;
            bool hovered = _hovered || _rayHovered;
            Color bg = pressed ? _pressedColor : hovered ? _hoverColor : _normalColor;
            Color text = pressed ? _labelPressedColor : hovered ? _labelHoverColor : _labelNormalColor;
            if (_background != null && _background.color != bg) _background.color = bg;
            if (_label != null && _label.color != text) _label.color = text;
        }

        // Event-time only (a press), never per frame.
        private bool TryGetRayHand(int pointerId, out Handedness hand)
        {
            hand = Handedness.Left;
            if (_rayInteractable == null) return false;
            foreach (RayInteractor interactor in _rayInteractable.Interactors)
            {
                if (interactor.Identifier == pointerId) return InteractorHandedness.TryResolve(interactor, out hand);
            }
            return false;
        }

        // Event-time only (a press), never per frame.
        private bool TryGetPressingHand(out Handedness hand)
        {
            hand = Handedness.Left;
            if (_pokeInteractable == null) return false;
            foreach (PokeInteractor interactor in _pokeInteractable.SelectingInteractors)
            {
                if (InteractorHandedness.TryResolve(interactor, out hand)) return true;
            }
            return false;
        }
    }
}
