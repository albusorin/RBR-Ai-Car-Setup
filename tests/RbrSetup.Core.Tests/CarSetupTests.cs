using System;
using System.Collections.Generic;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class CarSetupTests
    {
        private static CarSetup LoadSample() => SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

        private static ParameterDefinition TyreLF => ParameterCatalog.Get(LspKeys.Tyre(Corner.FrontLeft), LspKeys.Pressure);

        [Fact]
        public void Setting_above_max_clamps_to_max()
        {
            var setup = LoadSample();

            double applied = setup.SetDisplay(TyreLF, 10);

            Assert.Equal(3.5, applied);
            Assert.Equal(350000, setup.Tyres.GetPressure(Corner.FrontLeft));
        }

        [Fact]
        public void Setting_below_min_clamps_to_min()
        {
            var setup = LoadSample();

            setup.FrontLeft.Springs.Stiffness = 1;

            Assert.Equal(10000, setup.FrontLeft.Springs.Stiffness);
        }

        [Fact]
        public void Integer_parameters_are_rounded()
        {
            var setup = LoadSample();

            setup.FrontLeft.TopMount.Slot = 6.4;
            Assert.Equal(6, setup.FrontLeft.TopMount.Slot);

            setup.Gearbox.SetGearId(2, 4.5);
            Assert.Equal(5, setup.Gearbox.GetGearId(2));
        }

        [Fact]
        public void In_range_values_are_stored_exactly()
        {
            var setup = LoadSample();

            setup.RearLeft.Springs.Length = 0.3123456;

            Assert.Equal(0.3123456, setup.RearLeft.Springs.Length);
        }

        [Fact]
        public void Display_values_have_no_conversion_noise()
        {
            var setup = LoadSample();
            var length = ParameterCatalog.Get(LspKeys.SpringDamper(Corner.FrontLeft), LspKeys.HelperSpringLength);

            Assert.Equal(60, setup.GetDisplay(length)); // 0.06 m, without floating-point noise
            setup.SetDisplay(length, 80);
            Assert.Equal(0.08, setup.FrontLeft.Springs.HelperLength);
        }

        [Fact]
        public void Change_event_fires_once_with_old_and_new_values()
        {
            var setup = LoadSample();
            var events = new List<(string Id, double Old, double New)>();
            setup.ValueChanged += (d, oldValue, newValue) => events.Add((d.Id, oldValue, newValue));

            setup.AntiRollBars.Rear = 32000;
            setup.AntiRollBars.Rear = 32000; // same value: no event

            Assert.Single(events);
            Assert.Equal(("Car.RearRollBarStiffness", 28000.0, 32000.0), events[0]);
        }

        [Fact]
        public void Brake_bias_keeps_total_pressure()
        {
            var setup = LoadSample();
            double total = setup.Brakes.FrontPressure.Value + setup.Brakes.RearPressure.Value;

            setup.Brakes.FrontBias = 0.6;

            Assert.Equal(0.6, setup.Brakes.FrontBias.Value, 9);
            Assert.Equal(total, setup.Brakes.FrontPressure.Value + setup.Brakes.RearPressure.Value, 6);
            Assert.Equal(7200000, setup.Brakes.FrontPressure.Value, 6);
        }

        [Fact]
        public void Clone_is_independent()
        {
            var setup = LoadSample();
            var copy = setup.Clone();

            copy.FrontLeft.Dampers.Rebound = 6000;

            Assert.Equal(6000, copy.FrontLeft.Dampers.Rebound);
            Assert.Equal(5200, setup.FrontLeft.Dampers.Rebound);
        }

        [Fact]
        public void Null_and_non_finite_values_are_rejected()
        {
            var setup = LoadSample();

            Assert.Throws<ArgumentNullException>(() => setup.FrontLeft.Springs.Stiffness = null);
            Assert.Throws<ArgumentOutOfRangeException>(() => setup.Set(TyreLF, double.NaN));
        }

        [Fact]
        public void Out_of_range_index_is_rejected()
        {
            var setup = LoadSample();

            Assert.Throws<ArgumentOutOfRangeException>(() => setup.Gearbox.GetGearId(8));
            Assert.Throws<ArgumentOutOfRangeException>(() => setup.Differential.Rear.GetThrottleLock(11));
        }
    }
}
