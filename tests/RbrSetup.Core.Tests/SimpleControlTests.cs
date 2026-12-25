using System.Linq;
using RbrSetup.Core.Lsp;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simple;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class SimpleControlTests
    {
        private static CarSetup LoadSample() => SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

        [Fact]
        public void Catalog_has_unique_ids_and_every_control_works_on_the_sample()
        {
            var setup = LoadSample();

            Assert.Equal(21, SimpleCatalog.All.Count);
            Assert.Equal(SimpleCatalog.All.Count, SimpleCatalog.All.Select(c => c.Id).Distinct().Count());
            Assert.All(SimpleCatalog.All, c =>
            {
                Assert.True(c.IsAvailable(setup), c.Id);
                Assert.NotNull(c.GetDisplay(setup));
                Assert.False(c.IsUneven(setup), c.Id);
            });
        }

        [Fact]
        public void Axle_control_reads_and_sets_both_wheels()
        {
            var setup = LoadSample();
            var springs = SimpleCatalog.Get("front-springs");

            Assert.Equal(50, springs.GetDisplay(setup));
            Assert.Equal("N/mm", springs.Unit);

            Assert.Equal(60, springs.SetDisplay(setup, 60));
            Assert.Equal(60000, setup.FrontLeft.Springs.Stiffness);
            Assert.Equal(60000, setup.FrontRight.Springs.Stiffness);
            Assert.Equal(45000, setup.RearLeft.Springs.Stiffness); // rear untouched
        }

        [Fact]
        public void Uneven_sides_show_the_average_and_setting_makes_them_equal()
        {
            var setup = LoadSample();
            setup.FrontRight.Springs.Stiffness = 52000;
            var springs = SimpleCatalog.Get("front-springs");

            Assert.True(springs.IsUneven(setup));
            Assert.Equal(51, springs.GetDisplay(setup));

            springs.SetDisplay(setup, 51);
            Assert.False(springs.IsUneven(setup));
            Assert.Equal(51000, setup.FrontLeft.Springs.Stiffness);
        }

        [Fact]
        public void Values_are_clamped_to_the_range()
        {
            var setup = LoadSample();

            Assert.Equal(250, SimpleCatalog.Get("front-springs").SetDisplay(setup, 900));
            Assert.Equal(1.0, SimpleCatalog.Get("rear-tyres").SetDisplay(setup, 0.2));
        }

        [Fact]
        public void Camber_is_shown_in_degrees()
        {
            var setup = LoadSample();
            var camber = SimpleCatalog.Get("front-camber");

            Assert.Equal(-2.8648, camber.GetDisplay(setup).Value, 4);
            camber.SetDisplay(setup, -2);
            Assert.Equal(-2 * System.Math.PI / 180, setup.FrontLeft.Alignment.Camber.Value, 9);
        }

        [Fact]
        public void Damping_scales_rebound_and_fast_bump_with_bump()
        {
            var setup = LoadSample();
            var damping = SimpleCatalog.Get("front-damping");

            Assert.Equal(5600, damping.GetDisplay(setup));
            damping.SetDisplay(setup, 11200); // twice as firm

            Assert.Equal(11200, setup.FrontLeft.Dampers.Bump);
            Assert.Equal(10400, setup.FrontLeft.Dampers.Rebound.Value, 6);
            Assert.Equal(16800, setup.FrontRight.Dampers.FastBump.Value, 6);
            Assert.Equal(1.2, setup.FrontLeft.Dampers.FastBumpThreshold); // not a damping rate, untouched
            Assert.Equal(4800, setup.RearLeft.Dampers.Bump);
        }

        [Fact]
        public void Brake_bias_keeps_the_total_and_brake_force_keeps_the_bias()
        {
            var setup = LoadSample();
            var bias = SimpleCatalog.Get("brake-bias");
            var force = SimpleCatalog.Get("brake-force");

            Assert.Equal(58.33, bias.GetDisplay(setup).Value, 2);
            Assert.Equal(120, force.GetDisplay(setup).Value, 6);

            bias.SetDisplay(setup, 60);
            Assert.Equal(120, force.GetDisplay(setup).Value, 6);

            force.SetDisplay(setup, 130);
            Assert.Equal(60, bias.GetDisplay(setup).Value, 6);
            Assert.Equal(78, setup.Brakes.FrontPressure.Value / 1e5, 6);
        }

        [Fact]
        public void Controls_whose_parameters_are_missing_are_unavailable()
        {
            var setup = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" Car (\"Car\" MaxSteeringLock 1.4)))"));

            var available = SimpleCatalog.All.Where(c => c.IsAvailable(setup)).Select(c => c.Id).ToList();

            Assert.Equal(new[] { "steering-lock" }, available);
            Assert.Null(SimpleCatalog.Get("front-springs").GetDisplay(setup));
            Assert.Null(SimpleCatalog.Get("brake-force").SetDisplay(setup, 100));
        }

        [Fact]
        public void Targets_list_every_parameter_a_control_can_change()
        {
            Assert.Equal(6, SimpleCatalog.Get("front-damping").Targets.Count); // bump, rebound, fast bump × 2
            Assert.Equal(2, SimpleCatalog.Get("brake-bias").Targets.Count);
            Assert.Single(SimpleCatalog.Get("center-diff").Targets);
        }
    }
}
