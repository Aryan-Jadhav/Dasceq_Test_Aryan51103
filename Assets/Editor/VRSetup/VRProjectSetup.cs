using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Automatic, run-once project setup for the Quest 3 assessment project.
    ///
    /// Runs from [InitializeOnLoadMethod] (deferred with delayCall until the AssetDatabase is idle).
    /// Each step is guarded by an EditorPrefs flag keyed to this project's path, so it runs exactly
    /// once and is skipped on every later script reload. Call ResetSetupFlags() to rebuild.
    ///
    /// The single exception is the Play Mode OpenXR runtime (Meta XR Simulator): it lives in
    /// per-process environment variables, so it is applied once per editor session (SessionState).
    /// </summary>
    public static class VRProjectSetup
    {
        private const string LogPrefix = "[VRSetup] ";
        private const string ReportPath = "Assets/Editor/SETUP-REPORT.md";

        internal enum StepResult { Done, Deferred, Failed }

        private sealed class Step
        {
            public readonly string Id;
            public readonly string Description;
            public readonly Func<StepResult> Run;
            public readonly string[] Requires;

            public Step(string id, string description, Func<StepResult> run, params string[] requires)
            {
                Id = id; Description = description; Run = run; Requires = requires;
            }
        }

        // Order matters: content steps come after the settings they depend on.
        private static readonly Step[] Steps =
        {
            new Step("PlayerSettings",   "Colour space, batching, MT rendering, Android player",  ProjectConfigSteps.ApplyPlayerSettings),
            new Step("GraphicsApis",     "Vulkan-first graphics APIs (Windows + Android)",        ProjectConfigSteps.ApplyGraphicsApis),
            new Step("XRManagement",     "OpenXR loader + Initialize XR on Startup",              ProjectConfigSteps.ApplyXRManagement),
            new Step("OpenXRFeatures",   "Meta XR feature group, Quest support, profiles, SPI",   ProjectConfigSteps.ApplyOpenXRFeatures, "XRManagement"),
            new Step("OVRProjectConfig", "Target device Quest 3",                                 ProjectConfigSteps.ApplyOVRProjectConfig),
            new Step("URPAssets",        "URP assets, renderers, volume profiles",                RenderingSteps.ApplyUrpAssets),
            new Step("GraphicsQuality",  "Default RP asset + per-quality-level RP assets",        RenderingSteps.ApplyGraphicsAndQuality, "URPAssets"),
            new Step("TMPEssentials",    "Import TextMeshPro Essential Resources",                ContentSteps.EnsureTmpEssentials),
            new Step("Materials",        "URP materials in Assets/Materials",                     ContentSteps.CreateMaterials),
            new Step("DoorAnimation",    "Door clips + Door.controller",                          ContentSteps.CreateDoorAnimation),
            new Step("ShapePrefabs",     "Shape_Cube / Shape_Sphere / Shape_Cylinder",            ContentSteps.CreateShapePrefabs, "Materials"),
            new Step("SocketPrefabs",    "Socket_Cube / Socket_Sphere / Socket_Cylinder",         ContentSteps.CreateSocketPrefabs, "Materials"),
            new Step("MainScene",        "Assets/Scenes/Main.unity (room, rig, UI, systems)",     SceneBuilder.BuildMainScene,
                     "TMPEssentials", "Materials", "DoorAnimation", "ShapePrefabs", "SocketPrefabs", "GraphicsQuality"),
            // Upgrade step: adds button colour feedback to a Main.unity built before it existed.
            // On a fresh build the scene already has it and this step only confirms.
            new Step("ButtonColorFeedback", "Poke buttons change colour like the shapes",   ButtonFeedbackSetup.ApplyToMainScene, "MainScene"),
            new Step("RayCanvas",        "Ray clicking on Dashboard + WristMenu, longer rig rays", RayCanvasSetup.Apply, "ButtonColorFeedback"),
            new Step("PlaceholderAudio", "Import settings + assign Assets/Audio clips",       AudioSetup.Apply, "MainScene"),
            new Step("ExtraGrabWiring",  "Wire each shape's extra HandGrabInteractable into ShapeObject", ExtraGrabWiring.Apply, "ShapePrefabs"),
        };

        /// <summary>Things the setup could not do in code. Written to SETUP-REPORT.md after each run.</summary>
        internal static readonly List<string> ManualItems = new List<string>();

        private static bool _scheduled;
        private static bool _running;

        [InitializeOnLoadMethod]
        private static void OnEditorLoaded()
        {
            Schedule();
        }

        internal static void Schedule()
        {
            if (_scheduled) return;
            _scheduled = true;
            EditorApplication.delayCall += RunPending;
        }

        private static void RunPending()
        {
            _scheduled = false;
            if (_running) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Schedule();
                return;
            }

            _running = true;
            try
            {
                SimulatorActivation.ApplyOncePerSession();
                RunSteps();
            }
            finally
            {
                _running = false;
            }
        }

        private static void RunSteps()
        {
            var ran = new List<string>();
            var skipped = new List<string>();
            var deferred = new List<string>();
            var failed = new List<string>();
            var blocked = new List<string>();
            ManualItems.Clear();

            bool anyPending = false;
            foreach (Step step in Steps)
            {
                if (IsDone(step.Id))
                {
                    skipped.Add(step.Id);
                    continue;
                }
                anyPending = true;

                string missing = FirstUnmetRequirement(step);
                if (missing != null)
                {
                    blocked.Add($"{step.Id} (waiting for {missing})");
                    continue;
                }

                StepResult result;
                try
                {
                    Log($"Running step '{step.Id}': {step.Description}");
                    result = step.Run();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    result = StepResult.Failed;
                }

                switch (result)
                {
                    case StepResult.Done:
                        MarkDone(step.Id);
                        ran.Add(step.Id);
                        break;
                    case StepResult.Deferred:
                        deferred.Add(step.Id);
                        break;
                    default:
                        failed.Add(step.Id);
                        break;
                }
            }

            if (!anyPending)
            {
                Log($"All {Steps.Length} setup steps already done; skipped: {string.Join(", ", skipped)}. " +
                    "Call VRAssessment.EditorSetup.VRProjectSetup.ResetSetupFlags() to rebuild.");
                return;
            }

            AssetDatabase.SaveAssets();

            Log($"Ran: [{string.Join(", ", ran)}]  Skipped (already done): [{string.Join(", ", skipped)}]");
            if (deferred.Count > 0) Log($"Deferred until next reload/import: [{string.Join(", ", deferred)}]");
            if (blocked.Count > 0) Log($"Blocked: [{string.Join(", ", blocked)}]");
            if (failed.Count > 0) Debug.LogError(LogPrefix + $"FAILED (will retry next reload): [{string.Join(", ", failed)}]");

            WriteReport(ran, skipped, deferred, blocked, failed);
        }

        private static string FirstUnmetRequirement(Step step)
        {
            foreach (string req in step.Requires)
            {
                if (!IsDone(req)) return req;
            }
            return null;
        }

        // ------------------------------------------------------------------ flags

        private static string ProjectKey
        {
            get
            {
                string projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').ToLowerInvariant();
                return "VRAssessment.Setup." + Hash128.Compute(projectPath);
            }
        }

        private static string KeyFor(string stepId) => ProjectKey + "." + stepId;
        private static bool IsDone(string stepId) => EditorPrefs.GetBool(KeyFor(stepId), false);
        private static void MarkDone(string stepId) => EditorPrefs.SetBool(KeyFor(stepId), true);

        /// <summary>
        /// Clears every run-once flag for this project (and the per-session simulator flag), then
        /// schedules the setup to run again. Prefabs, materials, the animator and Main.unity are rebuilt.
        /// Call from any editor script, or the Immediate window:
        /// VRAssessment.EditorSetup.VRProjectSetup.ResetSetupFlags()
        /// </summary>
        public static void ResetSetupFlags()
        {
            foreach (Step step in Steps)
            {
                EditorPrefs.DeleteKey(KeyFor(step.Id));
            }
            SimulatorActivation.ResetSessionFlag();
            Log("All setup flags cleared. Setup will run again now.");
            Schedule();
        }

        /// <summary>Clear a single step (e.g. "MainScene") so only it re-runs.</summary>
        public static void ResetStep(string stepId)
        {
            EditorPrefs.DeleteKey(KeyFor(stepId));
            Log($"Flag cleared for step '{stepId}'.");
            Schedule();
        }

        // ------------------------------------------------------------------ logging

        internal static void Log(string message) => Debug.Log(LogPrefix + message);
        internal static void Warn(string message) => Debug.LogWarning(LogPrefix + message);

        /// <summary>Log an error and add the item to the manual checklist in SETUP-REPORT.md.</summary>
        internal static void Manual(string message)
        {
            Debug.LogError(LogPrefix + "MANUAL STEP NEEDED: " + message);
            ManualItems.Add(message);
        }

        private static void WriteReport(List<string> ran, List<string> skipped, List<string> deferred,
                                        List<string> blocked, List<string> failed)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# VR setup report (generated)");
            sb.AppendLine();
            sb.AppendLine($"Last run: {DateTime.Now:yyyy-MM-dd HH:mm:ss}. This file is overwritten on every run that does work.");
            sb.AppendLine();
            sb.AppendLine($"- Ran: {Join(ran)}");
            sb.AppendLine($"- Skipped (already done): {Join(skipped)}");
            sb.AppendLine($"- Deferred: {Join(deferred)}");
            sb.AppendLine($"- Blocked: {Join(blocked)}");
            sb.AppendLine($"- Failed: {Join(failed)}");
            sb.AppendLine();
            sb.AppendLine("## Manual items detected during this run");
            sb.AppendLine();
            if (ManualItems.Count == 0) sb.AppendLine("None. See MANUAL-STEPS.md for the standing checklist.");
            for (int i = 0; i < ManualItems.Count; i++) sb.AppendLine($"{i + 1}. {ManualItems[i]}");

            File.WriteAllText(ReportPath, sb.ToString());
            AssetDatabase.ImportAsset(ReportPath);
        }

        private static string Join(List<string> items) => items.Count == 0 ? "none" : string.Join(", ", items);
    }
}
