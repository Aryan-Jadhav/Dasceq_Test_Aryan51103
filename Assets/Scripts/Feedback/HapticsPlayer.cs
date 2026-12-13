using System;
using Oculus.Haptics;
using UnityEngine;
using Handedness = Oculus.Interaction.Input.Handedness;
using HapticController = Oculus.Haptics.Controller;

namespace VRAssessment.Feedback
{
    /// <summary>
    /// Thin wrapper over the Meta Haptics SDK. One HapticClipPlayer per FeedbackEvent is created once
    /// and reused, so playing a haptic never allocates.
    ///
    /// Every Play call is a clean no-op when:
    ///  - the clip for that event is not assigned,
    ///  - the Haptics SDK failed to initialise (e.g. no runtime support in the simulator),
    ///  - the active input is hand tracking rather than Touch controllers.
    /// </summary>
    public sealed class HapticsPlayer : IDisposable
    {
        private readonly HapticClipPlayer[] _players;
        private bool _available;

        public bool IsAvailable => _available;

        /// <param name="clipsByEvent">Indexed by (int)FeedbackEvent. Null entries are allowed.</param>
        public HapticsPlayer(HapticClip[] clipsByEvent)
        {
            int count = clipsByEvent != null ? clipsByEvent.Length : 0;
            _players = new HapticClipPlayer[count];
            _available = true;

            for (int i = 0; i < count; i++)
            {
                if (clipsByEvent[i] == null) continue;
                try
                {
                    _players[i] = new HapticClipPlayer(clipsByEvent[i]);
                }
                catch (Exception e)
                {
                    // Native haptics unavailable on this runtime: disable haptics for the session.
                    Debug.LogWarning($"[HapticsPlayer] Haptics disabled: {e.Message}");
                    _available = false;
                    DisposePlayers();
                    return;
                }
            }
        }

        public void Play(FeedbackEvent feedbackEvent, Handedness hand, bool handKnown)
        {
            if (!_available) return;

            int index = (int)feedbackEvent;
            if (index < 0 || index >= _players.Length) return;

            HapticClipPlayer player = _players[index];
            if (player == null) return;
            if (!ControllersAreActive()) return;

            HapticController target = !handKnown
                ? HapticController.Both
                : hand == Handedness.Left ? HapticController.Left : HapticController.Right;
            player.Play(target);
        }

        /// <summary>True only when a Touch controller (not a tracked hand) is the active input.</summary>
        private static bool ControllersAreActive()
        {
            OVRInput.Controller active = OVRInput.GetActiveController();
            const OVRInput.Controller handMask =
                OVRInput.Controller.Hands | OVRInput.Controller.LHand | OVRInput.Controller.RHand;
            const OVRInput.Controller touchMask =
                OVRInput.Controller.Touch | OVRInput.Controller.LTouch | OVRInput.Controller.RTouch;
            return (active & handMask) == 0 && (active & touchMask) != 0;
        }

        public void Dispose()
        {
            DisposePlayers();
            _available = false;
        }

        private void DisposePlayers()
        {
            for (int i = 0; i < _players.Length; i++)
            {
                _players[i]?.Dispose();
                _players[i] = null;
            }
        }
    }
}
