using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RbrSetup.Core.Editing;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simple;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Owns the setup being edited and tells everyone else when it changes.
    /// UI and 3D views never edit the CarSetup directly; they call the methods here and react to
    /// ParameterChanged. Each user edit is wrapped in an undo step, so linked left/right edits and
    /// brake bias changes undo in one go.
    ///
    /// "Original" values are the file as opened or last saved; they drive the changed markers,
    /// reset-to-file and the unsaved-changes prompt.
    /// </summary>
    public sealed class SetupController : MonoBehaviour
    {
        [Tooltip("Setup to open on start. Leave empty to reopen the most recent file, or the bundled sample.")]
        [SerializeField] private string startupFile = "";
        [SerializeField] private string bundledSample = "Samples/d_gravel.lsp";
        [Tooltip("Edit both wheels of an axle together.")]
        [SerializeField] private bool linkSides = true;

        private CarSetup _original; // as opened or last saved
        private CarSetup _baseline; // as opened; not moved by saving

        /// <summary>A setup was opened (also raised for the startup file).</summary>
        public event Action<SetupController> SetupLoaded;

        /// <summary>A file could not be opened; the previous setup stays active.</summary>
        public event Action<string> LoadFailed;

        /// <summary>The setup was written to disk; the saved state is the new "original".</summary>
        public event Action<SetupController> Saved;

        /// <summary>One parameter changed: definition, old file value, new file value.</summary>
        public event Action<ParameterDefinition, double, double> ParameterChanged;

        /// <summary>Undo/redo availability changed.</summary>
        public event Action HistoryChanged;

        /// <summary>The recent files list or the RBR folder changed.</summary>
        public event Action SettingsChanged;

        public SetupFile CurrentFile { get; private set; }
        public CarSetup Setup => CurrentFile?.Setup;
        public bool HasSetup => CurrentFile != null;
        public UndoHistory History { get; private set; }
        public AppSettings Settings { get; private set; }
        public RecentFiles Recent { get; private set; }

        /// <summary>Full path of the open file, or null.</summary>
        public string CurrentPath => CurrentFile?.Path;

        /// <summary>File name for display, e.g. "d_gravel.lsp".</summary>
        public string DisplayName => CurrentPath != null ? Path.GetFileName(CurrentPath) : "(no setup)";

        /// <summary>
        /// The bundled sample is a read-only starting point: saving it always asks for a new location.
        /// </summary>
        public bool IsBundledSample { get; private set; }

        public bool CanSaveInPlace => HasSetup && CurrentPath != null && !IsBundledSample;

        /// <summary>Number of parameters that differ from the file as opened or last saved.</summary>
        public int ModifiedCount { get; private set; }

        public bool IsDirty => ModifiedCount > 0;

        public bool LinkSides
        {
            get => linkSides;
            set => linkSides = value;
        }

        /// <summary>Whether the setup panel is in Simple mode; remembered between runs.</summary>
        public bool SimpleMode
        {
            get => Settings == null || Settings.simpleMode;
            set
            {
                if (Settings == null || Settings.simpleMode == value) return;
                Settings.simpleMode = value;
                Settings.Save();
            }
        }

        public string RbrFolder
        {
            get => Settings.rbrFolder;
            set
            {
                Settings.rbrFolder = value ?? "";
                Settings.Save();
                SettingsChanged?.Invoke();
            }
        }

        /// <summary>Where the file browser should start: last folder used, the open file's folder, the RBR folder, or Documents.</summary>
        public string SuggestedFolder
        {
            get
            {
                if (Directory.Exists(Settings.lastFolder)) return Settings.lastFolder;
                string fileFolder = CurrentPath != null && !IsBundledSample ? Path.GetDirectoryName(CurrentPath) : null;
                if (fileFolder != null && Directory.Exists(fileFolder)) return fileFolder;
                if (Directory.Exists(Settings.rbrFolder)) return Settings.rbrFolder;
                return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Settings = AppSettings.Load();
            Recent = new RecentFiles(10, Settings.recentFiles);
            if (Recent.RemoveMissing(System.IO.File.Exists) > 0) SaveRecent();
        }

        private void Start()
        {
            string sample = Path.Combine(Application.streamingAssetsPath, bundledSample);

            if (!string.IsNullOrWhiteSpace(startupFile) && Load(startupFile)) return;
            string recent = Recent.Items.FirstOrDefault(System.IO.File.Exists);
            if (recent != null && Load(recent)) return;
            Load(sample);
        }

        private void OnDestroy()
        {
            Detach();
        }

        // ------------------------------------------------------------------ open and save

        public bool Load(string path)
        {
            SetupFile file;
            try
            {
                file = SetupFile.Load(path);
            }
            catch (Exception e) when (IsFileError(e))
            {
                string message = $"Could not open {Path.GetFileName(path)}: {e.Message}";
                Debug.LogWarning("[RBR] " + message);
                if (!System.IO.File.Exists(path) && Recent.Remove(path)) SaveRecent();
                LoadFailed?.Invoke(message);
                return false;
            }

            Detach();

            CurrentFile = file;
            IsBundledSample = IsInsideStreamingAssets(path);
            _original = file.Setup.Clone();
            _baseline = file.Setup.Clone();
            ModifiedCount = 0;
            Setup.ValueChanged += OnValueChanged;
            History = new UndoHistory(Setup);
            History.Changed += OnHistoryChanged;

            if (!IsBundledSample) Remember(path);

            SetupLoaded?.Invoke(this);
            HistoryChanged?.Invoke();
            return true;
        }

        /// <summary>Saves over the open file. Fails (with an error) when there is nowhere to save in place.</summary>
        public bool Save(out string error)
        {
            if (!CanSaveInPlace)
            {
                error = "Choose where to save this setup (Save As).";
                return false;
            }
            return SaveAs(CurrentPath, out error);
        }

        /// <summary>
        /// Saves to <paramref name="path"/> (".lsp" is added if there is no extension). Before
        /// overwriting a file for the first time, a copy is kept next to it as name.lsp.bak.
        /// </summary>
        public bool SaveAs(string path, out string error)
        {
            error = null;
            if (!HasSetup)
            {
                error = "No setup is open.";
                return false;
            }

            try
            {
                path = Path.GetFullPath(path);
                if (!Path.HasExtension(path)) path += ".lsp";

                if (System.IO.File.Exists(path)) BackUpOnce(path);
                CurrentFile.Save(path);
            }
            catch (Exception e) when (IsFileError(e))
            {
                error = $"Could not save {Path.GetFileName(path)}: {e.Message}";
                Debug.LogWarning("[RBR] " + error);
                return false;
            }

            IsBundledSample = false;
            _original = Setup.Clone();
            ModifiedCount = 0;
            Remember(path);
            Saved?.Invoke(this);
            return true;
        }

        public void ClearRecent()
        {
            Recent.Clear();
            SaveRecent();
        }

        /// <summary>Remembers the folder the file browser last showed.</summary>
        public void RememberFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || folder == Settings.lastFolder) return;
            Settings.lastFolder = folder;
            Settings.Save();
        }

        // ------------------------------------------------------------------ editing

        /// <summary>Sets a value in display units (linked to the other side if LinkSides is on). Returns the applied value.</summary>
        public double SetDisplay(ParameterDefinition definition, double displayValue)
        {
            using (History.BeginEdit())
                return Setup.SetDisplayLinked(definition, displayValue, linkSides);
        }

        /// <summary>Sets a Simple mode control (several parameters at once) as one undo step. Returns the value shown.</summary>
        public double? SetSimple(SimpleControl control, double displayValue)
        {
            if (!HasSetup || control == null) return null;
            using (History.BeginEdit(control.Name))
                return control.SetDisplay(Setup, displayValue);
        }

        /// <summary>Applies several Simple mode values (e.g. the AI assistant's suggestions) as one undo step.</summary>
        public void ApplySimpleChanges(IEnumerable<KeyValuePair<SimpleControl, double>> changes, string label)
        {
            if (!HasSetup || changes == null) return;
            using (History.BeginEdit(label))
            {
                foreach (var change in changes)
                    if (change.Key.IsAvailable(Setup)) change.Key.SetDisplay(Setup, change.Value);
            }
        }

        public const float MinUiScale = 0.75f;
        public const float MaxUiScale = 2.5f;

        /// <summary>Interface size multiplier; remembered between runs. Raises <see cref="SettingsChanged"/>.</summary>
        public float UiScale
        {
            get => Settings == null || Settings.uiScale <= 0f ? 1.25f : Mathf.Clamp(Settings.uiScale, MinUiScale, MaxUiScale);
            set
            {
                value = Mathf.Clamp(value, MinUiScale, MaxUiScale);
                if (Settings == null || Mathf.Approximately(Settings.uiScale, value)) return;
                Settings.uiScale = value;
                Settings.Save();
                SettingsChanged?.Invoke();
            }
        }

        public string AiEndpoint
        {
            get => Settings?.aiEndpoint ?? "";
            set
            {
                Settings.aiEndpoint = value ?? "";
                Settings.Save();
            }
        }

        public string AiModel
        {
            get => Settings?.aiModel ?? "";
            set
            {
                Settings.aiModel = value ?? "";
                Settings.Save();
            }
        }

        /// <summary>Sets the front share of brake pressure (0-1) as one undo step. Returns the applied bias.</summary>
        public double? SetFrontBrakeBias(double fraction)
        {
            using (History.BeginEdit("Front brake bias"))
                Setup.Brakes.FrontBias = fraction;
            return Setup.Brakes.FrontBias;
        }

        /// <summary>The value as it was when the file was opened or last saved, in file units.</summary>
        public double? GetOriginal(ParameterDefinition definition) => _original?.Get(definition);

        /// <summary>
        /// The value when the file was opened (saving does not move it). The 3D view measures toe,
        /// track and wheelbase changes from this, so they stay visible after a save.
        /// </summary>
        public double? GetBaseline(ParameterDefinition definition) => _baseline?.Get(definition);

        public bool IsModified(ParameterDefinition definition)
        {
            double? current = Setup?.Get(definition);
            return current.HasValue && !current.Equals(GetOriginal(definition));
        }

        /// <summary>Puts parameters back to their file values exactly (unclamped), as one undo step.</summary>
        public void ResetToOriginal(params ParameterDefinition[] definitions)
        {
            if (!HasSetup || definitions == null) return;

            using (History.BeginEdit(definitions.Length == 1 ? "Reset " + definitions[0].FullName : "Reset"))
            {
                foreach (var definition in definitions)
                {
                    double? original = GetOriginal(definition);
                    if (original.HasValue && Setup.IsPresent(definition)) Setup.SetExact(definition, original.Value);
                }
            }
        }

        /// <summary>
        /// Copies values into the open setup exactly (unclamped), as one undo step. Parameters the
        /// open file doesn't have are skipped, because saving never adds keys. Returns how many changed.
        /// </summary>
        public int ApplyValues(IEnumerable<KeyValuePair<ParameterDefinition, double>> values, string label)
        {
            if (!HasSetup || values == null) return 0;

            int changed = 0;
            using (History.BeginEdit(label))
            {
                foreach (var pair in values)
                {
                    if (!Setup.IsPresent(pair.Key) || Setup.Get(pair.Key).Equals(pair.Value)) continue;
                    Setup.SetExact(pair.Key, pair.Value);
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>A copy of the setup as it was when the file was opened, for comparing against.</summary>
        public CarSetup CloneBaseline() => _baseline?.Clone();

        public bool Undo() => History != null && History.Undo();

        public bool Redo() => History != null && History.Redo();

        // ------------------------------------------------------------------ internals

        private void OnValueChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            // Recounting is cheap (a few hundred parameters) and stays correct when edits are undone.
            ModifiedCount = Setup.PresentParameters.Count(IsModified);
            ParameterChanged?.Invoke(definition, oldValue, newValue);
        }

        private void OnHistoryChanged() => HistoryChanged?.Invoke();

        private void Detach()
        {
            if (Setup != null) Setup.ValueChanged -= OnValueChanged;
            if (History != null)
            {
                History.Changed -= OnHistoryChanged;
                History.Dispose();
                History = null;
            }
        }

        private void Remember(string path)
        {
            Recent.Add(path);
            Settings.lastFolder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? Settings.lastFolder;
            SaveRecent();
        }

        private void SaveRecent()
        {
            Settings.recentFiles = Recent.Items.ToList();
            Settings.Save();
            SettingsChanged?.Invoke();
        }

        /// <summary>The first overwrite of a file keeps the previous version as .bak; later saves leave that backup alone.</summary>
        private static void BackUpOnce(string path)
        {
            string backup = path + ".bak";
            if (!System.IO.File.Exists(backup)) System.IO.File.Copy(path, backup);
        }

        private static bool IsInsideStreamingAssets(string path)
        {
            try
            {
                string root = Path.GetFullPath(Application.streamingAssetsPath);
                return Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) when (IsFileError(e))
            {
                return false;
            }
        }

        private static bool IsFileError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is FormatException ||
            e is ArgumentException || e is NotSupportedException;
    }
}
