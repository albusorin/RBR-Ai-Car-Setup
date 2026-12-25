using System;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.Core.Setup
{
    /// <summary>Anti-roll bar stiffness, N/m.</summary>
    public sealed class AntiRollBars : SetupSection
    {
        internal AntiRollBars(CarSetup setup) : base(setup) { }

        public double? Front
        {
            get => Get(K.Car, K.FrontRollBarStiffness);
            set => Set(K.Car, K.FrontRollBarStiffness, value);
        }

        public double? Rear
        {
            get => Get(K.Car, K.RearRollBarStiffness);
            set => Set(K.Car, K.RearRollBarStiffness, value);
        }
    }

    public sealed class Steering : SetupSection
    {
        internal Steering(CarSetup setup) : base(setup) { }

        /// <summary>MaxSteeringLock (unit unconfirmed).</summary>
        public double? MaxLock
        {
            get => Get(K.Car, K.MaxSteeringLock);
            set => Set(K.Car, K.MaxSteeringLock, value);
        }
    }

    /// <summary>
    /// Brake pressures in Pa. The file has no bias value: bias is derived from the two pressures.
    /// The file has no handbrake strength either; see Differential.CenterHandbrakeRelease.
    /// </summary>
    public sealed class Brakes : SetupSection
    {
        internal Brakes(CarSetup setup) : base(setup) { }

        public double? FrontPressure
        {
            get => Get(K.Drive, K.MaxBrakePressureFront);
            set => Set(K.Drive, K.MaxBrakePressureFront, value);
        }

        public double? RearPressure
        {
            get => Get(K.Drive, K.MaxBrakePressureRear);
            set => Set(K.Drive, K.MaxBrakePressureRear, value);
        }

        /// <summary>
        /// Front share of total brake pressure, 0-1 (0.6 = 60% front).
        /// Setting it keeps the total pressure and splits it again; each side is still clamped to its range.
        /// </summary>
        public double? FrontBias
        {
            get
            {
                double? front = FrontPressure, rear = RearPressure;
                if (!front.HasValue || !rear.HasValue) return null;
                double total = front.Value + rear.Value;
                return total > 0 ? front.Value / total : (double?)null;
            }
            set
            {
                if (!value.HasValue) throw new ArgumentNullException(nameof(value));
                double total = (FrontPressure ?? throw Missing()) + (RearPressure ?? throw Missing());
                double bias = Math.Min(1, Math.Max(0, value.Value));
                FrontPressure = total * bias;
                RearPressure = total * (1 - bias);
            }
        }

        private static InvalidOperationException Missing() =>
            new InvalidOperationException("Brake bias needs both front and rear brake pressure in the file.");
    }

    public sealed class Tyres : SetupSection
    {
        internal Tyres(CarSetup setup) : base(setup) { }

        /// <summary>Tyre pressure in Pa.</summary>
        public double? GetPressure(Corner corner) => Get(K.Tyre(corner), K.Pressure);

        public void SetPressure(Corner corner, double value) => Set(K.Tyre(corner), K.Pressure, value);
    }
}
