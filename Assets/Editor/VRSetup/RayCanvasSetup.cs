using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRAssessment.UI;
using Object = UnityEngine.Object;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Ray clicking on the Dashboard and WristMenu canvases, alongside the existing poke buttons.
    ///
    /// Ray path:  RayInteractor (rig) -> RayInteractable (canvas-sized ClippedPlaneSurface)
    ///            -> PointableCanvas -> PointableCanvasModule (EventSystem) -> uGUI Button / ButtonColorFeedback.
    /// Poke path: unchanged (per-button PokeInteractable -> InteractableUnityEventWrapper).
    /// The two never double-fire: the per-button PokeInteractables do not forward to the PointableCanvas.
    /// </summary>
    internal static class RayCanvasSetup
    {
        private const float MaxRayLength = 10f;   // room is 6 m; dashboard is ~3 m from the start point
        private const string RaySurfaceName = "RaySurface";

        public static StepResult Apply()
        {
            if (!ButtonFeedbackSetup.TryOpenMainScene(out Scene scene, "ray canvas setup")) return StepResult.Deferred;

            bool any = false;

            DashboardUI dashboard = Object.FindAnyObjectByType<DashboardUI>(FindObjectsInactive.Include);
            if (dashboard == null)
            {
                VRProjectSetup.Manual("Ray clicking: no DashboardUI in Main.unity, dashboard not set up for rays.");
            }
            else
            {
                RayInteractable ray = SetupCanvas(dashboard.GetComponent<Canvas>(), dashboard.transform, "Dashboard");
                Button reset = MakeRayButton(Ref<InteractableUnityEventWrapper>(dashboard, "_resetButton"), ray);
                Button restart = MakeRayButton(Ref<InteractableUnityEventWrapper>(dashboard, "_restartButton"), ray);
                SetupUtil.Wire(dashboard, ("_resetRayButton", reset), ("_restartRayButton", restart));
                any = true;
            }

            WristMenuController wrist = Object.FindAnyObjectByType<WristMenuController>(FindObjectsInactive.Include);
            if (wrist != null)
            {
                // The ray surface lives under the fader's content root, so a hidden menu has no ray target.
                UIFader fader = Ref<UIFader>(wrist, "_fader");
                GameObject content = fader != null ? Ref<GameObject>(fader, "_contentRoot") : null;
                Transform rayParent = content != null ? content.transform : wrist.transform;

                RayInteractable ray = SetupCanvas(wrist.GetComponent<Canvas>(), rayParent, "WristMenu");
                SetupUtil.Wire(wrist,
                    ("_resetSceneRayButton", MakeRayButton(Ref<InteractableUnityEventWrapper>(wrist, "_resetSceneButton"), ray)),
                    ("_restartTaskRayButton", MakeRayButton(Ref<InteractableUnityEventWrapper>(wrist, "_restartTaskButton"), ray)),
                    ("_toggleHandsRayButton", MakeRayButton(Ref<InteractableUnityEventWrapper>(wrist, "_toggleHandsButton"), ray)));
                any = true;
            }

            if (any) EnsureEventSystem();
            TuneRigRays();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return StepResult.Done;
        }

        // ------------------------------------------------------------------ canvas

        private static RayInteractable SetupCanvas(Canvas canvas, Transform rayParent, string label)
        {
            if (canvas == null)
            {
                VRProjectSetup.Manual($"{label}: no Canvas found, ray clicking not added.");
                return null;
            }
            GameObject canvasGo = canvas.gameObject;

            // PointableCanvas asserts that the canvas has a GraphicRaycaster.
            if (!canvasGo.TryGetComponent(out GraphicRaycaster _)) canvasGo.AddComponent<GraphicRaycaster>();

            if (!canvasGo.TryGetComponent(out PointableCanvas pointableCanvas))
            {
                pointableCanvas = canvasGo.AddComponent<PointableCanvas>();
            }
            SetupUtil.Wire(pointableCanvas, ("_canvas", canvas));
            if (!SetupUtil.KeepOnlyIfFullyWired(pointableCanvas, $"{label} canvas")) return null;

            // Canvas-sized surface. Child of the canvas (or its stretched content root), local scale 1,
            // so the clipper size is in canvas units, exactly the canvas rect.
            Vector2 size = ((RectTransform)canvas.transform).sizeDelta;
            Transform existing = rayParent.Find(RaySurfaceName);
            GameObject surfaceGo = existing != null ? existing.gameObject : SetupUtil.CreateChild(RaySurfaceName, rayParent, Vector3.zero);
            surfaceGo.transform.localRotation = Quaternion.identity;
            surfaceGo.transform.localScale = Vector3.one;

            PlaneSurface plane = GetOrAdd<PlaneSurface>(surfaceGo);            // faces the viewer (Backward)
            BoundsClipper clipper = GetOrAdd<BoundsClipper>(surfaceGo);
            SetupUtil.Wire(clipper, ("_position", Vector3.zero), ("_size", new Vector3(size.x, size.y, 10f)));
            ClippedPlaneSurface clipped = GetOrAdd<ClippedPlaneSurface>(surfaceGo);
            SetupUtil.Wire(clipped, ("_planeSurface", plane), ("_clippers", new List<Object> { clipper }));
            if (!SetupUtil.KeepOnlyIfFullyWired(clipped, $"{label}/{RaySurfaceName}")) return null;

            RayInteractable ray = GetOrAdd<RayInteractable>(surfaceGo);
            SetupUtil.Wire(ray, ("_surface", clipped), ("_pointableElement", pointableCanvas));
            if (!SetupUtil.KeepOnlyIfFullyWired(ray, $"{label}/{RaySurfaceName}")) return null;

            VRProjectSetup.Log($"{label}: PointableCanvas + GraphicRaycaster + RayInteractable ({size.x}x{size.y} canvas units).");
            return ray;
        }

        /// <summary>uGUI Button (no transition: ButtonColorFeedback owns colours) + raycastable image.</summary>
        private static Button MakeRayButton(InteractableUnityEventWrapper pokeWrapper, RayInteractable ray)
        {
            if (pokeWrapper == null) return null;
            GameObject go = pokeWrapper.gameObject;

            if (go.TryGetComponent(out Image image)) image.raycastTarget = true;
            Button button = GetOrAdd<Button>(go);
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = image;

            if (go.TryGetComponent(out ButtonColorFeedback colors))
            {
                SetupUtil.Wire(colors, ("_rayInteractable", ray));
            }
            EditorUtility.SetDirty(go);
            return button;
        }

        // ------------------------------------------------------------------ EventSystem

        private static void EnsureEventSystem()
        {
            EventSystem eventSystem = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (eventSystem == null)
            {
                eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();
            }
            PointableCanvasModule module = GetOrAdd<PointableCanvasModule>(eventSystem.gameObject);
            // Exclusive: disables any other input module (e.g. a mouse module) so only rays/pokes drive the UI.
            SetupUtil.Wire(module, ("_exclusiveMode", true));
            VRProjectSetup.Log($"EventSystem '{eventSystem.name}' has PointableCanvasModule (exclusive).");
        }

        // ------------------------------------------------------------------ rig rays

        private static void TuneRigRays()
        {
            int interactors = 0, visuals = 0;
            foreach (RayInteractor rayInteractor in Object.FindObjectsByType<RayInteractor>(FindObjectsInactive.Include))
            {
                SetupUtil.Wire(rayInteractor, ("_maxRayLength", MaxRayLength));
                PrefabUtility.RecordPrefabInstancePropertyModifications(rayInteractor);
                interactors++;
            }
            foreach (RayInteractorRayVisual visual in Object.FindObjectsByType<RayInteractorRayVisual>(FindObjectsInactive.Include))
            {
                SetupUtil.Wire(visual, ("_maxRayVisualLength", MaxRayLength), ("_hideWhenNoInteractable", false));
                PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
                visuals++;
            }
            if (interactors == 0)
            {
                VRProjectSetup.Manual("No RayInteractor found in Main.unity (interaction rig missing?), ray length not raised.");
            }
            VRProjectSetup.Log($"Rig rays: {interactors} RayInteractor(s) Max Ray Length = {MaxRayLength} m; " +
                               $"{visuals} RayInteractorRayVisual(s) Max Ray Visual Length = {MaxRayLength} m, Hide When No Interactable = off.");
        }

        // ------------------------------------------------------------------ helpers

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            return go.TryGetComponent(out T existing) ? existing : go.AddComponent<T>();
        }

        private static T Ref<T>(Object owner, string field) where T : Object
        {
            SerializedProperty p = new SerializedObject(owner).FindProperty(field);
            return p != null ? p.objectReferenceValue as T : null;
        }
    }
}
