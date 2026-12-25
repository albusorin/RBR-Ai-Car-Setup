using System;
using System.Linq;
using RbrSetup.Core.Gearing;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class GearingTests
    {
        [Fact]
        public void Speed_follows_rpm_radius_and_ratio()
        {
            // 7000 rpm = 116.67 rev/s; × 2π × 0.32 m = 234.57 m/s at the gearbox; ÷ 12 = 19.55 m/s = 70.37 km/h.
            Assert.Equal(70.37, GearingCalculator.SpeedKmh(7000, 12, 0.32), 2);
        }

        [Fact]
        public void Calculates_top_speed_and_rpm_drop_per_gear()
        {
            var input = new GearingInput(new[] { ("1st", 3.0), ("2nd", 2.0) }, 4.0, 1.0, 0.32, 7000);

            var results = GearingCalculator.Calculate(input);

            Assert.Equal(2, results.Count);
            Assert.Equal(12.0, results[0].TotalRatio);
            Assert.Equal(70.37, results[0].SpeedAtRedlineKmh, 2);
            Assert.Equal(105.56, results[1].SpeedAtRedlineKmh, 2);
            Assert.Equal(7000 * 2.0 / 3.0, results[0].RpmAfterUpshift.Value, 6);
            Assert.Null(results[1].RpmAfterUpshift);
            Assert.Equal(results[0].SpeedAtRedlineKmh / 7, results[0].KmhPer1000Rpm, 6);
        }

        [Fact]
        public void Drop_gear_adds_to_the_total_ratio()
        {
            var input = new GearingInput(new[] { ("1st", 3.0) }, 4.0, 1.5, 0.32, 7000);

            Assert.Equal(18.0, GearingCalculator.Calculate(input)[0].TotalRatio, 9);
        }

        [Fact]
        public void Invalid_input_is_rejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new GearingInput(new[] { ("1st", 0.0) }, 4, 1, 0.32, 7000));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GearingInput(new[] { ("1st", 3.0) }, 4, 1, 0, 7000));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GearRatioTable().Set(RatioKind.Gear, 1, -2));
        }

        [Fact]
        public void Resolves_the_sample_ids_through_the_table()
        {
            var setup = SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;
            var table = new GearRatioTable();
            double[] ratios = { 3.2, 2.3, 1.8, 1.45, 1.2, 1.0 };
            for (int i = 0; i < ratios.Length; i++) table.Set(RatioKind.Gear, i + 3, ratios[i]); // slots 2-7 use IDs 3-8
            table.Set(RatioKind.FinalDrive, 9, 4.5);
            table.Set(RatioKind.DropGear, 11, 1.1);

            var resolution = SetupGearing.Resolve(setup, table, firstForwardSlot: 2);

            Assert.Equal(8, resolution.Gears.Count);
            Assert.Equal(new[] { "Slot 0", "Slot 1", "1st", "2nd", "3rd", "4th", "5th", "6th" },
                         resolution.Gears.Select(g => g.Name));
            Assert.True(resolution.IsComplete);

            var input = resolution.ToInput(0.32, 7500);
            Assert.Equal(6, input.ForwardGears.Count);
            Assert.Equal(4.5, input.FinalDriveRatio);
            Assert.Equal(1.1, input.DropGearRatio);
        }

        [Fact]
        public void Missing_ratios_are_listed_and_block_the_chart()
        {
            var setup = SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;
            var table = new GearRatioTable();
            table.Set(RatioKind.Gear, 3, 3.2);

            var resolution = SetupGearing.Resolve(setup, table, firstForwardSlot: 2);

            Assert.False(resolution.IsComplete);
            Assert.Null(resolution.ToInput(0.32, 7500));
            // 5 forward gears without ratios + final drive + drop gear; slots 0-1 are not required.
            Assert.Equal(7, resolution.Missing.Count);
        }

        [Theory]
        [InlineData(1, "1st")]
        [InlineData(2, "2nd")]
        [InlineData(3, "3rd")]
        [InlineData(4, "4th")]
        [InlineData(11, "11th")]
        [InlineData(22, "22nd")]
        public void Ordinals(int n, string expected) => Assert.Equal(expected, SetupGearing.Ordinal(n));
    }
}
