using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Oculus.Interaction;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace VRAssessment.EditorSetup
{
    /// <summary>Shared editor helpers: folders, asset lookup, SerializedObject wiring and validation.</summary>
    internal static class SetupUtil
    {
        public static void EnsureFolder(string assetFolder)
        {
            assetFolder = assetFolder.TrimEnd('/');
            if (AssetDatabase.IsValidFolder(assetFolder)) return;
            string parent = Path.GetDirectoryName(assetFolder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetFolder));
        }

        /// <summary>
        /// Finds an asset whose file name matches exactly, searching Assets and every package.
        /// Searching by name (not path) survives SDK folder reorganisations between versions.
        /// </summary>
        public static T FindAssetByExactName<T>(string name, string typeFilter) where T : Object
        {
            string[] guids = AssetDatabase.FindAssets($"{name} t:{typeFilter}");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != name) continue;
                T asset = AssetDatabase.LoadAssetAtPath<T>(path);
                if (asset != null) return asset;
            }
            return null;
        }

        // ------------------------------------------------------------------ SerializedObject wiring

        /// <summary>Set serialized fields by name. Logs (and returns false) for any field that does not exist.</summary>
        public static bool Wire(Object target, params (string field, object value)[] assignments)
        {
            var so = new SerializedObject(target);
            bool ok = true;
            foreach ((string field, object value) in assignments)
            {
                SerializedProperty prop = so.FindProperty(field);
                if (prop == null)
                {
                    Debug.LogError($"[VRSetup] {target.GetType().Name} has no serialized field '{field}'.", target);
                    ok = false;
                    continue;
                }
                if (!Assign(prop, value))
                {
                    Debug.LogError($"[VRSetup] Could not assign {target.GetType().Name}.{field} ({prop.propertyType}).", target);
                    ok = false;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return ok;
        }

        private static bool Assign(SerializedProperty prop, object value)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    prop.objectReferenceValue = value as Object;
                    return value == null || prop.objectReferenceValue != null;
                case SerializedPropertyType.Boolean:
                    prop.boolValue = (bool)value; return true;
                case SerializedPropertyType.Integer:
                    prop.intValue = Convert.ToInt32(value); return true;
                case SerializedPropertyType.Enum:
                    prop.intValue = Convert.ToInt32(value); return true;
                case SerializedPropertyType.Float:
                    prop.floatValue = Convert.ToSingle(value); return true;
                case SerializedPropertyType.String:
                    prop.stringValue = (string)value; return true;
                case SerializedPropertyType.Vector3:
                    prop.vector3Value = (Vector3)value; return true;
                case SerializedPropertyType.Generic when prop.isArray && value is IList list:
                    prop.arraySize = list.Count;
                    for (int i = 0; i < list.Count; i++)
                    {
                        SerializedProperty element = prop.GetArrayElementAtIndex(i);
                        if (element.propertyType != SerializedPropertyType.ObjectReference) return false;
                        element.objectReferenceValue = list[i] as Object;
                    }
                    return true;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------ Interaction SDK validation

        /// <summary>
        /// Returns the names of serialized Object-reference fields that are required (no [Optional])
        /// and still empty. An empty list means the component is fully wired.
        /// </summary>
        public static List<string> MissingRequiredFields(Component component)
        {
            var missing = new List<string>();
            for (Type t = component.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    bool serialized = field.IsPublic || field.IsDefined(typeof(SerializeField), true);
                    if (!serialized || field.IsDefined(typeof(NonSerializedAttribute), true)) continue;
                    if (field.IsDefined(typeof(OptionalAttribute), true)) continue;

                    object value = field.GetValue(component);
                    if (typeof(Object).IsAssignableFrom(field.FieldType))
                    {
                        if (!(value is Object o) || o == null) missing.Add(field.Name);
                    }
                    else if (typeof(IList).IsAssignableFrom(field.FieldType) && IsObjectList(field.FieldType)
                             && field.IsDefined(typeof(InterfaceAttribute), true))
                    {
                        // Required interface lists (e.g. ClippedPlaneSurface._clippers) must have live entries.
                        if (!(value is IList list) || list.Count == 0 || ContainsNull(list)) missing.Add(field.Name);
                    }
                }
            }
            return missing;
        }

        private static bool IsObjectList(Type listType)
        {
            Type element = listType.IsArray ? listType.GetElementType()
                : listType.IsGenericType ? listType.GetGenericArguments()[0] : null;
            return element != null && typeof(Object).IsAssignableFrom(element);
        }

        private static bool ContainsNull(IList list)
        {
            foreach (object item in list)
            {
                if (!(item is Object o) || o == null) return true;
            }
            return false;
        }

        /// <summary>
        /// Enforces "a half-wired component is worse than none": if any required field is empty, the
        /// component is destroyed and a manual checklist entry is recorded.
        /// </summary>
        public static bool KeepOnlyIfFullyWired(Component component, string ownerDescription)
        {
            List<string> missing = MissingRequiredFields(component);
            if (missing.Count == 0) return true;

            string typeName = component.GetType().Name;
            Object.DestroyImmediate(component, true);
            VRProjectSetup.Manual($"{ownerDescription}: removed {typeName} because required field(s) " +
                                  $"[{string.Join(", ", missing)}] could not be wired. Add {typeName} by hand and wire them.");
            return false;
        }

        public static GameObject CreatePrimitive(PrimitiveType type, string name, Transform parent,
                                                 Vector3 localPosition, Vector3 localScale, Material material,
                                                 bool keepCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            if (material != null) go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject CreateChild(string name, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go;
        }
    }
}
