using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>Player, graphics API, XR Plug-in Management, OpenXR and OVR project settings.</summary>
    internal static class ProjectConfigSteps
    {
        private const string MetaXRFeatureSetId = "com.meta.openxr.featureset.metaxr";
        private const string OpenXRLoaderTypeName = "UnityEngine.XR.OpenXR.OpenXRLoader";
        private const AndroidSdkVersions QuestStoreTargetApi = (AndroidSdkVersions)34;

        private static readonly BuildTargetGroup[] XRGroups = { BuildTargetGroup.Standalone, BuildTargetGroup.Android };

        // ------------------------------------------------------------------ Player settings

        public static StepResult ApplyPlayerSettings()
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Static batching merges meshes into combined buffers at build/load time, which breaks
            // per-object instanced stereo draws. Off on both platforms.
            PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.Android, false);

            PlayerSettings.MTRendering = true;
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.Android, true);

            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;

            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            // 34, per Meta's own project-setup rule for Meta Quest Store uploads (not "highest installed").
            PlayerSettings.Android.targetSdkVersion = QuestStoreTargetApi;

            VRProjectSetup.Log("Player: Linear, static batching OFF (Win+Android), MT rendering ON, " +
                               "Android ARM64 / IL2CPP / min API 32 / target API 34.");
            return StepResult.Done;
        }

        // ------------------------------------------------------------------ Graphics APIs

        public static StepResult ApplyGraphicsApis()
        {
            bool restartNeeded = false;
            restartNeeded |= SetApis(BuildTarget.StandaloneWindows64,
                new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.Direct3D11 });
            restartNeeded |= SetApis(BuildTarget.Android,
                new[] { GraphicsDeviceType.Vulkan });

            if (restartNeeded)
            {
                Debug.LogWarning("[VRSetup] *** RESTART UNITY NOW *** The graphics API list of the ACTIVE build " +
                                 "target changed. The editor keeps using its current graphics device until it restarts. " +
                                 "Without a restart the Meta XR Simulator can render nothing (black screen) on Intel GPUs.");
            }
            return StepResult.Done;
        }

        /// <returns>True if the list changed for the editor's active build target (restart required).</returns>
        private static bool SetApis(BuildTarget target, GraphicsDeviceType[] desired)
        {
            bool wasAutomatic = PlayerSettings.GetUseDefaultGraphicsAPIs(target);
            GraphicsDeviceType[] current = PlayerSettings.GetGraphicsAPIs(target);
            bool changed = wasAutomatic || !current.SequenceEqual(desired);

            if (!changed)
            {
                VRProjectSetup.Log($"Graphics APIs for {target} already [{string.Join(", ", desired)}], Auto off. No change.");
                return false;
            }

            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, desired);
            VRProjectSetup.Log($"Graphics APIs for {target}: [{string.Join(", ", current)}] (auto={wasAutomatic}) -> " +
                               $"[{string.Join(", ", desired)}], Auto off.");

            return EditorUserBuildSettings.activeBuildTarget == target;
        }

        // ------------------------------------------------------------------ XR Plug-in Management

        public static StepResult ApplyXRManagement()
        {
            bool ok = true;
            foreach (BuildTargetGroup group in XRGroups)
            {
                XRGeneralSettings general = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(group);
                if (general == null || general.Manager == null)
                {
                    VRProjectSetup.Manual($"XR Plug-in Management has no settings for {group}. Open Project Settings > " +
                                          $"XR Plug-in Management, select the {group} tab and tick OpenXR.");
                    ok = false;
                    continue;
                }

                general.InitManagerOnStart = true;
                EditorUtility.SetDirty(general);

                XRManagerSettings manager = general.Manager;
                bool hasOpenXR = manager.activeLoaders.Any(l => l != null && l.GetType().FullName == OpenXRLoaderTypeName);
                if (!hasOpenXR && !XRPackageMetadataStore.AssignLoader(manager, OpenXRLoaderTypeName, group))
                {
                    VRProjectSetup.Manual($"Could not assign the OpenXR loader for {group}. Tick OpenXR in " +
                                          $"Project Settings > XR Plug-in Management ({group} tab).");
                    ok = false;
                    continue;
                }
                EditorUtility.SetDirty(manager);
                VRProjectSetup.Log($"XR Management {group}: OpenXR loader active, Initialize XR on Startup ON.");
            }
            return ok ? StepResult.Done : StepResult.Failed;
        }

        // ------------------------------------------------------------------ OpenXR features

        public static StepResult ApplyOpenXRFeatures()
        {
            foreach (BuildTargetGroup group in XRGroups)
            {
                OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (settings == null)
                {
                    VRProjectSetup.Manual($"No OpenXR settings for {group}. Open Project Settings > XR Plug-in Management > OpenXR once.");
                    return StepResult.Failed;
                }

                // 1. Meta XR feature group.
                OpenXRFeatureSetManager.FeatureSet metaSet = OpenXRFeatureSetManager.GetFeatureSetWithId(group, MetaXRFeatureSetId);
                if (metaSet == null)
                {
                    VRProjectSetup.Manual($"OpenXR feature group '{MetaXRFeatureSetId}' not found for {group}. " +
                                          "Enable 'Meta XR' under Project Settings > XR Plug-in Management > OpenXR Feature Groups.");
                }
                else
                {
                    metaSet.isEnabled = true;
                    OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets(group);
                }

                // 2. Render mode.
                settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;

                // 3. Features: interaction profiles = Touch Plus + Hand Interaction only.
                var enabledProfiles = new List<string>();
                foreach (OpenXRFeature feature in settings.GetFeatures())
                {
                    if (feature == null) continue;
                    string typeName = feature.GetType().Name;

                    if (feature is OpenXRInteractionFeature)
                    {
                        bool keep = feature is MetaQuestTouchPlusControllerProfile || feature is HandInteractionProfile;
                        feature.enabled = keep;
                        if (keep) enabledProfiles.Add(typeName);
                    }
                    else if (typeName == "MetaXRFeature")
                    {
                        feature.enabled = true;
                    }
                    else if (group == BuildTargetGroup.Android && typeName == "MetaQuestFeature")
                    {
                        feature.enabled = true; // "Meta Quest Support" (Android-only in OpenXR 1.19)
                    }
                    else if (typeName == "OculusQuestFeature")
                    {
                        feature.enabled = false; // deprecated predecessor of Meta Quest Support; conflicts with it
                    }
                    EditorUtility.SetDirty(feature);
                }
                EditorUtility.SetDirty(settings);

                VRProjectSetup.Log($"OpenXR {group}: Meta XR feature group ON, Single Pass Instanced, " +
                                   $"interaction profiles [{string.Join(", ", enabledProfiles)}]" +
                                   (group == BuildTargetGroup.Android ? ", Meta Quest Support ON." : "."));

                if (enabledProfiles.Count != 2)
                {
                    VRProjectSetup.Manual($"OpenXR {group}: expected exactly 2 interaction profiles, found {enabledProfiles.Count}. " +
                                          "Check Project Settings > XR Plug-in Management > OpenXR > Interaction Profiles.");
                }
            }
            AssetDatabase.SaveAssets();
            return StepResult.Done;
        }

        // ------------------------------------------------------------------ OVR project config

        public static StepResult ApplyOVRProjectConfig()
        {
            OVRProjectConfig config = OVRProjectConfig.CachedProjectConfig;
            if (config == null)
            {
                VRProjectSetup.Manual("OVRProjectConfig not found. Set Target Devices = Quest 3 in the OVRManager inspector (Quest Features > General).");
                return StepResult.Failed;
            }
            config.targetDeviceTypes = new List<OVRProjectConfig.DeviceType> { OVRProjectConfig.DeviceType.Quest3 };
            OVRProjectConfig.CommitProjectConfig(config);
            VRProjectSetup.Log("OVRProjectConfig: target devices = [Quest3].");
            return StepResult.Done;
        }
    }
}
