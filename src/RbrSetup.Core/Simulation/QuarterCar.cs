using System;
using RbrSetup.Core.Setup;

namespace RbrSetup.Core.Simulation
{
    /// <summary>
    /// One corner of the car as a mass on a spring and damper, with the wheel held still.
    /// Good enough to compare how quickly setups settle; it is not RBR's physics model.
    ///
    /// Assumptions: the spring and damper act directly at the wheel (motion ratio 1), helper springs
    /// and anti-roll bars are ignored, and above FastBumpThreshold the bump force grows with the
    /// FastBumpDamping slope (a two-stage damper with a knee).
    /// </summary>
    public sealed class QuarterCar
    {
        public QuarterCar(
            double sprungMass, double springRate,
            double bumpDamping, double reboundDamping,
            double fastBumpDamping, double fastBumpThreshold)
        {
            if (!(sprungMass > 0)) throw new ArgumentOutOfRangeException(nameof(sprungMass), "Mass must be positive.");
            if (!(springRate > 0)) throw new ArgumentOutOfRangeException(nameof(springRate), "Spring rate must be positive.");
            if (bumpDamping < 0 || reboundDamping < 0 || fastBumpDamping < 0)
                throw new ArgumentOutOfRangeException(nameof(bumpDamping), "Damping cannot be negative.");
            if (!(fastBumpThreshold > 0)) throw new ArgumentOutOfRangeException(nameof(fastBumpThreshold), "Threshold must be positive.");

            SprungMass = sprungMass;
            SpringRate = springRate;
            BumpDamping = bumpDamping;
            ReboundDamping = reboundDamping;
            FastBumpDamping = fastBumpDamping;
            FastBumpThreshold = fastBumpThreshold;
        }

        /// <summary>kg carried by this corner.</summary>
        public double SprungMass { get; }

        /// <summary>N/m.</summary>
        public double SpringRate { get; }

        /// <summary>N·s/m while compressing below the threshold speed.</summary>
        public double BumpDamping { get; }

        /// <summary>N·s/m while extending.</summary>
        public double ReboundDamping { get; }

        /// <summary>N·s/m slope while compressing above the threshold speed.</summary>
        public double FastBumpDamping { get; }

        /// <summary>m/s compression speed where the fast bump slope starts. Infinity = single stage.</summary>
        public double FastBumpThreshold { get; }

        public double NaturalFrequencyHz => Math.Sqrt(SpringRate / SprungMass) / (2 * Math.PI);

        /// <summary>Bump damping relative to critical damping: below 1 overshoots, 1 or more does not.</summary>
        public double BumpDampingRatio => BumpDamping / (2 * Math.Sqrt(SpringRate * SprungMass));

        public double ReboundDampingRatio => ReboundDamping / (2 * Math.Sqrt(SpringRate * SprungMass));

        /// <summary>
        /// Damper force opposing motion, in N. <paramref name="compressionSpeed"/> is positive while
        /// compressing and negative while extending; the result has the same sign.
        /// </summary>
        public double DampingForce(double compressionSpeed)
        {
            if (compressionSpeed < 0) return ReboundDamping * compressionSpeed;
            if (compressionSpeed <= FastBumpThreshold) return BumpDamping * compressionSpeed;
            return BumpDamping * FastBumpThreshold + FastBumpDamping * (compressionSpeed - FastBumpThreshold);
        }

        /// <summary>
        /// Builds a quarter car from one corner of a setup, or returns null if the file lacks the
        /// spring rate or the bump and rebound damping. Missing fast-bump values mean a single-stage damper.
        /// </summary>
        public static QuarterCar FromSetup(CarSetup setup, Corner corner, double sprungMass)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));

            var springs = setup[corner].Springs;
            var dampers = setup[corner].Dampers;
            if (!springs.Stiffness.HasValue || !dampers.Bump.HasValue || !dampers.Rebound.HasValue) return null;
            if (springs.Stiffness.Value <= 0) return null;

            double threshold = dampers.FastBumpThreshold ?? double.PositiveInfinity;
            if (threshold <= 0) threshold = double.PositiveInfinity;

            return new QuarterCar(
                sprungMass,
                springs.Stiffness.Value,
                dampers.Bump.Value,
                dampers.Rebound.Value,
                dampers.FastBump ?? dampers.Bump.Value,
                threshold);
        }
    }
}
