using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// The setup panel on the right. Tabs, sections and rows are generated from ParameterCatalog,
    /// so a parameter added to the catalog appears here with no UI code. Per-wheel parameters are
    /// shown as left/right pairs. Only parameters present in the open file are shown.
    ///
    /// Edits go to SetupController; the panel refreshes from SetupController.ParameterChanged, so it
    /// also stays correct when values change from elsewhere (linked sides, undo later on).
    ///
    /// Simple mode (SetupPanel.Simple.cs) replaces the tabs with a short list of combined controls.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed partial class SetupPanel : MonoBehaviour
    {
        private const string ModifiedClass = "param-row--modified";
        private const string WarningClass = "param-row--warning";
        private const string ActiveTabClass = "tab-bar__tab--active";
        private const string DefaultInfo = "Hover a parameter for details. Double-click a name to reset it to the file value.";

        [SerializeField] private SetupController controller;
        [Tooltip("Told how much of the screen the panel covers, so the car stays centred beside it.")]
        [SerializeField] private OrbitCamera orbitCamera;

        private readonly Dictionary<string, Binding> _bindings = new Dictionary<string, Binding>();
        private readonly Dictionary<ParameterGroup, Button> _tabButtons = new Dictionary<ParameterGroup, Button>();
        private readonly Dictionary<ParameterGroup, Vector2> _scrollOffsets = new Dictionary<ParameterGroup, Vector2>();
        private readonly Dictionary<string, bool> _sectionOpen = new Dictionary<string, bool>();

        private UIDocument _document;
        private VisualElement _panel;
        private VisualElement _tabBar;
        private ScrollView _content;
        private Label _title;
        private Label _status;
        private Label _info;
        private Toggle _linkSides;
        private ValueEditor _biasEditor;
        private ParameterGroup _activeTab = ParameterGroup.Front;
        private string _loadError;
        private VisualElement _options;
        private Button _modeSimpleButton;
        private Button _modeAdvancedButton;
        private bool _simpleMode = true;

        /// <summary>
        /// Raised after a tab's generated rows are built, with the tab's content container, so other
        /// components can append their own sections (the gear chart adds itself to the Gearbox tab).
        /// </summary>
        public event Action<ParameterGroup, VisualElement> TabBuilt;

        /// <summary>
        /// Adds a collapsible section in the panel's style. Its open/closed state is remembered like
        /// the generated sections'.
        /// </summary>
        public VisualElement AddCustomSection(ParameterGroup group, string title) => AddSection(group, title);

        /// <summary>One on-screen editor bound to one parameter.</summary>
        private sealed class Binding
        {
            public ParameterDefinition Definition;
            public ValueEditor Editor;
            public VisualElement Row;
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            var root = _document.rootVisualElement;

            _panel = root.Q<VisualElement>("setup-panel");
            if (_panel == null)
            {
                Debug.LogError("SetupPanel: MainView.uxml has no element named 'setup-panel'.", this);
                enabled = false;
                return;
            }

            _title = _panel.Q<Label>("setup-title");
            _status = _panel.Q<Label>("setup-status");
            _info = _panel.Q<Label>("info-bar");
            _tabBar = _panel.Q<VisualElement>("tab-bar");
            _content = _panel.Q<ScrollView>("tab-content");
            _content.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _linkSides = _panel.Q<Toggle>("link-sides");
            _options = _panel.Q<VisualElement>("panel-options");
            _modeSimpleButton = _panel.Q<Button>("mode-simple");
            _modeAdvancedButton = _panel.Q<Button>("mode-advanced");
            if (_modeSimpleButton != null) _modeSimpleButton.clicked += SwitchToSimple;
            if (_modeAdvancedButton != null) _modeAdvancedButton.clicked += SwitchToAdvanced;

            BuildTabBar();
            _linkSides.RegisterValueChangedCallback(OnLinkSidesChanged);
            _panel.RegisterCallback<GeometryChangedEvent>(OnPanelGeometryChanged);
            _info.text = DefaultInfo;

            if (controller == null)
            {
                Debug.LogError("SetupPanel: no SetupController assigned.", this);
                return;
            }

            controller.SetupLoaded += OnSetupLoaded;
            controller.LoadFailed += OnLoadFailed;
            controller.Saved += OnSaved;
            controller.ParameterChanged += OnParameterChanged;
            _linkSides.SetValueWithoutNotify(controller.LinkSides);
            if (controller.Settings != null) _simpleMode = controller.SimpleMode; // else read when the setup loads
            ApplyModeChrome();

            if (controller.HasSetup) OnSetupLoaded(controller);
            else UpdateHeader();
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.SetupLoaded -= OnSetupLoaded;
                controller.LoadFailed -= OnLoadFailed;
                controller.Saved -= OnSaved;
                controller.ParameterChanged -= OnParameterChanged;
            }

            _linkSides?.UnregisterValueChangedCallback(OnLinkSidesChanged);
            if (_modeSimpleButton != null) _modeSimpleButton.clicked -= SwitchToSimple;
            if (_modeAdvancedButton != null) _modeAdvancedButton.clicked -= SwitchToAdvanced;
            _simpleRows.Clear();
            _panel?.UnregisterCallback<GeometryChangedEvent>(OnPanelGeometryChanged);
            _bindings.Clear();
            _tabButtons.Clear();
            _tabBar?.Clear();
        }

        // ------------------------------------------------------------------ controller events

        private void OnSetupLoaded(SetupController _)
        {
            _loadError = null;
            _scrollOffsets.Clear();
            _simpleMode = controller.SimpleMode;
            ApplyModeChrome();
            RebuildContent();
            UpdateHeader();
        }

        /// <summary>The saved state is the new baseline: changed markers clear, and the title loses its dot.</summary>
        private void OnSaved(SetupController _)
        {
            RebuildContent();
            UpdateHeader();
        }

        private void OnLoadFailed(string message)
        {
            _loadError = message;
            UpdateHeader();
        }

        private void OnParameterChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            if (_simpleMode)
            {
                RefreshSimpleRows();
            }
            else
            {
                if (_bindings.TryGetValue(definition.Id, out var binding)) Refresh(binding);
                if (definition.EntryKey == LspKeys.MaxBrakePressureFront || definition.EntryKey == LspKeys.MaxBrakePressureRear)
                    RefreshBrakeBias();
            }
            UpdateHeader();
        }

        // ------------------------------------------------------------------ header and tabs

        private void BuildTabBar()
        {
            _tabBar.Clear();
            _tabButtons.Clear();
            foreach (ParameterGroup group in Enum.GetValues(typeof(ParameterGroup)))
            {
                var tab = new Button(() => ShowAdvancedTab(group)) { text = group.ToString() };
                tab.AddToClassList("tab-bar__tab");
                _tabBar.Add(tab);
                _tabButtons[group] = tab;
            }
        }


        private void UpdateHeader()
        {
            if (controller == null || !controller.HasSetup)
            {
                _title.text = "No setup";
                SetStatus(_loadError ?? "Open a setup file to start.", _loadError != null);
                return;
            }

            _title.text = controller.DisplayName + (controller.IsDirty ? "  •" : "");

            if (_loadError != null)
            {
                SetStatus(_loadError, true);
                return;
            }

            var setup = controller.Setup;
            var present = setup.PresentParameters.ToList();
            int outOfRange = present.Count(d => !d.IsInRange(setup.Get(d).Value));

            var parts = new List<string> { $"{present.Count} parameters" };
            if (outOfRange > 0) parts.Add($"{outOfRange} out of range");
            if (controller.ModifiedCount > 0) parts.Add($"{controller.ModifiedCount} unsaved");
            if (controller.IsBundledSample) parts.Add("bundled sample, use Save As to keep changes");
            SetStatus(string.Join("  ·  ", parts), outOfRange > 0);
        }

        private void SetStatus(string text, bool isWarning)
        {
            _status.text = text;
            _status.EnableInClassList("setup-panel__status--warning", isWarning);
        }

        private void OnLinkSidesChanged(ChangeEvent<bool> evt)
        {
            if (controller != null) controller.LinkSides = evt.newValue;
        }

        private void OnPanelGeometryChanged(GeometryChangedEvent evt)
        {
            if (orbitCamera == null) return;

            float screenWidth = _document.rootVisualElement.worldBound.width;
            if (screenWidth <= 0f) return;

            // Everything from the panel's left edge to the right of the screen is covered.
            orbitCamera.SetRightInset(this, Mathf.Max(0f, (screenWidth - _panel.worldBound.xMin) / screenWidth));
        }

        /// <summary>
        /// Shows a tab of all parameters, switching from Simple to Advanced mode if needed
        /// (the compare list uses this to jump to a parameter).
        /// </summary>
        public void ShowTab(ParameterGroup group)
        {
            if (_simpleMode) SetSimpleMode(false, rebuild: false);
            ShowAdvancedTab(group);
        }

        /// <summary>Builds the panel's content for the current mode.</summary>
        private void RebuildContent()
        {
            if (_simpleMode) BuildSimpleContent();
            else ShowAdvancedTab(_activeTab);
        }

        private void ShowAdvancedTab(ParameterGroup group)
        {
            if (_content == null) return;

            if (_showingSimple) _simpleScroll = _content.scrollOffset;
            else _scrollOffsets[_activeTab] = _content.scrollOffset;
            _showingSimple = false;
            _activeTab = group;
            foreach (var pair in _tabButtons) pair.Value.EnableInClassList(ActiveTabClass, pair.Key == group);

            BuildTabContent(group);

            // Restore the scroll position once the new content has been laid out.
            if (_scrollOffsets.TryGetValue(group, out var offset))
                _content.schedule.Execute(() => _content.scrollOffset = offset);
        }

        // ------------------------------------------------------------------ tab content

        private void BuildTabContent(ParameterGroup group)
        {
            _content.Clear();
            _bindings.Clear();
            _biasEditor = null;

            if (controller == null || !controller.HasSetup)
            {
                AddMessage("No setup is open.");
                return;
            }

            var setup = controller.Setup;
            var definitions = ParameterCatalog.InGroup(group).Where(setup.IsPresent).ToList();

            if (group == ParameterGroup.Brakes) AddBrakeBalance();

            if (definitions.Count == 0 && _biasEditor == null)
            {
                AddMessage("This setup file has none of these parameters.");
                return;
            }

            foreach (string section in definitions.Select(d => d.Section).Distinct())
            {
                var sectionDefinitions = definitions.Where(d => d.Section == section).ToList();
                var body = AddSection(group, section);
                AddRows(body, sectionDefinitions);
            }

            TabBuilt?.Invoke(group, _content);
        }

        /// <summary>Adds rows in catalog order, pairing each per-wheel parameter with the other side.</summary>
        private void AddRows(VisualElement body, List<ParameterDefinition> definitions)
        {
            bool mixedAxles = definitions.Any(d => d.Corner?.IsFront() == true) &&
                              definitions.Any(d => d.Corner?.IsFront() == false);
            var placed = new HashSet<ParameterDefinition>();

            foreach (var definition in definitions)
            {
                if (!placed.Add(definition)) continue;

                if (definition.Corner.HasValue &&
                    ParameterCatalog.TryGetMirror(definition, out var mirror) &&
                    definitions.Contains(mirror))
                {
                    placed.Add(mirror);
                    bool isLeft = definition.Corner.Value.IsLeft();
                    var left = isLeft ? definition : mirror;
                    var right = isLeft ? mirror : definition;

                    string label = definition.DisplayName;
                    if (mixedAxles) label += definition.Corner.Value.IsFront() ? " — front" : " — rear";
                    body.Add(CreatePairRow(label, left, right));
                }
                else
                {
                    body.Add(CreateSingleRow(definition));
                }
            }
        }

        private VisualElement AddSection(ParameterGroup group, string section)
        {
            string key = group + "/" + section;
            if (!_sectionOpen.TryGetValue(key, out bool open))
                open = !section.Contains("map"); // the 44-point diff maps start collapsed

            var foldout = new Foldout { text = section, value = open };
            foldout.AddToClassList("param-section");
            foldout.RegisterValueChangedCallback(evt =>
            {
                // ChangeEvent<bool> also bubbles up from toggles inside; only react to the foldout itself.
                if (evt.target == foldout) _sectionOpen[key] = evt.newValue;
            });
            _content.Add(foldout);
            return foldout;
        }

        private void AddMessage(string text)
        {
            var label = new Label(text);
            label.AddToClassList("tab-content__message");
            _content.Add(label);
        }

        // ------------------------------------------------------------------ rows

        private VisualElement CreateSingleRow(ParameterDefinition definition)
        {
            var row = new VisualElement();
            row.AddToClassList("param-row");

            var label = new Label(definition.FullName);
            label.AddToClassList("param-row__label");
            label.RegisterCallback<ClickEvent>(e => ResetOnDoubleClick(e, definition));
            row.Add(label);

            row.Add(Bind(definition, row));
            row.Add(CreateUnitLabel(definition.Unit.Symbol));
            return row;
        }

        /// <summary>A header with the name and unit, then one line per side.</summary>
        private VisualElement CreatePairRow(string labelText, ParameterDefinition left, ParameterDefinition right)
        {
            var pair = new VisualElement();
            pair.AddToClassList("param-pair");

            var header = new VisualElement();
            header.AddToClassList("param-pair__header");
            var label = new Label(labelText);
            label.AddToClassList("param-pair__label");
            label.RegisterCallback<ClickEvent>(e => ResetOnDoubleClick(e, left, right));
            header.Add(label);
            header.Add(CreateUnitLabel(left.Unit.Symbol));
            pair.Add(header);

            pair.Add(CreateSideLine(left));
            pair.Add(CreateSideLine(right));
            return pair;
        }

        private VisualElement CreateSideLine(ParameterDefinition definition)
        {
            var line = new VisualElement();
            line.AddToClassList("param-row");
            line.AddToClassList("param-row--side");

            var tag = new Label(definition.Corner.Value.ShortName());
            tag.AddToClassList("param-row__tag");
            tag.RegisterCallback<ClickEvent>(e => ResetOnDoubleClick(e, definition));
            line.Add(tag);

            line.Add(Bind(definition, line));
            return line;
        }

        private static Label CreateUnitLabel(string unit)
        {
            var label = new Label(unit);
            label.AddToClassList("param-row__unit");
            return label;
        }

        /// <summary>Creates the editor for a parameter and registers it for refreshes and hover info.</summary>
        private ValueEditor Bind(ParameterDefinition definition, VisualElement row)
        {
            var editor = new ValueEditor(definition.Min, definition.Max, definition.Step,
                definition.Kind == ValueKind.Integer,
                value => controller.SetDisplay(definition, value));

            var binding = new Binding { Definition = definition, Editor = editor, Row = row };
            _bindings[definition.Id] = binding;

            row.RegisterCallback<PointerEnterEvent>(_ => ShowInfo(definition));
            row.RegisterCallback<PointerLeaveEvent>(_ => _info.text = DefaultInfo);

            Refresh(binding);
            return editor;
        }

        private void Refresh(Binding binding)
        {
            var setup = controller.Setup;
            var definition = binding.Definition;
            double? value = setup.Get(definition);

            binding.Editor.SetValue(setup.GetDisplay(definition));
            binding.Row.EnableInClassList(ModifiedClass, controller.IsModified(definition));
            binding.Row.EnableInClassList(WarningClass, value.HasValue && !definition.IsInRange(value.Value));
        }

        /// <summary>Double-click resets the given parameters to their file values, as one undo step.</summary>
        private void ResetOnDoubleClick(ClickEvent evt, params ParameterDefinition[] definitions)
        {
            if (evt.clickCount != 2) return;
            var modified = definitions.Where(controller.IsModified).ToArray();
            if (modified.Length > 0) controller.ResetToOriginal(modified);
        }

        // ------------------------------------------------------------------ brake bias (derived)

        /// <summary>
        /// Brake bias is not stored in the file; it is front / (front + rear) pressure. Editing it
        /// rescales both pressures and keeps the total.
        /// </summary>
        private void AddBrakeBalance()
        {
            if (controller.Setup.Brakes.FrontBias == null) return;

            var body = AddSection(ParameterGroup.Brakes, "Balance");
            var row = new VisualElement();
            row.AddToClassList("param-row");

            var label = new Label("Front bias");
            label.AddToClassList("param-row__label");
            row.Add(label);

            _biasEditor = new ValueEditor(0, 100, 0.5, false, percent =>
            {
                // One undo step, although it changes both pressures.
                return (controller.SetFrontBrakeBias(percent / 100.0) ?? 0) * 100.0;
            });
            row.Add(_biasEditor);
            row.Add(CreateUnitLabel("%"));
            row.RegisterCallback<PointerEnterEvent>(_ =>
                _info.text = "Front bias · share of total brake pressure going to the front. Derived from the two pressures; changing it keeps the total.");
            row.RegisterCallback<PointerLeaveEvent>(_ => _info.text = DefaultInfo);
            body.Add(row);

            RefreshBrakeBias();
        }

        private void RefreshBrakeBias()
        {
            double? bias = controller?.Setup?.Brakes.FrontBias;
            _biasEditor?.SetValue(bias * 100.0);
        }

        // ------------------------------------------------------------------ info bar

        private void ShowInfo(ParameterDefinition definition)
        {
            string unit = string.IsNullOrEmpty(definition.Unit.Symbol) ? "" : " " + definition.Unit.Symbol;
            string text = $"{definition.FullName}  ·  {Format(definition.Min)} to {Format(definition.Max)}{unit}  ·  step {Format(definition.Step)}";

            double? original = controller.GetOriginal(definition);
            if (original.HasValue && controller.IsModified(definition))
                text += $"  ·  file value {Format(definition.ToDisplay(original.Value))}{unit}";

            text += $"\n{definition.BlockKey} › {definition.EntryKey}" +
                    (definition.ValueIndex > 0 ? $" [{definition.ValueIndex}]" : "");
            if (!string.IsNullOrEmpty(definition.Notes)) text += "\n" + definition.Notes;

            _info.text = text;
        }

        private static string Format(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
