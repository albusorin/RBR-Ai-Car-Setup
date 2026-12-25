using System;
using System.Collections.Generic;
using System.Linq;
using RbrSetup.Core.Parameters;

namespace RbrSetup.Core.Setup
{
    /// <summary>
    /// The editable values of one setup, keyed by parameter. Values are stored in file units (SI):
    /// N/m, m, rad, Pa. Use GetDisplay/SetDisplay for UI units.
    ///
    /// A parameter is "present" only if the loaded file contains it; missing ones cannot be set,
    /// because the writer only changes values that already exist in the file.
    ///
    /// The typed properties (FrontLeft.Springs.Stiffness, Brakes.FrontBias...) are thin views over
    /// the same values, so the UI, undo and compare can all work generically by parameter.
    /// </summary>
    public sealed class CarSetup
    {
        private readonly Dictionary<string, double> _values = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly SuspensionCorner[] _corners;

        public CarSetup()
        {
            _corners = CornerExtensions.All.Select(c => new SuspensionCorner(this, c)).ToArray();
            AntiRollBars = new AntiRollBars(this);
            Steering = new Steering(this);
            Gearbox = new Gearbox(this);
            Differential = new Differential(this);
            Brakes = new Brakes(this);
            Tyres = new Tyres(this);
        }

        /// <summary>Raised after a value changes: definition, old file value, new file value.</summary>
        public event Action<ParameterDefinition, double, double> ValueChanged;

        public SuspensionCorner this[Corner corner] => _corners[(int)corner];
        public SuspensionCorner FrontLeft => this[Corner.FrontLeft];
        public SuspensionCorner FrontRight => this[Corner.FrontRight];
        public SuspensionCorner RearLeft => this[Corner.RearLeft];
        public SuspensionCorner RearRight => this[Corner.RearRight];

        public AntiRollBars AntiRollBars { get; }
        public Steering Steering { get; }
        public Gearbox Gearbox { get; }
        public Differential Differential { get; }
        public Brakes Brakes { get; }
        public Tyres Tyres { get; }

        /// <summary>Parameters from the catalog that this setup's file contains, in catalog order.</summary>
        public IEnumerable<ParameterDefinition> PresentParameters => ParameterCatalog.All.Where(IsPresent);

        public bool IsPresent(ParameterDefinition definition) => _values.ContainsKey(Require(definition).Id);

        /// <summary>The value in file units, or null if the file does not contain this parameter.</summary>
        public double? Get(ParameterDefinition definition) =>
            _values.TryGetValue(Require(definition).Id, out double value) ? value : (double?)null;

        public double? GetDisplay(ParameterDefinition definition)
        {
            double? value = Get(definition);
            return value.HasValue ? definition.ToDisplay(value.Value) : (double?)null;
        }

        /// <summary>Sets a value in file units, clamped to the definition's range. Returns the value applied.</summary>
        public double Set(ParameterDefinition definition, double fileValue)
        {
            if (!_values.TryGetValue(Require(definition).Id, out double old))
                throw new InvalidOperationException($"'{definition.FullName}' is not in this setup file, so it cannot be set.");

            double applied = definition.ClampFile(fileValue);
            if (applied.Equals(old)) return applied;

            _values[definition.Id] = applied;
            ValueChanged?.Invoke(definition, old, applied);
            return applied;
        }

        /// <summary>
        /// Sets a value in file units exactly as given, without clamping. For restoring a known
        /// earlier value (undo, reset to the file value), which may legitimately be out of range.
        /// </summary>
        public void SetExact(ParameterDefinition definition, double fileValue)
        {
            if (!_values.TryGetValue(Require(definition).Id, out double old))
                throw new InvalidOperationException($"'{definition.FullName}' is not in this setup file, so it cannot be set.");
            if (double.IsNaN(fileValue) || double.IsInfinity(fileValue))
                throw new ArgumentOutOfRangeException(nameof(fileValue), $"{definition.FullName}: value must be finite.");
            if (fileValue.Equals(old)) return;

            _values[definition.Id] = fileValue;
            ValueChanged?.Invoke(definition, old, fileValue);
        }

        /// <summary>Sets a value in display units, clamped. Returns the display value applied.</summary>
        public double SetDisplay(ParameterDefinition definition, double displayValue) =>
            Require(definition).ToDisplay(Set(definition, definition.ToFile(displayValue)));

        /// <summary>
        /// Like SetDisplay, but with <paramref name="linkSides"/> also sets the same parameter on the
        /// other wheel of the axle (when the file has it), flipping the sign where the geometry is
        /// mirrored. Returns the display value applied to <paramref name="definition"/>.
        /// </summary>
        public double SetDisplayLinked(ParameterDefinition definition, double displayValue, bool linkSides)
        {
            double applied = Set(Require(definition), definition.ToFile(displayValue));

            if (linkSides && ParameterCatalog.TryGetMirror(definition, out var mirror) && IsPresent(mirror))
                Set(mirror, definition.MirrorValue(applied));

            return definition.ToDisplay(applied);
        }

        /// <summary>A deep copy of the values, without event subscribers. Useful for undo and compare.</summary>
        public CarSetup Clone()
        {
            var copy = new CarSetup();
            foreach (var pair in _values) copy._values.Add(pair.Key, pair.Value);
            return copy;
        }

        /// <summary>Stores a value exactly as read from the file, without clamping or events.</summary>
        internal void Load(ParameterDefinition definition, double fileValue) => _values[definition.Id] = fileValue;

        private static ParameterDefinition Require(ParameterDefinition definition) =>
            definition ?? throw new ArgumentNullException(nameof(definition));
    }
}
