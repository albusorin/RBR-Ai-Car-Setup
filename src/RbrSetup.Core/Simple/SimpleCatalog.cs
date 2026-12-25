using System.Collections.Generic;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.Core.Simple
{
    /// <summary>
    /// The controls shown in Simple mode, in display order: the settings most people change, one
    /// knob per axle where Advanced mode has one per wheel. Everything else (top mounts, helper
    /// springs, diff maps, gear IDs) stays in Advanced mode, untouched.
    /// </summary>
    public static class SimpleCatalog
    {
        public const string RideHeight = "Ride height";
        public const string Alignment = "Alignment";
        public const string SpringsAndDampers = "Springs and dampers";
        public const string AntiRollBars = "Anti-roll bars";
        public const string Tyres = "Tyres";
        public const string Brakes = "Brakes";
        public const string Differentials = "Differentials";
        public const string Steering = "Steering";

        private static readonly List<SimpleControl> Controls = Build();

        public static IReadOnlyList<SimpleControl> All => Controls;

        public static SimpleControl Get(string id) => Controls.First(c => c.Id == id);

        private static List<SimpleControl> Build()
        {
            var front = new[] { Corner.FrontLeft, Corner.FrontRight };
            var rear = new[] { Corner.RearLeft, Corner.RearRight };
            const string unconfirmed = "Meaning inferred from the key name (unconfirmed). ";

            return new List<SimpleControl>
            {
                Axle("front-ride-height", "Front ride height", RideHeight, front, K.Wheel, K.StrutPlatformHeight,
                    unconfirmed + "Spring platform height of both front wheels."),
                Axle("rear-ride-height", "Rear ride height", RideHeight, rear, K.Wheel, K.StrutPlatformHeight,
                    unconfirmed + "Spring platform height of both rear wheels."),

                Axle("front-camber", "Front camber", Alignment, front, K.Wheel, K.WheelAxisInclination,
                    unconfirmed + "Negative leans the top of the wheels in."),
                Axle("rear-camber", "Rear camber", Alignment, rear, K.Wheel, K.WheelAxisInclination,
                    unconfirmed + "Negative leans the top of the wheels in."),
                Axle("front-toe", "Front toe (steering rod)", Alignment, front, K.Wheel, K.SteeringRodLength,
                    unconfirmed + "Steering rod length of both front wheels."),
                Axle("rear-toe", "Rear toe (steering rod)", Alignment, rear, K.Wheel, K.SteeringRodLength,
                    unconfirmed + "Steering rod length of both rear wheels."),

                Axle("front-springs", "Front springs", SpringsAndDampers, front, K.SpringDamper, K.SpringStiffness,
                    "Spring rate of both front wheels."),
                Axle("rear-springs", "Rear springs", SpringsAndDampers, rear, K.SpringDamper, K.SpringStiffness,
                    "Spring rate of both rear wheels."),
                Dampers("front-damping", "Front damping", front),
                Dampers("rear-damping", "Rear damping", rear),

                new MatchedControl("front-arb", "Front anti-roll bar", AntiRollBars, "Front anti-roll bar stiffness.",
                    Def(K.Car, K.FrontRollBarStiffness)),
                new MatchedControl("rear-arb", "Rear anti-roll bar", AntiRollBars, "Rear anti-roll bar stiffness.",
                    Def(K.Car, K.RearRollBarStiffness)),

                Axle("front-tyres", "Front tyre pressure", Tyres, front, K.Tyre, K.Pressure, "Pressure of both front tyres."),
                Axle("rear-tyres", "Rear tyre pressure", Tyres, rear, K.Tyre, K.Pressure, "Pressure of both rear tyres."),

                new BrakeBiasControl("brake-bias", Brakes, Def(K.Drive, K.MaxBrakePressureFront), Def(K.Drive, K.MaxBrakePressureRear)),
                new BrakeForceControl("brake-force", Brakes, Def(K.Drive, K.MaxBrakePressureFront), Def(K.Drive, K.MaxBrakePressureRear)),

                new MatchedControl("front-diff", "Front diff lock", Differentials,
                    "Maximum locking torque of the front diff. The lock maps are in Advanced mode.", Def(K.Drive, K.FrontDiffMaxTorque)),
                new MatchedControl("center-diff", "Center diff lock", Differentials,
                    "Maximum locking torque of the center diff. The lock maps are in Advanced mode.", Def(K.Drive, K.CenterDiffMaxTorque)),
                new MatchedControl("rear-diff", "Rear diff lock", Differentials,
                    "Maximum locking torque of the rear diff. The lock maps are in Advanced mode.", Def(K.Drive, K.RearDiffMaxTorque)),
                new MatchedControl("handbrake-release", "Handbrake center release", Differentials,
                    unconfirmed + "How much the center diff opens when the handbrake is pulled.", Def(K.VehicleControlUnit, K.CenterDiffHandbrakeRelease)),

                new MatchedControl("steering-lock", "Steering lock", Steering,
                    unconfirmed + "Maximum steering lock.", Def(K.Car, K.MaxSteeringLock)),
            };
        }

        private static MatchedControl Axle(string id, string name, string section, Corner[] corners,
                                           System.Func<Corner, string> block, string key, string notes) =>
            new MatchedControl(id, name, section, notes, corners.Select(c => Def(block(c), key)).ToArray());

        private static DamperControl Dampers(string id, string name, Corner[] corners) =>
            new DamperControl(id, name, SpringsAndDampers,
                corners.Select(c => Def(K.SpringDamper(c), K.DampingBump)).ToArray(),
                corners.SelectMany(c => new[]
                {
                    Def(K.SpringDamper(c), K.DampingRebound),
                    Def(K.SpringDamper(c), K.DampingBumpHighSpeed)
                }).ToArray());

        private static ParameterDefinition Def(string block, string key) => ParameterCatalog.Get(block, key);
    }
}
