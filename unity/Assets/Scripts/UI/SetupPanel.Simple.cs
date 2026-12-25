using System.Collections.Generic;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Simple;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// Simple mode: instead of the six tabs of raw parameters, one short list of combined controls
    /// from SimpleCatalog (one knob per axle, damper firmness, brake bias and force...). Left and
    /// right are always set together. Everything not listed stays exactly as it is in the file.
    /// </summary>
    public sealed partial class SetupPanel
    {
        private const string ActiveModeClass = "mode-switch__button--active";

        private readonly List<SimpleRow> _simpleRows = new List<SimpleRow>();
        private bool _showingSimple;
        private Vector2 _simpleScroll;

        private sealed class SimpleRow
        {
            public SimpleControl Control;
            public ValueEditor Editor;
            public VisualElement Row;
            public Label Uneven;
        }

        // ------------------------------------------------------------------ mode

        private void SwitchToSimple() => SetSimpleMode(true, rebuild: true);

        private void SwitchToAdvanced() => SetSimpleMode(false, rebuild: true);

        private void SetSimpleMode(bool simple, bool rebuild)
        {
            if (_simpleMode == simple) return;

            _simpleMode = simple;
            if (controller != null) controller.SimpleMode = simple;
            ApplyModeChrome();
            if (rebuild) RebuildContent();
            UpdateHeader();
        }

        /// <summary>Shows the tab bar and the link toggle only in Advanced mode, and highlights the mode button.</summary>
        private void ApplyModeChrome()
        {
            var advancedOnly = _simpleMode ? DisplayStyle.None : DisplayStyle.Flex;
            if (_tabBar != null) _tabBar.style.display = advancedOnly;
            if (_options != null) _options.style.display = advancedOnly;

            _modeSimpleButton?.EnableInClassList(ActiveModeClass, _simpleMode);
            _modeAdvancedButton?.EnableInClassList(ActiveModeClass, !_simpleMode);
        }

        // ------------------------------------------------------------------ content

        private void BuildSimpleContent()
        {
            if (_content == null) return;

            // Keep each mode's scroll position when switching between them.
            if (_showingSimple) _simpleScroll = _content.scrollOffset;
            else _scrollOffsets[_activeTab] = _content.scrollOffset;
            _showingSimple = true;

            _content.Clear();
            _bindings.Clear();
            _simpleRows.Clear();
            _biasEditor = null;

            if (controller == null || !controller.HasSetup)
            {
                AddMessage("No setup is open.");
                return;
            }

            var setup = controller.Setup;
            var available = SimpleCatalog.All.Where(c => c.IsAvailable(setup)).ToList();
            if (available.Count == 0)
            {
                AddMessage("None of the simple settings are in this file. Switch to Advanced to see its parameters.");
                return;
            }

            foreach (string section in available.Select(c => c.Section).Distinct())
            {
                var body = AddSimpleSection(section);
                foreach (var control in available.Where(c => c.Section == section)) body.Add(CreateSimpleRow(control));
            }

            AddSimpleFooter(setup.PresentParameters.Count());

            var offset = _simpleScroll;
            _content.schedule.Execute(() => _content.scrollOffset = offset);
        }

        private VisualElement AddSimpleSection(string title)
        {
            string key = "Simple/" + title;
            if (!_sectionOpen.TryGetValue(key, out bool open)) open = true;

            var foldout = new Foldout { text = title, value = open };
            foldout.AddToClassList("param-section");
            foldout.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == foldout) _sectionOpen[key] = evt.newValue;
            });
            _content.Add(foldout);
            return foldout;
        }

        private VisualElement CreateSimpleRow(SimpleControl control)
        {
            var row = new VisualElement();
            row.AddToClassList("param-row");
            row.AddToClassList("simple-row");

            var label = new Label(control.Name);
            label.AddToClassList("param-row__label");
            label.AddToClassList("simple-row__label");
            label.RegisterCallback<ClickEvent>(evt => ResetSimpleOnDoubleClick(evt, control));
            row.Add(label);

            // Shown when left and right (or the parameters behind the knob) don't match.
            var uneven = new Label("L≠R");
            uneven.AddToClassList("simple-row__uneven");
            uneven.tooltip = "The two sides differ in the file. Showing their average; changing the value sets both sides to it.";
            row.Add(uneven);

            var editor = new ValueEditor(control.Min, control.Max, control.Step, control.IsInteger,
                value => controller.SetSimple(control, value) ?? value);
            row.Add(editor);

            var unit = new Label(control.Unit);
            unit.AddToClassList("param-row__unit");
            row.Add(unit);

            row.RegisterCallback<PointerEnterEvent>(_ => ShowSimpleInfo(control));
            row.RegisterCallback<PointerLeaveEvent>(_ => _info.text = DefaultInfo);

            var simpleRow = new SimpleRow { Control = control, Editor = editor, Row = row, Uneven = uneven };
            _simpleRows.Add(simpleRow);
            RefreshSimpleRow(simpleRow);
            return row;
        }

        private void AddSimpleFooter(int parameterCount)
        {
            var footer = new VisualElement();
            footer.AddToClassList("simple-footer");

            var text = new Label($"Simple mode shows the {_simpleRows.Count} most-used settings. Diff maps, top mounts, " +
                                 $"helper springs and gear IDs are in Advanced mode, with all {parameterCount} parameters of this file.");
            text.AddToClassList("simple-footer__text");
            footer.Add(text);

            var button = new Button(SwitchToAdvanced) { text = "Show all parameters" };
            button.AddToClassList("panel-button");
            footer.Add(button);

            _content.Add(footer);
        }

        // ------------------------------------------------------------------ refresh, reset, info

        private void RefreshSimpleRows()
        {
            foreach (var row in _simpleRows) RefreshSimpleRow(row);
        }

        private void RefreshSimpleRow(SimpleRow row)
        {
            var setup = controller.Setup;
            var control = row.Control;

            row.Editor.SetValue(control.GetDisplay(setup));
            row.Uneven.style.display = control.IsUneven(setup) ? DisplayStyle.Flex : DisplayStyle.None;

            var present = control.Targets.Where(setup.IsPresent).ToList();
            row.Row.EnableInClassList(ModifiedClass, present.Any(controller.IsModified));
            row.Row.EnableInClassList(WarningClass, present.Any(d => !d.IsInRange(setup.Get(d).Value)));
        }

        /// <summary>Double-click resets every parameter behind the control to its file value, as one undo step.</summary>
        private void ResetSimpleOnDoubleClick(ClickEvent evt, SimpleControl control)
        {
            if (evt.clickCount != 2) return;
            var modified = control.Targets.Where(d => controller.Setup.IsPresent(d) && controller.IsModified(d)).ToArray();
            if (modified.Length > 0) controller.ResetToOriginal(modified);
        }

        private void ShowSimpleInfo(SimpleControl control)
        {
            string unit = string.IsNullOrEmpty(control.Unit) ? "" : " " + control.Unit;
            string range = $"{Format(control.Min)} to {Format(control.Max)}{unit}";
            string changes = string.Join(", ", control.Targets.Where(controller.Setup.IsPresent).Select(Describe));

            _info.text = $"{control.Name}  ·  {range}\n{control.Notes}\nChanges: {changes}";
        }

        /// <summary>"SpringDamperLF › SpringStiffness".</summary>
        private static string Describe(ParameterDefinition definition) => $"{definition.BlockKey} › {definition.EntryKey}";
    }
}
