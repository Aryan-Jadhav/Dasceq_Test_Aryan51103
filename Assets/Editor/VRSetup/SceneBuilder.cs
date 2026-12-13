using System;
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Editor;
using Oculus.Interaction.Input;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VRAssessment.Feedback;
using VRAssessment.Gameplay;
using VRAssessment.Interaction;
using VRAssessment.UI;
using Object = UnityEngine.Object;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Builds Assets/Scenes/Main.unity entirely through editor APIs: room, door, table, plinth,
    /// sockets, shapes, Meta camera rig + interaction rig, world-space UI, gameplay systems, lighting.
    /// Every scene reference the gameplay scripts need is wired here via SerializedObject.
    /// </summary>
    internal static class SceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        private const string LightingSettingsPath = "Assets/Settings/Main_LightingSettings.lighting";

        // Room interior: x,z in [-3, 3], y in [0, 3]. Wall thickness 0.1 m.
        private const float Half = 3f, Height = 3f, Thick = 0.1f;
        private const float TableTopY = 0.75f;
        private static readonly Vector3 TableCenter = new Vector3(0f, 0f, 0.9f);
        private static readonly Vector3 PlinthPosition = new Vector3(0f, TableTopY, 1.05f);
        private const float PlinthHeight = 0.06f;
        private const float ShapeRowZ = 0.72f;
        private const float EyeHeight = 1.6f;

        private sealed class Materials
        {
            public Material Floor, Wall, Table, Door, Plinth;
        }

        public static StepResult BuildMainScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    VRProjectSetup.Warn($"Scene '{SceneManager.GetSceneAt(i).name}' has unsaved changes; not replacing it. " +
                                        "Save or discard it, and the Main scene will be built on the next script reload.");
                    EditorSceneManager.sceneSaved -= OnSceneSaved;
                    EditorSceneManager.sceneSaved += OnSceneSaved;
                    return StepResult.Deferred;
                }
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var mats = new Materials
            {
                Floor = ContentSteps.LoadMaterial("Floor"),
                Wall = ContentSteps.LoadMaterial("Wall"),
                Table = ContentSteps.LoadMaterial("Table"),
                Door = ContentSteps.LoadMaterial("Door"),
                Plinth = ContentSteps.LoadMaterial("Plinth"),
            };

            BuildLighting();

            Transform room = new GameObject("Room").transform;
            BuildShell(room, mats);
            Animator doorAnimator = BuildDoor(room, mats);
            BuildTable(room, mats);
            Collider placementZone = BuildPlinth(room, mats, out Transform plinthRoot);
            BuildInstructionBoard(room, mats);

            ShapeSocket[] sockets = InstantiateSockets(plinthRoot);
            ShapeObject[] shapes = InstantiateShapes();

            // ---- Systems
            var systems = new GameObject("Systems");
            var timer = systems.AddComponent<TimerService>();
            var save = systems.AddComponent<SaveService>();
            var feedback = systems.AddComponent<FeedbackService>();
            var audioGo = SetupUtil.CreateChild("FeedbackAudio", systems.transform, Vector3.zero);
            var audioSource = audioGo.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 1f;
            SetupUtil.Wire(feedback, ("_audioSource", audioSource));
            var puzzle = systems.AddComponent<PuzzleManager>();

            // ---- Camera rig + interaction rig
            Transform leftHandAnchor = BuildRig(out Camera eyeCamera, out List<GameObject> handVisuals);

            // ---- UI
            BuildDashboard(eyeCamera, puzzle, timer, out MessageBanner banner);
            if (leftHandAnchor != null)
            {
                BuildWristMenu(leftHandAnchor, eyeCamera, puzzle, handVisuals);
            }
            else
            {
                VRProjectSetup.Manual("WristMenu not built: no LeftHandAnchor (camera rig missing). After adding OVRCameraRig, " +
                                      "call VRProjectSetup.ResetStep(\"MainScene\") to rebuild the scene.");
            }

            // ---- Scene wiring
            foreach (ShapeObject shape in shapes)
            {
                SetupUtil.Wire(shape.GetComponent<ReturnToOrigin>(), ("_placementZone", placementZone));
                SetupUtil.Wire(shape.GetComponent<HighlightOnHover>(), ("_feedback", feedback));
            }
            foreach (ShapeSocket socket in sockets)
            {
                SetupUtil.Wire(socket, ("_feedback", feedback));
            }
            foreach (ButtonColorFeedback button in Object.FindObjectsByType<ButtonColorFeedback>(FindObjectsInactive.Include))
            {
                SetupUtil.Wire(button, ("_feedback", feedback)); // wrist-menu buttons are inactive, hence Include
            }
            SetupUtil.Wire(puzzle,
                ("_sockets", sockets),
                ("_shapes", shapes),
                ("_doorAnimator", doorAnimator),
                ("_openTriggerName", ContentSteps.DoorOpenTrigger),
                ("_timer", timer),
                ("_feedback", feedback),
                ("_banner", banner),
                ("_saveService", save));

            ValidateScene();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                VRProjectSetup.Manual($"Could not save {ScenePath}.");
                return StepResult.Failed;
            }
            SetFirstInBuildSettings();
            VRProjectSetup.Log($"{ScenePath} built, saved, open/active, and scene 0 in Build Settings.");
            return StepResult.Done;
        }

        private static void OnSceneSaved(Scene _)
        {
            EditorSceneManager.sceneSaved -= OnSceneSaved;
            VRProjectSetup.Schedule();
        }

        // ================================================================== lighting

        private static void BuildLighting()
        {
            var lightGo = new GameObject("Directional Light");
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1f;
            light.color = Color.white;
            light.shadows = LightShadows.Hard;
            light.lightmapBakeType = LightmapBakeType.Realtime;

            if (AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath) != null)
            {
                AssetDatabase.DeleteAsset(LightingSettingsPath);
            }
            SetupUtil.EnsureFolder("Assets/Settings");
            var lighting = new LightingSettings
            {
                name = "Main_LightingSettings",
                bakedGI = false,      // no lightmaps
            };
#pragma warning disable CS0618 // Enlighten is deprecated in 6000.7; still force it off explicitly.
            lighting.realtimeGI = false;  // realtime direct lighting only, no GI of any kind
#pragma warning restore CS0618
            AssetDatabase.CreateAsset(lighting, LightingSettingsPath);
            Lightmapping.lightingSettings = lighting;
            Lightmapping.lightingDataAsset = null;

            // Flat ambient: needs no baked ambient probe.
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.42f, 0.45f);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.sun = light;
        }

        // ================================================================== room

        private static void BuildShell(Transform room, Materials m)
        {
            // Cubes: each face's normal points away from the cube centre, so the face toward the
            // room interior has an inward-facing normal. Colliders kept for physics.
            Prim("Floor", room, new Vector3(0f, -Thick / 2f, 0f), new Vector3(2 * Half + 2 * Thick, Thick, 2 * Half + 2 * Thick), m.Floor);
            Prim("Ceiling", room, new Vector3(0f, Height + Thick / 2f, 0f), new Vector3(2 * Half + 2 * Thick, Thick, 2 * Half + 2 * Thick), m.Wall);
            Prim("Wall_Back", room, new Vector3(0f, Height / 2f, Half + Thick / 2f), new Vector3(2 * Half + 2 * Thick, Height, Thick), m.Wall);
            Prim("Wall_Right", room, new Vector3(Half + Thick / 2f, Height / 2f, 0f), new Vector3(Thick, Height, 2 * Half + 2 * Thick), m.Wall);

            // Left wall with a doorway: z in [0.5, 1.5], height 2.1.
            float x = -Half - Thick / 2f;
            Prim("Wall_Left_A", room, new Vector3(x, Height / 2f, (-Half - Thick + 0.5f) / 2f), new Vector3(Thick, Height, 0.5f + Half + Thick), m.Wall);
            Prim("Wall_Left_B", room, new Vector3(x, Height / 2f, (1.5f + Half + Thick) / 2f), new Vector3(Thick, Height, Half + Thick - 1.5f), m.Wall);
            Prim("Wall_Left_Lintel", room, new Vector3(x, (2.1f + Height) / 2f, 1.0f), new Vector3(Thick, Height - 2.1f, 1.0f), m.Wall);
        }

        private static Animator BuildDoor(Transform room, Materials m)
        {
            Transform door = SetupUtil.CreateChild("Door", room, Vector3.zero).transform;
            float x = -Half - Thick / 2f;

            // Frame
            Prim("DoorFrame_Jamb_A", door, new Vector3(x, 1.05f, 0.525f), new Vector3(0.14f, 2.1f, 0.05f), m.Door);
            Prim("DoorFrame_Jamb_B", door, new Vector3(x, 1.05f, 1.475f), new Vector3(0.14f, 2.1f, 0.05f), m.Door);
            Prim("DoorFrame_Head", door, new Vector3(x, 2.075f, 1.0f), new Vector3(0.14f, 0.05f, 1.0f), m.Door);

            // Panel pivoted at the hinge edge: "DoorPanel" sits ON the hinge line and is what rotates;
            // the visible slab is offset so its edge touches the hinge.
            GameObject hinge = SetupUtil.CreateChild("DoorPanel", door, new Vector3(x, 0f, 0.55f));
            Prim("DoorPanelMesh", hinge.transform, new Vector3(0f, 1.02f, 0.45f), new Vector3(0.04f, 2.04f, 0.9f), m.Door);

            var animator = hinge.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ContentSteps.DoorControllerPath);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // open even if not on screen at that moment
            if (animator.runtimeAnimatorController == null)
            {
                VRProjectSetup.Manual($"DoorPanel Animator has no controller: {ContentSteps.DoorControllerPath} missing.");
            }
            return animator;
        }

        private static void BuildTable(Transform room, Materials m)
        {
            Transform table = SetupUtil.CreateChild("Table", room, TableCenter).transform;
            const float topThickness = 0.04f;
            Prim("TableTop", table, new Vector3(0f, TableTopY - topThickness / 2f, 0f), new Vector3(1.2f, topThickness, 0.6f), m.Table);
            float legH = TableTopY - topThickness;
            for (int i = 0; i < 4; i++)
            {
                float lx = (i % 2 == 0 ? -1f : 1f) * 0.55f;
                float lz = (i < 2 ? -1f : 1f) * 0.25f;
                Prim($"Leg_{i + 1}", table, new Vector3(lx, legH / 2f, lz), new Vector3(0.05f, legH, 0.05f), m.Table);
            }
        }

        private static Collider BuildPlinth(Transform room, Materials m, out Transform plinthRoot)
        {
            plinthRoot = SetupUtil.CreateChild("Plinth", room, PlinthPosition).transform;
            Prim("PlinthMesh", plinthRoot, new Vector3(0f, PlinthHeight / 2f, 0f), new Vector3(0.95f, PlinthHeight, 0.24f), m.Plinth);

            GameObject zoneGo = SetupUtil.CreateChild("PlacementZone", plinthRoot, Vector3.zero);
            var zone = zoneGo.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, PlinthHeight + 0.14f, 0f);
            zone.size = new Vector3(1.0f, 0.3f, 0.32f);
            return zone;
        }

        private static void BuildInstructionBoard(Transform room, Materials m)
        {
            // On the right wall, facing into the room (forward = +x into the wall, front faces -x).
            GameObject board = SetupUtil.CreateChild("InstructionBoard", room, new Vector3(Half - 0.01f, 1.6f, 0.4f));
            board.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            Prim("BoardMesh", board.transform, new Vector3(0f, 0f, 0.01f), new Vector3(1.3f, 0.75f, 0.02f), m.Door);

            GameObject textGo = SetupUtil.CreateChild("BoardText", board.transform, new Vector3(0f, 0f, -0.002f));
            var text = textGo.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(1.2f, 0.65f);
            text.text = "<b>Shape Sorting</b>\n\n" +
                        "Pick up each shape from the table and place it on the matching socket on the plinth.\n" +
                        "Correct shapes turn green. All three open the door.\n\n" +
                        "Left menu button (or M): wrist menu.";
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.2f;
            text.fontSizeMax = 0.7f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
        }

        private static GameObject Prim(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            return SetupUtil.CreatePrimitive(PrimitiveType.Cube, name, parent, pos, scale, mat);
        }

        // ================================================================== sockets & shapes

        private static ShapeSocket[] InstantiateSockets(Transform plinthRoot)
        {
            Transform parent = SetupUtil.CreateChild("Sockets", plinthRoot, new Vector3(0f, PlinthHeight, 0f)).transform;
            // Socket order on the plinth differs from the shape order on the table, so it is a real puzzle.
            int[] order = { 1, 2, 0 }; // Sphere, Cylinder, Cube (indices into ContentSteps.Shapes)
            var sockets = new List<ShapeSocket>();
            for (int i = 0; i < order.Length; i++)
            {
                ContentSteps.ShapeSpec spec = ContentSteps.Shapes[order[i]];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.SocketPrefabPath);
                if (prefab == null) { VRProjectSetup.Manual($"Missing prefab {spec.SocketPrefabPath}."); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.localPosition = new Vector3((i - 1) * 0.3f, 0f, 0f);
                sockets.Add(go.GetComponent<ShapeSocket>());
            }
            return sockets.ToArray();
        }

        private static ShapeObject[] InstantiateShapes()
        {
            Transform parent = new GameObject("Shapes").transform;
            var shapes = new List<ShapeObject>();
            for (int i = 0; i < ContentSteps.Shapes.Length; i++)
            {
                ContentSteps.ShapeSpec spec = ContentSteps.Shapes[i];
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.ShapePrefabPath);
                if (prefab == null) { VRProjectSetup.Manual($"Missing prefab {spec.ShapePrefabPath}."); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.position = new Vector3((i - 1) * 0.3f, TableTopY + spec.HalfHeight + 0.005f, ShapeRowZ);
                shapes.Add(go.GetComponent<ShapeObject>());
            }
            return shapes.ToArray();
        }

        // ================================================================== rig

        private static Transform BuildRig(out Camera eyeCamera, out List<GameObject> handVisuals)
        {
            eyeCamera = null;
            handVisuals = new List<GameObject>();

            GameObject rigPrefab = SetupUtil.FindAssetByExactName<GameObject>("OVRCameraRig", "Prefab");
            if (rigPrefab == null)
            {
                VRProjectSetup.Manual("OVRCameraRig prefab not found by name in Assets or Packages. Drag Meta's OVRCameraRig " +
                                      "prefab into Main.unity at (0,0,0), then call VRProjectSetup.ResetStep(\"MainScene\").");
                return null;
            }

            var rigGo = (GameObject)PrefabUtility.InstantiatePrefab(rigPrefab);
            rigGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var cameraRig = rigGo.GetComponent<OVRCameraRig>();
            VRProjectSetup.Log($"Instantiated camera rig from {AssetDatabase.GetAssetPath(rigPrefab)}.");

            // ---- OVRManager
            var manager = rigGo.GetComponentInChildren<OVRManager>(true);
            if (manager == null)
            {
                manager = rigGo.AddComponent<OVRManager>();
                VRProjectSetup.Warn("OVRCameraRig prefab had no OVRManager; added one to the rig root.");
            }
            // _trackingOriginType has no editor-time setter (the property calls into the runtime), so
            // set the serialized field, exactly as Meta's own rig wizard does.
            SetupUtil.Wire(manager,
                ("_trackingOriginType", (int)OVRManager.TrackingOrigin.FloorLevel),
                ("_enableDynamicResolution", false));
            manager.controllerDrivenHandPosesType = OVRManager.ControllerDrivenHandPosesType.ConformingToController;
            EditorUtility.SetDirty(manager);
            PrefabUtility.RecordPrefabInstancePropertyModifications(manager);

            // ---- Centre-eye camera
            Transform centerEye = FindDeep(rigGo.transform, "CenterEyeAnchor");
            eyeCamera = centerEye != null ? centerEye.GetComponent<Camera>() : rigGo.GetComponentInChildren<Camera>(true);
            if (eyeCamera == null)
            {
                VRProjectSetup.Manual("No Camera found on the rig's CenterEyeAnchor. Configure it by hand (Base, Everything, Skybox, Both eyes, near 0.01, far 200).");
            }
            else
            {
                eyeCamera.clearFlags = CameraClearFlags.Skybox;
                eyeCamera.cullingMask = ~0;
                eyeCamera.stereoTargetEye = StereoTargetEyeMask.Both;
                eyeCamera.nearClipPlane = 0.01f;
                eyeCamera.farClipPlane = 200f;
                eyeCamera.allowDynamicResolution = false;
                eyeCamera.allowHDR = false;
                eyeCamera.allowMSAA = true;
                UniversalAdditionalCameraData urp = eyeCamera.GetUniversalAdditionalCameraData();
                urp.renderType = CameraRenderType.Base;
                urp.renderPostProcessing = false;
                EditorUtility.SetDirty(eyeCamera);
                EditorUtility.SetDirty(urp);
                PrefabUtility.RecordPrefabInstancePropertyModifications(eyeCamera);
                PrefabUtility.RecordPrefabInstancePropertyModifications(urp);
            }

            // ---- Interaction SDK rig under the camera rig (what Meta's Comprehensive Rig wizard does)
            GameObject interactionPrefab = SetupUtil.FindAssetByExactName<GameObject>("OVRComprehensiveInteractionRig", "Prefab");
            if (interactionPrefab == null)
            {
                VRProjectSetup.Manual("OVRComprehensiveInteractionRig prefab not found. Right-click OVRCameraRig > Interaction SDK > " +
                                      "Add Comprehensive Interaction Rig, so hands/controllers can grab and poke.");
            }
            else
            {
                var interactionRig = (GameObject)PrefabUtility.InstantiatePrefab(interactionPrefab, rigGo.transform);
                try
                {
                    // Lets the Interaction SDK's own auto-wiring run, as its wizard does after adding the rig.
                    UnityObjectAddedBroadcaster.HandleObjectWasAdded(interactionRig);
                }
                catch (Exception e)
                {
                    VRProjectSetup.Warn($"Interaction SDK auto-wiring threw ({e.Message}); continuing with explicit wiring.");
                }

                OVRCameraRigRef rigRef = interactionRig.GetComponentInChildren<OVRCameraRigRef>(true);
                if (rigRef == null)
                {
                    VRProjectSetup.Manual("OVRComprehensiveInteractionRig has no OVRCameraRigRef; set its Camera Rig field by hand.");
                }
                else
                {
                    SetupUtil.Wire(rigRef, ("_ovrCameraRig", cameraRig));
                    if (new SerializedObject(rigRef).FindProperty("_ovrCameraRig").objectReferenceValue == null)
                    {
                        VRProjectSetup.Manual("OVRCameraRigRef._ovrCameraRig could not be wired; drag OVRCameraRig into it.");
                    }
                }

                // Same as OVRComprehensiveInteractionRigWizard.DisableDuplicateVisuals: hide the camera
                // rig's own OVRHand visuals now that the Interaction SDK draws the hands.
                Transform trackingSpace = FindDeep(rigGo.transform, "TrackingSpace");
                if (trackingSpace != null)
                {
                    foreach (OVRHand hand in trackingSpace.GetComponentsInChildren<OVRHand>(true))
                    {
                        DisableDuplicateVisuals(hand);
                    }
                }

                foreach (HandVisual visual in interactionRig.GetComponentsInChildren<HandVisual>(true))
                {
                    if (!handVisuals.Contains(visual.gameObject)) handVisuals.Add(visual.gameObject);
                }
                VRProjectSetup.Log($"Added {interactionPrefab.name} under the camera rig ({handVisuals.Count} HandVisual objects found).");
            }

            return FindDeep(rigGo.transform, "LeftHandAnchor");
        }

        private static void DisableDuplicateVisuals(OVRHand hand)
        {
            if (hand.TryGetComponent(out OVRSkeletonRenderer skeletonRenderer)) skeletonRenderer.enabled = false;
            if (hand.TryGetComponent(out OVRMesh mesh)) mesh.enabled = false;
            if (hand.TryGetComponent(out OVRMeshRenderer meshRenderer)) meshRenderer.enabled = false;
            if (hand.TryGetComponent(out SkinnedMeshRenderer skinned)) skinned.enabled = false;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        // ================================================================== UI

        private static void BuildDashboard(Camera eyeCamera, PuzzleManager puzzle, TimerService timer, out MessageBanner banner)
        {
            // Back wall, eye height. Canvas forward points into the wall; the UI face looks into the room.
            Canvas canvas = CreateWorldCanvas("Dashboard", null, new Vector2(800f, 500f), 0.001f, eyeCamera);
            canvas.transform.position = new Vector3(0f, EyeHeight, Half - 0.02f);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();

            CreatePanel("Background", canvas.transform, Vector2.zero, new Vector2(800f, 500f), new Color(0.08f, 0.1f, 0.14f, 0.92f));
            CreateText("Title", canvas.transform, new Vector2(0f, 195f), new Vector2(740f, 70f), "Shape Sorting Task", 46, FontStyles.Bold);
            TMP_Text remaining = CreateText("ObjectsRemainingText", canvas.transform, new Vector2(0f, 115f), new Vector2(740f, 70f), "Objects remaining: 3 / 3", 42);
            TMP_Text timerText = CreateText("TimerText", canvas.transform, new Vector2(0f, 40f), new Vector2(740f, 70f), "Time 00:00", 42);

            // Banner: own CanvasGroup + fader so it can fade independently of the dashboard.
            Image bannerBg = CreatePanel("MessageBanner", canvas.transform, new Vector2(0f, -65f), new Vector2(740f, 90f), new Color(0.95f, 0.65f, 0.15f, 1f));
            GameObject bannerGo = bannerBg.gameObject;
            var bannerGroup = bannerGo.AddComponent<CanvasGroup>();
            TMP_Text bannerText = CreateText("Text", bannerGo.transform, Vector2.zero, new Vector2(720f, 80f), "", 36);
            bannerText.color = new Color(0.1f, 0.08f, 0.05f);
            var bannerFader = bannerGo.AddComponent<UIFader>();
            SetupUtil.Wire(bannerFader, ("_canvasGroup", bannerGroup), ("_startHidden", true));
            banner = bannerGo.AddComponent<MessageBanner>();
            SetupUtil.Wire(banner, ("_text", bannerText), ("_fader", bannerFader));
            bannerGroup.alpha = 0f;

            InteractableUnityEventWrapper reset = CreatePokeButton("ResetButton", canvas.transform, new Vector2(-190f, -185f), new Vector2(320f, 90f), "Reset Scene", 36, "Dashboard");
            InteractableUnityEventWrapper restart = CreatePokeButton("RestartButton", canvas.transform, new Vector2(190f, -185f), new Vector2(320f, 90f), "Restart Task", 36, "Dashboard");

            var fader = canvas.gameObject.AddComponent<UIFader>();
            SetupUtil.Wire(fader, ("_canvasGroup", group), ("_startHidden", true));
            group.alpha = 0f;

            var dashboard = canvas.gameObject.AddComponent<DashboardUI>();
            SetupUtil.Wire(dashboard,
                ("_puzzle", puzzle),
                ("_timer", timer),
                ("_remainingText", remaining),
                ("_timerText", timerText),
                ("_resetButton", reset),
                ("_restartButton", restart),
                ("_fader", fader));
        }

        private static void BuildWristMenu(Transform leftHandAnchor, Camera eyeCamera, PuzzleManager puzzle, List<GameObject> handVisuals)
        {
            Canvas canvas = CreateWorldCanvas("WristMenu", leftHandAnchor, new Vector2(400f, 430f), 0.0005f, eyeCamera);
            canvas.transform.localPosition = new Vector3(0f, 0.08f, 0.02f);
            canvas.transform.localRotation = Quaternion.Euler(30f, 0f, 0f);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();

            // Content is deactivated while hidden so its poke buttons cannot fire; the root stays active.
            var content = new GameObject("Content", typeof(RectTransform));
            var contentRt = (RectTransform)content.transform;
            contentRt.SetParent(canvas.transform, false);
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            CreatePanel("Background", content.transform, Vector2.zero, new Vector2(400f, 430f), new Color(0.08f, 0.1f, 0.14f, 0.92f));
            CreateText("Title", content.transform, new Vector2(0f, 170f), new Vector2(360f, 60f), "Menu", 40, FontStyles.Bold);
            InteractableUnityEventWrapper reset = CreatePokeButton("ResetSceneButton", content.transform, new Vector2(0f, 75f), new Vector2(340f, 90f), "Reset Scene", 34, "WristMenu");
            InteractableUnityEventWrapper restart = CreatePokeButton("RestartTaskButton", content.transform, new Vector2(0f, -35f), new Vector2(340f, 90f), "Restart Task", 34, "WristMenu");
            InteractableUnityEventWrapper hands = CreatePokeButton("ToggleHandsButton", content.transform, new Vector2(0f, -145f), new Vector2(340f, 90f), "Toggle Hand Visualisation", 28, "WristMenu");

            var fader = canvas.gameObject.AddComponent<UIFader>();
            SetupUtil.Wire(fader, ("_canvasGroup", group), ("_startHidden", true), ("_contentRoot", content));
            var controller = canvas.gameObject.AddComponent<WristMenuController>();
            SetupUtil.Wire(controller,
                ("_puzzle", puzzle),
                ("_fader", fader),
                ("_resetSceneButton", reset),
                ("_restartTaskButton", restart),
                ("_toggleHandsButton", hands),
                ("_handVisuals", handVisuals));

            if (handVisuals.Count == 0)
            {
                VRProjectSetup.Manual("WristMenuController._handVisuals is empty (no HandVisual found in the interaction rig). " +
                                      "Drag the left and right hand visual GameObjects into it.");
            }

            // Hidden by default.
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            content.SetActive(false);
        }

        private static Canvas CreateWorldCanvas(string name, Transform parent, Vector2 size, float scale, Camera eventCamera)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eventCamera;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * scale;
            return canvas;
        }

        private static Image CreatePanel(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text CreateText(string name, Transform parent, Vector2 position, Vector2 size, string text,
                                           float fontSize, FontStyles style = FontStyles.Normal)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>
        /// A poke button: PlaneSurface + BoundsClipper -> ClippedPlaneSurface -> PokeInteractable ->
        /// InteractableUnityEventWrapper. Each SDK component is kept only if fully wired.
        /// </summary>
        private static InteractableUnityEventWrapper CreatePokeButton(string name, Transform parent, Vector2 position,
                                                                      Vector2 size, string label, float fontSize, string owner)
        {
            Image bg = CreatePanel(name, parent, position, size, new Color(0.2f, 0.45f, 0.9f, 1f));
            GameObject go = bg.gameObject;
            CreateText("Label", go.transform, Vector2.zero, size - new Vector2(16f, 8f), label, fontSize);
            string where = $"{owner}/{name}";

            var plane = go.AddComponent<PlaneSurface>();       // default facing Backward: normal points at the viewer
            var clipper = go.AddComponent<BoundsClipper>();
            SetupUtil.Wire(clipper, ("_position", Vector3.zero), ("_size", new Vector3(size.x, size.y, 10f)));

            var clipped = go.AddComponent<ClippedPlaneSurface>();
            SetupUtil.Wire(clipped, ("_planeSurface", plane), ("_clippers", new List<Object> { clipper }));
            if (!SetupUtil.KeepOnlyIfFullyWired(clipped, where)) return null;

            var poke = go.AddComponent<PokeInteractable>();
            SetupUtil.Wire(poke, ("_surfacePatch", clipped));
            if (!SetupUtil.KeepOnlyIfFullyWired(poke, where)) return null;

            var wrapper = go.AddComponent<InteractableUnityEventWrapper>();
            SetupUtil.Wire(wrapper, ("_interactableView", poke));
            if (!SetupUtil.KeepOnlyIfFullyWired(wrapper, where)) return null;

            // Colour change like the shapes (base -> highlight -> correct green). FeedbackService is wired
            // later, in BuildMainScene, once the Systems object exists.
            ButtonFeedbackSetup.Attach(go, null);
            return wrapper;
        }

        // ================================================================== validation & build settings

        private static void ValidateScene()
        {
            int managers = Object.FindObjectsByType<OVRManager>(FindObjectsInactive.Include).Length;
            int rigs = Object.FindObjectsByType<OVRCameraRig>(FindObjectsInactive.Include).Length;
            if (managers != 1) VRProjectSetup.Manual($"Main scene has {managers} OVRManager components; exactly one is required.");
            if (rigs != 1) VRProjectSetup.Manual($"Main scene has {rigs} OVRCameraRig components; exactly one is required.");

            int directional = 0;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type == LightType.Directional) directional++;
            }
            if (directional != 1) VRProjectSetup.Manual($"Main scene has {directional} directional lights; exactly one is required.");

            foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (cam.GetComponentInParent<OVRCameraRig>(true) == null)
                {
                    VRProjectSetup.Warn($"Removing stray camera '{cam.name}' (not part of the camera rig).");
                    Object.DestroyImmediate(cam.gameObject);
                }
            }
            VRProjectSetup.Log($"Scene check: OVRManager={managers}, OVRCameraRig={rigs}, directional lights={directional}.");
        }

        private static void SetFirstInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            {
                if (s.path != ScenePath) scenes.Add(s);
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
