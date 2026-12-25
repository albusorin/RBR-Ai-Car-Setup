using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RbrSetup.Core.Gearing;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Gear ratio tables entered by the user, one profile per car, saved as gear_ratios.json in
    /// Application.persistentDataPath. A profile is picked by the setup file's folder name, because
    /// RBR keeps each car's setups together (all setups in a folder share one table).
    /// </summary>
    [Serializable]
    public sealed class GearProfile
    {
        public string name = "Default";
        [Tooltip("Rolling radius, metres.")]
        public float tyreRadius = 0.32f;
        public float redlineRpm = 7500f;
        [Tooltip("Gear slot that holds 1st gear; slots below it (R, N) are not charted.")]
        public int firstForwardSlot = 2;
        public List<RatioEntry> ratios = new List<RatioEntry>();

        public GearRatioTable ToTable()
        {
            var table = new GearRatioTable();
            foreach (var entry in ratios)
                if (entry.ratio > 0) table.Set(entry.kind, entry.id, entry.ratio);
            return table;
        }

        public void SetRatio(RatioKind kind, int id, double? ratio)
        {
            ratios.RemoveAll(e => e.kind == kind && e.id == id);
            if (ratio.HasValue && ratio.Value > 0) ratios.Add(new RatioEntry { kind = kind, id = id, ratio = ratio.Value });
        }
    }

    [Serializable]
    public sealed class RatioEntry
    {
        public RatioKind kind;
        public int id;
        public double ratio;
    }

    public sealed class GearRatioStore
    {
        [Serializable]
        private sealed class FileFormat
        {
            public List<GearProfile> profiles = new List<GearProfile>();
        }

        private readonly FileFormat _data;

        private GearRatioStore(FileFormat data) => _data = data;

        private static string FilePath => Path.Combine(Application.persistentDataPath, "gear_ratios.json");

        public static GearRatioStore Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return new GearRatioStore(JsonUtility.FromJson<FileFormat>(File.ReadAllText(FilePath)) ?? new FileFormat());
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RBR] Could not read gear ratios, starting empty: {e.Message}");
            }
            return new GearRatioStore(new FileFormat());
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(_data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RBR] Could not save gear ratios: {e.Message}");
            }
        }

        public GearProfile GetOrCreate(string name)
        {
            var profile = _data.profiles.FirstOrDefault(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase));
            if (profile != null) return profile;

            profile = new GearProfile { name = name };
            _data.profiles.Add(profile);
            return profile;
        }

        /// <summary>Profile name for a setup: its folder's name, or "Default" when there is no file.</summary>
        public static string ProfileNameFor(string setupPath)
        {
            string folder = string.IsNullOrEmpty(setupPath) ? null : Path.GetFileName(Path.GetDirectoryName(setupPath));
            return string.IsNullOrEmpty(folder) ? "Default" : folder;
        }
    }
}
