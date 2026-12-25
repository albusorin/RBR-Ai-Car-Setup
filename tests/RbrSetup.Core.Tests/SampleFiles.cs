using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RbrSetup.Core.Lsp;

namespace RbrSetup.Core.Tests
{
    /// <summary>Access to the .lsp files in the Samples folder (copied to the test output directory).</summary>
    public static class SampleFiles
    {
        public const string Gravel = "d_gravel.lsp";

        public static string SamplesDirectory => Path.Combine(AppContext.BaseDirectory, "Samples");

        public static string PathOf(string fileName) => Path.Combine(SamplesDirectory, fileName);

        public static byte[] ReadBytes(string fileName) => File.ReadAllBytes(PathOf(fileName));

        /// <summary>Sample text decoded the same way LspFile does it, for string-level comparisons.</summary>
        public static string ReadText(string fileName) =>
            Encoding.GetEncoding(28591).GetString(ReadBytes(fileName));

        public static LspList LoadCarSetup(string fileName)
        {
            var document = LspFile.Load(PathOf(fileName));
            return document.FindList("CarSetup");
        }

        /// <summary>xUnit MemberData source: one test case per sample file.</summary>
        public static IEnumerable<object[]> All() =>
            Directory.GetFiles(SamplesDirectory, "*.lsp")
                     .Select(path => new object[] { Path.GetFileName(path) });
    }
}
