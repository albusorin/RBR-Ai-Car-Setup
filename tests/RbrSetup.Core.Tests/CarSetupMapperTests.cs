using System;
using System.Text;
using RbrSetup.Core.Lsp;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using Xunit;

namespace RbrSetup.Core.Tests
{
    public class CarSetupMapperTests
    {
        private static CarSetup LoadSample() => SetupFile.Load(SampleFiles.PathOf(SampleFiles.Gravel)).Setup;

        [Fact]
        public void Reads_suspension_values_in_file_units()
        {
            var setup = LoadSample();

            Assert.Equal(50000, setup.FrontLeft.Springs.Stiffness);
            Assert.Equal(45000, setup.RearRight.Springs.Stiffness);
            Assert.Equal(0.32, setup.RearLeft.Springs.Length);
            Assert.Equal(5600, setup.FrontRight.Dampers.Bump);
            Assert.Equal(7400, setup.RearLeft.Dampers.FastBump);
            Assert.Equal(-0.05, setup.FrontLeft.Alignment.Camber);
            Assert.Equal(0.448, setup.RearRight.Alignment.SteeringRodLength);
            Assert.Equal(0.035, setup.RearLeft.RideHeight.SpringPlatformHeight);
            Assert.Equal(4, setup.FrontRight.TopMount.Slot);
            Assert.Equal(-0.55, setup.FrontRight.TopMount.X);
            Assert.Equal(-2.55, setup.FrontRight.TopMount.Y);
            Assert.Equal(0.76, setup.RearRight.TopMount.Z);
        }

        [Fact]
        public void Reads_car_wide_values()
        {
            var setup = LoadSample();

            Assert.Equal(22000, setup.AntiRollBars.Front);
            Assert.Equal(28000, setup.AntiRollBars.Rear);
            Assert.Equal(1.35, setup.Steering.MaxLock);
            Assert.Equal(7000000, setup.Brakes.FrontPressure);
            Assert.Equal(0.5833, setup.Brakes.FrontBias.Value, 4);
            Assert.Equal(220000, setup.Tyres.GetPressure(Corner.RearLeft));
            Assert.Equal(1, setup.Gearbox.GetGearId(0));
            Assert.Equal(8, setup.Gearbox.GetGearId(7));
            Assert.Equal(9, setup.Gearbox.FinalDriveId);
            Assert.Equal(11, setup.Gearbox.DropGearId);
            Assert.Equal(650, setup.Differential.CenterMaxTorque);
            Assert.Equal(0.6, setup.Differential.CenterHandbrakeRelease);
            Assert.Equal(0.3, setup.Differential.Center.GetThrottleLock(3));
            Assert.Equal(0.25, setup.Differential.CenterLeftFoot.GetBrakeLock(4));
            Assert.Equal(45, setup.Differential.Front.GetSpeedPointVelocity(9));
            Assert.Equal(0.8, setup.Differential.Rear.GetSpeedPointFactor(5));
        }

        [Fact]
        public void Converts_to_display_units()
        {
            var setup = LoadSample();

            Assert.Equal(50, Display(setup, LspKeys.SpringDamper(Corner.FrontLeft), LspKeys.SpringStiffness));
            Assert.Equal(-2.8648, Display(setup, LspKeys.Wheel(Corner.FrontLeft), LspKeys.WheelAxisInclination), 4);
            Assert.Equal(20, Display(setup, LspKeys.Wheel(Corner.FrontLeft), LspKeys.StrutPlatformHeight));
            Assert.Equal(2.2, Display(setup, LspKeys.Tyre(Corner.FrontLeft), LspKeys.Pressure));
            Assert.Equal(70, Display(setup, LspKeys.Drive, LspKeys.MaxBrakePressureFront));
            Assert.Equal(180, Display(setup, LspKeys.VehicleControlUnit,
                LspKeys.SpeedMapVelocity(DiffMapKind.Center, 10)));
            Assert.Equal(5, Display(setup, LspKeys.VehicleControlUnit, LspKeys.DiffThrottle(DiffMapKind.Center, 1)));
        }

        [Fact]
        public void Writing_an_unedited_setup_changes_nothing()
        {
            byte[] original = SampleFiles.ReadBytes(SampleFiles.Gravel);
            var file = SetupFile.Parse(original);

            var result = CarSetupMapper.Write(file.Setup, file.Document);

            Assert.Equal(0, result.ChangedCount);
            Assert.Empty(result.Skipped);
            Assert.Equal(original, file.ToBytes());
        }

        [Fact]
        public void Writing_an_edit_changes_only_that_number()
        {
            string original = SampleFiles.ReadText(SampleFiles.Gravel);
            var file = SetupFile.Parse(SampleFiles.ReadBytes(SampleFiles.Gravel));
            int offset = file.Document.FindList(LspKeys.CarSetupBlock)
                             .FindBlock("SpringDamperLF").FindEntry("SpringStiffness")
                             .GetValueAtom().Token.Offset;

            file.Setup.FrontLeft.Springs.Stiffness = 52000;

            string expected = original.Substring(0, offset) + "52000" + original.Substring(offset + 5);
            Assert.Equal(expected, Latin1(file.ToBytes()));
        }

        [Fact]
        public void Display_edit_round_trips_through_the_file()
        {
            var file = SetupFile.Parse(SampleFiles.ReadBytes(SampleFiles.Gravel));
            var camber = ParameterCatalog.Get(LspKeys.Wheel(Corner.RearLeft), LspKeys.WheelAxisInclination);
            var height = ParameterCatalog.Get(LspKeys.Wheel(Corner.FrontRight), LspKeys.StrutPlatformHeight);

            file.Setup.SetDisplay(camber, -2.0);
            file.Setup.SetDisplay(height, 25);

            var reloaded = SetupFile.Parse(file.ToBytes()).Setup;
            Assert.Equal(-2.0, reloaded.GetDisplay(camber).Value, 6);
            Assert.Equal(0.025, reloaded.FrontRight.RideHeight.SpringPlatformHeight);
            Assert.Equal(-0.02, reloaded.RearRight.Alignment.Camber); // other side untouched
        }

        [Fact]
        public void Missing_parameters_are_not_present_and_cannot_be_set()
        {
            var setup = CarSetupMapper.Read(LspParser.Parse("((\"CarSetup\" Car (\"Car\" MaxSteeringLock 1.4)))"));

            Assert.Equal(1.4, setup.Steering.MaxLock);
            Assert.Null(setup.AntiRollBars.Front);
            Assert.Null(setup.Brakes.FrontBias);
            Assert.Throws<InvalidOperationException>(() => setup.AntiRollBars.Front = 25000);
        }

        [Fact]
        public void Document_without_car_setup_block_is_rejected()
        {
            Assert.Throws<FormatException>(() => CarSetupMapper.Read(LspParser.Parse("((\"Something\" A 1))")));
        }

        [Fact]
        public void Values_that_cannot_be_written_back_are_reported()
        {
            var full = LoadSample();
            var tiny = LspParser.Parse("((\"CarSetup\" Car (\"Car\" MaxSteeringLock 1.4)))");

            var result = CarSetupMapper.Write(full, tiny);

            Assert.Equal(ParameterCatalog.All.Count - 1, result.Skipped.Count);
        }

        private static double Display(CarSetup setup, string block, string key) =>
            setup.GetDisplay(ParameterCatalog.Get(block, key)).Value;

        private static string Latin1(byte[] bytes) => Encoding.GetEncoding(28591).GetString(bytes);
    }
}
