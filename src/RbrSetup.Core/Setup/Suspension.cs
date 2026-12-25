using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.Core.Setup
{
    /// <summary>Everything for one wheel. All values are in file units (metres, radians, N/m, N·s/m).</summary>
    public sealed class SuspensionCorner
    {
        internal SuspensionCorner(CarSetup setup, Corner corner)
        {
            Corner = corner;
            Alignment = new Alignment(setup, corner);
            RideHeight = new RideHeight(setup, corner);
            Springs = new Springs(setup, corner);
            Dampers = new Dampers(setup, corner);
            TopMount = new TopMount(setup, corner);
        }

        public Corner Corner { get; }
        public Alignment Alignment { get; }
        public RideHeight RideHeight { get; }
        public Springs Springs { get; }
        public Dampers Dampers { get; }
        public TopMount TopMount { get; }
    }

    /// <summary>
    /// Wheel alignment. The file has no direct toe or caster angle: toe is assumed to come from the
    /// steering rod length, and caster from the top mount position (derived later for the 3D view).
    /// </summary>
    public sealed class Alignment : SetupSection
    {
        private readonly string _block;

        internal Alignment(CarSetup setup, Corner corner) : base(setup) => _block = K.Wheel(corner);

        /// <summary>WheelAxisInclination, assumed to be camber in radians (negative = top leans in).</summary>
        public double? Camber
        {
            get => Get(_block, K.WheelAxisInclination);
            set => Set(_block, K.WheelAxisInclination, value);
        }

        /// <summary>SteeringRodLength in metres, assumed to set toe.</summary>
        public double? SteeringRodLength
        {
            get => Get(_block, K.SteeringRodLength);
            set => Set(_block, K.SteeringRodLength, value);
        }
    }

    public sealed class RideHeight : SetupSection
    {
        private readonly string _block;

        internal RideHeight(CarSetup setup, Corner corner) : base(setup) => _block = K.Wheel(corner);

        /// <summary>StrutPlatformHeight in metres, assumed to raise or lower the car at this corner.</summary>
        public double? SpringPlatformHeight
        {
            get => Get(_block, K.StrutPlatformHeight);
            set => Set(_block, K.StrutPlatformHeight, value);
        }
    }

    public sealed class Springs : SetupSection
    {
        private readonly string _block;

        internal Springs(CarSetup setup, Corner corner) : base(setup) => _block = K.SpringDamper(corner);

        /// <summary>Main spring rate, N/m.</summary>
        public double? Stiffness
        {
            get => Get(_block, K.SpringStiffness);
            set => Set(_block, K.SpringStiffness, value);
        }

        /// <summary>Main spring free length, m.</summary>
        public double? Length
        {
            get => Get(_block, K.SpringLength);
            set => Set(_block, K.SpringLength, value);
        }

        public double? HelperStiffness
        {
            get => Get(_block, K.HelperSpringStiffness);
            set => Set(_block, K.HelperSpringStiffness, value);
        }

        public double? HelperLength
        {
            get => Get(_block, K.HelperSpringLength);
            set => Set(_block, K.HelperSpringLength, value);
        }

        public double? HelperMinLength
        {
            get => Get(_block, K.HelperSpringMinLength);
            set => Set(_block, K.HelperSpringMinLength, value);
        }
    }

    /// <summary>Damper coefficients in N·s/m, with a separate fast-bump rate above a threshold speed.</summary>
    public sealed class Dampers : SetupSection
    {
        private readonly string _block;

        internal Dampers(CarSetup setup, Corner corner) : base(setup) => _block = K.SpringDamper(corner);

        public double? Bump
        {
            get => Get(_block, K.DampingBump);
            set => Set(_block, K.DampingBump, value);
        }

        public double? Rebound
        {
            get => Get(_block, K.DampingRebound);
            set => Set(_block, K.DampingRebound, value);
        }

        public double? FastBump
        {
            get => Get(_block, K.DampingBumpHighSpeed);
            set => Set(_block, K.DampingBumpHighSpeed, value);
        }

        /// <summary>BumpHighSpeedBreak: damper speed where FastBump takes over (unit unconfirmed).</summary>
        public double? FastBumpThreshold
        {
            get => Get(_block, K.BumpHighSpeedBreak);
            set => Set(_block, K.BumpHighSpeedBreak, value);
        }
    }

    /// <summary>Strut top mount: a slot number and a position vector in metres (x lateral, y longitudinal, z up).</summary>
    public sealed class TopMount : SetupSection
    {
        private readonly string _block;

        internal TopMount(CarSetup setup, Corner corner) : base(setup) => _block = K.Wheel(corner);

        public double? Slot
        {
            get => Get(_block, K.TopMountSlot);
            set => Set(_block, K.TopMountSlot, value);
        }

        public double? X
        {
            get => Get(_block, K.TopMountPosition, 0);
            set => Set(_block, K.TopMountPosition, value, 0);
        }

        public double? Y
        {
            get => Get(_block, K.TopMountPosition, 1);
            set => Set(_block, K.TopMountPosition, value, 1);
        }

        public double? Z
        {
            get => Get(_block, K.TopMountPosition, 2);
            set => Set(_block, K.TopMountPosition, value, 2);
        }
    }
}
