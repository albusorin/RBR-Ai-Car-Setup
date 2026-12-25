using System.Globalization;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEngine;
using UnityEngine.UIElements;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.App
{
    /// <summary>
    /// Small read-only gauges in the bottom-left corner of the 3D view:
    /// <list type="bullet">
    /// <item>Brake bias: front/rear split of brake pressure.</item>
    /// <item>Front, center and rear diff: max locking torque, plus a mini chart of the lock (0-100%)
    ///   against throttle (orange) and brake (blue) pedal position (0-100%). The center card also
    ///   shows the handbrake release.</item>
    /// </list>
    /// A card is hidden when the setup file lacks its values (e.g. a two-wheel-drive car).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SetupGauges : MonoBehaviour
    {
        private static readonly Color ThrottleColor = new Color(0.91f, 0.45f, 0.12f);
        private static readonly Color BrakeColor = new Color(0.30f, 0.60f, 0.95f);

        [SerializeField] private SetupController controller;

        private VisualElement _container;
        private VisualElement _brakeCard;
        private BalanceBar _brakeBar;
        private Label _brakeValue;
        private readonly DiffCard[] _diffs = new DiffCard[3];

        private sealed class DiffCard
        {
            public DiffMapKind Map;
            public string TorqueKey;
            public VisualElement Card;
            public Label Torque;
            public LineChart Chart;
            public Label Extra;
        }

        private void OnEnable()
        {
            _container = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("gauges");
            if (_container == null)
            {
                Debug.LogError("SetupGauges: MainView.uxml has no element named 'gauges'.", this);
                enabled = false;
                return;
            }

            Build();
            if (controller != null)
            {
                controller.SetupLoaded += OnSetupLoaded;
                controller.ParameterChanged += OnParameterChanged;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.SetupLoaded -= OnSetupLoaded;
                controller.ParameterChanged -= OnParameterChanged;
            }
            _container?.Clear();
        }

        private void OnSetupLoaded(SetupController _) => Refresh();

        private void OnParameterChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            // Brake pressures, diff torques and the diff maps live in Drive and VehicleControlUnit.
            if (definition.BlockKey == K.Drive || definition.BlockKey == K.VehicleControlUnit) Refresh();
        }

        // ------------------------------------------------------------------ layout

        private void Build()
        {
            _container.Clear();

            _brakeCard = Card("BRAKE BIAS");
            _brakeBar = new BalanceBar { FrontColor = ThrottleColor, RearColor = BrakeColor, pickingMode = PickingMode.Ignore };
            _brakeCard.Add(_brakeBar);
            _brakeValue = SmallLabel("gauge__value");
            _brakeCard.Add(_brakeValue);
            _container.Add(_brakeCard);

            _diffs[0] = BuildDiff("FRONT DIFF", DiffMapKind.Front, K.FrontDiffMaxTorque);
            _diffs[1] = BuildDiff("CENTER DIFF", DiffMapKind.Center, K.CenterDiffMaxTorque);
            _diffs[2] = BuildDiff("REAR DIFF", DiffMapKind.Rear, K.RearDiffMaxTorque);
        }

        private DiffCard BuildDiff(string title, DiffMapKind map, string torqueKey)
        {
            var card = Card(title);
            var diff = new DiffCard { Map = map, TorqueKey = torqueKey, Card = card };

            diff.Torque = SmallLabel("gauge__value");
            card.Add(diff.Torque);

            diff.Chart = new LineChart { XDivisions = 2, YDivisions = 2, pickingMode = PickingMode.Ignore };
            diff.Chart.AddToClassList("gauge__chart");
            card.Add(diff.Chart);

            var legend = new VisualElement { pickingMode = PickingMode.Ignore };
            legend.AddToClassList("gauge__legend");
            var throttle = SmallLabel("gauge__legend-item");
            throttle.text = "throttle";
            throttle.style.color = ThrottleColor;
            var brake = SmallLabel("gauge__legend-item");
            brake.text = "brake";
            brake.style.color = BrakeColor;
            legend.Add(throttle);
            legend.Add(brake);
            card.Add(legend);

            diff.Extra = SmallLabel("gauge__extra");
            card.Add(diff.Extra);

            _container.Add(card);
            return diff;
        }

        private static VisualElement Card(string title)
        {
            var card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.AddToClassList("gauge");
            var heading = SmallLabel("gauge__title");
            heading.text = title;
            card.Add(heading);
            return card;
        }

        private static Label SmallLabel(string className)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        // ------------------------------------------------------------------ values

        private void Refresh()
        {
            var setup = controller != null ? controller.Setup : null;
            _container.style.display = setup != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (setup == null) return;

            double? bias = setup.Brakes.FrontBias;
            Show(_brakeCard, bias.HasValue);
            if (bias.HasValue)
            {
                _brakeBar.Fraction = (float)bias.Value;
                _brakeValue.text = $"{Percent(bias.Value)} front  ·  {Percent(1 - bias.Value)} rear";
            }

            foreach (var diff in _diffs) RefreshDiff(setup, diff);
        }

        private static void RefreshDiff(CarSetup setup, DiffCard diff)
        {
            double? torque = setup.Get(ParameterCatalog.Get(K.Drive, diff.TorqueKey));
            Show(diff.Card, torque.HasValue);
            if (!torque.HasValue) return;

            diff.Torque.text = torque.Value.ToString("0", CultureInfo.InvariantCulture) + " N·m max lock";

            var map = setup.Differential.Map(diff.Map);
            var throttle = new LineChart.Series { Color = ThrottleColor, Width = 2f };
            var brake = new LineChart.Series { Color = BrakeColor, Width = 2f };
            for (int i = 0; i < map.PointCount; i++)
            {
                float pedal = i * 100f / (map.PointCount - 1);
                double? t = map.GetThrottleLock(i);
                double? b = map.GetBrakeLock(i);
                if (t.HasValue) throttle.Points.Add(new Vector2(pedal, (float)(t.Value * 100)));
                if (b.HasValue) brake.Points.Add(new Vector2(pedal, (float)(b.Value * 100)));
            }
            diff.Chart.SetData(new[] { brake, throttle }, new Rect(0, 0, 100, 100));

            if (diff.Map == DiffMapKind.Center)
            {
                double? release = setup.Differential.CenterHandbrakeRelease;
                diff.Extra.text = release.HasValue ? "handbrake release " + Percent(release.Value) : "";
            }
            Show(diff.Extra, !string.IsNullOrEmpty(diff.Extra.text));
        }

        private static void Show(VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        private static string Percent(double fraction) =>
            (fraction * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    }
}
