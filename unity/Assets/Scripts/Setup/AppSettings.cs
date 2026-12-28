using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// User settings kept between runs, as JSON in Application.persistentDataPath/settings.json
    /// (on Windows: %USERPROFILE%\AppData\LocalLow\&lt;company&gt;\&lt;product&gt;\).
    /// </summary>
    [Serializable]
    public sealed class AppSettings
    {
        /// <summary>RBR install folder, e.g. C:\Richard Burns Rally. Empty when not set.</summary>
        public string rbrFolder = "";

        /// <summary>Most recent first.</summary>
        public List<string> recentFiles = new List<string>();

        /// <summary>Folder the file browser last showed.</summary>
        public string lastFolder = "";

        /// <summary>Setup panel shows the short Simple list (true) or every parameter (false).</summary>
        public bool simpleMode = true;

        /// <summary>Interface size multiplier (1 = original size). Scales text and layout together.</summary>
        public float uiScale = 1.25f;

        /// <summary>Ollama server for the AI assistant.</summary>
        public string aiEndpoint = "http://localhost:11434";

        /// <summary>Ollama model the AI assistant uses, e.g. "llama3.1:8b". Empty until chosen.</summary>
        public string aiModel = "";

        private static string FilePath => Path.Combine(Application.persistentDataPath, "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonUtility.FromJson<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RBR] Could not read settings, using defaults: {e.Message}");
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(this, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RBR] Could not save settings: {e.Message}");
            }
        }
    }
}
