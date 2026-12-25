using System;
using System.Collections.Generic;

namespace RbrSetup.Core.Gearing
{
    public sealed class GearingInput
    {
        /// <param name="forwardGears">Name and ratio of each forward gear, first gear first.</param>
        /// <param name="finalDriveRatio">Final drive (differential) ratio.</param>
        /// <param name="dropGearRatio">Extra reduction between gearbox and final drive; 1 if none.</param>
        /// <param name="tyreRadius">Rolling radius in metres.</param>
        /// <param name="redlineRpm">Engine speed used for top speed per gear and shift points.</param>
        public GearingInput(IReadOnlyList<(string Name, double Ratio)> forwardGears, double finalDriveRatio,
                            double dropGearRatio, double tyreRadius, double redlineRpm)
        {
            if (forwardGears == null) throw new ArgumentNullException(nameof(forwardGears));
            foreach (var gear in forwardGears) RequirePositive(gear.Ratio, gear.Name);
            RequirePositive(finalDriveRatio, nameof(finalDriveRatio));
            RequirePositive(dropGearRatio, nameof(dropGearRatio));
            RequirePositive(tyreRadius, nameof(tyreRadius));
            RequirePositive(redlineRpm, nameof(redlineRpm));

            ForwardGears = forwardGears;
            FinalDriveRatio = finalDriveRatio;
            DropGearRatio = dropGearRatio;
            TyreRadius = tyreRadius;
            RedlineRpm = redlineRpm;
        }

        public IReadOnlyList<(string Name, double Ratio)> ForwardGears { get; }
        public double FinalDriveRatio { get; }
        public double DropGearRatio { get; }
        public double TyreRadius { get; }
        public double RedlineRpm { get; }

        private static void RequirePositive(double value, string name)
        {
            if (!(value > 0) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, $"{name} must be a positive number.");
        }
    }

    public sealed class GearResult
    {
        internal GearResult(string name, double ratio, double totalRatio, double speedAtRedlineKmh,
                            double kmhPer1000Rpm, double? rpmAfterUpshift)
        {
            Name = name;
            Ratio = ratio;
            TotalRatio = totalRatio;
            SpeedAtRedlineKmh = speedAtRedlineKmh;
            KmhPer1000Rpm = kmhPer1000Rpm;
            RpmAfterUpshift = rpmAfterUpshift;
        }

        public string Name { get; }
        public double Ratio { get; }

        /// <summary>Gear × drop gear × final drive: engine turns per wheel turn.</summary>
        public double TotalRatio { get; }

        public double SpeedAtRedlineKmh { get; }
        public double KmhPer1000Rpm { get; }

        /// <summary>Engine speed after shifting up at the redline into the next gear; null for top gear.</summary>
        public double? RpmAfterUpshift { get; }
    }

    /// <summary>Road speed per gear, assuming no wheelspin.</summary>
    public static class GearingCalculator
    {
        /// <summary>km/h at an engine speed: rpm / 60 × 2π × radius / total ratio, converted from m/s.</summary>
        public static double SpeedKmh(double rpm, double totalRatio, double tyreRadius) =>
            rpm / 60.0 * 2.0 * Math.PI * tyreRadius / totalRatio * 3.6;

        public static IReadOnlyList<GearResult> Calculate(GearingInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));

            var results = new List<GearResult>();
            var gears = input.ForwardGears;
            for (int i = 0; i < gears.Count; i++)
            {
                double total = gears[i].Ratio * input.DropGearRatio * input.FinalDriveRatio;

                // Same road speed after the shift, so rpm scales with the ratio of the two gears.
                double? rpmAfterUpshift = i + 1 < gears.Count
                    ? input.RedlineRpm * gears[i + 1].Ratio / gears[i].Ratio
                    : (double?)null;

                results.Add(new GearResult(
                    gears[i].Name, gears[i].Ratio, total,
                    SpeedKmh(input.RedlineRpm, total, input.TyreRadius),
                    SpeedKmh(1000, total, input.TyreRadius),
                    rpmAfterUpshift));
            }
            return results;
        }
    }
}
