using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.Core.Gearing
{
    /// <summary>One ratio ID used by the setup, and its ratio if the table knows it.</summary>
    public sealed class ResolvedRatio
    {
        internal ResolvedRatio(RatioKind kind, string name, int? slot, int id, double? ratio, bool isForward)
        {
            Kind = kind;
            Name = name;
            Slot = slot;
            Id = id;
            Ratio = ratio;
            IsForward = isForward;
        }

        public RatioKind Kind { get; }

        /// <summary>"1st", "Slot 0", "Final drive"...</summary>
        public string Name { get; }

        /// <summary>Gear slot (GearIdN); null for final drive and drop gear.</summary>
        public int? Slot { get; }

        public int Id { get; }
        public double? Ratio { get; }
        public bool IsForward { get; }
    }

    /// <summary>The setup's ratio IDs looked up in a GearRatioTable.</summary>
    public sealed class GearingResolution
    {
        internal GearingResolution(IReadOnlyList<ResolvedRatio> gears, ResolvedRatio finalDrive, ResolvedRatio dropGear)
        {
            Gears = gears;
            FinalDrive = finalDrive;
            DropGear = dropGear;
        }

        /// <summary>Every gear slot the file has, in slot order (including non-forward slots).</summary>
        public IReadOnlyList<ResolvedRatio> Gears { get; }

        /// <summary>Null when the file has no FinalDriveId.</summary>
        public ResolvedRatio FinalDrive { get; }

        /// <summary>Null when the file has no DropGearId (then no drop reduction is applied).</summary>
        public ResolvedRatio DropGear { get; }

        /// <summary>Everything needed for the chart has a ratio.</summary>
        public bool IsComplete => Missing.Count == 0 && FinalDrive != null && Gears.Any(g => g.IsForward);

        /// <summary>IDs used for the chart that the table has no ratio for.</summary>
        public IReadOnlyList<ResolvedRatio> Missing =>
            Gears.Where(g => g.IsForward).Concat(new[] { FinalDrive, DropGear })
                 .Where(r => r != null && !r.Ratio.HasValue).ToList();

        /// <summary>Inputs for GearingCalculator, or null while ratios are missing.</summary>
        public GearingInput ToInput(double tyreRadius, double redlineRpm)
        {
            if (!IsComplete) return null;
            var forward = Gears.Where(g => g.IsForward).Select(g => (g.Name, g.Ratio.Value)).ToList();
            return new GearingInput(forward, FinalDrive.Ratio.Value, DropGear?.Ratio ?? 1.0, tyreRadius, redlineRpm);
        }
    }

    public static class SetupGearing
    {
        /// <param name="firstForwardSlot">
        /// Gear slot holding 1st gear. Slots below it (for example R and N) are listed but not charted.
        /// The sample has 8 slots, so 2 (R, N, then 1st-6th) is the likely default; unconfirmed.
        /// </param>
        public static GearingResolution Resolve(CarSetup setup, GearRatioTable table, int firstForwardSlot)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (table == null) throw new ArgumentNullException(nameof(table));

            var gears = new List<ResolvedRatio>();
            for (int slot = 0; slot < K.GearSlotCount; slot++)
            {
                int? id = ReadId(setup, K.GearId(slot));
                if (!id.HasValue) continue;

                bool forward = slot >= firstForwardSlot;
                string name = forward ? Ordinal(slot - firstForwardSlot + 1) : "Slot " + slot.ToString(CultureInfo.InvariantCulture);
                gears.Add(new ResolvedRatio(RatioKind.Gear, name, slot, id.Value, table.Get(RatioKind.Gear, id.Value), forward));
            }

            return new GearingResolution(
                gears,
                Resolve(setup, table, K.FinalDriveId, RatioKind.FinalDrive, "Final drive"),
                Resolve(setup, table, K.DropGearId, RatioKind.DropGear, "Drop gear"));
        }

        private static ResolvedRatio Resolve(CarSetup setup, GearRatioTable table, string key, RatioKind kind, string name)
        {
            int? id = ReadId(setup, key);
            return id.HasValue ? new ResolvedRatio(kind, name, null, id.Value, table.Get(kind, id.Value), false) : null;
        }

        private static int? ReadId(CarSetup setup, string key)
        {
            double? value = setup.Get(ParameterCatalog.Get(K.Drive, key));
            return value.HasValue ? (int)Math.Round(value.Value) : (int?)null;
        }

        /// <summary>1st, 2nd, 3rd, 4th...</summary>
        public static string Ordinal(int n)
        {
            string suffix = (n % 100) >= 11 && (n % 100) <= 13 ? "th"
                : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th";
            return n.ToString(CultureInfo.InvariantCulture) + suffix;
        }
    }
}
