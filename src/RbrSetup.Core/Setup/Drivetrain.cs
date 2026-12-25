using System;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.Core.Setup
{
    /// <summary>
    /// Gear selections. The setup file stores IDs that refer to ratios defined in the car's physics
    /// files, not the ratios themselves.
    /// </summary>
    public sealed class Gearbox : SetupSection
    {
        internal Gearbox(CarSetup setup) : base(setup) { }

        public int SlotCount => K.GearSlotCount;

        public double? GetGearId(int slot) => Get(K.Drive, K.GearId(CheckSlot(slot)));

        public void SetGearId(int slot, double value) => Set(K.Drive, K.GearId(CheckSlot(slot)), value);

        public double? FinalDriveId
        {
            get => Get(K.Drive, K.FinalDriveId);
            set => Set(K.Drive, K.FinalDriveId, value);
        }

        public double? DropGearId
        {
            get => Get(K.Drive, K.DropGearId);
            set => Set(K.Drive, K.DropGearId, value);
        }

        private int CheckSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return slot;
        }
    }

    public sealed class Differential : SetupSection
    {
        internal Differential(CarSetup setup) : base(setup)
        {
            Center = new DiffMap(setup, DiffMapKind.Center);
            CenterLeftFoot = new DiffMap(setup, DiffMapKind.CenterLeftFoot);
            Front = new DiffMap(setup, DiffMapKind.Front);
            Rear = new DiffMap(setup, DiffMapKind.Rear);
        }

        public DiffMap Center { get; }

        /// <summary>Center diff maps used while left-foot braking.</summary>
        public DiffMap CenterLeftFoot { get; }

        public DiffMap Front { get; }
        public DiffMap Rear { get; }

        public DiffMap Map(DiffMapKind kind)
        {
            switch (kind)
            {
                case DiffMapKind.Center: return Center;
                case DiffMapKind.CenterLeftFoot: return CenterLeftFoot;
                case DiffMapKind.Front: return Front;
                default: return Rear;
            }
        }

        /// <summary>Max locking torque, N·m.</summary>
        public double? FrontMaxTorque
        {
            get => Get(K.Drive, K.FrontDiffMaxTorque);
            set => Set(K.Drive, K.FrontDiffMaxTorque, value);
        }

        public double? CenterMaxTorque
        {
            get => Get(K.Drive, K.CenterDiffMaxTorque);
            set => Set(K.Drive, K.CenterDiffMaxTorque, value);
        }

        public double? RearMaxTorque
        {
            get => Get(K.Drive, K.RearDiffMaxTorque);
            set => Set(K.Drive, K.RearDiffMaxTorque, value);
        }

        /// <summary>CenterDiffHandbrakeRelease, 0-1.</summary>
        public double? CenterHandbrakeRelease
        {
            get => Get(K.VehicleControlUnit, K.CenterDiffHandbrakeRelease);
            set => Set(K.VehicleControlUnit, K.CenterDiffHandbrakeRelease, value);
        }

        /// <summary>LeftFootBrakeThreshold, 0-1.</summary>
        public double? LeftFootBrakeThreshold
        {
            get => Get(K.VehicleControlUnit, K.LeftFootBrakeThreshold);
            set => Set(K.VehicleControlUnit, K.LeftFootBrakeThreshold, value);
        }
    }

    /// <summary>
    /// One diff's lock maps, each with 11 points. Lock values are fractions 0-1.
    /// Throttle and brake points are at 0%, 10% ... 100% pedal; speed points have their own speed (m/s).
    /// </summary>
    public sealed class DiffMap : SetupSection
    {
        internal DiffMap(CarSetup setup, DiffMapKind kind) : base(setup) => Kind = kind;

        public DiffMapKind Kind { get; }
        public int PointCount => K.MapPointCount;

        public double? GetThrottleLock(int point) => Get(K.VehicleControlUnit, K.DiffThrottle(Kind, Check(point)));
        public void SetThrottleLock(int point, double value) => Set(K.VehicleControlUnit, K.DiffThrottle(Kind, Check(point)), value);

        public double? GetBrakeLock(int point) => Get(K.VehicleControlUnit, K.DiffBrake(Kind, Check(point)));
        public void SetBrakeLock(int point, double value) => Set(K.VehicleControlUnit, K.DiffBrake(Kind, Check(point)), value);

        public double? GetSpeedPointVelocity(int point) => Get(K.VehicleControlUnit, K.SpeedMapVelocity(Kind, Check(point)));
        public void SetSpeedPointVelocity(int point, double value) => Set(K.VehicleControlUnit, K.SpeedMapVelocity(Kind, Check(point)), value);

        public double? GetSpeedPointFactor(int point) => Get(K.VehicleControlUnit, K.SpeedMapFactor(Kind, Check(point)));
        public void SetSpeedPointFactor(int point, double value) => Set(K.VehicleControlUnit, K.SpeedMapFactor(Kind, Check(point)), value);

        private int Check(int point)
        {
            if (point < 0 || point >= PointCount) throw new ArgumentOutOfRangeException(nameof(point));
            return point;
        }
    }
}
