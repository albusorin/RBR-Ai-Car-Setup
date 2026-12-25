using System.Globalization;

namespace RbrSetup.Core.Setup
{
    /// <summary>Which of the four diff lock maps in VehicleControlUnit.</summary>
    public enum DiffMapKind
    {
        Center,
        /// <summary>Center diff maps used while left-foot braking (keys prefixed "LFCenter").</summary>
        CenterLeftFoot,
        Front,
        Rear
    }

    /// <summary>
    /// Every block and key name the editor understands, exactly as written in RBR setup files.
    /// The catalog and the typed model both use these, so a spelling lives in one place only.
    /// </summary>
    public static class LspKeys
    {
        public const string CarSetupBlock = "CarSetup";

        // Top-level blocks
        public const string Car = "Car";
        public const string Drive = "Drive";
        public const string VehicleControlUnit = "VehicleControlUnit";
        public static string Wheel(Corner corner) => "Wheel" + corner.FileSuffix();
        public static string SpringDamper(Corner corner) => "SpringDamper" + corner.FileSuffix();
        public static string Tyre(Corner corner) => "Tyre" + corner.FileSuffix();

        // Car
        public const string MaxSteeringLock = "MaxSteeringLock";
        public const string FrontRollBarStiffness = "FrontRollBarStiffness";
        public const string RearRollBarStiffness = "RearRollBarStiffness";

        // Drive
        public const string FrontDiffMaxTorque = "FrontDiffMaxTorque";
        public const string CenterDiffMaxTorque = "CenterDiffMaxTorque";
        public const string RearDiffMaxTorque = "RearDiffMaxTorque";
        public const string MaxBrakePressureFront = "MaxBrakePressureFront";
        public const string MaxBrakePressureRear = "MaxBrakePressureRear";
        public const string FinalDriveId = "FinalDriveId";
        public const string DropGearId = "DropGearId";
        public const int GearSlotCount = 8;
        public static string GearId(int slot) => "GearId" + slot.ToString(CultureInfo.InvariantCulture);

        // VehicleControlUnit
        public const string CenterDiffHandbrakeRelease = "CenterDiffHandbrakeRelease";
        public const string LeftFootBrakeThreshold = "LeftFootBrakeThreshold";

        /// <summary>Each map has points _00 to _10.</summary>
        public const int MapPointCount = 11;

        public static string MapPrefix(DiffMapKind kind)
        {
            switch (kind)
            {
                case DiffMapKind.Center: return "Center";
                case DiffMapKind.CenterLeftFoot: return "LFCenter";
                case DiffMapKind.Front: return "Front";
                default: return "Rear";
            }
        }

        public static string DiffThrottle(DiffMapKind kind, int point) => MapPrefix(kind) + "DiffThrottle_" + Point(point);
        public static string DiffBrake(DiffMapKind kind, int point) => MapPrefix(kind) + "DiffBrake_" + Point(point);
        public static string SpeedMapVelocity(DiffMapKind kind, int point) => MapPrefix(kind) + "SpeedMapVelocity_" + Point(point);
        public static string SpeedMapFactor(DiffMapKind kind, int point) => MapPrefix(kind) + "SpeedMapFactor_" + Point(point);

        private static string Point(int point) => point.ToString("00", CultureInfo.InvariantCulture);

        // Wheel*
        public const string TopMountSlot = "TopMountSlot";
        public const string TopMountPosition = "vecTopMountPosition";
        public const string SteeringRodLength = "SteeringRodLength";
        public const string StrutPlatformHeight = "StrutPlatformHeight";
        public const string WheelAxisInclination = "WheelAxisInclination";

        // SpringDamper*
        public const string SpringLength = "SpringLength";
        public const string SpringStiffness = "SpringStiffness";
        public const string HelperSpringMinLength = "HelperSpringMinLength";
        public const string HelperSpringLength = "HelperSpringLength";
        public const string HelperSpringStiffness = "HelperSpringStiffness";
        public const string DampingBump = "DampingBump";
        public const string DampingRebound = "DampingRebound";
        public const string BumpHighSpeedBreak = "BumpHighSpeedBreak";
        public const string DampingBumpHighSpeed = "DampingBumpHighSpeed";

        // Tyre*
        public const string Pressure = "Pressure";
    }
}
