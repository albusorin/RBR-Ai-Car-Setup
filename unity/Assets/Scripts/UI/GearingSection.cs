using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RbrSetup.Core.Gearing;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.App
{
    /// <summary>
    /// Adds a "Speed per gear" section to the Gearbox tab:
    /// <list type="bullet">
    /// <item>a table to enter the ratio behind each ratio ID the setup uses (setups only store IDs),</item>
    /// <item>tyre radius, redline and which slot is 1st gear,</item>
    /// <item>a speed-vs-rpm chart with the shift sawtooth, and a per-gear results table.</item>
    /// </list>
    /// Ratios are saved per car profile (the setup's folder name) in gear_ratios.json.
    /// </summary>
    public sealed class GearingSection : MonoBehaviour
    {
        private static readonly Color[] GearColors =
        {
            new Color(0.30f, 0.60f, 0.95f), new Color(0.35f, 0.80f, 0.55f), new Color(0.95f, 0.80f, 0.25f),
            new Color(0.95f, 0.55f, 0.20f), new Color(0.90f, 0.30f, 0.30f), new Color(0.75f, 0.45f, 0.90f),
            new Color(0.60f, 0.85f, 0.95f), new Color(0.85f, 0.85f, 0.85f)
        };

        // Typical close-ratio 6-speed rally gearbox; only offered as a clearly labelled starting point.
        private static readonly double[] ExampleGearRatios = { 3.15, 2.30, 1.80, 1.45, 1.21, 1.03 };
        private const double ExampleFinalDrive = 4.10;
        private const double ExampleDropGear = 1.0;

        [SerializeField] private SetupController controller;
        [SerializeField] private SetupPanel panel;

        private GearRatioStore _store;
        private VisualElement _body;
        private LineChart _chart;
        private VisualElement _results;
        private Label _status;

        private void OnEnable()
        {
            _store = _store ?? GearRatioStore.Load();
            if (panel != null) panel.TabBuilt += OnTabBuilt;
            if (controller != null) controller.ParameterChanged += OnParameterChanged;
        }

        private void OnDisable()
        {
            if (panel != null) panel.TabBuilt -= OnTabBuilt;
            if (controller != null) controller.ParameterChanged -= OnParameterChanged;
            _body = null;
        }

        private GearProfile Profile => _store.GetOrCreate(GearRatioStore.ProfileNameFor(
            controller.IsBundledSample ? null : controller.CurrentPath));

        // ------------------------------------------------------------------ events

        private void OnTabBuilt(ParameterGroup group, VisualElement content)
        {
            _body = null;
            if (group != ParameterGroup.Gearbox || controller == null || !controller.HasSetup) return;

            _body = panel.AddCustomSection(ParameterGroup.Gearbox, "Speed per gear");
            Fill();
        }

        private void OnParameterChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            bool isGearing = definition.BlockKey == K.Drive &&
                             (definition.EntryKey.StartsWith("GearId", StringComparison.Ordinal) ||
                              definition.EntryKey == K.FinalDriveId || definition.EntryKey == K.DropGearId);
            if (isGearing && _body?.panel != null) Fill(); // the IDs shown in the ratio table changed
        }

        // ------------------------------------------------------------------ layout

        private void Fill()
        {
            _body.Clear();
            var profile = Profile;
            var resolution = Resolve(profile);

            AddNote($"Setups only store ratio IDs. Enter the ratio each ID stands for in this car's physics files. " +
                    $"These are shared by all setups in the folder “{profile.name}”.");

            AddNumberRow("Tyre radius", "mm", profile.tyreRadius * 1000.0, "0.#",
                v => v > 100 && v < 600, v => profile.tyreRadius = (float)(v / 1000.0));
            AddNumberRow("Redline", "rpm", profile.redlineRpm, "0",
                v => v >= 1000 && v <= 20000, v => profile.redlineRpm = (float)v);
            AddNumberRow("1st gear is slot", "", profile.firstForwardSlot, "0",
                v => v >= 0 && v < K.GearSlotCount && Math.Abs(v - Math.Round(v)) < 1e-9,
                v => profile.firstForwardSlot = (int)Math.Round(v), rebuild: true);

            AddHeading("Ratios");
            foreach (var gear in resolution.Gears) AddRatioRow(gear);
            if (resolution.FinalDrive != null) AddRatioRow(resolution.FinalDrive);
            if (resolution.DropGear != null) AddRatioRow(resolution.DropGear);

            var fill = new Button(() =>
            {
                FillExamples(profile, Resolve(profile));
                Fill();
                _status.text = "Example ratios filled in for empty IDs. Replace them with your car's real ratios.";
            }) { text = "Fill empty ratios with example values" };
            fill.AddToClassList("panel-button");
            fill.AddToClassList("gearing__button");
            _body.Add(fill);

            _status = new Label();
            _status.AddToClassList("gearing__status");
            _body.Add(_status);

            _chart = new LineChart
            {
                ShowAxisLabels = true,
                XDivisions = 5,
                YDivisions = 4,
                XFormat = v => (v / 1000f).ToString("0.#", CultureInfo.InvariantCulture) + "k",
                YFormat = v => v.ToString("0", CultureInfo.InvariantCulture)
            };
            _chart.AddToClassList("gearing__chart");
            _body.Add(_chart);

            _results = new VisualElement();
            _results.AddToClassList("gearing__results");
            _body.Add(_results);

            UpdateChart();
        }

        private void AddNote(string text)
        {
            var note = new Label(text);
            note.AddToClassList("gearing__note");
            _body.Add(note);
        }

        private void AddHeading(string text)
        {
            var heading = new Label(text);
            heading.AddToClassList("gearing__heading");
            _body.Add(heading);
        }

        private void AddNumberRow(string label, string unit, double value, string format,
                                  Func<double, bool> isValid, Action<double> apply, bool rebuild = false)
        {
            var field = AddFieldRow(label, unit, value.ToString(format, CultureInfo.InvariantCulture));
            field.RegisterValueChangedCallback(evt =>
            {
                if (TryParse(evt.newValue, out double parsed) && isValid(parsed))
                {
                    apply(parsed);
                    _store.Save();
                    if (rebuild) Fill();
                    else UpdateChart();
                }
                else
                {
                    field.SetValueWithoutNotify(evt.previousValue);
                    _status.text = $"{label}: \"{evt.newValue}\" is not a valid value.";
                }
            });
        }

        private void AddRatioRow(ResolvedRatio ratio)
        {
            string label = ratio.Slot.HasValue ? $"{ratio.Name}  (slot {ratio.Slot}, ID {ratio.Id})" : $"{ratio.Name}  (ID {ratio.Id})";
            string text = ratio.Ratio?.ToString("0.###", CultureInfo.InvariantCulture) ?? "";
            var field = AddFieldRow(label, ":1", text);
            field.EnableInClassList("gearing__field--missing", !ratio.Ratio.HasValue && (ratio.IsForward || !ratio.Slot.HasValue));

            field.RegisterValueChangedCallback(evt =>
            {
                string typed = evt.newValue?.Trim() ?? "";
                if (typed.Length == 0)
                {
                    Profile.SetRatio(ratio.Kind, ratio.Id, null);
                }
                else if (TryParse(typed, out double parsed) && parsed > 0)
                {
                    Profile.SetRatio(ratio.Kind, ratio.Id, parsed);
                }
                else
                {
                    field.SetValueWithoutNotify(evt.previousValue);
                    _status.text = $"\"{typed}\" is not a ratio. Use a positive number such as 3.15.";
                    return;
                }

                field.EnableInClassList("gearing__field--missing", typed.Length == 0);
                _store.Save();
                UpdateChart();
            });
        }

        private TextField AddFieldRow(string label, string unit, string value)
        {
            var row = new VisualElement();
            row.AddToClassList("param-row");

            var name = new Label(label);
            name.AddToClassList("param-row__label");
            name.AddToClassList("gearing__label");
            row.Add(name);

            var field = new TextField { isDelayed = true, value = value };
            field.AddToClassList("value-editor__field");
            field.AddToClassList("gearing__field");
            row.Add(field);

            var unitLabel = new Label(unit);
            unitLabel.AddToClassList("param-row__unit");
            row.Add(unitLabel);

            _body.Add(row);
            return field;
        }

        // ------------------------------------------------------------------ chart

        private void UpdateChart()
        {
            if (_chart == null) return;

            var profile = Profile;
            var resolution = Resolve(profile);
            _results.Clear();

            if (!resolution.IsComplete)
            {
                _chart.style.display = DisplayStyle.None;
                var missing = resolution.Missing.Select(r => $"{r.Name} (ID {r.Id})").ToList();
                _status.text = missing.Count > 0
                    ? "Enter the ratios for " + string.Join(", ", missing) + " to see the chart."
                    : "This setup has no forward gears or final drive to chart.";
                return;
            }

            var input = resolution.ToInput(profile.tyreRadius, profile.redlineRpm);
            var results = GearingCalculator.Calculate(input);
            _chart.style.display = DisplayStyle.Flex;
            _status.text = "";

            float redline = (float)input.RedlineRpm;
            var series = new List<LineChart.Series>();
            for (int i = 0; i < results.Count; i++)
            {
                var gear = results[i];
                var color = GearColors[i % GearColors.Length];
                float top = (float)gear.SpeedAtRedlineKmh;

                // Whole gear, faint: speed rises linearly with rpm.
                series.Add(Line(new Color(color.r, color.g, color.b, 0.28f), 1f, Vector2.zero, new Vector2(redline, top)));

                // The part of the gear you use when shifting at the redline.
                float startRpm = i == 0 ? 0f : (float)results[i - 1].RpmAfterUpshift.Value;
                float startSpeed = (float)GearingCalculator.SpeedKmh(startRpm, gear.TotalRatio, input.TyreRadius);
                series.Add(Line(color, 3f, new Vector2(startRpm, startSpeed), new Vector2(redline, top)));

                // The rpm drop at the shift into the next gear (same road speed).
                if (gear.RpmAfterUpshift.HasValue)
                    series.Add(Line(new Color(1f, 1f, 1f, 0.35f), 1f, new Vector2(redline, top), new Vector2((float)gear.RpmAfterUpshift.Value, top)));
            }

            float maxSpeed = (float)results.Max(r => r.SpeedAtRedlineKmh);
            float yMax = Mathf.Max(50f, Mathf.Ceil(maxSpeed / 50f) * 50f);
            _chart.SetData(series, new Rect(0f, 0f, redline, yMax));

            AddResultsHeader();
            for (int i = 0; i < results.Count; i++) AddResultRow(results[i], GearColors[i % GearColors.Length]);
        }

        private static LineChart.Series Line(Color color, float width, Vector2 from, Vector2 to)
        {
            var series = new LineChart.Series { Color = color, Width = width };
            series.Points.Add(from);
            series.Points.Add(to);
            return series;
        }

        private void AddResultsHeader() =>
            _results.Add(ResultRow(null, "Gear", "Ratio", "Total", "Top speed", "After upshift", isHeader: true));

        private void AddResultRow(GearResult result, Color color)
        {
            string ratio = result.Ratio.ToString("0.###", CultureInfo.InvariantCulture);
            string total = result.TotalRatio.ToString("0.##", CultureInfo.InvariantCulture);
            string speed = result.SpeedAtRedlineKmh.ToString("0", CultureInfo.InvariantCulture) + " km/h";
            string drop = result.RpmAfterUpshift.HasValue
                ? result.RpmAfterUpshift.Value.ToString("0", CultureInfo.InvariantCulture) + " rpm"
                : "—";
            _results.Add(ResultRow(color, result.Name, ratio, total, speed, drop, isHeader: false));
        }

        private static VisualElement ResultRow(Color? swatch, string gear, string ratio, string total, string speed, string drop, bool isHeader)
        {
            var row = new VisualElement();
            row.AddToClassList("gear-result");
            if (isHeader) row.AddToClassList("gear-result--header");

            var dot = new VisualElement();
            dot.AddToClassList("gear-result__swatch");
            if (swatch.HasValue) dot.style.backgroundColor = swatch.Value;
            row.Add(dot);

            foreach (var (text, cell) in new[] { (gear, "gear"), (ratio, "ratio"), (total, "total"), (speed, "speed"), (drop, "drop") })
            {
                var label = new Label(text);
                label.AddToClassList("gear-result__cell");
                label.AddToClassList("gear-result__cell--" + cell);
                row.Add(label);
            }
            return row;
        }

        // ------------------------------------------------------------------ helpers

        private GearingResolution Resolve(GearProfile profile) =>
            SetupGearing.Resolve(controller.Setup, profile.ToTable(), profile.firstForwardSlot);

        private void FillExamples(GearProfile profile, GearingResolution resolution)
        {
            var table = profile.ToTable();
            var forward = resolution.Gears.Where(g => g.IsForward).ToList();
            for (int i = 0; i < forward.Count && i < ExampleGearRatios.Length; i++)
            {
                if (!table.Get(RatioKind.Gear, forward[i].Id).HasValue)
                    profile.SetRatio(RatioKind.Gear, forward[i].Id, ExampleGearRatios[i]);
            }
            if (resolution.FinalDrive != null && !resolution.FinalDrive.Ratio.HasValue)
                profile.SetRatio(RatioKind.FinalDrive, resolution.FinalDrive.Id, ExampleFinalDrive);
            if (resolution.DropGear != null && !resolution.DropGear.Ratio.HasValue)
                profile.SetRatio(RatioKind.DropGear, resolution.DropGear.Id, ExampleDropGear);
            _store.Save();
        }

        /// <summary>Accepts a dot or a comma as the decimal separator.</summary>
        private static bool TryParse(string text, out double value) =>
            double.TryParse((text ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
