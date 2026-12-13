using System.Collections.Generic;
using System.IO;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Surfaces;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using VRAssessment.Core;
using VRAssessment.Feedback;
using VRAssessment.Interaction;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>TMP essentials, materials, door animation, shape and socket prefabs.</summary>
    internal static class ContentSteps
    {
        public const string MaterialsFolder = "Assets/Materials";
        public const string PrefabsFolder = "Assets/Prefabs";
        public const string AnimationsFolder = "Assets/Animations";
        public const string DoorControllerPath = AnimationsFolder + "/Door.controller";
        public const string DoorOpenTrigger = "Open";

        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string TmpImportRequestedKey = "VRAssessment.Setup.TmpImportRequested";

        // Shape geometry (metres). Visual child holds the scale; prefab roots stay unscaled so
        // HandGrabPoses and SnapPose children are not distorted.
        public static readonly ShapeSpec[] Shapes =
        {
            new ShapeSpec(ShapeType.Cube,     PrimitiveType.Cube,     new Vector3(0.07f, 0.07f, 0.07f), 0.035f),
            new ShapeSpec(ShapeType.Sphere,   PrimitiveType.Sphere,   new Vector3(0.07f, 0.07f, 0.07f), 0.035f),
            new ShapeSpec(ShapeType.Cylinder, PrimitiveType.Cylinder, new Vector3(0.06f, 0.04f, 0.06f), 0.04f),
        };

        public readonly struct ShapeSpec
        {
            public readonly ShapeType Type;
            public readonly PrimitiveType Primitive;
            public readonly Vector3 VisualScale;
            public readonly float HalfHeight;
            public ShapeSpec(ShapeType type, PrimitiveType primitive, Vector3 visualScale, float halfHeight)
            {
                Type = type; Primitive = primitive; VisualScale = visualScale; HalfHeight = halfHeight;
            }
            public string ShapePrefabPath => $"{PrefabsFolder}/Shape_{Type}.prefab";
            public string SocketPrefabPath => $"{PrefabsFolder}/Socket_{Type}.prefab";
        }

        // ------------------------------------------------------------------ TMP

        public static StepResult EnsureTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath))
            {
                VRProjectSetup.Log("TMP Essential Resources present.");
                return StepResult.Done;
            }

            if (!SessionState.GetBool(TmpImportRequestedKey, false))
            {
                SessionState.SetBool(TmpImportRequestedKey, true);
                AssetDatabase.importPackageCompleted += OnPackageImported;
                VRProjectSetup.Log("Importing TMP Essential Resources (non-interactive)...");
                TMP_PackageResourceImporter.ImportResources(true, false, false);
            }

            if (File.Exists(TmpSettingsPath)) return StepResult.Done;
            VRProjectSetup.Log("Waiting for TMP Essential Resources import to finish; setup continues afterwards.");
            return StepResult.Deferred;
        }

        private static void OnPackageImported(string packageName)
        {
            AssetDatabase.importPackageCompleted -= OnPackageImported;
            VRProjectSetup.Schedule();
        }

        // ------------------------------------------------------------------ Materials

        private static readonly (string name, Color color)[] OpaqueMaterials =
        {
            ("Floor",          new Color(0.36f, 0.33f, 0.30f)),
            ("Wall",           new Color(0.82f, 0.82f, 0.80f)),
            ("Table",          new Color(0.55f, 0.38f, 0.22f)),
            ("Door",           new Color(0.35f, 0.22f, 0.12f)),
            ("Plinth",         new Color(0.25f, 0.27f, 0.30f)),
            ("ShapeBase",      new Color(0.20f, 0.45f, 0.90f)),
            ("ShapeHighlight", new Color(1.00f, 0.80f, 0.20f)),
            ("ShapeCorrect",   new Color(0.20f, 0.80f, 0.30f)),
        };

        public const string GhostMaterialName = "SocketGhost";

        public static StepResult CreateMaterials()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                VRProjectSetup.Manual("Shader 'Universal Render Pipeline/Lit' not found; materials not created.");
                return StepResult.Failed;
            }
            SetupUtil.EnsureFolder(MaterialsFolder);

            foreach ((string name, Color color) in OpaqueMaterials)
            {
                Material m = GetOrCreateMaterial(name, lit);
                m.SetColor("_BaseColor", color);
                MakeOpaque(m);
                EditorUtility.SetDirty(m);
            }

            // Socket ghost: the only transparent material (30% alpha), shared by all three sockets.
            Material ghost = GetOrCreateMaterial(GhostMaterialName, lit);
            ghost.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.3f));
            MakeTransparent(ghost);
            EditorUtility.SetDirty(ghost);

            AssetDatabase.SaveAssets();
            VRProjectSetup.Log($"Materials ready in {MaterialsFolder}: {OpaqueMaterials.Length} opaque + {GhostMaterialName} (30% alpha).");
            return StepResult.Done;
        }

        public static Material LoadMaterial(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{name}.mat");
        }

        private static Material GetOrCreateMaterial(string name, Shader shader)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null)
            {
                if (m.shader != shader) m.shader = shader;
                return m;
            }
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static void MakeOpaque(Material m)
        {
            m.SetFloat("_Surface", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = (int)RenderQueue.Geometry;
            m.enableInstancing = true;
        }

        private static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.enableInstancing = true;
        }

        // ------------------------------------------------------------------ Door animation

        public static StepResult CreateDoorAnimation()
        {
            SetupUtil.EnsureFolder(AnimationsFolder);

            AnimationClip closed = CreateDoorClip($"{AnimationsFolder}/Door_Closed.anim",
                                                  AnimationCurve.Constant(0f, 1f / 60f, 0f));
            // 0 -> 95 degrees around Y over 1.2 s, ease in/out. Non-looping: holds the open pose.
            AnimationClip open = CreateDoorClip($"{AnimationsFolder}/Door_Open.anim",
                                                AnimationCurve.EaseInOut(0f, 0f, 1.2f, 95f));

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(DoorControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(DoorControllerPath);
            }
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(DoorControllerPath);
            controller.AddParameter(DoorOpenTrigger, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState closedState = sm.AddState("Closed");
            closedState.motion = closed;
            AnimatorState openingState = sm.AddState("Opening");
            openingState.motion = open;
            sm.defaultState = closedState;

            AnimatorStateTransition t = closedState.AddTransition(openingState);
            t.hasExitTime = false;
            t.duration = 0f;
            t.AddCondition(AnimatorConditionMode.If, 0f, DoorOpenTrigger);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            VRProjectSetup.Log($"Door animation: {DoorControllerPath} (Closed -> Opening on trigger '{DoorOpenTrigger}', 0-95 deg / 1.2 s).");
            return StepResult.Done;
        }

        private static AnimationClip CreateDoorClip(string path, AnimationCurve yCurve)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();

            float end = yCurve.keys[yCurve.length - 1].time;
            // Euler curves need all three components; x/z stay 0. Path "" = the Animator's own transform (the hinge).
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.x"), AnimationCurve.Constant(0f, end, 0f));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.y"), yCurve);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "localEulerAnglesRaw.z"), AnimationCurve.Constant(0f, end, 0f));

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        // ------------------------------------------------------------------ Shape prefabs

        public static StepResult CreateShapePrefabs()
        {
            SetupUtil.EnsureFolder(PrefabsFolder);
            Material baseMat = LoadMaterial("ShapeBase");
            Material highlight = LoadMaterial("ShapeHighlight");

            foreach (ShapeSpec spec in Shapes)
            {
                GameObject root = BuildShape(spec, baseMat, highlight);
                PrefabUtility.SaveAsPrefabAsset(root, spec.ShapePrefabPath);
                Object.DestroyImmediate(root);
                VRProjectSetup.Log($"Prefab {spec.ShapePrefabPath} saved.");
            }
            return StepResult.Done;
        }

        private static GameObject BuildShape(ShapeSpec spec, Material baseMat, Material highlight)
        {
            string label = $"Shape_{spec.Type}";
            var root = new GameObject(label);

            GameObject visual = SetupUtil.CreatePrimitive(spec.Primitive, "Visual", root.transform, Vector3.zero, spec.VisualScale, baseMat);
            Collider collider = visual.GetComponent<Collider>();
            if (spec.Primitive == PrimitiveType.Cylinder)
            {
                // The cylinder primitive ships with a CapsuleCollider (rounded ends). Use the exact mesh, convex.
                Object.DestroyImmediate(collider);
                var meshCollider = visual.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = visual.GetComponent<MeshFilter>().sharedMesh;
                meshCollider.convex = true;
                collider = meshCollider;
            }

            SetupUtil.CreateChild("HandGrabPoses", root.transform, Vector3.zero);

            var body = root.AddComponent<Rigidbody>();
            body.mass = 0.3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.useGravity = true;

            // ---- Interaction SDK (each kept only if every required field is wired)
            var grabbable = root.AddComponent<Grabbable>();
            SetupUtil.Wire(grabbable, ("_rigidbody", body), ("_kinematicWhileSelected", true), ("_throwWhenUnselected", true));
            bool hasGrabbable = SetupUtil.KeepOnlyIfFullyWired(grabbable, $"{label}.prefab");

            HandGrabInteractable handGrab = null;
            GrabInteractable grab = null;
            if (hasGrabbable)
            {
                handGrab = root.AddComponent<HandGrabInteractable>();
                SetupUtil.Wire(handGrab, ("_rigidbody", body), ("_pointableElement", grabbable));
                if (!SetupUtil.KeepOnlyIfFullyWired(handGrab, $"{label}.prefab")) handGrab = null;

                grab = root.AddComponent<GrabInteractable>();
                SetupUtil.Wire(grab, ("_rigidbody", body), ("_pointableElement", grabbable));
                if (!SetupUtil.KeepOnlyIfFullyWired(grab, $"{label}.prefab")) grab = null;
            }
            else
            {
                VRProjectSetup.Manual($"{label}.prefab: Grabbable missing, so HandGrabInteractable and GrabInteractable were not added.");
            }

            var surface = root.AddComponent<ColliderSurface>();
            SetupUtil.Wire(surface, ("_collider", collider));
            SetupUtil.KeepOnlyIfFullyWired(surface, $"{label}.prefab");

            // ---- Gameplay
            var returnToOrigin = root.AddComponent<ReturnToOrigin>();
            var shape = root.AddComponent<ShapeObject>();
            SetupUtil.Wire(shape,
                ("_shapeType", (int)spec.Type),
                ("_pointableElement", hasGrabbable ? grabbable : null),
                ("_handGrabInteractable", handGrab),
                ("_grabInteractable", grab),
                ("_rigidbody", body),
                ("_renderer", visual.GetComponent<MeshRenderer>()),
                ("_returnToOrigin", returnToOrigin));
            SetupUtil.Wire(returnToOrigin, ("_shape", shape));   // _placementZone: wired in the scene

            var highlightOnHover = root.AddComponent<HighlightOnHover>();
            SetupUtil.Wire(highlightOnHover, ("_shape", shape), ("_highlightMaterial", highlight)); // _feedback: scene

            return root;
        }

        // ------------------------------------------------------------------ Socket prefabs

        private const float SocketBaseHeight = 0.006f;

        public static StepResult CreateSocketPrefabs()
        {
            SetupUtil.EnsureFolder(PrefabsFolder);
            Material baseMat = LoadMaterial("Wall");
            Material ghostMat = LoadMaterial(GhostMaterialName);
            Material correct = LoadMaterial("ShapeCorrect");

            foreach (ShapeSpec spec in Shapes)
            {
                var root = new GameObject($"Socket_{spec.Type}");

                // Trigger that detects a shape released over the socket.
                var trigger = root.AddComponent<SphereCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, SocketBaseHeight + spec.HalfHeight, 0f);
                trigger.radius = 0.07f;

                SetupUtil.CreatePrimitive(PrimitiveType.Cylinder, "Base", root.transform,
                    new Vector3(0f, SocketBaseHeight * 0.5f, 0f), new Vector3(0.12f, SocketBaseHeight * 0.5f, 0.12f),
                    baseMat, keepCollider: false);

                GameObject snapPose = SetupUtil.CreateChild("SnapPose", root.transform,
                    new Vector3(0f, SocketBaseHeight + spec.HalfHeight + 0.002f, 0f));

                GameObject ghost = SetupUtil.CreatePrimitive(spec.Primitive, "Ghost", root.transform,
                    snapPose.transform.localPosition, spec.VisualScale, ghostMat, keepCollider: false);
                ghost.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var socket = root.AddComponent<ShapeSocket>();
                SetupUtil.Wire(socket,
                    ("_acceptedShape", (int)spec.Type),
                    ("_snapPose", snapPose.transform),
                    ("_correctMaterial", correct));   // _feedback: wired in the scene

                PrefabUtility.SaveAsPrefabAsset(root, spec.SocketPrefabPath);
                Object.DestroyImmediate(root);
                VRProjectSetup.Log($"Prefab {spec.SocketPrefabPath} saved.");
            }
            return StepResult.Done;
        }
    }
}
