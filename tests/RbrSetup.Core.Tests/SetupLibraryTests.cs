using System;
using System.IO;
using System.Linq;
using System.Threading;
using RbrSetup.Core.Library;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public sealed class SetupLibraryTests : IDisposable
    {
        private readonly string _root;

        public SetupLibraryTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "rbr-library-" + Guid.NewGuid().ToString("N"));
            string sample = SampleFiles.PathOf(SampleFiles.Gravel);

            Write(@"Cars/Lancer/d_gravel.lsp", File.ReadAllBytes(sample));
            Write(@"Cars/Lancer/d_tarmac.lsp", File.ReadAllBytes(sample));
            Write(@"Cars/Lancer/fast_stage.lsp", File.ReadAllBytes(sample));
            Write(@"SavedGames/my_snow.lsp",
                SampleFiles.ReadBytes(SampleFiles.Gravel).Concat(new byte[] { (byte)'\r', (byte)'\n' }).ToArray());
            Write(@"Physics/Lancer/common.lsp", System.Text.Encoding.ASCII.GetBytes("((\"Physics\" Mass 1230))"));
            Write(@"Cars/Lancer/broken.lsp", System.Text.Encoding.ASCII.GetBytes("((\"CarSetup\" Car (\"Car\" A 1)"));
            Write(@"Cars/Lancer/readme.txt", System.Text.Encoding.ASCII.GetBytes("\"CarSetup\""));
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch (IOException) { }
        }

        [Fact]
        public void Finds_only_files_that_are_setups()
        {
            var entries = SetupLibrary.Scan(_root);

            Assert.Equal(new[] { "d_gravel", "d_tarmac", "fast_stage", "my_snow" },
                         entries.Select(e => e.SetupName).OrderBy(n => n));
        }

        [Fact]
        public void Groups_by_folder_with_defaults_first()
        {
            var entries = SetupLibrary.Scan(_root);

            var lancer = entries.Where(e => e.CarName == "Lancer").ToList();
            Assert.Equal(new[] { "d_gravel", "d_tarmac", "fast_stage" }, lancer.Select(e => e.SetupName));
            Assert.True(lancer[0].IsDefault);
            Assert.False(lancer[2].IsDefault);
            Assert.Equal(Path.Combine("Cars", "Lancer"), lancer[0].RelativeFolder);

            Assert.Equal("SavedGames", entries.Single(e => e.SetupName == "my_snow").CarName);
        }

        [Fact]
        public void Detects_surfaces_from_the_name()
        {
            var entries = SetupLibrary.Scan(_root).ToDictionary(e => e.SetupName);

            Assert.Equal(Surface.Gravel, entries["d_gravel"].Surface);
            Assert.Equal(Surface.Tarmac, entries["d_tarmac"].Surface);
            Assert.Equal(Surface.Snow, entries["my_snow"].Surface);
            Assert.Equal(Surface.Unknown, entries["fast_stage"].Surface);
            Assert.Equal(Surface.Tarmac, SetupLibrary.DetectSurface("Asphalt_Wet.lsp"));
        }

        [Fact]
        public void Reads_headline_values_for_the_tiles()
        {
            var entry = SetupLibrary.Scan(_root).First(e => e.SetupName == "d_gravel");

            Assert.Equal(50, entry.FrontSprings);
            Assert.Equal(45, entry.RearSprings);
            Assert.Equal(20, entry.FrontRideHeight);
            Assert.Equal(35, entry.RearRideHeight);
            Assert.Equal(58.33, entry.BrakeBias.Value, 2);
            Assert.Equal(2.2, entry.FrontTyres);
        }

        [Fact]
        public void Missing_folder_gives_an_empty_list()
        {
            Assert.Empty(SetupLibrary.Scan(Path.Combine(_root, "does-not-exist")));
            Assert.Empty(SetupLibrary.Scan(""));
        }

        [Fact]
        public void Scan_can_be_cancelled()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.Throws<OperationCanceledException>(() => SetupLibrary.Scan(_root, cancellation.Token));
            }
        }

        [Fact]
        public void Stops_after_the_file_limit()
        {
            Assert.True(SetupLibrary.Scan(_root, maxFiles: 2).Count <= 2);
        }

        [Fact]
        public void Reports_progress()
        {
            int last = 0;
            SetupLibrary.Scan(_root, progress: new SyncProgress(n => last = n));

            Assert.Equal(4, last);
        }

        private void Write(string relativePath, byte[] bytes)
        {
            string path = Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
        }

        /// <summary>Progress&lt;T&gt; posts asynchronously; this reports immediately, so the test can check it.</summary>
        private sealed class SyncProgress : IProgress<int>
        {
            private readonly Action<int> _report;
            public SyncProgress(Action<int> report) => _report = report;
            public void Report(int value) => _report(value);
        }
    }
}
