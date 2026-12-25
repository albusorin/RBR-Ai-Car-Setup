using System;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEngine;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.App
{
    /// <summary>
    /// Turns the open setup into a pose for the primitive car and animates towards it.
    ///
    /// What is shown, and what the exaggeration factor multiplies:
    /// <list type="bullet">
    /// <item>Camber (WheelAxisInclination): wheel roll; the real angle × exaggeration.</item>
    /// <item>Toe (SteeringRodLength): wheel yaw from the change in rod length since the file was
    ///   opened (a small-angle model, see Toe settings); × exaggeration.</item>
    /// <item>Ride height (StrutPlatformHeight): body height, pitch and roll from the four corners'
    ///   difference to their average in the file, so rake in the file is visible; × exaggeration.</item>
    /// <item>Track width and wheelbase (vecTopMountPosition X and Y): wheel and top mount moved by
    ///   the change since the file was opened; × exaggeration.</item>
    /// </list>
    /// The meanings of these keys are assumptions (see ParameterCatalog notes).
    /// While a bump test plays, its compression is added to each corner's height after smoothing,
    /// 1:1 and not exaggerated.
    ///
    /// With a Setup Override (the ghost car in compare mode) it shows setup B instead, still measured
    /// against the open file's baseline, so the two cars differ exactly where the setups differ.
    /// </summary>
    public sealed class CarVisualizer : MonoBehaviour
    {
        public const float MinExaggeration = 1f;
        public const float MaxExaggeration = 10f;

        [SerializeField] private SetupController controller;
        [SerializeField] private CarRig car;
        [Tooltip("Optional: adds the bump test motion to the body.")]
        [SerializeField] private BumpTestPlayer bumpTest;
        [Tooltip("Optional: show this setup (compare mode's B) instead of the open one.")]
        [SerializeField] private CompareController setupOverride;

        [Tooltip("Multiplies angles and changes, because real alignment values are too small to see.")]
        [Range(MinExaggeration, MaxExaggeration)]
        [SerializeField] private float exaggeration = 1f;

        [Tooltip("How quickly the car follows a change (per second). 0 = instant.")]
        [SerializeField] private float responsiveness = 12f;

        [Header("Toe model (unconfirmed)")]
        [Tooltip("Lever arm the steering rod acts on. Toe change ≈ rod length change / arm length (radians).")]
        [SerializeField] private float steeringArmLength = 0.12f;
        [Tooltip("Whether a longer steering rod turns the front of the wheel outwards.")]
        [SerializeField] private bool longerRodGivesToeOut = true;

        private readonly CornerPose[] _target = new CornerPose[4];
        private readonly CornerPose[] _current = new CornerPose[4];
        private bool _snapNextFrame = true;

        /// <summary>Per-wheel pose in setup conventions (see WheelRig.ApplyPose).</summary>
        private struct CornerPose
        {
            public float Outward, Forward, Camber, ToeIn;

            /// <summary>Body height at this corner, metres (from ride height, already exaggerated).</summary>
            public float Height;

            public static CornerPose Lerp(CornerPose a, CornerPose b, float t) => new CornerPose
            {
                Height = Mathf.Lerp(a.Height, b.Height, t),
                Outward = Mathf.Lerp(a.Outward, b.Outward, t),
                Forward = Mathf.Lerp(a.Forward, b.Forward, t),
                Camber = Mathf.Lerp(a.Camber, b.Camber, t),
                ToeIn = Mathf.Lerp(a.ToeIn, b.ToeIn, t)
            };
        }

        private struct BodyPose
        {
            public float Height, Pitch, Roll;
        }

        public event Action<float> ExaggerationChanged;

        public float Exaggeration
        {
            get => exaggeration;
            set
            {
                float clamped = Mathf.Clamp(value, MinExaggeration, MaxExaggeration);
                if (Mathf.Approximately(clamped, exaggeration)) return;
                exaggeration = clamped;
                Recompute();
                ExaggerationChanged?.Invoke(exaggeration);
            }
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.SetupLoaded += OnSetupLoaded;
                controller.ParameterChanged += OnParameterChanged;
            }
            if (car != null) car.Built += OnCarBuilt;
            if (setupOverride != null) setupOverride.Changed += OnOverrideChanged;

            _snapNextFrame = true;
            Recompute();
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.SetupLoaded -= OnSetupLoaded;
                controller.ParameterChanged -= OnParameterChanged;
            }
            if (car != null) car.Built -= OnCarBuilt;
            if (setupOverride != null) setupOverride.Changed -= OnOverrideChanged;
        }

        private void OnValidate()
        {
            // Inspector edits in play mode take effect immediately.
            if (Application.isPlaying && isActiveAndEnabled) Recompute();
        }

        private void LateUpdate()
        {
            if (car == null || !car.IsBuilt) return;

            float t = _snapNextFrame || responsiveness <= 0f
                ? 1f
                : 1f - Mathf.Exp(-responsiveness * Time.unscaledDeltaTime);
            _snapNextFrame = false;

            for (int i = 0; i < 4; i++) _current[i] = CornerPose.Lerp(_current[i], _target[i], t);

            Apply();
        }

        private void OnSetupLoaded(SetupController _)
        {
            _snapNextFrame = true; // a new file jumps straight to its pose
            Recompute();
        }

        private void OnParameterChanged(ParameterDefinition definition, double oldValue, double newValue) => Recompute();

        private void OnOverrideChanged()
        {
            _snapNextFrame = true;
            Recompute();
        }

        /// <summary>The setup whose values are shown: B in compare mode, otherwise the open one.</summary>
        private CarSetup ShownSetup =>
            setupOverride != null ? setupOverride.Setup : controller != null ? controller.Setup : null;

        private void OnCarBuilt()
        {
            _snapNextFrame = true;
            Recompute();
        }

        // ------------------------------------------------------------------ setup → pose

        private void Recompute()
        {
            var setup = ShownSetup;
            if (setup == null || controller == null)
            {
                Array.Clear(_target, 0, _target.Length);
                return;
            }

            foreach (var corner in CornerExtensions.All)
            {
                string wheel = K.Wheel(corner);
                _target[(int)corner] = new CornerPose
                {
                    Camber = (float)(Current(wheel, K.WheelAxisInclination) * Mathf.Rad2Deg) * exaggeration,
                    ToeIn = ToeInDegrees(Change(wheel, K.SteeringRodLength)) * exaggeration,
                    Outward = (float)LateralChange(wheel) * exaggeration,
                    // RBR's longitudinal axis points backwards (front wheels sit at -2.5), so -Y is forward.
                    Forward = (float)-Change(wheel, K.TopMountPosition, 1) * exaggeration
                };
            }

            SetCornerHeights();
        }

        /// <summary>
        /// Each corner's platform height relative to the average of the four in the file, times the
        /// exaggeration, so the file's own rake and any changes are both visible.
        /// </summary>
        private void SetCornerHeights()
        {
            double reference = 0;
            int count = 0;
            foreach (var corner in CornerExtensions.All)
            {
                double? original = controller.GetBaseline(Definition(K.Wheel(corner), K.StrutPlatformHeight));
                if (!original.HasValue) continue;
                reference += original.Value;
                count++;
            }
            if (count == 0) return;
            reference /= count;

            foreach (var corner in CornerExtensions.All)
            {
                double? value = ShownSetup.Get(Definition(K.Wheel(corner), K.StrutPlatformHeight));
                _target[(int)corner].Height = value.HasValue ? (float)(value.Value - reference) * exaggeration : 0f;
            }
        }

        /// <summary>
        /// Body height is the mean of the four corner heights; pitch and roll come from the axle and
        /// side differences over the wheelbase and track width.
        /// </summary>
        private BodyPose BodyFromCorners(float fl, float fr, float rl, float rr)
        {
            var d = car.Dimensions;
            float track = d.frontHalfTrack + d.rearHalfTrack; // average half track × 2

            return new BodyPose
            {
                Height = (fl + fr + rl + rr) * 0.25f,
                Pitch = Mathf.Atan2((fl + fr) * 0.5f - (rl + rr) * 0.5f, d.wheelbase) * Mathf.Rad2Deg,
                Roll = Mathf.Atan2((fr + rr) * 0.5f - (fl + rl) * 0.5f, track) * Mathf.Rad2Deg
            };
        }

        /// <summary>Smoothed ride-height pose of a corner, minus any bump test compression.</summary>
        private float CornerHeightNow(Corner corner)
        {
            float bump = bumpTest != null ? bumpTest.GetCompression(corner) : 0f;
            return _current[(int)corner].Height - bump;
        }

        /// <summary>Small-angle model: angle (rad) ≈ change in rod length / steering arm length.</summary>
        private float ToeInDegrees(double rodLengthChange)
        {
            if (steeringArmLength <= 0f) return 0f;
            float toeOut = (float)(rodLengthChange / steeringArmLength) * Mathf.Rad2Deg;
            return longerRodGivesToeOut ? -toeOut : toeOut;
        }

        /// <summary>Change in distance from the centre line; the sign of X differs per side, so compare magnitudes.</summary>
        private double LateralChange(string wheelBlock)
        {
            var definition = Definition(wheelBlock, K.TopMountPosition, 0);
            double? current = ShownSetup.Get(definition);
            double? original = controller.GetBaseline(definition);
            return current.HasValue && original.HasValue ? Math.Abs(current.Value) - Math.Abs(original.Value) : 0;
        }

        private double Current(string block, string key, int index = 0) =>
            ShownSetup.Get(Definition(block, key, index)) ?? 0;

        private double Change(string block, string key, int index = 0)
        {
            var definition = Definition(block, key, index);
            double? current = ShownSetup.Get(definition);
            double? original = controller.GetBaseline(definition);
            return current.HasValue && original.HasValue ? current.Value - original.Value : 0;
        }

        private static ParameterDefinition Definition(string block, string key, int index = 0) =>
            ParameterCatalog.Get(block, key, index);

        // ------------------------------------------------------------------ pose → transforms

        private void Apply()
        {
            foreach (var corner in CornerExtensions.All)
            {
                var pose = _current[(int)corner];
                car.GetWheel(corner).ApplyPose(pose.Outward, pose.Forward, pose.Camber, pose.ToeIn);
            }

            var body = BodyFromCorners(
                CornerHeightNow(Corner.FrontLeft), CornerHeightNow(Corner.FrontRight),
                CornerHeightNow(Corner.RearLeft), CornerHeightNow(Corner.RearRight));
            car.SetBodyPose(body.Height, body.Pitch, body.Roll);

            // Struts last: they join the wheel to the top mount, which moves with the body.
            foreach (var corner in CornerExtensions.All) car.GetWheel(corner).UpdateStrut();
        }
    }
}
