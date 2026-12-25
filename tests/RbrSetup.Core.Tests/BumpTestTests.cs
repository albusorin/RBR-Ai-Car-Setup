using System;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simulation;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class BumpTestTests
    {
        private const double Mass = 300;
        private const double Spring = 50000;

        private static QuarterCar Car(double bump, double rebound, double fastBump = -1, double threshold = double.PositiveInfinity) =>
            new QuarterCar(Mass, Spring, bump, rebound, fastBump < 0 ? bump : fastBump, threshold);

        [Fact]
        public void Undamped_corner_reaches_the_energy_peak_and_never_settles()
        {
            var result = BumpTest.Run(Car(0, 0), initialCompressionSpeed: 1.0);

            // ½mv² = ½kx²  →  x = v·√(m/k)
            double expectedPeak = 1.0 * Math.Sqrt(Mass / Spring);
            Assert.Equal(expectedPeak, result.PeakCompression, 3);
            Assert.Equal(expectedPeak, result.PeakExtension, 3);
            Assert.Null(result.SettlingTime);
        }

        [Fact]
        public void Heavily_damped_corner_does_not_overshoot()
        {
            double critical = 2 * Math.Sqrt(Spring * Mass);

            var result = BumpTest.Run(Car(critical * 1.5, critical * 1.5), 1.0);

            Assert.True(result.PeakExtension < 0.0005, $"overshoot {result.PeakExtension}");
            Assert.NotNull(result.SettlingTime);
        }

        [Fact]
        public void More_rebound_damping_means_less_overshoot()
        {
            var soft = BumpTest.Run(Car(3000, 2000), 1.0);
            var firm = BumpTest.Run(Car(3000, 6000), 1.0);

            Assert.True(firm.PeakExtension < soft.PeakExtension);
            Assert.Equal(soft.PeakCompression, firm.PeakCompression, 6); // first compression is unaffected by rebound
        }

        [Fact]
        public void Firm_fast_bump_limits_compression_above_the_threshold()
        {
            var singleStage = BumpTest.Run(Car(3000, 3000), 2.0);
            var twoStage = BumpTest.Run(Car(3000, 3000, fastBump: 12000, threshold: 0.5), 2.0);

            Assert.True(twoStage.PeakCompression < singleStage.PeakCompression);
        }

        [Fact]
        public void Damping_force_follows_the_two_stage_curve()
        {
            var car = Car(5000, 4000, fastBump: 8000, threshold: 1.5);

            Assert.Equal(5000 * 1.0, car.DampingForce(1.0));
            Assert.Equal(5000 * 1.5 + 8000 * 0.5, car.DampingForce(2.0));
            Assert.Equal(-4000 * 0.5, car.DampingForce(-0.5));
        }

        [Fact]
        public void Compression_is_interpolated_between_samples()
        {
            var result = BumpTest.Run(Car(3000, 3000), 1.0, samplesPerSecond: 100);

            double midway = result.CompressionAt(0.015);
            double expected = (result.Samples[1] + result.Samples[2]) / 2;
            Assert.Equal(expected, midway, 9);
            Assert.Equal(0, result.CompressionAt(-1));
            Assert.Equal(result.Samples[result.Samples.Count - 1], result.CompressionAt(100));
        }

        [Fact]
        public void Sample_front_corner_is_plausible()
        {
            var setup = SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

            var car = QuarterCar.FromSetup(setup, Corner.FrontLeft, sprungMass: 310);
            var result = BumpTest.Run(car, initialCompressionSpeed: 2.0);

            Assert.NotNull(car);
            Assert.InRange(car.NaturalFrequencyHz, 1.9, 2.1);  // 50 N/mm on 310 kg
            Assert.InRange(car.BumpDampingRatio, 0.6, 0.75);   // 5600 N·s/m
            Assert.Equal(1.2, car.FastBumpThreshold);
            Assert.NotNull(result.SettlingTime);
            Assert.InRange(result.SettlingTime.Value, 0.1, 1.5);
            Assert.InRange(result.PeakCompression, 0.03, 0.15);
        }

        [Fact]
        public void Missing_spring_or_damper_values_give_no_quarter_car()
        {
            var setup = CarSetupMapper.Read(RbrSetup.Core.Lsp.LspParser.Parse(
                "((\"CarSetup\" SpringDamperLF (\":-D\" SpringStiffness 50000)))"));

            Assert.Null(QuarterCar.FromSetup(setup, Corner.FrontLeft, 300));
        }

        [Fact]
        public void Invalid_inputs_are_rejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new QuarterCar(0, Spring, 1, 1, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new QuarterCar(Mass, Spring, -1, 1, 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => BumpTest.Run(Car(1, 1), 1, duration: 0));
        }
    }
}
