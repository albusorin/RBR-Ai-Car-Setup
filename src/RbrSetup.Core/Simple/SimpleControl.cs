using System;
using System.Collections.Generic;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;

namespace RbrSetup.Core.Simple
{
    /// <summary>
    /// One knob in Simple mode. It reads and writes several raw parameters at once, for example
    /// "Front springs" sets the spring rate of both front wheels. Values are in display units.
    /// Setting a value clamps it, so a simple control can never write something Advanced mode wouldn't allow.
    /// </summary>
    public abstract class SimpleControl
    {
        protected SimpleControl(string id, string name, string section, string unit,
                                double min, double max, double step, bool isInteger, string notes,
                                IReadOnlyList<ParameterDefinition> targets)
        {
            if (targets == null || targets.Count == 0) throw new ArgumentException("A simple control needs targets.", nameof(targets));
            Id = id;
            Name = name;
            Section = section;
            Unit = unit ?? "";
            Min = min;
            Max = max;
            Step = step;
            IsInteger = isInteger;
            Notes = notes;
            Targets = targets;
        }

        public string Id { get; }
        public string Name { get; }

        /// <summary>Heading the control is listed under, e.g. "Springs and dampers".</summary>
        public string Section { get; }

        public string Unit { get; }
        public double Min { get; }
        public double Max { get; }
        public double Step { get; }
        public bool IsInteger { get; }

        /// <summary>Tooltip text: what the control changes and how.</summary>
        public string Notes { get; }

        /// <summary>Every raw parameter this control may change (for reset, changed markers and the info bar).</summary>
        public IReadOnlyList<ParameterDefinition> Targets { get; }

        /// <summary>True when the file has at least one of the parameters this control needs.</summary>
        public virtual bool IsAvailable(CarSetup setup) => Targets.Any(setup.IsPresent);

        /// <summary>The value shown, or null if the file lacks the parameters.</summary>
        public abstract double? GetDisplay(CarSetup setup);

        /// <summary>Applies a value (clamped to Min-Max) and returns the value now shown.</summary>
        public abstract double? SetDisplay(CarSetup setup, double displayValue);

        /// <summary>
        /// True when the parameters behind the control don't agree, e.g. different left and right
        /// spring rates. The control then shows their average, and setting it makes them equal.
        /// </summary>
        public virtual bool IsUneven(CarSetup setup) => false;

        protected double Clamp(double value)
        {
            double clamped = Math.Min(Max, Math.Max(Min, value));
            return IsInteger ? Math.Round(clamped, MidpointRounding.AwayFromZero) : clamped;
        }

        protected static double? Average(IEnumerable<double?> values)
        {
            var present = values.Where(v => v.HasValue).Select(v => v.Value).ToList();
            return present.Count > 0 ? present.Average() : (double?)null;
        }

        protected static bool AllEqual(IEnumerable<double?> values)
        {
            var present = values.Where(v => v.HasValue).Select(v => v.Value).ToList();
            return present.All(v => Math.Abs(v - present[0]) <= 1e-9 * Math.Max(1.0, Math.Abs(v)));
        }

        public override string ToString() => Id;
    }

    /// <summary>
    /// Several parameters of the same kind set to one value, such as the two front spring rates.
    /// Unit, range and step come from the first parameter.
    /// </summary>
    public sealed class MatchedControl : SimpleControl
    {
        private readonly ParameterDefinition _template;

        public MatchedControl(string id, string name, string section, string notes, params ParameterDefinition[] targets)
            : base(id, name, section, targets[0].Unit.Symbol, targets[0].Min, targets[0].Max, targets[0].Step,
                   targets[0].Kind == ValueKind.Integer, notes, targets)
        {
            _template = targets[0];
        }

        public override double? GetDisplay(CarSetup setup)
        {
            double? average = Average(Targets.Select(setup.GetDisplay));
            // Averaging two display values can leave binary noise; one more unit round trip removes it.
            return average.HasValue ? _template.Unit.ToDisplay(_template.Unit.ToFile(average.Value)) : (double?)null;
        }

        public override double? SetDisplay(CarSetup setup, double displayValue)
        {
            double fileValue = _template.ToFile(Clamp(displayValue));
            foreach (var target in Targets.Where(setup.IsPresent)) setup.Set(target, fileValue);
            return GetDisplay(setup);
        }

        public override bool IsUneven(CarSetup setup) => !AllEqual(Targets.Select(setup.Get));
    }

    /// <summary>
    /// The dampers of one axle as one knob. It shows the slow bump damping; changing it scales
    /// rebound and fast bump by the same factor, so the damper's character stays the same and only
    /// its overall firmness changes.
    /// </summary>
    public sealed class DamperControl : SimpleControl
    {
        private readonly ParameterDefinition[] _bump;
        private readonly ParameterDefinition[] _scaled;

        public DamperControl(string id, string name, string section, ParameterDefinition[] bump, ParameterDefinition[] scaledWithBump)
            : base(id, name, section, bump[0].Unit.Symbol, bump[0].Min, bump[0].Max, bump[0].Step, false,
                   "Shows slow bump damping. Rebound and fast bump are scaled by the same factor, so their balance stays as it is.",
                   bump.Concat(scaledWithBump).ToList())
        {
            _bump = bump;
            _scaled = scaledWithBump;
        }

        public override bool IsAvailable(CarSetup setup) => _bump.Any(setup.IsPresent);

        public override double? GetDisplay(CarSetup setup) => Average(_bump.Select(setup.GetDisplay));

        public override double? SetDisplay(CarSetup setup, double displayValue)
        {
            double? oldBump = Average(_bump.Select(setup.Get));
            if (!oldBump.HasValue) return null;

            double newBump = _bump[0].ToFile(Clamp(displayValue));
            foreach (var target in _bump.Where(setup.IsPresent)) setup.Set(target, newBump);

            if (oldBump.Value > 0)
            {
                double factor = newBump / oldBump.Value;
                foreach (var target in _scaled.Where(setup.IsPresent)) setup.Set(target, setup.Get(target).Value * factor);
            }
            return GetDisplay(setup);
        }

        public override bool IsUneven(CarSetup setup) => !AllEqual(_bump.Select(setup.Get));
    }

    /// <summary>Front share of brake pressure, in percent. Changing it keeps the total pressure.</summary>
    public sealed class BrakeBiasControl : SimpleControl
    {
        public BrakeBiasControl(string id, string section, ParameterDefinition front, ParameterDefinition rear)
            : base(id, "Brake bias (front)", section, "%", 30, 80, 0.5, false,
                   "Share of brake pressure at the front. Changing it moves pressure between front and rear and keeps the total.",
                   new[] { front, rear })
        {
        }

        public override bool IsAvailable(CarSetup setup) => Targets.All(setup.IsPresent);

        public override double? GetDisplay(CarSetup setup) => setup.Brakes.FrontBias * 100.0;

        public override double? SetDisplay(CarSetup setup, double displayValue)
        {
            if (!IsAvailable(setup)) return null;
            setup.Brakes.FrontBias = Clamp(displayValue) / 100.0;
            return GetDisplay(setup);
        }
    }

    /// <summary>Total brake pressure (front + rear) in bar. Changing it keeps the bias.</summary>
    public sealed class BrakeForceControl : SimpleControl
    {
        public BrakeForceControl(string id, string section, ParameterDefinition front, ParameterDefinition rear)
            : base(id, "Brake force", section, "bar", 20, 300, 1, false,
                   "Front plus rear maximum brake pressure. Changing it scales both and keeps the bias.",
                   new[] { front, rear })
        {
        }

        public override bool IsAvailable(CarSetup setup) => Targets.All(setup.IsPresent);

        public override double? GetDisplay(CarSetup setup)
        {
            if (!IsAvailable(setup)) return null;
            return DisplayUnit.BarFromPascals.ToDisplay(setup.Brakes.FrontPressure.Value + setup.Brakes.RearPressure.Value);
        }

        public override double? SetDisplay(CarSetup setup, double displayValue)
        {
            if (!IsAvailable(setup)) return null;

            double bias = setup.Brakes.FrontBias ?? 0.5;
            double total = DisplayUnit.BarFromPascals.ToFile(Clamp(displayValue));
            setup.Brakes.FrontPressure = total * bias;
            setup.Brakes.RearPressure = total * (1 - bias);
            return GetDisplay(setup);
        }
    }
}
