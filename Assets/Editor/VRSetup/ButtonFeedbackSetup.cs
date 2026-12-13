using Oculus.Interaction;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRAssessment.Feedback;
using VRAssessment.UI;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Adds ButtonColorFeedback to every poke button (dashboard + wrist menu) so buttons change colour
    /// like the shapes: base -> ShapeHighlight on hover -> ShapeCorrect while pressed.
    /// Colours are read from the material assets so buttons and shapes always match.
    /// </summary>
    internal static class ButtonFeedbackSetup
    {
        /// <summary>Attach + wire on one button GameObject. Safe to call twice.</summary>
        public static bool Attach(GameObject buttonGo, FeedbackService feedback)
        {
            if (!buttonGo.TryGetComponent(out InteractableUnityEventWrapper wrapper)) return false;
            buttonGo.TryGetComponent(out PokeInteractable poke);
            buttonGo.TryGetComponent(out Image background);
            TMP_Text label = buttonGo.GetComponentInChildren<TMP_Text>(true);

            if (!buttonGo.TryGetComponent(out ButtonColorFeedback colors))
            {
                colors = buttonGo.AddComponent<ButtonColorFeedback>();
            }

            SetupUtil.Wire(colors,
                ("_button", wrapper),
                ("_pokeInteractable", poke),
                ("_background", background),
                ("_label", label),
                ("_feedback", feedback));
            WireColor(colors, "_normalColor", "ShapeBase");
            WireColor(colors, "_hoverColor", "ShapeHighlight");
            WireColor(colors, "_pressedColor", "ShapeCorrect");
            return true;
        }

        private static void WireColor(ButtonColorFeedback target, string field, string materialName)
        {
            Material m = ContentSteps.LoadMaterial(materialName);
            if (m == null || !m.HasProperty("_BaseColor")) return; // keep the script defaults
            var so = new SerializedObject(target);
            so.FindProperty(field).colorValue = m.GetColor("_BaseColor");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Makes Main.unity the active scene without discarding unsaved work elsewhere.</summary>
        internal static bool TryOpenMainScene(out Scene scene, string purpose)
        {
            scene = SceneManager.GetActiveScene();
            if (scene.path == SceneBuilder.ScenePath) return true;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    VRProjectSetup.Warn($"Unsaved scene open; {purpose} waits until it is saved (next script reload).");
                    return false;
                }
            }
            scene = EditorSceneManager.OpenScene(SceneBuilder.ScenePath, OpenSceneMode.Single);
            return scene.IsValid();
        }

        /// <summary>
        /// Setup step for a Main.unity that was built before ButtonColorFeedback existed.
        /// If the scene already has it on every button (fresh builds do), this just reports Done.
        /// </summary>
        public static StepResult ApplyToMainScene()
        {
            if (!TryOpenMainScene(out Scene scene, "button colour upgrade")) return StepResult.Deferred;

            FeedbackService feedback = Object.FindAnyObjectByType<FeedbackService>(FindObjectsInactive.Include);
            int added = 0, total = 0;
            foreach (InteractableUnityEventWrapper wrapper in Object.FindObjectsByType<InteractableUnityEventWrapper>(FindObjectsInactive.Include))
            {
                if (!wrapper.TryGetComponent(out PokeInteractable _)) continue;
                total++;
                if (wrapper.TryGetComponent(out ButtonColorFeedback _)) continue;
                if (Attach(wrapper.gameObject, feedback)) added++;
            }

            if (total == 0)
            {
                VRProjectSetup.Manual("No poke buttons found in Main.unity, so no ButtonColorFeedback was added.");
                return StepResult.Done;
            }
            if (added > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            VRProjectSetup.Log($"Button colour feedback: {total} poke buttons, {added} upgraded in place.");
            return StepResult.Done;
        }
    }
}
