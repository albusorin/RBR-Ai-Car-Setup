using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class ParameterCatalogTests
    {
        [Fact]
        public void Ids_are_unique_and_ordered()
        {
            var all = ParameterCatalog.All;

            Assert.Equal(all.Count, all.Select(d => d.Id).Distinct().Count());
            Assert.Equal(Enumerable.Range(0, all.Count), all.Select(d => d.Order));
        }

        [Fact]
        public void Covers_every_number_in_the_sample()
        {
            // 17 per corner x 4, Car 3, Drive 15, VehicleControlUnit 178.
            Assert.Equal(264, ParameterCatalog.All.Count);

            var setup = SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;
            Assert.All(ParameterCatalog.All, d => Assert.True(setup.IsPresent(d), d.Id));
        }

        [Fact]
        public void Every_tab_has_parameters()
        {
            foreach (ParameterGroup group in System.Enum.GetValues(typeof(ParameterGroup)))
                Assert.NotEmpty(ParameterCatalog.InGroup(group));
        }

        [Fact]
        public void Corner_parameters_go_to_the_matching_axle_tab()
        {
            foreach (var d in ParameterCatalog.All.Where(d => d.Corner.HasValue && d.Group != ParameterGroup.Tyres))
            {
                var expected = d.Corner.Value.IsFront() ? ParameterGroup.Front : ParameterGroup.Rear;
                Assert.Equal(expected, d.Group);
            }
        }

        [Fact]
        public void Lookup_by_block_and_key()
        {
            var definition = ParameterCatalog.Get(LspKeys.Wheel(Corner.FrontRight), LspKeys.TopMountPosition, 1);

            Assert.Equal("WheelRF.vecTopMountPosition[1]", definition.Id);
            Assert.Equal(Corner.FrontRight, definition.Corner);
            Assert.Equal("Top mount Y (longitudinal) (FR)", definition.FullName);
        }

        [Fact]
        public void Unknown_id_throws()
        {
            Assert.Throws<System.Collections.Generic.KeyNotFoundException>(() => ParameterCatalog.Get("Nope.Nothing"));
            Assert.False(ParameterCatalog.TryGet("Nope.Nothing", out _));
        }
    }
}
