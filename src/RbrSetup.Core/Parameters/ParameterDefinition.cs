using System;
using RbrSetup.Core.Setup;

namespace RbrSetup.Core.Parameters
{
    /// <summary>
    /// Describes one editable number in a setup file: where it lives (block, key, value index),
    /// how to show it (name, unit, tab, section) and its allowed range.
    /// Min, Max and Step are in display units; stored values are always in file units.
    /// </summary>
    public sealed class ParameterDefinition
    {
        internal ParameterDefinition(
            string blockKey, string entryKey, int valueIndex,
            string displayName, ParameterGroup group, string section, Corner? corner,
            DisplayUnit unit, double min, double max, double step, ValueKind kind, string notes, int order,
            bool mirrorNegates = false)
        {
            if (!(min < max)) throw new ArgumentException($"{blockKey}.{entryKey}: min must be below max.");
            if (!(step > 0)) throw new ArgumentException($"{blockKey}.{entryKey}: step must be positive.");

            BlockKey = blockKey;
            EntryKey = entryKey;
            ValueIndex = valueIndex;
            Id = MakeId(blockKey, entryKey, valueIndex);
            DisplayName = displayName;
            Group = group;
            Section = section;
            Corner = corner;
            Unit = unit;
            Min = min;
            Max = max;
            Step = step;
            Kind = kind;
            Notes = notes;
            Order = order;
            MirrorNegates = mirrorNegates;
        }

        /// <summary>Stable identifier such as "SpringDamperLF.SpringStiffness" or "WheelLF.vecTopMountPosition[1]".</summary>
        public string Id { get; }

        public string BlockKey { get; }
        public string EntryKey { get; }

        /// <summary>Position within the entry's values; 0 except for vectors such as vecTopMountPosition.</summary>
        public int ValueIndex { get; }

        /// <summary>Name without the corner, e.g. "Spring rate".</summary>
        public string DisplayName { get; }

        /// <summary>Name including the corner when there is one, e.g. "Spring rate (FL)".</summary>
        public string FullName => Corner.HasValue ? $"{DisplayName} ({Corner.Value.ShortName()})" : DisplayName;

        public ParameterGroup Group { get; }

        /// <summary>Heading inside the tab, e.g. "Springs".</summary>
        public string Section { get; }

        /// <summary>The wheel this parameter belongs to, or null for car-wide parameters.</summary>
        public Corner? Corner { get; }

        public DisplayUnit Unit { get; }
        public double Min { get; }
        public double Max { get; }
        public double Step { get; }
        public ValueKind Kind { get; }

        /// <summary>Optional tooltip text, including whether the meaning of the key is confirmed.</summary>
        public string Notes { get; }

        /// <summary>Position in the catalog; the UI lays parameters out in this order.</summary>
        public int Order { get; }

        /// <summary>
        /// True when the other side's value has the opposite sign, e.g. the lateral top mount
        /// position (+0.54 on the left, -0.54 on the right).
        /// </summary>
        public bool MirrorNegates { get; }

        /// <summary>Converts a value for this parameter into the value for the same parameter on the other side.</summary>
        public double MirrorValue(double fileValue) => MirrorNegates ? -fileValue : fileValue;

        public static string MakeId(string blockKey, string entryKey, int valueIndex = 0) =>
            valueIndex == 0 ? $"{blockKey}.{entryKey}" : $"{blockKey}.{entryKey}[{valueIndex}]";

        public double ToDisplay(double fileValue) => Unit.ToDisplay(fileValue);

        public double ToFile(double displayValue) => Unit.ToFile(displayValue);

        public bool IsInRange(double fileValue)
        {
            double display = ToDisplay(fileValue);
            double tolerance = (Max - Min) * 1e-9;
            return display >= Min - tolerance && display <= Max + tolerance;
        }

        /// <summary>
        /// Clamps a file-unit value to the allowed range and rounds integers.
        /// A value already in range comes back unchanged, so no conversion noise is introduced.
        /// </summary>
        public double ClampFile(double fileValue)
        {
            if (double.IsNaN(fileValue) || double.IsInfinity(fileValue))
                throw new ArgumentOutOfRangeException(nameof(fileValue), $"{FullName}: value must be finite.");

            double display = ToDisplay(fileValue);
            double clamped = Math.Min(Max, Math.Max(Min, display));
            if (Kind == ValueKind.Integer) clamped = Math.Round(clamped, MidpointRounding.AwayFromZero);

            return clamped == display ? fileValue : ToFile(clamped);
        }

        public override string ToString() => Id;
    }
}
