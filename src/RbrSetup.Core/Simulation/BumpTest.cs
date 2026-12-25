using System;
using System.Collections.Generic;

namespace RbrSetup.Core.Simulation
{
    /// <summary>Recorded motion of one corner after a bump.</summary>
    public sealed class BumpTestResult
    {
        internal BumpTestResult(double[] samples, double sampleInterval, double? settlingTime,
                                double peakCompression, double peakExtension)
        {
            Samples = samples;
            SampleInterval = sampleInterval;
            SettlingTime = settlingTime;
            PeakCompression = peakCompression;
            PeakExtension = peakExtension;
        }

        /// <summary>Compression in metres (positive = body lower than at rest), one per SampleInterval.</summary>
        public IReadOnlyList<double> Samples { get; }

        public double SampleInterval { get; }

        public double Duration => (Samples.Count - 1) * SampleInterval;

        /// <summary>Seconds until the motion stays within the tolerance; null if it never did within the run.</summary>
        public double? SettlingTime { get; }

        /// <summary>Largest compression, metres.</summary>
        public double PeakCompression { get; }

        /// <summary>Largest extension past the rest position (overshoot), metres; 0 if none.</summary>
        public double PeakExtension { get; }

        /// <summary>Compression at a time, interpolated between samples; 0 before the start, the last sample after the end.</summary>
        public double CompressionAt(double time)
        {
            if (time <= 0 || Samples.Count == 0) return 0;
            double position = time / SampleInterval;
            int index = (int)Math.Floor(position);
            if (index >= Samples.Count - 1) return Samples[Samples.Count - 1];

            double fraction = position - index;
            return Samples[index] + (Samples[index + 1] - Samples[index]) * fraction;
        }
    }

    /// <summary>
    /// "Drop test": the corner starts at rest height moving downwards (as after landing a jump)
    /// and is left to settle. Integrated with small fixed steps, so results are repeatable.
    /// </summary>
    public static class BumpTest
    {
        /// <param name="car">The corner to test.</param>
        /// <param name="initialCompressionSpeed">m/s, positive = moving into compression.</param>
        /// <param name="duration">Seconds to simulate.</param>
        /// <param name="samplesPerSecond">How often to record the motion (for playback).</param>
        /// <param name="settleTolerance">Metres; "settled" means staying within ± this.</param>
        public static BumpTestResult Run(
            QuarterCar car, double initialCompressionSpeed,
            double duration = 3.0, double samplesPerSecond = 120.0, double settleTolerance = 0.002)
        {
            if (car == null) throw new ArgumentNullException(nameof(car));
            if (!(duration > 0)) throw new ArgumentOutOfRangeException(nameof(duration));
            if (!(samplesPerSecond > 0)) throw new ArgumentOutOfRangeException(nameof(samplesPerSecond));

            // Small fixed steps keep the integration stable for stiff springs (well above any natural frequency here).
            const int stepsPerSample = 20;
            double sampleInterval = 1.0 / samplesPerSecond;
            double dt = sampleInterval / stepsPerSample;
            int sampleCount = (int)Math.Ceiling(duration * samplesPerSecond) + 1;

            var samples = new double[sampleCount];
            double x = 0, v = initialCompressionSpeed;
            double peakCompression = 0, peakExtension = 0;
            int lastOutside = -1;

            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = x;
                peakCompression = Math.Max(peakCompression, x);
                peakExtension = Math.Max(peakExtension, -x);
                if (Math.Abs(x) > settleTolerance) lastOutside = i;

                for (int step = 0; step < stepsPerSample; step++)
                {
                    // Semi-implicit Euler: update speed first, then position with the new speed.
                    double acceleration = (-car.SpringRate * x - car.DampingForce(v)) / car.SprungMass;
                    v += acceleration * dt;
                    x += v * dt;
                }
            }

            // Settled at the first sample after the last one outside the band, but only if it then stays
            // inside for a while: an oscillation that happens to end near zero has not settled.
            const double minimumHold = 0.3;
            double candidate = (lastOutside + 1) * sampleInterval;
            double endTime = (sampleCount - 1) * sampleInterval;
            double? settlingTime = endTime - candidate >= minimumHold - 1e-9 ? candidate : (double?)null;

            return new BumpTestResult(samples, sampleInterval, settlingTime, peakCompression, peakExtension);
        }
    }
}
