using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>URP assets, renderer assets, volume profiles, Graphics + Quality assignments.</summary>
    internal static class RenderingSteps
    {
        private static readonly string[] AssetsFolder = { "Assets" };

        // Renderer features switched off: SSAO (cost, approved) and on-tile post-processing (PP is disabled).
        private static readonly HashSet<string> FeaturesToDisable = new HashSet<string>
        {
            "ScreenSpaceAmbientOcclusion",
            "OnTilePostProcessFeature",
        };

        public static StepResult ApplyUrpAssets()
        {
            List<UniversalRenderPipelineAsset> pipelines = LoadAll<UniversalRenderPipelineAsset>("UniversalRenderPipelineAsset");
            if (pipelines.Count == 0)
            {
                VRProjectSetup.Manual("No UniversalRenderPipelineAsset found under Assets/. Create one (Assets > Create > Rendering > URP Asset).");
                return StepResult.Failed;
            }

            var renderers = new HashSet<ScriptableRendererData>();
            var profiles = new HashSet<VolumeProfile>();

            foreach (UniversalRenderPipelineAsset asset in pipelines)
            {
                var so = new SerializedObject(asset);
                SetBool(so, "m_SupportsHDR", false);
                SetInt(so, "m_MSAA", 4);
                SetFloat(so, "m_RenderScale", 1f);
                // Scaling Mode = None (URP's internal ScalingMode enum: 0 None, 1 Upscaling, 2 Supersampling).
                SetInt(so, "m_ScalingMode", 0);
                // No upscaler: in URP 17.7 the upscaler is chosen from m_UpscalerPriority (m_UpscalingFilter is
                // legacy). Leave a single plain Bilinear entry so FSR / STP can never be picked.
                SetSingleUpscaler(so, "unity.bilinear", "Bilinear");
                SetFloat(so, "m_ShadowDistance", 15f);
                SetInt(so, "m_ShadowCascadeCount", 1);
                SetBool(so, "m_SoftShadowsSupported", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);

                SerializedProperty list = so.FindProperty("m_RendererDataList");
                for (int i = 0; list != null && i < list.arraySize; i++)
                {
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue is ScriptableRendererData data) renderers.Add(data);
                }
                if (asset.volumeProfile != null) profiles.Add(asset.volumeProfile);

                VRProjectSetup.Log($"URP asset '{asset.name}': HDR off, MSAA 4x, scale 1.0, Scaling Mode None, no upscaler, " +
                                   "shadows 15 m / 1 cascade / hard.");
            }

            foreach (UniversalRendererData data in LoadAll<UniversalRendererData>("UniversalRendererData")) renderers.Add(data);
            foreach (VolumeProfile profile in LoadAll<VolumeProfile>("VolumeProfile")) profiles.Add(profile);

            foreach (ScriptableRendererData data in renderers) ApplyRenderer(data);
            foreach (VolumeProfile profile in profiles) ApplyVolumeProfile(profile);

            AssetDatabase.SaveAssets();
            return StepResult.Done;
        }

        private static void ApplyRenderer(ScriptableRendererData data)
        {
            var so = new SerializedObject(data);
            SerializedProperty tileOnly = so.FindProperty("m_TileOnlyMode");
            if (tileOnly != null) tileOnly.boolValue = false;
            SerializedProperty pp = so.FindProperty("postProcessData");
            if (pp != null) pp.objectReferenceValue = null; // null PostProcessData = post-processing disabled
            so.ApplyModifiedPropertiesWithoutUndo();

            var disabled = new List<string>();
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
            {
                if (feature == null || !FeaturesToDisable.Contains(feature.GetType().Name)) continue;
                feature.SetActive(false);
                EditorUtility.SetDirty(feature);
                disabled.Add(feature.GetType().Name);
            }
            EditorUtility.SetDirty(data);
            VRProjectSetup.Log($"Renderer '{data.name}': Tile-Only OFF, post-processing data removed" +
                               (disabled.Count > 0 ? $", disabled features [{string.Join(", ", disabled)}]." : "."));
        }

        private static void ApplyVolumeProfile(VolumeProfile profile)
        {
            int missingScripts = 0;
            var disabled = new List<string>();
            // Iterate manually: profiles can hold null entries (components whose script is missing),
            // which VolumeProfile.TryGet would dereference.
            foreach (VolumeComponent component in profile.components)
            {
                if (component == null) { missingScripts++; continue; }
                if (component is Bloom || component is Vignette || component is MotionBlur)
                {
                    component.active = false;
                    EditorUtility.SetDirty(component);
                    disabled.Add(component.GetType().Name);
                }
            }
            EditorUtility.SetDirty(profile);
            VRProjectSetup.Log($"Volume profile '{profile.name}': disabled [{string.Join(", ", disabled)}]" +
                               (missingScripts > 0 ? $"; left {missingScripts} component(s) with missing scripts untouched (test-assembly leftovers)." : "."));
        }

        // ------------------------------------------------------------------ Graphics + Quality

        public static StepResult ApplyGraphicsAndQuality()
        {
            List<UniversalRenderPipelineAsset> pipelines = LoadAll<UniversalRenderPipelineAsset>("UniversalRenderPipelineAsset");
            UniversalRenderPipelineAsset mobile = null, pc = null;
            foreach (UniversalRenderPipelineAsset asset in pipelines)
            {
                if (asset.name.IndexOf("Mobile", System.StringComparison.OrdinalIgnoreCase) >= 0) mobile = mobile ? mobile : asset;
                else pc = pc ? pc : asset;
            }
            pc = pc ? pc : mobile;
            mobile = mobile ? mobile : pc;
            if (pc == null)
            {
                VRProjectSetup.Manual("No URP asset to assign in Project Settings > Graphics.");
                return StepResult.Failed;
            }

            GraphicsSettings.defaultRenderPipeline = pc;
            VRProjectSetup.Log($"Graphics default Render Pipeline Asset = '{pc.name}'.");

            Object[] qualityAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qualityAssets == null || qualityAssets.Length == 0)
            {
                VRProjectSetup.Manual("Could not load ProjectSettings/QualitySettings.asset to assign RP assets per quality level.");
                return StepResult.Failed;
            }

            var so = new SerializedObject(qualityAssets[0]);
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            var levelAssets = new UniversalRenderPipelineAsset[levels.arraySize];
            var levelNames = new string[levels.arraySize];

            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                levelNames[i] = level.FindPropertyRelative("name").stringValue;
                SerializedProperty rp = level.FindPropertyRelative("customRenderPipeline");
                bool isMobileLevel = levelNames[i].IndexOf("Mobile", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (rp.objectReferenceValue == null || !(rp.objectReferenceValue is UniversalRenderPipelineAsset))
                {
                    rp.objectReferenceValue = isMobileLevel ? mobile : pc;
                }
                levelAssets[i] = rp.objectReferenceValue as UniversalRenderPipelineAsset;
            }

            // The default quality level for Android / Meta Quest must use the mobile asset.
            SerializedProperty perPlatform = so.FindProperty("m_PerPlatformDefaultQuality");
            for (int i = 0; perPlatform != null && i < perPlatform.arraySize; i++)
            {
                SerializedProperty pair = perPlatform.GetArrayElementAtIndex(i);
                string platform = pair.FindPropertyRelative("first").stringValue;
                int index = pair.FindPropertyRelative("second").intValue;
                if (index < 0 || index >= levels.arraySize) continue;

                if (platform == "Android" || platform == "MetaQuest")
                {
                    SerializedProperty rp = levels.GetArrayElementAtIndex(index).FindPropertyRelative("customRenderPipeline");
                    if (rp.objectReferenceValue != mobile)
                    {
                        rp.objectReferenceValue = mobile;
                        levelAssets[index] = mobile;
                        VRProjectSetup.Log($"{platform} default quality level '{levelNames[index]}' now uses '{mobile.name}'.");
                    }
                }
                else if (platform == "Standalone")
                {
                    VRProjectSetup.Log($"Standalone default quality level: '{levelNames[index]}' -> '{levelAssets[index]?.name}'.");
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            for (int i = 0; i < levelAssets.Length; i++)
            {
                VRProjectSetup.Log($"Quality level {i} '{levelNames[i]}' -> RP asset '{levelAssets[i]?.name}'.");
            }
            AssetDatabase.SaveAssets();
            return StepResult.Done;
        }

        // ------------------------------------------------------------------ helpers

        private static List<T> LoadAll<T>(string typeFilter) where T : Object
        {
            var result = new List<T>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + typeFilter, AssetsFolder))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && !result.Contains(asset)) result.Add(asset);
            }
            return result;
        }

        private static void SetSingleUpscaler(SerializedObject so, string id, string name)
        {
            SerializedProperty list = so.FindProperty("m_UpscalerPriority");
            if (list == null || !list.isArray) { VRProjectSetup.Warn($"{so.targetObject.name}: no m_UpscalerPriority list"); return; }
            list.arraySize = 1;
            SerializedProperty entry = list.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("upscalerId").stringValue = id;
            entry.FindPropertyRelative("upscalerName").stringValue = name;
        }

        private static void SetBool(SerializedObject so, string name, bool value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { VRProjectSetup.Warn($"{so.targetObject.name}: no field {name}"); return; }
            p.boolValue = value;
        }

        private static void SetInt(SerializedObject so, string name, int value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { VRProjectSetup.Warn($"{so.targetObject.name}: no field {name}"); return; }
            p.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string name, float value)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p == null) { VRProjectSetup.Warn($"{so.targetObject.name}: no field {name}"); return; }
            p.floatValue = value;
        }
    }
}
