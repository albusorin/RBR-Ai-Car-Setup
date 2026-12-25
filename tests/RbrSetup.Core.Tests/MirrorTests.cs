using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class MirrorTests
    {
        private static CarSetup LoadSample() => SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

        [Theory]
        [InlineData("SpringDamperLF.SpringStiffness", "SpringDamperRF.SpringStiffness")]
        [InlineData("WheelRB.WheelAxisInclination", "WheelLB.WheelAxisInclination")]
        [InlineData("TyreLB.Pressure", "TyreRB.Pressure")]
        [InlineData("WheelLF.vecTopMountPosition[2]", "WheelRF.vecTopMountPosition[2]")]
        public void Finds_the_other_side(string id, string expectedMirrorId)
        {
            Assert.True(ParameterCatalog.TryGetMirror(ParameterCatalog.Get(id), out var mirror));
            Assert.Equal(expectedMirrorId, mirror.Id);
        }

        [Fact]
        public void Every_corner_parameter_has_a_mirror_that_points_back()
        {
            foreach (var definition in ParameterCatalog.All)
            {
                if (!definition.Corner.HasValue) continue;

                Assert.True(ParameterCatalog.TryGetMirror(definition, out var mirror), definition.Id);
                Assert.True(ParameterCatalog.TryGetMirror(mirror, out var back));
                Assert.Same(definition, back);
            }
        }

        [Fact]
        public void Car_wide_parameters_have_no_mirror()
        {
            Assert.False(ParameterCatalog.TryGetMirror(ParameterCatalog.Get("Car.FrontRollBarStiffness"), out _));
        }

        [Fact]
        public void Linked_edit_sets_both_sides()
        {
            var setup = LoadSample();
            var springLF = ParameterCatalog.Get("SpringDamperLF.SpringStiffness");

            setup.SetDisplayLinked(springLF, 60, linkSides: true);

            Assert.Equal(60000, setup.FrontLeft.Springs.Stiffness);
            Assert.Equal(60000, setup.FrontRight.Springs.Stiffness);
        }

        [Fact]
        public void Unlinked_edit_sets_one_side()
        {
            var setup = LoadSample();

            setup.SetDisplayLinked(ParameterCatalog.Get("SpringDamperLB.DampingBump"), 5000, linkSides: false);

            Assert.Equal(5000, setup.RearLeft.Dampers.Bump);
            Assert.Equal(4800, setup.RearRight.Dampers.Bump);
        }

        [Fact]
        public void Linked_lateral_position_is_mirrored()
        {
            var setup = LoadSample();

            setup.SetDisplayLinked(ParameterCatalog.Get("WheelLF.vecTopMountPosition"), 560, linkSides: true);

            Assert.Equal(0.56, setup.FrontLeft.TopMount.X);
            Assert.Equal(-0.56, setup.FrontRight.TopMount.X);
        }
    }
}
