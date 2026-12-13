using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEngine;

namespace VRAssessment.Interaction
{
    /// <summary>
    /// Works out which hand an Interaction SDK interactor belongs to, for both tracked hands and
    /// Touch controllers. Called on select events only (never per frame); GetComponentInParent does
    /// not allocate.
    /// </summary>
    public static class InteractorHandedness
    {
        public static bool TryResolve(object interactor, out Handedness handedness)
        {
            handedness = Handedness.Left;

            if (interactor is HandGrabInteractor handGrab && handGrab.Hand != null)
            {
                handedness = handGrab.Hand.Handedness;
                return true;
            }
            if (!(interactor is Component component)) return false;

            // Controller interactors (ControllerGrabInteractor, ControllerPokeInteractor, ...) sit under a ControllerRef.
            IController controller = component.GetComponentInParent<IController>();
            if (controller != null)
            {
                handedness = controller.Handedness;
                return true;
            }
            // Hand interactors (HandPokeInteractor, ...) sit under a HandRef.
            IHand hand = component.GetComponentInParent<IHand>();
            if (hand != null)
            {
                handedness = hand.Handedness;
                return true;
            }
            return false;
        }
    }
}
