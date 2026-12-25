using System;
using System.Collections.Generic;
using System.IO;
using RbrSetup.Core.Editing;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Holds setup B for compare mode: another file, or the open file as it was when opened.
    /// B is read-only. Differences are always "B compared with the open setup (A)".
    /// </summary>
    public sealed class CompareController : MonoBehaviour
    {
        [SerializeField] private SetupController controller;

        private bool _isOpenedVersion;

        /// <summary>B was set, replaced or cleared.</summary>
        public event Action Changed;

        /// <summary>A or B changed in a way that changes the differences list.</summary>
        public event Action DifferencesChanged;

        public SetupController Main => controller;
        public CarSetup Setup { get; private set; }
        public bool IsActive => Setup != null;

        /// <summary>Full path of file B, or null when comparing with the opened version.</summary>
        public string Path { get; private set; }

        /// <summary>"d_tarmac.lsp", or "d_gravel.lsp as opened".</summary>
        public string Label { get; private set; } = "";

        private void OnEnable()
        {
            if (controller == null) return;
            controller.SetupLoaded += OnMainLoaded;
            controller.ParameterChanged += OnMainParameterChanged;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.SetupLoaded -= OnMainLoaded;
            controller.ParameterChanged -= OnMainParameterChanged;
        }

        /// <summary>Compares with another setup file. On failure B is left as it was.</summary>
        public bool Load(string path, out string error)
        {
            error = null;
            try
            {
                var file = SetupFile.Load(path);
                Set(file.Setup, System.IO.Path.GetFullPath(path), System.IO.Path.GetFileName(path), isOpenedVersion: false);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException ||
                                      e is ArgumentException || e is NotSupportedException)
            {
                error = $"Could not open {System.IO.Path.GetFileName(path)}: {e.Message}";
                return false;
            }
        }

        /// <summary>Compares the edits made since the file was opened.</summary>
        public bool UseOpenedVersion()
        {
            var baseline = controller != null ? controller.CloneBaseline() : null;
            if (baseline == null) return false;

            Set(baseline, null, controller.DisplayName + " as opened", isOpenedVersion: true);
            return true;
        }

        /// <summary>
        /// Compares with a copy taken earlier, e.g. the setup just before the AI assistant's changes.
        /// Like "as opened", it belongs to the open file and ends when another file is opened.
        /// </summary>
        public void UseSnapshot(CarSetup snapshot, string label)
        {
            if (snapshot == null) return;
            Set(snapshot, null, label, isOpenedVersion: true);
        }

        public void Clear()
        {
            if (!IsActive) return;
            Setup = null;
            Path = null;
            Label = "";
            _isOpenedVersion = false;
            Changed?.Invoke();
            DifferencesChanged?.Invoke();
        }

        /// <summary>Differences between the open setup (A) and B, in catalog order; empty when not comparing.</summary>
        public IReadOnlyList<ParameterDifference> Differences(bool includeMissing = true) =>
            IsActive && controller != null && controller.HasSetup
                ? SetupComparer.Compare(controller.Setup, Setup, includeMissing)
                : (IReadOnlyList<ParameterDifference>)Array.Empty<ParameterDifference>();

        /// <summary>Copies B's values for the given parameters into the open setup, as one undo step.</summary>
        public int TakeFromB(IEnumerable<ParameterDefinition> definitions, string label)
        {
            if (!IsActive || controller == null) return 0;

            var values = new List<KeyValuePair<ParameterDefinition, double>>();
            foreach (var definition in definitions)
            {
                double? b = Setup.Get(definition);
                if (b.HasValue) values.Add(new KeyValuePair<ParameterDefinition, double>(definition, b.Value));
            }
            return controller.ApplyValues(values, label);
        }

        private void Set(CarSetup setup, string path, string label, bool isOpenedVersion)
        {
            Setup = setup;
            Path = path;
            Label = label;
            _isOpenedVersion = isOpenedVersion;
            Changed?.Invoke();
            DifferencesChanged?.Invoke();
        }

        private void OnMainLoaded(SetupController _)
        {
            // "As opened" belongs to the previous file; another file B stays useful for the new A.
            if (_isOpenedVersion) Clear();
            else DifferencesChanged?.Invoke();
        }

        private void OnMainParameterChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            if (IsActive) DifferencesChanged?.Invoke();
        }
    }
}
