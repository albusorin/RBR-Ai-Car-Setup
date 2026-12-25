using System;
using System.Collections.Generic;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;

namespace RbrSetup.Core.Editing
{
    public enum DifferenceKind
    {
        /// <summary>Both files have the parameter, with different values.</summary>
        Changed,

        /// <summary>Only setup A has the parameter.</summary>
        OnlyInA,

        /// <summary>Only setup B has the parameter.</summary>
        OnlyInB
    }

    /// <summary>One parameter that differs between setup A and setup B. Values are in file units.</summary>
    public sealed class ParameterDifference
    {
        internal ParameterDifference(ParameterDefinition definition, double? a, double? b, DifferenceKind kind)
        {
            Definition = definition;
            A = a;
            B = b;
            Kind = kind;
        }

        public ParameterDefinition Definition { get; }
        public double? A { get; }
        public double? B { get; }
        public DifferenceKind Kind { get; }

        public double? DisplayA => A.HasValue ? Definition.ToDisplay(A.Value) : (double?)null;
        public double? DisplayB => B.HasValue ? Definition.ToDisplay(B.Value) : (double?)null;

        /// <summary>B − A in display units (e.g. +2 for 50 → 52 N/mm); null unless both exist.</summary>
        public double? DisplayDelta => DisplayA.HasValue && DisplayB.HasValue
            ? Definition.Unit.ToDisplay(B.Value - A.Value)
            : (double?)null;

        /// <summary>(B − A) / |A|; null when either is missing or A is zero.</summary>
        public double? RelativeChange => A.HasValue && B.HasValue && A.Value != 0
            ? (B.Value - A.Value) / Math.Abs(A.Value)
            : (double?)null;

        public override string ToString() => $"{Definition.Id}: {A} → {B} ({Kind})";
    }

    /// <summary>Lists the catalog parameters whose values differ between two setups, in catalog (UI) order.</summary>
    public static class SetupComparer
    {
        /// <param name="a">The setup being edited.</param>
        /// <param name="b">The setup it is compared with.</param>
        /// <param name="includeMissing">Also list parameters only one of the files has (different cars).</param>
        public static IReadOnlyList<ParameterDifference> Compare(CarSetup a, CarSetup b, bool includeMissing = true)
        {
            if (a == null) throw new ArgumentNullException(nameof(a));
            if (b == null) throw new ArgumentNullException(nameof(b));

            var differences = new List<ParameterDifference>();
            foreach (var definition in ParameterCatalog.All)
            {
                double? va = a.Get(definition);
                double? vb = b.Get(definition);

                if (va.HasValue && vb.HasValue)
                {
                    if (!AreEqual(va.Value, vb.Value))
                        differences.Add(new ParameterDifference(definition, va, vb, DifferenceKind.Changed));
                }
                else if (includeMissing && (va.HasValue || vb.HasValue))
                {
                    differences.Add(new ParameterDifference(definition, va, vb,
                        va.HasValue ? DifferenceKind.OnlyInA : DifferenceKind.OnlyInB));
                }
            }
            return differences;
        }

        /// <summary>Counts per tab, for headings such as "Front (4)".</summary>
        public static IReadOnlyDictionary<ParameterGroup, int> CountByGroup(IEnumerable<ParameterDifference> differences) =>
            differences.GroupBy(d => d.Definition.Group).ToDictionary(g => g.Key, g => g.Count());

        /// <summary>
        /// Values parsed from files are exact, so equal text gives equal doubles ("0.03" and "0.030").
        /// The tolerance only absorbs arithmetic noise from edits such as brake bias rescaling.
        /// </summary>
        private static bool AreEqual(double x, double y) =>
            Math.Abs(x - y) <= 1e-9 * Math.Max(1.0, Math.Max(Math.Abs(x), Math.Abs(y)));
    }
}
