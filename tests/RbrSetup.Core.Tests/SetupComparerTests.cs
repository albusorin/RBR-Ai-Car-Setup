using System.Linq;
using RbrSetup.Core.Editing;
using RbrSetup.Core.Lsp;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class SetupComparerTests
    {
        private static CarSetup LoadSample() => SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

        [Fact]
        public void Identical_setups_have_no_differences()
        {
            var a = LoadSample();

            Assert.Empty(SetupComparer.Compare(a, a.Clone()));
        }

        [Fact]
        public void A_changed_value_is_listed_with_its_delta_in_display_units()
        {
            var a = LoadSample();
            var b = a.Clone();
            b.FrontLeft.Springs.Stiffness = 52000;

            var difference = Assert.Single(SetupComparer.Compare(a, b));

            Assert.Equal("SpringDamperLF.SpringStiffness", difference.Definition.Id);
            Assert.Equal(DifferenceKind.Changed, difference.Kind);
            Assert.Equal(50000, difference.A);
            Assert.Equal(52000, difference.B);
            Assert.Equal(50, difference.DisplayA);
            Assert.Equal(52, difference.DisplayB);
            Assert.Equal(2, difference.DisplayDelta.Value, 9);
            Assert.Equal(0.04, difference.RelativeChange.Value, 9);
        }

        [Fact]
        public void Differences_come_in_catalog_order()
        {
            var a = LoadSample();
            var b = a.Clone();
            b.Tyres.SetPressure(Corner.RearRight, 200000);   // Tyres tab, near the end of the catalog
            b.AntiRollBars.Front = 25000;                     // Front tab, at the start

            var ids = SetupComparer.Compare(a, b).Select(d => d.Definition.Id).ToList();

            Assert.Equal(new[] { "Car.FrontRollBarStiffness", "TyreRB.Pressure" }, ids);
        }

        [Fact]
        public void Parameters_only_one_file_has_are_listed_separately()
        {
            var a = LoadSample();
            var b = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" Car (\"Car\" MaxSteeringLock 1.2)))"));

            var differences = SetupComparer.Compare(a, b);

            Assert.Equal(ParameterCatalog.All.Count, differences.Count);
            Assert.Equal(DifferenceKind.Changed, differences.Single(d => d.Definition.Id == "Car.MaxSteeringLock").Kind);
            Assert.All(differences.Where(d => d.Definition.Id != "Car.MaxSteeringLock"),
                       d => Assert.Equal(DifferenceKind.OnlyInA, d.Kind));
            Assert.Null(differences.First(d => d.Kind == DifferenceKind.OnlyInA).DisplayDelta);

            var swapped = SetupComparer.Compare(b, a);
            Assert.Contains(swapped, d => d.Kind == DifferenceKind.OnlyInB);
        }

        [Fact]
        public void Missing_parameters_can_be_left_out()
        {
            var a = LoadSample();
            var b = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" Car (\"Car\" MaxSteeringLock 1.2)))"));

            Assert.Single(SetupComparer.Compare(a, b, includeMissing: false));
        }

        [Fact]
        public void Arithmetic_noise_is_not_a_difference()
        {
            var a = LoadSample();
            var b = a.Clone();
            double bias = b.Brakes.FrontBias.Value;
            b.Brakes.FrontBias = 0.6;
            b.Brakes.FrontBias = bias; // back to where it was, through floating-point rescaling

            Assert.Empty(SetupComparer.Compare(a, b));
        }

        [Fact]
        public void Counts_per_tab()
        {
            var a = LoadSample();
            var b = a.Clone();
            b.FrontLeft.Springs.Stiffness = 52000;
            b.FrontRight.Springs.Stiffness = 52000;
            b.Tyres.SetPressure(Corner.RearLeft, 200000);

            var counts = SetupComparer.CountByGroup(SetupComparer.Compare(a, b));

            Assert.Equal(2, counts[ParameterGroup.Front]);
            Assert.Equal(1, counts[ParameterGroup.Tyres]);
            Assert.False(counts.ContainsKey(ParameterGroup.Rear));
        }
    }
}
