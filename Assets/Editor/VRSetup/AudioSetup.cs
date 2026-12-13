using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRAssessment.Feedback;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Import settings for the placeholder clips in Assets/Audio and assignment to Systems > FeedbackService.
    /// Short clips: Force To Mono, Decompress On Load. The jingle: Force To Mono, Compressed In Memory.
    /// Placeholders only: replace the files (same names) or re-drag the slots for final audio.
    /// </summary>
    internal static class AudioSetup
    {
        private const string Folder = "Assets/Audio";

        private static readonly (string file, string field, bool isLong)[] Clips =
        {
            ("UI_Hover.wav",      "_hoverClip",    false),
            ("Shape_Grab.wav",    "_grabClip",     false),
            ("Shape_Place.wav",   "_placeClip",    false),
            ("Shape_Wrong.wav",   "_wrongClip",    false),
            ("Task_Complete.wav", "_completeClip", true),
            ("UI_Press.wav",      "_pressClip",    false),
        };

        public static StepResult Apply()
        {
            foreach ((string file, string _, bool isLong) in Clips)
            {
                string path = $"{Folder}/{file}";
                if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
                {
                    VRProjectSetup.Manual($"Placeholder audio missing: {path}. Assign your own clip to FeedbackService instead.");
                    continue;
                }
                importer.forceToMono = true;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = isLong ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.7f;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            if (!ButtonFeedbackSetup.TryOpenMainScene(out Scene scene, "audio assignment")) return StepResult.Deferred;

            FeedbackService feedback = Object.FindAnyObjectByType<FeedbackService>(FindObjectsInactive.Include);
            if (feedback == null)
            {
                VRProjectSetup.Manual("No FeedbackService in Main.unity; placeholder audio not assigned.");
                return StepResult.Done;
            }

            var so = new SerializedObject(feedback);
            int assigned = 0;
            foreach ((string file, string field, bool _) in Clips)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{Folder}/{file}");
                SerializedProperty prop = so.FindProperty(field);
                if (clip == null || prop == null) continue;
                // Never overwrite a clip you have already assigned yourself.
                if (prop.objectReferenceValue != null && prop.objectReferenceValue != clip) continue;
                prop.objectReferenceValue = clip;
                assigned++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            VRProjectSetup.Log($"Placeholder audio: import settings applied, {assigned} clip(s) assigned to Systems > FeedbackService.");
            return StepResult.Done;
        }
    }
}
