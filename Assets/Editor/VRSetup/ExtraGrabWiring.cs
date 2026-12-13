using Oculus.Interaction.HandGrab;
using UnityEditor;
using UnityEngine;
using VRAssessment.Interaction;
using StepResult = VRAssessment.EditorSetup.VRProjectSetup.StepResult;

namespace VRAssessment.EditorSetup
{
    /// <summary>
    /// Assigns each shape's child "HandGrabInteractable" to ShapeObject._extraHandGrabInteractable,
    /// so ShapeObject.Lock() disables it along with the other interactables.
    /// </summary>
    internal static class ExtraGrabWiring
    {
        private const string ChildName = "HandGrabInteractable";

        private static readonly string[] PrefabPaths =
        {
            "Assets/Prefabs/Shape_Cube.prefab",
            "Assets/Prefabs/Shape_Sphere.prefab",
            "Assets/Prefabs/Shape_Cylinder.prefab",
        };

        public static StepResult Apply()
        {
            foreach (string path in PrefabPaths)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                {
                    VRProjectSetup.Manual($"{path} not found; extra HandGrabInteractable not wired.");
                    continue;
                }

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ShapeObject shape = root.GetComponent<ShapeObject>();
                    Transform child = root.transform.Find(ChildName);
                    HandGrabInteractable extra = child != null ? child.GetComponent<HandGrabInteractable>() : null;

                    if (shape == null || extra == null)
                    {
                        Debug.Log($"[VRSetup] {path}: no ShapeObject or no child '{ChildName}', nothing to wire.");
                        continue;
                    }

                    var so = new SerializedObject(shape);
                    so.FindProperty("_extraHandGrabInteractable").objectReferenceValue = extra;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[VRSetup] {path}: ShapeObject › Extra Hand Grab Interactable = {ChildName}.");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
            return StepResult.Done;
        }
    }
}
