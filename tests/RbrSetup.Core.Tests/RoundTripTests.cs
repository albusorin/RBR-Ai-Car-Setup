using System.IO;
using System.Text;
using RbrSetup.Core.Lsp;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class RoundTripTests
    {
        [Theory]
        [MemberData(nameof(SampleFiles.All), MemberType = typeof(SampleFiles))]
        public void Sample_file_round_trips_byte_identical(string fileName)
        {
            byte[] original = SampleFiles.ReadBytes(fileName);

            var document = LspFile.Parse(original);

            Assert.Equal(original, LspFile.ToBytes(document));
        }

        [Theory]
        [InlineData("\n")]
        [InlineData("\r\n")]
        public void Line_endings_are_preserved(string newline)
        {
            string text = SampleFiles.ReadText(SampleFiles.Gravel)
                                     .Replace("\r\n", "\n")
                                     .Replace("\n", newline);

            Assert.Equal(text, LspWriter.Write(LspParser.Parse(text)));
        }

        [Fact]
        public void Comments_and_odd_whitespace_are_preserved()
        {
            const string text =
                "; header comment\n" +
                "((\"CarSetup\"   ; trailing comment\n" +
                " Car\t(\"Car\"\n" +
                "\t\tMaxSteeringLock   1.4\t  \n" +
                "   ; ;; nested ; semicolons\n" +
                " )))\n" +
                "; footer, no final newline";

            Assert.Equal(text, LspWriter.Write(LspParser.Parse(text)));
        }

        [Fact]
        public void Utf8_bom_is_preserved()
        {
            byte[] original = Encoding.UTF8.GetPreamble();
            original = Concat(original, Encoding.ASCII.GetBytes("((\"CarSetup\" Car (\"Car\" A 1)))\r\n"));

            var document = LspFile.Parse(original);

            Assert.True(document.HasUtf8Bom);
            Assert.Equal(original, LspFile.ToBytes(document));
        }

        [Fact]
        public void Non_ascii_bytes_without_bom_are_preserved()
        {
            // 0xE9 is "é" in Windows-1252; a comment written in an old editor might contain it.
            byte[] original = Concat(Encoding.ASCII.GetBytes("; caf"), new byte[] { 0xE9 },
                                     Encoding.ASCII.GetBytes("\n(A 1)"));

            Assert.Equal(original, LspFile.ToBytes(LspFile.Parse(original)));
        }

        [Fact]
        public void Save_then_load_gives_identical_file()
        {
            byte[] original = SampleFiles.ReadBytes(SampleFiles.Gravel);
            string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".lsp");
            try
            {
                LspFile.Save(LspFile.Parse(original), path);
                LspFile.Save(LspFile.Load(path), path); // second save exercises the replace-existing path

                Assert.Equal(original, File.ReadAllBytes(path));
                Assert.False(File.Exists(path + ".tmp"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static byte[] Concat(params byte[][] parts)
        {
            using (var stream = new MemoryStream())
            {
                foreach (var part in parts) stream.Write(part, 0, part.Length);
                return stream.ToArray();
            }
        }
    }
}
