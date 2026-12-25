using System;
using System.Collections.Generic;
using System.Globalization;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simulation;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Runs a "drop" bump test on all four corners and plays it back. Each corner is simulated as a
    /// mass on the setup's spring and dampers (see QuarterCar), starting at rest height while moving
    /// down at DropSpeed, as when landing a small jump. CarVisualizer adds the compression to the
    /// body pose, 1:1 in metres (real motion is large enough to see without exaggeration).
    /// </summary>
    public sealed class BumpTestPlayer : MonoBehaviour
    {
        [SerializeField] private SetupController controller;

        [Header("Car (assumed)")]
        [Tooltip("Sprung mass carried by each front corner, kg.")]
        [SerializeField] private float frontCornerMass = 320f;
        [Tooltip("Sprung mass carried by each rear corner, kg.")]
        [SerializeField] private float rearCornerMass = 290f;

        [Header("Test")]
        [Tooltip("Compression speed at the start, m/s. Above the fast-bump threshold the fast bump damping is used.")]
        [SerializeField] private float dropSpeed = 2f;
        [SerializeField] private float duration = 2.5f;
        [Tooltip("1 = real time. Lower values play in slow motion.")]
        [Range(0.1f, 2f)]
        [SerializeField] private float playbackSpeed = 1f;

        private readonly BumpTestResult[] _results = new BumpTestResult[4];
        private float _time;

        /// <summary>Playback started or stopped, or the results were cleared by an edit or a new file.</summary>
        public event Action<BumpTestPlayer> StateChanged;

        public bool IsPlaying { get; private set; }

        /// <summary>Results per corner (index = Corner); null where the file lacks spring or damper values.</summary>
        public IReadOnlyList<BumpTestResult> Results => _results;

        public bool HasResults { get; private set; }

        private void OnEnable()
        {
            if (controller == null) return;
            controller.SetupLoaded += OnSetupLoaded;
            controller.ParameterChanged += OnParameterChanged;
        }

        private void OnDisable()
        {
            if (controller == null) return;
            controller.SetupLoaded -= OnSetupLoaded;
            controller.ParameterChanged -= OnParameterChanged;
        }

        private void Update()
        {
            if (!IsPlaying) return;

            _time += Time.unscaledDeltaTime * playbackSpeed;
            if (_time >= duration) Stop();
        }

        /// <summary>Simulates the current setup and starts playback. Returns false if nothing could be simulated.</summary>
        public bool Play()
        {
            var setup = controller != null ? controller.Setup : null;
            if (setup == null) return false;

            bool any = false;
            foreach (var corner in CornerExtensions.All)
            {
                float mass = corner.IsFront() ? frontCornerMass : rearCornerMass;
                var quarterCar = QuarterCar.FromSetup(setup, corner, mass);
                _results[(int)corner] = quarterCar != null ? BumpTest.Run(quarterCar, dropSpeed, duration) : null;
                any |= quarterCar != null;
            }

            HasResults = any;
            if (!any) return false;

            _time = 0f;
            IsPlaying = true;
            StateChanged?.Invoke(this);
            return true;
        }

        public void Stop()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            StateChanged?.Invoke(this);
        }

        /// <summary>Current compression of a corner in metres (positive = body lower); 0 when not playing.</summary>
        public float GetCompression(Corner corner)
        {
            var result = _results[(int)corner];
            return IsPlaying && result != null ? (float)result.CompressionAt(_time) : 0f;
        }

        /// <summary>One line per axle with settling time and peak compression, for the UI.</summary>
        public string Summary()
        {
            if (!HasResults) return "";

            string Describe(Corner corner)
            {
                var r = _results[(int)corner];
                if (r == null) return $"{corner.ShortName()} —";
                string settle = r.SettlingTime.HasValue
                    ? r.SettlingTime.Value.ToString("0.00", CultureInfo.InvariantCulture) + " s"
                    : "not settled";
                string peak = (r.PeakCompression * 1000).ToString("0", CultureInfo.InvariantCulture);
                string overshoot = (r.PeakExtension * 1000).ToString("0", CultureInfo.InvariantCulture);
                return $"{corner.ShortName()} {settle}, {peak} mm deep, {overshoot} mm overshoot";
            }

            return "Bump test (drop at " + dropSpeed.ToString("0.#", CultureInfo.InvariantCulture) + " m/s, settled = within ±2 mm)\n" +
                   $"{Describe(Corner.FrontLeft)}   ·   {Describe(Corner.FrontRight)}\n" +
                   $"{Describe(Corner.RearLeft)}   ·   {Describe(Corner.RearRight)}";
        }

        private void OnSetupLoaded(SetupController _) => ClearResults();

        /// <summary>Results describe the springs and dampers they were run with; an edit makes them stale.</summary>
        private void OnParameterChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            bool affectsTest = false;
            foreach (var corner in CornerExtensions.All)
                affectsTest |= definition.BlockKey == LspKeys.SpringDamper(corner);
            if (affectsTest && HasResults && !IsPlaying) ClearResults();
        }

        private void ClearResults()
        {
            Stop();
            HasResults = false;
            Array.Clear(_results, 0, _results.Length);
            StateChanged?.Invoke(this);
        }
    }
}
