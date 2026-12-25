using System;
using System.IO;
using RbrSetup.Core.Library;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class RsfSelectionTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "rsfsel-" + Guid.NewGuid().ToString("N"));
        private string Cache => Path.Combine(_root, "rsfdata", "cache");

        public RsfSelectionTests() => Directory.CreateDirectory(Cache);

        public void Dispose() => Directory.Delete(_root, true);

        private void Write(string name, string text) => File.WriteAllText(Path.Combine(Cache, name), text);

        [Fact]
        public void ParsesRecentIni()
        {
            RsfSelectionReader.ParseRecent("[PracticeCar]\r\nid = 11\r\n\r\n[PracticeStage]\r\nid = 363\r\n", out string car, out string stage);
            Assert.Equal("11", car);
            Assert.Equal("363", stage);
        }

        [Fact]
        public void ResolvesNamesFolderAndSurface()
        {
            Write("recent.ini", "[PracticeCar]\nid = 11\n[PracticeStage]\nid = 363\n");
            Write("cars.json", "[{\"id\":\"10\",\"name\":\"Other\",\"path\":\"Other_ngp6\"},{\"id\":\"11\",\"name\":\"Ford Fiesta WRC 2019\",\"path\":\"Ford_Fiesta_WRC_2019_ngp6\"}]");
            Write("stages_data.json", "[{\"id\":\"363\",\"name\":\"La Rocca\",\"tarmac\":\"0\",\"gravel\":\"100\",\"snow\":\"0\"}]");

            var s = RsfSelectionReader.Read(_root);

            Assert.Equal("Ford Fiesta WRC 2019", s.CarName);
            Assert.Equal("La Rocca", s.StageName);
            Assert.Equal(Surface.Gravel, s.StageSurface);
            Assert.True(s.MatchesCarFolder("ford_fiesta_wrc_2019_NGP6"));
            Assert.False(s.MatchesCarFolder("Other_ngp6"));
        }

        [Fact]
        public void KeepsIdsWhenNamesCannotBeResolved()
        {
            Write("recent.ini", "[PracticeCar]\nid = 99\n");
            Write("cars.json", "not json");

            var s = RsfSelectionReader.Read(_root);

            Assert.Equal("99", s.CarId);
            Assert.Null(s.CarName);
            Assert.False(s.MatchesCarFolder("anything"));
        }

        [Fact]
        public void ReturnsNullWithoutRsfData() => Assert.Null(RsfSelectionReader.Read(Path.Combine(_root, "missing")));

        [Theory]
        [InlineData(100, 0, 0, Surface.Gravel)]
        [InlineData(0, 100, 0, Surface.Tarmac)]
        [InlineData(10, 0, 90, Surface.Snow)]
        [InlineData(0, 0, 0, Surface.Unknown)]
        public void PicksDominantSurface(double gravel, double tarmac, double snow, Surface expected) =>
            Assert.Equal(expected, RsfSelectionReader.DominantSurface(gravel, tarmac, snow));
    }
}
