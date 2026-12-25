using System.Linq;
using RbrSetup.Core.Lsp;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class LspParserTests
    {
        [Fact]
        public void Finds_all_top_level_blocks_in_order()
        {
            var carSetup = SampleFiles.LoadCarSetup(SampleFiles.Gravel);

            Assert.NotNull(carSetup);
            Assert.Equal(
                new[]
                {
                    "Car", "Drive", "Engine", "VehicleControlUnit",
                    "WheelLF", "WheelRF", "WheelLB", "WheelRB",
                    "SpringDamperLF", "SpringDamperRF", "SpringDamperLB", "SpringDamperRB",
                    "TyreLF", "TyreRF", "TyreLB", "TyreRB"
                },
                carSetup.Entries.Select(e => e.Key));
        }

        [Fact]
        public void Every_top_level_entry_holds_a_named_block()
        {
            var carSetup = SampleFiles.LoadCarSetup(SampleFiles.Gravel);

            Assert.Equal("Car", carSetup.FindBlock("Car").Name);
            Assert.All(carSetup.Entries.Skip(1), e => Assert.Equal(":-D", e.Block.Name));
        }

        [Fact]
        public void Reads_simple_numbers()
        {
            var car = SampleFiles.LoadCarSetup(SampleFiles.Gravel).FindBlock("Car");

            Assert.Equal(1.35, car.FindEntry("MaxSteeringLock").GetNumber());
            Assert.Equal(22000.0, car.FindEntry("FrontRollBarStiffness").GetNumber());
            Assert.Equal(28000.0, car.FindEntry("RearRollBarStiffness").GetNumber());
        }

        [Fact]
        public void Reads_entry_with_several_values()
        {
            var wheel = SampleFiles.LoadCarSetup(SampleFiles.Gravel).FindBlock("WheelLF");
            var entry = wheel.FindEntry("vecTopMountPosition");

            Assert.Equal(3, entry.Values.Count);
            Assert.Equal(0.55, entry.GetNumber(0));
            Assert.Equal(-2.55, entry.GetNumber(1));
            Assert.Equal(0.72, entry.GetNumber(2));
            Assert.Equal("+0.55", entry.GetValueAtom(0).Text); // original text is kept
        }

        [Fact]
        public void Splits_two_entries_written_on_one_line()
        {
            var vcu = SampleFiles.LoadCarSetup(SampleFiles.Gravel).FindBlock("VehicleControlUnit");

            Assert.Equal(10, vcu.FindEntry("CenterSpeedMapVelocity_02").GetNumber());
            Assert.Single(vcu.FindEntry("CenterSpeedMapVelocity_02").Values);
            Assert.Equal(0.15, vcu.FindEntry("CenterSpeedMapFactor_02").GetNumber());
        }

        [Fact]
        public void Counts_entries_per_block()
        {
            var carSetup = SampleFiles.LoadCarSetup(SampleFiles.Gravel);

            Assert.Equal(3, carSetup.FindBlock("Car").Entries.Count);
            Assert.Equal(15, carSetup.FindBlock("Drive").Entries.Count);
            Assert.Equal(178, carSetup.FindBlock("VehicleControlUnit").Entries.Count);
            Assert.Equal(5, carSetup.FindBlock("WheelRB").Entries.Count);
            Assert.Equal(9, carSetup.FindBlock("SpringDamperLB").Entries.Count);
            Assert.Single(carSetup.FindBlock("TyreRF").Entries);
        }

        [Fact]
        public void Key_lookup_is_case_insensitive()
        {
            var damper = SampleFiles.LoadCarSetup(SampleFiles.Gravel).FindBlock("springdamperlf");

            Assert.Equal(50000, damper.FindEntry("springstiffness").GetNumber());
        }

        [Fact]
        public void Missing_close_paren_reports_where_the_list_opened()
        {
            var ex = Assert.Throws<LspParseException>(() => LspParser.Parse("((\"CarSetup\"\n Car (\"Car\" A 1)\n"));

            // The innermost unclosed list is the CarSetup block, opened by the second '('.
            Assert.Contains("opened at line 1, column 2", ex.Message);
        }

        [Fact]
        public void Extra_close_paren_is_rejected()
        {
            var ex = Assert.Throws<LspParseException>(() => LspParser.Parse("(A 1))"));

            Assert.Equal(1, ex.Line);
            Assert.Equal(6, ex.Column);
        }
    }
}
