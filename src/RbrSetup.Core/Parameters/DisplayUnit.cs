using System;
using System.Globalization;

namespace RbrSetup.Core.Parameters
{
    /// <summary>
    /// Converts between the SI value stored in the file and the value shown in the UI.
    /// display = file × Scale. For example springs are stored in N/m and shown in N/mm.
    /// </summary>
    public sealed class DisplayUnit
    {
        public static readonly DisplayUnit None = new DisplayUnit("", 1);
        public static readonly DisplayUnit MillimetresFromMetres = new DisplayUnit("mm", 1000);
        public static readonly DisplayUnit NewtonsPerMillimetre = new DisplayUnit("N/mm", 0.001);
        public static readonly DisplayUnit NewtonSecondsPerMetre = new DisplayUnit("N·s/m", 1);
        public static readonly DisplayUnit NewtonMetres = new DisplayUnit("N·m", 1);
        public static readonly DisplayUnit DegreesFromRadians = new DisplayUnit("°", 180.0 / Math.PI);
        public static readonly DisplayUnit BarFromPascals = new DisplayUnit("bar", 1e-5);
        public static readonly DisplayUnit KilometresPerHour = new DisplayUnit("km/h", 3.6);
        public static readonly DisplayUnit PercentFromFraction = new DisplayUnit("%", 100);

        public DisplayUnit(string symbol, double scale)
        {
            if (scale == 0 || double.IsNaN(scale) || double.IsInfinity(scale))
                throw new ArgumentOutOfRangeException(nameof(scale));
            Symbol = symbol ?? string.Empty;
            Scale = scale;
        }

        /// <summary>Unit label for the UI, e.g. "N/mm". Empty for unitless values.</summary>
        public string Symbol { get; }

        public double Scale { get; }

        public double ToDisplay(double fileValue) => Tidy(fileValue * Scale);

        public double ToFile(double displayValue) => Tidy(displayValue / Scale);

        // Scaling leaves binary noise (0.07 * 1000 = 70.00000000000001). Rounding to 12 significant
        // digits removes it; setup values never carry that much precision.
        private static double Tidy(double value) =>
            double.Parse(value.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

        public override string ToString() => Symbol;
    }
}
