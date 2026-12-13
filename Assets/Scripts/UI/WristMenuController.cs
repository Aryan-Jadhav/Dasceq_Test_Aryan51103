using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VRAssessment.Gameplay;

namespace VRAssessment.UI
{
    /// <summary>
    /// Wrist menu on the left hand: Reset Scene, Restart Task, Toggle Hand Visualisation.
    /// Shown and hidden through UIFader. The open/close action is an Input System action, so it is
    /// event driven (performed callback) instead of polling a button in Update.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WristMenuController : MonoBehaviour
    {
        [SerializeField] private PuzzleManager _puzzle;
        [SerializeField] private UIFader _fader;

        [Header("Poke buttons")]
        [SerializeField] private InteractableUnityEventWrapper _resetSceneButton;
        [SerializeField] private InteractableUnityEventWrapper _restartTaskButton;
        [SerializeField] private InteractableUnityEventWrapper _toggleHandsButton;

        [Header("Ray buttons (uGUI Button on the same objects, clicked via PointableCanvas)")]
        [SerializeField] private Button _resetSceneRayButton;
        [SerializeField] private Button _restartTaskRayButton;
        [SerializeField] private Button _toggleHandsRayButton;

        [Header("Hand visualisation")]
        [Tooltip("GameObjects switched on/off by 'Toggle Hand Visualisation' (the rig's hand visuals).")]
        [SerializeField] private GameObject[] _handVisuals = System.Array.Empty<GameObject>();

        [Header("Open / close")]
        [Tooltip("Toggles the menu. Defaults: left controller menu button, and M on the keyboard (simulator).")]
        [SerializeField] private InputAction _toggleMenuAction = CreateDefaultToggleAction();
        [SerializeField] private bool _hideAfterCommand = true;

        private bool _handVisualsVisible = true;
        private UnityAction _resetAction;
        private UnityAction _restartAction;
        private UnityAction _toggleHandsAction;
        private System.Action<InputAction.CallbackContext> _togglePerformed;

        private static InputAction CreateDefaultToggleAction()
        {
            var action = new InputAction("ToggleWristMenu", InputActionType.Button);
            action.AddBinding("<XRController>{LeftHand}/{MenuButton}");
            action.AddBinding("<Keyboard>/m");
            return action;
        }

        private void Awake()
        {
            _resetAction = HandleResetScene;
            _restartAction = HandleRestartTask;
            _toggleHandsAction = ToggleHandVisualisation;
            _togglePerformed = HandleTogglePerformed;
        }

        private void OnEnable()
        {
            if (_resetSceneButton != null) _resetSceneButton.WhenSelect.AddListener(_resetAction);
            if (_restartTaskButton != null) _restartTaskButton.WhenSelect.AddListener(_restartAction);
            if (_toggleHandsButton != null) _toggleHandsButton.WhenSelect.AddListener(_toggleHandsAction);
            if (_resetSceneRayButton != null) _resetSceneRayButton.onClick.AddListener(_resetAction);
            if (_restartTaskRayButton != null) _restartTaskRayButton.onClick.AddListener(_restartAction);
            if (_toggleHandsRayButton != null) _toggleHandsRayButton.onClick.AddListener(_toggleHandsAction);
            if (_toggleMenuAction != null)
            {
                _toggleMenuAction.performed += _togglePerformed;
                _toggleMenuAction.Enable();
            }
        }

        private void OnDisable()
        {
            if (_resetSceneButton != null) _resetSceneButton.WhenSelect.RemoveListener(_resetAction);
            if (_restartTaskButton != null) _restartTaskButton.WhenSelect.RemoveListener(_restartAction);
            if (_toggleHandsButton != null) _toggleHandsButton.WhenSelect.RemoveListener(_toggleHandsAction);
            if (_resetSceneRayButton != null) _resetSceneRayButton.onClick.RemoveListener(_resetAction);
            if (_restartTaskRayButton != null) _restartTaskRayButton.onClick.RemoveListener(_restartAction);
            if (_toggleHandsRayButton != null) _toggleHandsRayButton.onClick.RemoveListener(_toggleHandsAction);
            if (_toggleMenuAction != null)
            {
                _toggleMenuAction.performed -= _togglePerformed;
                _toggleMenuAction.Disable();
            }
        }

        private void HandleTogglePerformed(InputAction.CallbackContext _) => Toggle();

        public void Show() { if (_fader != null) _fader.Show(); }
        public void Hide() { if (_fader != null) _fader.Hide(); }
        public void Toggle() { if (_fader != null) _fader.Toggle(); }

        private void HandleResetScene()
        {
            if (_puzzle != null) _puzzle.ResetScene();
            if (_hideAfterCommand) Hide();
        }

        private void HandleRestartTask()
        {
            if (_puzzle != null) _puzzle.RestartTask();
            if (_hideAfterCommand) Hide();
        }

        public void ToggleHandVisualisation()
        {
            _handVisualsVisible = !_handVisualsVisible;
            for (int i = 0; i < _handVisuals.Length; i++)
            {
                if (_handVisuals[i] != null) _handVisuals[i].SetActive(_handVisualsVisible);
            }
        }
    }
}
