using System;
using System.Collections.Generic;
using System.Linq;

namespace RbrSetup.Core.Gearing
{
    /// <summary>Which list in the car's physics a ratio ID refers to.</summary>
    public enum RatioKind
    {
        Gear,
        FinalDrive,
        DropGear
    }

    /// <summary>
    /// What each ratio ID means for one car. Setup files only store IDs (GearId0 = 1, FinalDriveId = 9);
    /// the actual ratios come from the car's physics files, which the user enters here.
    /// Gear, final drive and drop gear IDs are kept apart in case the same number is used in each list.
    /// </summary>
    public sealed class GearRatioTable
    {
        private readonly Dictionary<(RatioKind, int), double> _ratios = new Dictionary<(RatioKind, int), double>();

        public double? Get(RatioKind kind, int id) =>
            _ratios.TryGetValue((kind, id), out double ratio) ? ratio : (double?)null;

        /// <summary>Stores a ratio (engine turns per output turn, so larger = shorter gear).</summary>
        public void Set(RatioKind kind, int id, double ratio)
        {
            if (!(ratio > 0) || double.IsInfinity(ratio))
                throw new ArgumentOutOfRangeException(nameof(ratio), "A ratio must be a positive number.");
            _ratios[(kind, id)] = ratio;
        }

        public bool Remove(RatioKind kind, int id) => _ratios.Remove((kind, id));

        public int Count => _ratios.Count;

        public IEnumerable<(RatioKind Kind, int Id, double Ratio)> Entries =>
            _ratios.OrderBy(p => p.Key.Item1).ThenBy(p => p.Key.Item2)
                   .Select(p => (p.Key.Item1, p.Key.Item2, p.Value));
    }
}
