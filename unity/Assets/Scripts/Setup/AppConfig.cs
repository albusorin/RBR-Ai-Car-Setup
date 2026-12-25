using System;
using System.IO;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Application configuration shipped with the app, as JSON in StreamingAssets/appconfig.json.
    /// Unlike <see cref="AppSettings"/> it is not edited by the user. Set "Mode" to "AiAssistant" to
    /// show the AI assistant and AI settings; any other value (or no file) hides them.
    /// </summary>
    [Serializable]
    public sealed class AppConfig
    {
        public const string AiAssistantMode = "AiAssistant";

        public string Mode = "";

        public bool AiAssistantEnabled => string.Equals(Mode?.Trim(), AiAssistantMode, StringComparison.OrdinalIgnoreCase);

        private static AppConfig _current;

        public static AppConfig Current => _current ?? (_current = Load());

        private static string FilePath => Path.Combine(Application.streamingAssetsPath, "appconfig.json");

        private static AppConfig Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonUtility.FromJson<AppConfig>(File.ReadAllText(FilePath)) ?? new AppConfig();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RBR] Could not read appconfig.json, using defaults: {e.Message}");
            }
            return new AppConfig();
        }
    }
}
