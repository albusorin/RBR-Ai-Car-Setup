using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RbrSetup.Core.Editing;
using RbrSetup.Core.Parameters;
using UnityEngine;
using UnityEngine.UIElements;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.App
{
    /// <summary>
    /// The differences list shown while comparing: one collapsible group per tab, and per parameter
    /// A (the open setup), B, and B − A in display units. "Take" copies B's value into A, as an undo
    /// step; parameters only one file has can't be taken, because saving never adds keys.
    /// Clicking a name opens that parameter's tab in the setup panel.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ComparePanel : MonoBehaviour
    {
        private const float MinRebuildInterval = 0.1f; // seconds; keeps slider drags smooth

        [SerializeField] private CompareController compare;
        [SerializeField] private GhostCar ghost;
        [SerializeField] private SetupPanel setupPanel;
        [SerializeField] private OrbitCamera orbitCamera;

        private readonly Dictionary<ParameterGroup, bool> _groupOpen = new Dictionary<ParameterGroup, bool>();
        private UIDocument _document;
        private VisualElement _panel;
        private Label _nameA;
        private Label _nameB;
        private VisualElement _swatchB;
        private Label _status;
        private Button _ghostButton;
        private Button _placementButton;
        private Button _takeAllButton;
        private Toggle _showMissing;
        private ScrollView _list;
        private bool _dirty;
        private float _lastBuild = -1f;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            _panel = _document.rootVisualElement.Q<VisualElement>("compare-panel");
            if (_panel == null || compare == null)
            {
                Debug.LogError("ComparePanel: needs 'compare-panel' in MainView.uxml and a CompareController.", this);
                enabled = false;
                return;
            }

            _nameA = _panel.Q<Label>("compare-name-a");
            _nameB = _panel.Q<Label>("compare-name-b");
            _swatchB = _panel.Q<VisualElement>("compare-swatch-b");
            _status = _panel.Q<Label>("compare-status");
            _ghostButton = _panel.Q<Button>("compare-ghost");
            _placementButton = _panel.Q<Button>("compare-placement");
            _takeAllButton = _panel.Q<Button>("compare-take-all");
            _showMissing = _panel.Q<Toggle>("compare-show-missing");
            _list = _panel.Q<ScrollView>("compare-list");
            _list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;

            _panel.Q<Button>("compare-close").clicked += compare.Clear;
            _ghostButton.clicked += ToggleGhost;
            _placementButton.clicked += TogglePlacement;
            _takeAllButton.clicked += TakeAll;
            _showMissing.RegisterValueChangedCallback(OnShowMissingChanged);
            _panel.RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);

            compare.Changed += OnCompareChanged;
            compare.DifferencesChanged += MarkDirty;
            if (ghost != null) ghost.StateChanged += RefreshButtons;

            OnCompareChanged();
        }

        private void OnDisable()
        {
            if (_panel == null || compare == null) return;

            _panel.Q<Button>("compare-close").clicked -= compare.Clear;
            _ghostButton.clicked -= ToggleGhost;
            _placementButton.clicked -= TogglePlacement;
            _takeAllButton.clicked -= TakeAll;
            _showMissing.UnregisterValueChangedCallback(OnShowMissingChanged);
            _panel.UnregisterCallback<GeometryChangedEvent>(OnGeometryChanged);

            compare.Changed -= OnCompareChanged;
            compare.DifferencesChanged -= MarkDirty;
            if (ghost != null) ghost.StateChanged -= RefreshButtons;
            if (orbitCamera != null) orbitCamera.SetRightInset(this, 0f);
        }

        private void Update()
        {
            if (_dirty && Time.unscaledTime - _lastBuild >= MinRebuildInterval) Rebuild();
        }

        // ------------------------------------------------------------------ events

        private void OnCompareChanged()
        {
            bool open = compare.IsActive;
            _panel.EnableInClassList("compare-panel--open", open);
            if (!open && orbitCamera != null) orbitCamera.SetRightInset(this, 0f);

            var main = compare.Main;
            _nameA.text = main != null && main.HasSetup ? main.DisplayName + (main.IsDirty ? "  (with unsaved edits)" : "") : "";
            _nameB.text = compare.Label;
            if (ghost != null && _swatchB != null) _swatchB.style.backgroundColor = ghost.Tint;

            RefreshButtons();
            Rebuild();
        }

        private void MarkDirty() => _dirty = true;

        private void OnShowMissingChanged(ChangeEvent<bool> _) => Rebuild();

        private void OnGeometryChanged(GeometryChangedEvent _)
        {
            if (orbitCamera == null || !compare.IsActive) return;
            float screenWidth = _document.rootVisualElement.worldBound.width;
            if (screenWidth > 0f)
                orbitCamera.SetRightInset(this, (screenWidth - _panel.worldBound.xMin) / screenWidth);
        }

        private void ToggleGhost()
        {
            if (ghost != null) ghost.ShowGhost = !ghost.ShowGhost;
        }

        private void TogglePlacement()
        {
            if (ghost == null) return;
            ghost.Placement = ghost.Placement == GhostPlacement.Overlay ? GhostPlacement.SideBySide : GhostPlacement.Overlay;
        }

        private void RefreshButtons()
        {
            bool hasGhost = ghost != null;
            _ghostButton.SetEnabled(hasGhost);
            _placementButton.SetEnabled(hasGhost && ghost.ShowGhost);
            _ghostButton.EnableInClassList("toolbar__button--active", hasGhost && ghost.ShowGhost);
            _placementButton.EnableInClassList("toolbar__button--active", hasGhost && ghost.Placement == GhostPlacement.SideBySide);
        }

        private void TakeAll()
        {
            var takeable = compare.Differences(includeMissing: false).Select(d => d.Definition).ToList();
            compare.TakeFromB(takeable, $"Take all from {compare.Label}");
        }

        // ------------------------------------------------------------------ list

        private void Rebuild()
        {
            _dirty = false;
            _lastBuild = Time.unscaledTime;
            if (!compare.IsActive || compare.Main == null || !compare.Main.HasSetup)
            {
                _list.Clear();
                return;
            }

            var main = compare.Main;
            _nameA.text = main.DisplayName + (main.IsDirty ? "  (with unsaved edits)" : "");

            var all = compare.Differences(includeMissing: true);
            var changed = all.Where(d => d.Kind == DifferenceKind.Changed).ToList();
            int missing = all.Count - changed.Count;
            IReadOnlyList<ParameterDifference> shown = _showMissing.value ? all : changed;

            _status.text = StatusText(changed.Count, missing);
            _takeAllButton.SetEnabled(changed.Count > 0);
            _showMissing.style.display = missing > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            var offset = _list.scrollOffset;
            _list.Clear();

            if (shown.Count == 0)
            {
                var empty = new Label(changed.Count == 0 && missing == 0
                    ? "No differences: the setups are identical."
                    : "No differences in the parameters both files have.");
                empty.AddToClassList("tab-content__message");
                _list.Add(empty);
                return;
            }

            foreach (var group in shown.GroupBy(d => d.Definition.Group))
                _list.Add(BuildGroup(group.Key, group.ToList()));

            _list.schedule.Execute(() => _list.scrollOffset = offset);
        }

        private static string StatusText(int changed, int missing)
        {
            string text = changed == 1 ? "1 difference" : $"{changed} differences";
            if (missing > 0) text += $"  ·  {missing} parameters only one file has (a different car?)";
            return text;
        }

        private VisualElement BuildGroup(ParameterGroup group, List<ParameterDifference> differences)
        {
            if (!_groupOpen.TryGetValue(group, out bool open)) open = differences.Count <= 40;

            var foldout = new Foldout { text = $"{group}  ({differences.Count})", value = open };
            foldout.AddToClassList("param-section");
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) _groupOpen[group] = evt.newValue;
            });

            foldout.Add(HeaderRow(group, differences));
            if (group == ParameterGroup.Brakes) AddBrakeBiasRow(foldout);
            foreach (var difference in differences) foldout.Add(DifferenceRow(difference));
            return foldout;
        }

        private VisualElement HeaderRow(ParameterGroup group, List<ParameterDifference> differences)
        {
            var row = new VisualElement();
            row.AddToClassList("diff-row");
            row.AddToClassList("diff-row--header");
            row.Add(Cell("", "name"));
            row.Add(Cell("A", "value"));
            row.Add(Cell("B", "value"));
            row.Add(Cell("B − A", "delta"));

            var takeable = differences.Where(d => d.Kind == DifferenceKind.Changed).Select(d => d.Definition).ToList();
            var take = new Button(() => compare.TakeFromB(takeable, $"Take {group} from {compare.Label}")) { text = "Take all" };
            take.AddToClassList("diff-row__take");
            take.SetEnabled(takeable.Count > 0);
            row.Add(take);
            return row;
        }

        private VisualElement DifferenceRow(ParameterDifference difference)
        {
            var definition = difference.Definition;
            string format = ValueEditor.FormatFor(definition.Step, definition.Kind == ValueKind.Integer);
            string unit = definition.Unit.Symbol;

            var row = new VisualElement();
            row.AddToClassList("diff-row");
            row.EnableInClassList("diff-row--missing", difference.Kind != DifferenceKind.Changed);

            var name = Cell(definition.FullName, "name");
            name.tooltip = $"{definition.BlockKey} › {definition.EntryKey}" +
                           (definition.ValueIndex > 0 ? $" [{definition.ValueIndex}]" : "") + ". Click to open its tab.";
            name.RegisterCallback<ClickEvent>(_ => setupPanel?.ShowTab(definition.Group));
            row.Add(name);

            row.Add(Cell(Format(difference.DisplayA, format), "value"));
            row.Add(Cell(Format(difference.DisplayB, format), "value"));

            string delta;
            switch (difference.Kind)
            {
                case DifferenceKind.OnlyInA: delta = "only in A"; break;
                case DifferenceKind.OnlyInB: delta = "only in B"; break;
                default: delta = FormatSigned(difference.DisplayDelta.Value, format) + (unit.Length > 0 ? " " + unit : ""); break;
            }
            row.Add(Cell(delta, "delta"));

            var take = new Button(() => compare.TakeFromB(new[] { definition }, "Take " + definition.FullName)) { text = "Take" };
            take.AddToClassList("diff-row__take");
            take.SetEnabled(difference.Kind == DifferenceKind.Changed);
            take.tooltip = difference.Kind == DifferenceKind.Changed
                ? "Use B's value in the open setup (undoable)."
                : "Can't take: saving only changes values the open file already has.";
            row.Add(take);
            return row;
        }

        /// <summary>Brake bias is derived from the two pressures, so it gets its own row when it differs.</summary>
        private void AddBrakeBiasRow(VisualElement parent)
        {
            double? a = compare.Main.Setup.Brakes.FrontBias;
            double? b = compare.Setup.Brakes.FrontBias;
            if (!a.HasValue || !b.HasValue || Math.Abs(a.Value - b.Value) < 0.0005) return;

            var row = new VisualElement();
            row.AddToClassList("diff-row");
            row.AddToClassList("diff-row--derived");
            var name = Cell("Front bias (derived)", "name");
            name.tooltip = "Front share of the total brake pressure. Take copies both pressures.";
            row.Add(name);
            row.Add(Cell(Format(a * 100, "0.#") + "%", "value"));
            row.Add(Cell(Format(b * 100, "0.#") + "%", "value"));
            row.Add(Cell(FormatSigned((b.Value - a.Value) * 100, "0.#") + " %", "delta"));

            var pressures = new[]
            {
                ParameterCatalog.Get(K.Drive, K.MaxBrakePressureFront),
                ParameterCatalog.Get(K.Drive, K.MaxBrakePressureRear)
            };
            var take = new Button(() => compare.TakeFromB(pressures, "Take front brake bias")) { text = "Take" };
            take.AddToClassList("diff-row__take");
            row.Add(take);
            parent.Add(row);
        }

        private static Label Cell(string text, string kind)
        {
            var label = new Label(text);
            label.AddToClassList("diff-row__cell");
            label.AddToClassList("diff-row__cell--" + kind);
            return label;
        }

        private static string Format(double? value, string format) =>
            value.HasValue ? value.Value.ToString(format, CultureInfo.InvariantCulture) : "—";

        private static string FormatSigned(double value, string format) =>
            value.ToString("+" + format + ";-" + format + ";0", CultureInfo.InvariantCulture);
    }
}
