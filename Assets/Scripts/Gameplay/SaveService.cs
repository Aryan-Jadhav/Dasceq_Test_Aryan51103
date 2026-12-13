using System;
using System.Collections.Generic;
using UnityEngine;
using VRAssessment.Core;

namespace VRAssessment.Gameplay
{
    /// <summary>Snapshot persisted as JSON in PlayerPrefs.</summary>
    [Serializable]
    public sealed class PuzzleSaveData
    {
        public List<ShapeType> placedShapes = new List<ShapeType>(3);
        public float elapsedSeconds;

        public void Clear()
        {
            placedShapes.Clear();
            elapsedSeconds = 0f;
        }
    }

    /// <summary>
    /// Passive PlayerPrefs store. PuzzleManager decides when to save (on placement, reset, pause, quit)
    /// and loads once on launch. Writes only happen on those events, never per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SaveService : MonoBehaviour
    {
        [Tooltip("Untick to disable loading and saving entirely.")]
        [SerializeField] private bool _saveEnabled = true;
        [SerializeField] private string _playerPrefsKey = "VRAssessment.PuzzleSave";

        public bool SaveEnabled => _saveEnabled;

        public bool TryLoad(PuzzleSaveData into)
        {
            if (!_saveEnabled || into == null || !PlayerPrefs.HasKey(_playerPrefsKey)) return false;
            string json = PlayerPrefs.GetString(_playerPrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                JsonUtility.FromJsonOverwrite(json, into);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[SaveService] Ignoring corrupt save: {e.Message}", this);
                Delete();
                return false;
            }
        }

        public void Save(PuzzleSaveData data)
        {
            if (!_saveEnabled || data == null) return;
            PlayerPrefs.SetString(_playerPrefsKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public void Delete()
        {
            if (!PlayerPrefs.HasKey(_playerPrefsKey)) return;
            PlayerPrefs.DeleteKey(_playerPrefsKey);
            PlayerPrefs.Save();
        }
    }
}
