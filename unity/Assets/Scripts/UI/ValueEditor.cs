using System;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// A slider and a number field editing the same value, in display units.
    /// The slider snaps to the step; the field accepts any value (the model clamps it).
    /// Every edit goes through <c>commit</c>, which returns the value actually applied,
    /// and the editor then shows that value.
    /// </summary>
    public sealed class ValueEditor : VisualElement
    {
        public const string UssClassName = "value-editor";

        private readonly Slider _slider;
        private readonly DoubleField _field;
        private readonly double _min;
        private readonly double _max;
        private readonly double _step;
        private readonly bool _integer;
        private readonly Func<double, double> _commit;
        private double? _value;

        public ValueEditor(double min, double max, double step, bool integer, Func<double, double> commit)
        {
            _min = min;
            _max = max;
            _step = step;
            _integer = integer;
            _commit = commit ?? throw new ArgumentNullException(nameof(commit));

            AddToClassList(UssClassName);

            Add(MakeStepButton("−", -1));

            _slider = new Slider((float)min, (float)max);
            _slider.AddToClassList(UssClassName + "__slider");
            _slider.RegisterValueChangedCallback(e => Commit(Snap(e.newValue)));
            Add(_slider);

            Add(MakeStepButton("+", 1));

            // Delayed: the value is committed on Enter or when the field loses focus, not per keystroke.
            _field = new DoubleField { isDelayed = true, formatString = FormatFor(step, integer) };
            _field.AddToClassList(UssClassName + "__field");
            _field.RegisterValueChangedCallback(e => Commit(e.newValue));
            Add(_field);
        }

        /// <summary>Shows a value without triggering a commit. Null disables the editor.</summary>
        public void SetValue(double? value)
        {
            _value = value;
            SetEnabled(value.HasValue);
            if (!value.HasValue) return;

            // A file value outside the range pins the slider to the end; the field shows the real value.
            _slider.SetValueWithoutNotify((float)Math.Min(_max, Math.Max(_min, value.Value)));
            _field.SetValueWithoutNotify(value.Value);
        }

        // Hold to repeat. Steps from the current value, snapped to the step grid, clamped by Commit's model.
        private RepeatButton MakeStepButton(string text, int direction)
        {
            var button = new RepeatButton(() => StepBy(direction), 400, 60) { text = text };
            button.AddToClassList(UssClassName + "__step");
            if (direction > 0) button.AddToClassList(UssClassName + "__step--right");
            return button;
        }

        private void StepBy(int direction)
        {
            if (!_value.HasValue) return;
            double next = Math.Round((_value.Value + direction * _step) / _step) * _step;
            if (_integer) next = Math.Round(next);
            Commit(Math.Round(Math.Min(_max, Math.Max(_min, next)), 6));
        }

        private void Commit(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                SetValue(_value);
                return;
            }
            SetValue(_commit(value));
        }

        private double Snap(float sliderValue)
        {
            double snapped = Math.Round(sliderValue / _step) * _step;
            if (_integer) snapped = Math.Round(snapped);
            // Rounding to 6 decimals removes the float noise of value / step * step.
            return Math.Round(Math.Min(_max, Math.Max(_min, snapped)), 6);
        }

        /// <summary>Shows two more decimals than the step, so file values like -4.5837° stay readable.</summary>
        internal static string FormatFor(double step, bool integer)
        {
            if (integer) return "0";

            int stepDecimals = 0;
            for (double s = step; stepDecimals < 6 && Math.Abs(s - Math.Round(s)) > 1e-9; s *= 10) stepDecimals++;
            return "0." + new string('#', Math.Min(5, stepDecimals + 2));
        }
    }
}
