using System.IO;
using System.Linq;
using RbrSetup.Core.Lsp;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class SetupValidatorTests
    {
        [Fact]
        public void Sample_setup_has_no_issues()
        {
            var setup = SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

            Assert.Empty(SetupValidator.Validate(setup));
        }

        [Fact]
        public void Out_of_range_value_in_file_is_kept_and_reported()
        {
            var setup = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" TyreLF (\":-D\" Pressure 900000)))"));

            var warnings = SetupValidator.Validate(setup).Where(i => i.Severity == IssueSeverity.Warning).ToList();

            Assert.Equal(900000, setup.Tyres.GetPressure(Corner.FrontLeft)); // loading does not clamp
            var warning = Assert.Single(warnings);
            Assert.Equal("TyreLF.Pressure", warning.Definition.Id);
            Assert.Equal("Pressure (FL) is 9 bar, outside 1 to 3.5.", warning.Message);
        }

        [Fact]
        public void Missing_parameters_are_info_only()
        {
            var setup = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" Car (\"Car\" MaxSteeringLock 1.4)))"));

            var issues = SetupValidator.Validate(setup);

            Assert.All(issues, i => Assert.Equal(IssueSeverity.Info, i.Severity));
            Assert.Equal(263, issues.Count);
        }
    }

    public class SetupFileTests
    {
        [Fact]
        public void Edit_save_and_reload()
        {
            string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".lsp");
            File.Copy(SampleFiles.PathOf(SampleFiles.Gravel), path);
            try
            {
                var file = SetupFile.Load(path);
                file.Setup.Tyres.SetPressure(Corner.RearRight, 180000);
                file.Save();

                var reloaded = SetupFile.Load(path);
                Assert.Equal(180000, reloaded.Setup.Tyres.GetPressure(Corner.RearRight));
                Assert.Equal(220000, reloaded.Setup.Tyres.GetPressure(Corner.RearLeft));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
