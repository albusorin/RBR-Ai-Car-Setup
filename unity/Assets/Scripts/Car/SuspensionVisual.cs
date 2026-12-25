using System.Collections.Generic;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEngine;
using K = RbrSetup.Core.Setup.LspKeys;

namespace RbrSetup.App
{
    /// <summary>
    /// Shows stiffness on the springs and anti-roll bars:
    /// <list type="bullet">
    /// <item>Spring rate → coil wire thickness and a soft (blue) to stiff (red) colour.</item>
    /// <item>Anti-roll bar stiffness → bar thickness.</item>
    /// <item>Editing a spring, damper or anti-roll bar value briefly highlights that part.</item>
    /// </list>
    /// Stiffness is mapped on a log scale, so a change from 40 to 50 N/mm is as visible as one from
    /// 120 to 150 N/mm. Dampers are shown by the bump test (BumpTestPlayer).
    /// </summary>
    public sealed class SuspensionVisual : MonoBehaviour
    {
        [SerializeField] private SetupController controller;
        [SerializeField] private CarRig car;

        [Header("Springs (N/m)")]
        [SerializeField] private Vector2 springRateRange = new Vector2(20000f, 200000f);
        [SerializeField] private Vector2 wireRadiusRange = new Vector2(0.005f, 0.013f);
        [SerializeField] private Color softColor = new Color(0.25f, 0.62f, 0.95f);
        [SerializeField] private Color mediumColor = new Color(0.95f, 0.80f, 0.25f);
        [SerializeField] private Color stiffColor = new Color(0.92f, 0.25f, 0.20f);

        [Header("Anti-roll bars (N/m)")]
        [SerializeField] private Vector2 antiRollBarRange = new Vector2(5000f, 80000f);
        [SerializeField] private Vector2 antiRollBarDiameterRange = new Vector2(0.012f, 0.040f);
        [SerializeField] private Color antiRollBarColor = new Color(0.95f, 0.76f, 0.16f);

        [Header("Highlight on edit")]
        [SerializeField] private Color highlightColor = Color.white;
        [SerializeField] private float highlightSeconds = 0.9f;
        [Range(0f, 1f)]
        [SerializeField] private float highlightStrength = 0.75f;

        private readonly Part[] _springs = new Part[4];
        private readonly Part[] _struts = new Part[4];
        private readonly Part[] _bars = new Part[2]; // 0 = front, 1 = rear
        private readonly List<Material> _ownedMaterials = new List<Material>();

        /// <summary>A renderer whose colour this component controls, with its fading highlight.</summary>
        private sealed class Part
        {
            public Renderer Renderer;
            public Material Material;
            public Color BaseColor;
            public float Highlight; // 1 = just edited, fades to 0
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.SetupLoaded += OnSetupLoaded;
                controller.ParameterChanged += OnParameterChanged;
            }
            if (car != null) car.Built += OnCarBuilt;
            if (car != null && car.IsBuilt) OnCarBuilt();
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.SetupLoaded -= OnSetupLoaded;
                controller.ParameterChanged -= OnParameterChanged;
            }
            if (car != null) car.Built -= OnCarBuilt;
        }

        private void OnDestroy() => ReleaseMaterials();

        private void Update()
        {
            float fade = highlightSeconds > 0f ? Time.unscaledDeltaTime / highlightSeconds : 1f;
            foreach (var part in AllParts())
            {
                if (part == null || part.Material == null) continue;
                part.Highlight = Mathf.Max(0f, part.Highlight - fade);
                part.Material.color = Color.Lerp(part.BaseColor, highlightColor, part.Highlight * highlightStrength);
            }
        }

        // ------------------------------------------------------------------ events

        private void OnCarBuilt()
        {
            // Each part gets its own material so its colour can change independently.
            ReleaseMaterials();
            foreach (var corner in CornerExtensions.All)
            {
                var wheel = car.GetWheel(corner);
                _springs[(int)corner] = Own(wheel.Spring.MeshRenderer);
                _struts[(int)corner] = Own(wheel.Strut.GetComponent<Renderer>());
            }
            _bars[0] = Own(car.FrontAntiRollBar.GetComponent<Renderer>());
            _bars[1] = Own(car.RearAntiRollBar.GetComponent<Renderer>());
            Refresh();
        }

        private void OnSetupLoaded(SetupController _) => Refresh();

        private void OnParameterChanged(ParameterDefinition definition, double oldValue, double newValue)
        {
            Highlight(definition);
            Refresh();
        }

        private void Highlight(ParameterDefinition definition)
        {
            if (definition.BlockKey == K.Car)
            {
                if (definition.EntryKey == K.FrontRollBarStiffness) Flash(_bars[0]);
                if (definition.EntryKey == K.RearRollBarStiffness) Flash(_bars[1]);
                return;
            }

            foreach (var corner in CornerExtensions.All)
            {
                if (definition.BlockKey != K.SpringDamper(corner)) continue;

                bool isDamper = definition.EntryKey.StartsWith("Damping", System.StringComparison.Ordinal) || definition.EntryKey == K.BumpHighSpeedBreak;
                Flash(isDamper ? _struts[(int)corner] : _springs[(int)corner]);
            }
        }

        private static void Flash(Part part)
        {
            if (part != null) part.Highlight = 1f;
        }

        // ------------------------------------------------------------------ setup → looks

        private void Refresh()
        {
            if (car == null || !car.IsBuilt) return;
            var setup = controller != null ? controller.Setup : null;

            foreach (var corner in CornerExtensions.All)
            {
                var part = _springs[(int)corner];
                double? rate = setup?[corner].Springs.Stiffness;
                float t = rate.HasValue ? LogFraction(rate.Value, springRateRange) : 0.5f;

                car.GetWheel(corner).Spring.WireRadius = Mathf.Lerp(wireRadiusRange.x, wireRadiusRange.y, t);
                if (part != null) part.BaseColor = SoftToStiff(t);
            }

            SetBar(car.FrontAntiRollBar, _bars[0], setup?.AntiRollBars.Front);
            SetBar(car.RearAntiRollBar, _bars[1], setup?.AntiRollBars.Rear);
        }

        private void SetBar(Transform bar, Part part, double? stiffness)
        {
            if (bar == null) return;

            // Hide the bar if the file has no stiffness for it; otherwise scale its thickness.
            bar.gameObject.SetActive(stiffness.HasValue);
            if (!stiffness.HasValue) return;

            float t = LogFraction(stiffness.Value, antiRollBarRange);
            float diameter = Mathf.Lerp(antiRollBarDiameterRange.x, antiRollBarDiameterRange.y, t);
            var scale = bar.localScale; // y holds the length, set when the car was built
            bar.localScale = new Vector3(diameter, scale.y, diameter);
            if (part != null) part.BaseColor = antiRollBarColor;
        }

        /// <summary>0 at range.x, 1 at range.y, on a log scale; clamped.</summary>
        private static float LogFraction(double value, Vector2 range)
        {
            if (value <= 0 || range.x <= 0 || range.y <= range.x) return 0f;
            return Mathf.Clamp01(Mathf.InverseLerp(Mathf.Log(range.x), Mathf.Log(range.y), Mathf.Log((float)value)));
        }

        private Color SoftToStiff(float t) =>
            t < 0.5f ? Color.Lerp(softColor, mediumColor, t * 2f) : Color.Lerp(mediumColor, stiffColor, (t - 0.5f) * 2f);

        // ------------------------------------------------------------------ materials

        private Part Own(Renderer renderer)
        {
            if (renderer == null) return null;
            var material = new Material(renderer.sharedMaterial);
            renderer.sharedMaterial = material;
            _ownedMaterials.Add(material);
            return new Part { Renderer = renderer, Material = material, BaseColor = material.color };
        }

        private void ReleaseMaterials()
        {
            foreach (var material in _ownedMaterials)
                if (material != null) Destroy(material);
            _ownedMaterials.Clear();
        }

        private IEnumerable<Part> AllParts()
        {
            foreach (var part in _springs) yield return part;
            foreach (var part in _struts) yield return part;
            foreach (var part in _bars) yield return part;
        }
    }
}
