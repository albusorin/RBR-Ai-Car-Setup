using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RbrSetup.Core.Setup;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.Core.Parameters
{
    /// <summary>
    /// The list of every parameter the editor knows, in UI order. The UI is generated from this,
    /// so adding a parameter here makes it appear in the panel.
    ///
    /// Ranges are generous starting points chosen around the sample setup; tighten them once real
    /// limits are known. Notes marked "Unconfirmed" are meanings inferred from key names.
    /// </summary>
    public static class ParameterCatalog
    {
        private const string Unconfirmed = "Unconfirmed: meaning inferred from the key name.";

        private static readonly List<ParameterDefinition> Definitions = new List<ParameterDefinition>();
        private static readonly Dictionary<string, ParameterDefinition> ById;

        static ParameterCatalog()
        {
            AddFront();
            AddRear();
            AddGearbox();
            AddDifferential();
            AddBrakes();
            AddTyres();

            ById = Definitions.ToDictionary(d => d.Id, StringComparer.Ordinal);
        }

        public static IReadOnlyList<ParameterDefinition> All => Definitions;

        public static IEnumerable<ParameterDefinition> InGroup(ParameterGroup group) =>
            Definitions.Where(d => d.Group == group);

        public static bool TryGet(string id, out ParameterDefinition definition) =>
            ById.TryGetValue(id, out definition);

        public static ParameterDefinition Get(string id)
        {
            if (ById.TryGetValue(id, out var definition)) return definition;
            throw new KeyNotFoundException($"No parameter '{id}' in the catalog.");
        }

        public static ParameterDefinition Get(string blockKey, string entryKey, int valueIndex = 0) =>
            Get(ParameterDefinition.MakeId(blockKey, entryKey, valueIndex));

        /// <summary>
        /// The same parameter on the other wheel of the axle (SpringDamperLF.SpringStiffness →
        /// SpringDamperRF.SpringStiffness). False for parameters that are not per-wheel.
        /// </summary>
        public static bool TryGetMirror(ParameterDefinition definition, out ParameterDefinition mirror)
        {
            mirror = null;
            if (definition?.Corner == null) return false;

            // Per-wheel block names end with the two-letter corner suffix (WheelLF, TyreRB...).
            string suffix = definition.Corner.Value.FileSuffix();
            string block = definition.BlockKey;
            if (!block.EndsWith(suffix, StringComparison.Ordinal)) return false;

            string mirrorBlock = block.Substring(0, block.Length - suffix.Length) + definition.Corner.Value.Mirror().FileSuffix();
            return TryGet(ParameterDefinition.MakeId(mirrorBlock, definition.EntryKey, definition.ValueIndex), out mirror);
        }

        // ---------------------------------------------------------------- tabs

        private static void AddFront()
        {
            Add(K.Car, K.MaxSteeringLock, "Max steering lock", ParameterGroup.Front, "Steering", null,
                DisplayUnit.None, 0.2, 3.0, 0.01, notes: Unconfirmed + " Unit unknown (possibly radians).");
            Add(K.Car, K.FrontRollBarStiffness, "Anti-roll bar", ParameterGroup.Front, "Anti-roll bar", null,
                DisplayUnit.NewtonsPerMillimetre, 0, 100, 0.5);
            AddCorners(ParameterGroup.Front, Corner.FrontLeft, Corner.FrontRight);
        }

        private static void AddRear()
        {
            Add(K.Car, K.RearRollBarStiffness, "Anti-roll bar", ParameterGroup.Rear, "Anti-roll bar", null,
                DisplayUnit.NewtonsPerMillimetre, 0, 100, 0.5);
            AddCorners(ParameterGroup.Rear, Corner.RearLeft, Corner.RearRight);
        }

        /// <summary>Adds per-wheel parameters for one axle, left then right for each parameter.</summary>
        private static void AddCorners(ParameterGroup group, Corner left, Corner right)
        {
            var corners = new[] { left, right };
            bool front = left.IsFront();

            void ForEach(Action<Corner> add)
            {
                foreach (var corner in corners) add(corner);
            }

            ForEach(c => Add(K.Wheel(c), K.WheelAxisInclination, "Camber", group, "Alignment", c,
                DisplayUnit.DegreesFromRadians, -10, 5, 0.05, notes: Unconfirmed + " Assumed to be camber in radians."));
            ForEach(c => Add(K.Wheel(c), K.SteeringRodLength, "Steering rod length (toe)", group, "Alignment", c,
                DisplayUnit.MillimetresFromMetres, 250, 550, 0.1, notes: Unconfirmed + " Assumed to set toe."));

            ForEach(c => Add(K.Wheel(c), K.StrutPlatformHeight, "Spring platform height", group, "Ride height", c,
                DisplayUnit.MillimetresFromMetres, -50, 100, 0.5, notes: Unconfirmed + " Assumed to set ride height."));

            ForEach(c => Add(K.SpringDamper(c), K.SpringStiffness, "Spring rate", group, "Springs", c,
                DisplayUnit.NewtonsPerMillimetre, 10, 250, 0.5));
            ForEach(c => Add(K.SpringDamper(c), K.SpringLength, "Spring length", group, "Springs", c,
                DisplayUnit.MillimetresFromMetres, 150, 500, 1));

            ForEach(c => Add(K.SpringDamper(c), K.HelperSpringStiffness, "Helper spring rate", group, "Helper springs", c,
                DisplayUnit.NewtonsPerMillimetre, 0, 100, 0.5));
            ForEach(c => Add(K.SpringDamper(c), K.HelperSpringLength, "Helper spring length", group, "Helper springs", c,
                DisplayUnit.MillimetresFromMetres, 0, 150, 1));
            ForEach(c => Add(K.SpringDamper(c), K.HelperSpringMinLength, "Helper spring min length", group, "Helper springs", c,
                DisplayUnit.MillimetresFromMetres, 0, 100, 1));

            ForEach(c => Add(K.SpringDamper(c), K.DampingBump, "Bump (slow)", group, "Dampers", c,
                DisplayUnit.NewtonSecondsPerMetre, 500, 20000, 50));
            ForEach(c => Add(K.SpringDamper(c), K.DampingRebound, "Rebound", group, "Dampers", c,
                DisplayUnit.NewtonSecondsPerMetre, 500, 20000, 50));
            ForEach(c => Add(K.SpringDamper(c), K.DampingBumpHighSpeed, "Bump (fast)", group, "Dampers", c,
                DisplayUnit.NewtonSecondsPerMetre, 500, 20000, 50));
            ForEach(c => Add(K.SpringDamper(c), K.BumpHighSpeedBreak, "Fast bump threshold", group, "Dampers", c,
                DisplayUnit.None, 0, 5, 0.05, notes: Unconfirmed + " Damper speed where fast bump takes over; unit unknown."));

            ForEach(c => Add(K.Wheel(c), K.TopMountSlot, "Top mount slot", group, "Top mount", c,
                DisplayUnit.None, 0, 10, 1, ValueKind.Integer, Unconfirmed + " Selects a predefined top mount position."));

            // vecTopMountPosition is x y z in metres; x is lateral (left positive), y is longitudinal.
            ForEach(c => Add(K.Wheel(c), K.TopMountPosition, "Top mount X (lateral)", group, "Top mount", c,
                DisplayUnit.MillimetresFromMetres, c.IsLeft() ? 300 : -800, c.IsLeft() ? 800 : -300, 1, index: 0,
                mirrorNegates: true));
            ForEach(c => Add(K.Wheel(c), K.TopMountPosition, "Top mount Y (longitudinal)", group, "Top mount", c,
                DisplayUnit.MillimetresFromMetres, front ? -3500 : -1000, front ? -1500 : 1000, 1, index: 1));
            ForEach(c => Add(K.Wheel(c), K.TopMountPosition, "Top mount Z (height)", group, "Top mount", c,
                DisplayUnit.MillimetresFromMetres, 400, 1000, 1, index: 2));
        }

        private static void AddGearbox()
        {
            const string idNote = "ID of a ratio defined in the car's physics files, not a ratio itself.";
            for (int slot = 0; slot < K.GearSlotCount; slot++)
            {
                Add(K.Drive, K.GearId(slot), "Gear slot " + slot.ToString(CultureInfo.InvariantCulture),
                    ParameterGroup.Gearbox, "Gear ratio IDs", null, DisplayUnit.None, 0, 99, 1, ValueKind.Integer,
                    idNote + " Slots are probably R, N, 1st-6th (unconfirmed).");
            }
            Add(K.Drive, K.FinalDriveId, "Final drive", ParameterGroup.Gearbox, "Gear ratio IDs", null,
                DisplayUnit.None, 0, 99, 1, ValueKind.Integer, idNote);
            Add(K.Drive, K.DropGearId, "Drop gear", ParameterGroup.Gearbox, "Gear ratio IDs", null,
                DisplayUnit.None, 0, 99, 1, ValueKind.Integer, idNote);
        }

        private static void AddDifferential()
        {
            const string torque = "Max locking torque";
            Add(K.Drive, K.FrontDiffMaxTorque, "Front diff", ParameterGroup.Differential, torque, null,
                DisplayUnit.NewtonMetres, 0, 2000, 5);
            Add(K.Drive, K.CenterDiffMaxTorque, "Center diff", ParameterGroup.Differential, torque, null,
                DisplayUnit.NewtonMetres, 0, 2000, 5);
            Add(K.Drive, K.RearDiffMaxTorque, "Rear diff", ParameterGroup.Differential, torque, null,
                DisplayUnit.NewtonMetres, 0, 2000, 5);

            const string control = "Handbrake and left-foot braking";
            Add(K.VehicleControlUnit, K.CenterDiffHandbrakeRelease, "Center diff handbrake release",
                ParameterGroup.Differential, control, null, DisplayUnit.PercentFromFraction, 0, 100, 1,
                notes: Unconfirmed + " How much the center diff opens when the handbrake is pulled.");
            Add(K.VehicleControlUnit, K.LeftFootBrakeThreshold, "Left-foot brake threshold",
                ParameterGroup.Differential, control, null, DisplayUnit.PercentFromFraction, 0, 100, 1,
                notes: Unconfirmed + " Brake input with throttle above which the LF center maps are used.");

            AddDiffMap(DiffMapKind.Center, "Center diff");
            AddDiffMap(DiffMapKind.CenterLeftFoot, "Center diff (left-foot braking)");
            AddDiffMap(DiffMapKind.Front, "Front diff");
            AddDiffMap(DiffMapKind.Rear, "Rear diff");
        }

        /// <summary>
        /// Each map has 11 points. Throttle and brake maps give lock (0-1) at 0%, 10% ... 100% pedal.
        /// The speed map gives a lock factor at 11 car speeds (stored in m/s, shown in km/h).
        /// </summary>
        private static void AddDiffMap(DiffMapKind kind, string title)
        {
            for (int i = 0; i < K.MapPointCount; i++)
            {
                Add(K.VehicleControlUnit, K.DiffThrottle(kind, i), Pedal(i) + " throttle",
                    ParameterGroup.Differential, title + " · throttle lock map", null,
                    DisplayUnit.PercentFromFraction, 0, 100, 1);
            }
            for (int i = 0; i < K.MapPointCount; i++)
            {
                Add(K.VehicleControlUnit, K.DiffBrake(kind, i), Pedal(i) + " brake",
                    ParameterGroup.Differential, title + " · brake lock map", null,
                    DisplayUnit.PercentFromFraction, 0, 100, 1);
            }
            for (int i = 0; i < K.MapPointCount; i++)
            {
                string point = "Point " + i.ToString(CultureInfo.InvariantCulture);
                Add(K.VehicleControlUnit, K.SpeedMapVelocity(kind, i), point + " speed",
                    ParameterGroup.Differential, title + " · speed map", null,
                    DisplayUnit.KilometresPerHour, 0, 300, 1);
                Add(K.VehicleControlUnit, K.SpeedMapFactor(kind, i), point + " factor",
                    ParameterGroup.Differential, title + " · speed map", null,
                    DisplayUnit.PercentFromFraction, 0, 100, 1);
            }
        }

        private static string Pedal(int point) => (point * 10).ToString(CultureInfo.InvariantCulture) + "%";

        private static void AddBrakes()
        {
            Add(K.Drive, K.MaxBrakePressureFront, "Front max pressure", ParameterGroup.Brakes, "Brake pressure", null,
                DisplayUnit.BarFromPascals, 0, 150, 0.5);
            Add(K.Drive, K.MaxBrakePressureRear, "Rear max pressure", ParameterGroup.Brakes, "Brake pressure", null,
                DisplayUnit.BarFromPascals, 0, 150, 0.5);
        }

        private static void AddTyres()
        {
            foreach (var corner in CornerExtensions.All)
            {
                Add(K.Tyre(corner), K.Pressure, "Pressure", ParameterGroup.Tyres, "Pressure", corner,
                    DisplayUnit.BarFromPascals, 1.0, 3.5, 0.05);
            }
        }

        private static void Add(
            string block, string key, string name, ParameterGroup group, string section, Corner? corner,
            DisplayUnit unit, double min, double max, double step,
            ValueKind kind = ValueKind.Real, string notes = null, int index = 0, bool mirrorNegates = false)
        {
            Definitions.Add(new ParameterDefinition(
                block, key, index, name, group, section, corner, unit, min, max, step, kind, notes,
                Definitions.Count, mirrorNegates));
        }
    }
}
