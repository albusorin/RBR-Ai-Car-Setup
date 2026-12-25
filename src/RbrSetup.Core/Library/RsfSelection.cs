using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using RbrSetup.Core.Agent;

namespace RbrSetup.Core.Library
{
    /// <summary>The car and stage last chosen in Rally Sim Fans, resolved to names where possible.</summary>
    public sealed class RsfSelection
    {
        public string CarId { get; internal set; }
        public string CarName { get; internal set; }

        /// <summary>Folder name of the car's setups under SavedGames, e.g. "Ford_Fiesta_WRC_2019_ngp6".</summary>
        public string CarFolder { get; internal set; }

        public string StageId { get; internal set; }
        public string StageName { get; internal set; }

        /// <summary>The dominant surface of the stage, or Unknown when the stage data is missing.</summary>
        public Surface StageSurface { get; internal set; }

        public bool HasCar => !string.IsNullOrEmpty(CarId);
        public bool HasStage => !string.IsNullOrEmpty(StageId);

        public string StageSurfaceText => StageSurface == Surface.Unknown ? "" : StageSurface.ToString();

        /// <summary>True when a setup folder (a folder name or a path ending in it) belongs to the selected car.</summary>
        public bool MatchesCarFolder(string folderName) =>
            !string.IsNullOrEmpty(CarFolder) &&
            string.Equals(folderName, CarFolder, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reads what Rally Sim Fans keeps in "rsfdata\cache": recent.ini holds the last practice car and
    /// stage ids, cars.json and stages_data.json turn them into names. Every file is optional; whatever
    /// can't be read is left empty. This describes the last selection made in the RSF menu, which RSF
    /// writes when a stage starts, so it is not a live view of the menu.
    /// </summary>
    public static class RsfSelectionReader
    {
        public static RsfSelection Read(string rbrFolder)
        {
            if (string.IsNullOrWhiteSpace(rbrFolder)) return null;
            string cache = Path.Combine(rbrFolder, "rsfdata", "cache");
            string recent = Path.Combine(cache, "recent.ini");
            if (!File.Exists(recent)) return null;

            string carId, stageId;
            try
            {
                ParseRecent(File.ReadAllText(recent), out carId, out stageId);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
            if (carId == null && stageId == null) return null;

            var selection = new RsfSelection { CarId = carId, StageId = stageId };

            var car = Find(Path.Combine(cache, "cars.json"), "id", carId);
            if (car != null)
            {
                selection.CarName = Text(car, "name");
                selection.CarFolder = Text(car, "path");
            }

            var stage = Find(Path.Combine(cache, "stages_data.json"), "id", stageId);
            if (stage != null)
            {
                selection.StageName = Text(stage, "name");
                selection.StageSurface = DominantSurface(Number(stage, "gravel"), Number(stage, "tarmac"), Number(stage, "snow"));
            }

            return selection;
        }

        /// <summary>Takes [PracticeCar] id and [PracticeStage] id from the ini text.</summary>
        public static void ParseRecent(string text, out string carId, out string stageId)
        {
            carId = null;
            stageId = null;
            string section = "";
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq < 0 || !line.Substring(0, eq).Trim().Equals("id", StringComparison.OrdinalIgnoreCase)) continue;

                string value = line.Substring(eq + 1).Trim();
                if (value.Length == 0) continue;
                if (section.Equals("PracticeCar", StringComparison.OrdinalIgnoreCase)) carId = value;
                else if (section.Equals("PracticeStage", StringComparison.OrdinalIgnoreCase)) stageId = value;
            }
        }

        public static Surface DominantSurface(double gravel, double tarmac, double snow)
        {
            if (gravel <= 0 && tarmac <= 0 && snow <= 0) return Surface.Unknown;
            if (tarmac >= gravel && tarmac >= snow) return Surface.Tarmac;
            return snow > gravel ? Surface.Snow : Surface.Gravel;
        }

        private static Dictionary<string, object> Find(string file, string key, string id)
        {
            if (id == null || !File.Exists(file)) return null;
            try
            {
                if (!(MiniJson.Parse(File.ReadAllText(file)) is List<object> items)) return null;
                foreach (object item in items)
                    if (item is Dictionary<string, object> d && d.TryGetValue(key, out object v) && Convert.ToString(v, CultureInfo.InvariantCulture) == id)
                        return d;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException)
            {
                // Unreadable cache: the ids alone are still useful.
            }
            return null;
        }

        private static string Text(Dictionary<string, object> d, string key) =>
            d.TryGetValue(key, out object v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : null;

        private static double Number(Dictionary<string, object> d, string key) =>
            double.TryParse(Text(d, key), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) ? n : 0;
    }
}
