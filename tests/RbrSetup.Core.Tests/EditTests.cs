using System;
using RbrSetup.Core.Lsp;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class EditTests
    {
        [Fact]
        public void Editing_one_value_changes_only_that_value()
        {
            string original = SampleFiles.ReadText(SampleFiles.Gravel);
            var document = LspParser.Parse(original);
            var stiffness = document.FindList("CarSetup").FindBlock("SpringDamperLF").FindEntry("SpringStiffness");
            var atom = stiffness.GetValueAtom();
            int offset = atom.Token.Offset;

            stiffness.SetNumber(52000);

            string expected = original.Substring(0, offset) + "52000" + original.Substring(offset + "50000".Length);
            Assert.Equal(expected, LspWriter.Write(document));
        }

        [Fact]
        public void Edited_file_reparses_with_new_value_and_others_untouched()
        {
            var document = LspParser.Parse(SampleFiles.ReadText(SampleFiles.Gravel));
            document.FindList("CarSetup").FindBlock("SpringDamperLF").FindEntry("SpringStiffness").SetNumber(52000);

            var reparsed = LspParser.Parse(LspWriter.Write(document)).FindList("CarSetup");

            Assert.Equal(52000, reparsed.FindBlock("SpringDamperLF").FindEntry("SpringStiffness").GetNumber());
            Assert.Equal(50000, reparsed.FindBlock("SpringDamperRF").FindEntry("SpringStiffness").GetNumber());
        }

        [Fact]
        public void Editing_keeps_the_original_number_style()
        {
            var wheel = LspParser.Parse(SampleFiles.ReadText(SampleFiles.Gravel))
                                 .FindList("CarSetup").FindBlock("WheelLF");
            var rod = wheel.FindEntry("SteeringRodLength");
            var mount = wheel.FindEntry("vecTopMountPosition");

            rod.SetNumber(0.34);
            mount.SetNumber(-2.6, 1);

            Assert.Equal("+0.3400", rod.GetValueAtom().Text);
            Assert.Equal("-2.600", mount.GetValueAtom(1).Text);
            Assert.Equal("+0.55", mount.GetValueAtom(0).Text);
        }

        [Theory]
        [InlineData("1 2")]
        [InlineData("(")]
        [InlineData("Symbol")]
        [InlineData(" 5")]
        public void Raw_text_must_be_one_token_of_the_same_kind(string badText)
        {
            var atom = FirstValueOf("(A 1)", out _);

            Assert.Throws<ArgumentException>(() => atom.SetRawText(badText));
        }

        [Fact]
        public void Raw_text_accepts_a_valid_number()
        {
            var atom = FirstValueOf("(A 1)", out var document);

            atom.SetRawText("2.50");

            Assert.Equal("(A 2.50)", LspWriter.Write(document));
        }

        private static LspAtom FirstValueOf(string source, out LspDocument document)
        {
            document = LspParser.Parse(source);
            var list = (LspList)document.Nodes[0];
            return list.Entries[0].GetValueAtom();
        }
    }
}
