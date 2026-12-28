using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace RbrSetup.App
{
    /// <summary>Asks GitHub for the latest release and reports it when it is newer than the running version. Failures are silent.</summary>
    public static class UpdateChecker
    {
        public const string RepoUrl = "https://github.com/albusorin/RBR-Ai-Car-Setup";
        private const string LatestApi = "https://api.github.com/repos/albusorin/RBR-Ai-Car-Setup/releases/latest";

        [Serializable]
        private sealed class ReleaseInfo
        {
            public string tag_name;
            public string html_url;
        }

        /// <summary>Invokes <paramref name="onUpdate"/> with (latestVersion, releasePageUrl) if a newer release exists.</summary>
        public static IEnumerator Check(Action<string, string> onUpdate)
        {
            using (var request = UnityWebRequest.Get(LatestApi))
            {
                request.SetRequestHeader("User-Agent", "RBR-Setup-Editor");
                request.SetRequestHeader("Accept", "application/vnd.github+json");
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) yield break;

                ReleaseInfo info;
                try { info = JsonUtility.FromJson<ReleaseInfo>(request.downloadHandler.text); }
                catch (Exception) { yield break; }
                if (info == null || string.IsNullOrEmpty(info.tag_name)) yield break;

                if (TryParse(info.tag_name, out var latest) && TryParse(Application.version, out var current) && latest > current)
                    onUpdate?.Invoke(info.tag_name, string.IsNullOrEmpty(info.html_url) ? RepoUrl : info.html_url);
            }
        }

        private static bool TryParse(string text, out Version version)
        {
            text = (text ?? "").Trim().TrimStart('v', 'V');
            int cut = text.IndexOfAny(new[] { '-', '+', ' ' });
            if (cut >= 0) text = text.Substring(0, cut);
            if (!text.Contains(".")) text += ".0";
            return Version.TryParse(text, out version);
        }
    }
}
