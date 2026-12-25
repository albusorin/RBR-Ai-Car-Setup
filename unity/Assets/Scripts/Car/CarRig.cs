using System;
using System.Collections.Generic;
using RbrSetup.Core.Setup;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Builds a simple parametric car from primitives when play mode starts, and exposes the
    /// transforms later milestones animate:
    /// <code>
    /// Car (this)
    ///   Generated
    ///     Body                 move Y for ride height
    ///     Corner_FL..RR        WheelRig per corner
    ///     Suspension           struts, springs, top mounts
    ///     AntiRollBarFront/Rear
    /// </code>
    /// Nothing is saved into the scene: the car is rebuilt from CarDimensions on every run.
    /// </summary>
    public sealed class CarRig : MonoBehaviour
    {
        [SerializeField] private CarDimensions dimensions = new CarDimensions();

        [Header("Livery")]
        [SerializeField] private Color bodyColor = new Color(0.93f, 0.93f, 0.94f);
        [Tooltip("Wide stripes, side stripe and lamp pod accents.")]
        [SerializeField] private Color accentColor = new Color(0.91f, 0.45f, 0.12f);
        [Tooltip("Thin outer stripes.")]
        [SerializeField] private Color stripeColor = new Color(0.12f, 0.20f, 0.45f);
        [SerializeField] private Color glassColor = new Color(0.11f, 0.14f, 0.19f);
        [SerializeField] private Color trimColor = new Color(0.14f, 0.15f, 0.17f);
        [SerializeField] private Color cageColor = new Color(0.82f, 0.83f, 0.86f);

        [Header("Custom body (optional)")]
        [Tooltip("A body model (a prefab, or an imported FBX/OBJ/glTF, e.g. a CC0 car) to use instead of the built-in " +
                 "rally saloon. It is scaled to the body length and placed on the ground; the rig keeps its own wheels.")]
        [SerializeField] private GameObject customBody;
        [Tooltip("Rotation applied to the model first, so it faces +Z (forward). Many models need (0, 180, 0) or (0, 90, 0).")]
        [SerializeField] private Vector3 customBodyRotation = Vector3.zero;
        [Tooltip("Fine-tunes the model's position after fitting, in metres.")]
        [SerializeField] private Vector3 customBodyOffset = Vector3.zero;
        [Tooltip("Hide parts of the model whose names contain wheel, tire, tyre or rim, since the rig draws its own wheels.")]
        [SerializeField] private bool hideCustomBodyWheels = true;

        [Header("Running gear")]
        [SerializeField] private Color tyreColor = new Color(0.08f, 0.08f, 0.09f);
        [SerializeField] private Color rimColor = new Color(0.68f, 0.70f, 0.74f);
        [SerializeField] private Color strutColor = new Color(0.55f, 0.58f, 0.62f);
        [SerializeField] private Color springColor = new Color(0.85f, 0.24f, 0.20f);
        [SerializeField] private Color antiRollBarColor = new Color(0.95f, 0.76f, 0.16f);

        private readonly WheelRig[] _wheels = new WheelRig[4];
        private readonly List<Renderer> _bodyRenderers = new List<Renderer>();
        private readonly List<Renderer> _interiorRenderers = new List<Renderer>();
        private readonly HashSet<Mesh> _generatedMeshes = new HashSet<Mesh>();
        private Transform _generated;
        private bool _bodyVisible = true;

        /// <summary>Raised after the car has been (re)built.</summary>
        public event Action Built;

        public CarDimensions Dimensions => dimensions;
        public bool IsBuilt => _generated != null;
        public Transform Body { get; private set; }
        public Transform Suspension { get; private set; }
        public Transform FrontAntiRollBar { get; private set; }
        public Transform RearAntiRollBar { get; private set; }

        public WheelRig GetWheel(Corner corner) => _wheels[(int)corner];

        /// <summary>Copies the body look (custom model and livery) from another car, e.g. for the ghost car.</summary>
        public void CopyLookFrom(CarRig other)
        {
            if (other == null) return;
            customBody = other.customBody;
            customBodyRotation = other.customBodyRotation;
            customBodyOffset = other.customBodyOffset;
            hideCustomBodyWheels = other.hideCustomBodyWheels;
            bodyColor = other.bodyColor;
            accentColor = other.accentColor;
            stripeColor = other.stripeColor;
        }

        /// <summary>Shows or hides the body panels so the suspension underneath can be seen.</summary>
        public bool BodyVisible
        {
            get => _bodyVisible;
            set
            {
                _bodyVisible = value;
                foreach (var r in _bodyRenderers) r.enabled = value;
            }
        }

        private void Awake() => Build();

        /// <summary>
        /// Moves the body relative to the wheels: raised by <paramref name="height"/> metres,
        /// nose up for positive <paramref name="pitchDegrees"/>, right side up for positive
        /// <paramref name="rollDegrees"/>. It rotates about the centre of the body shell, not the
        /// ground, so small angles don't also shift it sideways or forwards.
        /// </summary>
        public void SetBodyPose(float height, float pitchDegrees, float rollDegrees)
        {
            if (Body == null) return;

            var d = dimensions;
            var pivot = new Vector3(0f, d.groundClearance + d.bodyHeight * 0.5f, d.bodyOffset);

            // Unity: +X rotation tips the nose down, +Z rotation lifts the right side.
            var rotation = Quaternion.Euler(-pitchDegrees, 0f, rollDegrees);
            Body.localRotation = rotation;
            Body.localPosition = pivot - rotation * pivot + new Vector3(0f, height, 0f);
        }

        /// <summary>World-space bounds of everything that is drawn, used to frame the camera.</summary>
        public Bounds CalculateBounds()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(transform.position, Vector3.one);

            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds;
        }

        [ContextMenu("Rebuild")]
        public void Build()
        {
            if (_generated != null)
            {
                // Detach first: Destroy is deferred, and the old parts must not count in CalculateBounds.
                _generated.SetParent(null);
                Destroy(_generated.gameObject);
            }
            foreach (var mesh in _generatedMeshes) if (mesh != null) Destroy(mesh);
            _generatedMeshes.Clear();
            _bodyRenderers.Clear();
            _interiorRenderers.Clear();

            _generated = Primitives.CreateEmpty("Generated", transform, Vector3.zero);
            BuildBody();
            Suspension = Primitives.CreateEmpty("Suspension", _generated, Vector3.zero);
            foreach (var corner in CornerExtensions.All) _wheels[(int)corner] = BuildCorner(corner);
            FrontAntiRollBar = BuildAntiRollBar("AntiRollBarFront", dimensions.frontHalfTrack, dimensions.FrontAxleZ - 0.25f);
            RearAntiRollBar = BuildAntiRollBar("AntiRollBarRear", dimensions.rearHalfTrack, dimensions.RearAxleZ + 0.25f);

            BodyVisible = _bodyVisible;
            Built?.Invoke();
        }

        // ------------------------------------------------------------------ body

        private void BuildBody()
        {
            Body = Primitives.CreateEmpty("Body", _generated, Vector3.zero);

            if (customBody != null && BuildCustomBody()) return;

            var palette = new RallyPalette
            {
                Paint = MaterialFactory.Get(bodyColor, 0.7f),
                Glass = MaterialFactory.Get(glassColor, 0.9f),
                Trim = MaterialFactory.Get(trimColor, 0.25f),
                WheelWell = MaterialFactory.Get(new Color(0.03f, 0.03f, 0.035f), 0.05f),
                StripeA = MaterialFactory.Get(accentColor, 0.6f),
                StripeB = MaterialFactory.Get(stripeColor, 0.6f),
                Lamp = MaterialFactory.Get(new Color(1.0f, 0.95f, 0.78f), 0.95f),
                TailLight = MaterialFactory.Get(new Color(0.75f, 0.06f, 0.06f), 0.8f),
                Plate = MaterialFactory.Get(new Color(0.97f, 0.97f, 0.97f), 0.3f),
                Cage = MaterialFactory.Get(cageColor, 0.5f),
                Seat = MaterialFactory.Get(new Color(0.10f, 0.10f, 0.12f), 0.15f)
            };

            RallyBody.Build(Body, dimensions, palette, _bodyRenderers, _interiorRenderers);
            foreach (var filter in Body.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh != null && IsGenerated(filter.sharedMesh))
                    _generatedMeshes.Add(filter.sharedMesh);
        }

        /// <summary>Procedural meshes made by RallyBody (Unity's built-in primitive meshes must not be destroyed).</summary>
        private static bool IsGenerated(Mesh mesh) => mesh.name == "RallyShell" || mesh.name == "RallyStripes" || mesh.name == "BoxFlare";

        /// <summary>
        /// Uses the assigned model as the body: rotated to face forward, scaled to the body length, and
        /// placed with its lowest point (its own wheels, usually) on the ground, centred on the body.
        /// Returns false if the model has nothing to draw, so the built-in body is used instead.
        /// </summary>
        private bool BuildCustomBody()
        {
            var model = Instantiate(customBody, Body, false);
            model.name = "CustomBody (" + customBody.name + ")";
            model.transform.localRotation = Quaternion.Euler(customBodyRotation);
            model.transform.localPosition = Vector3.zero;
            foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Destroy(collider);

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Debug.LogWarning($"[RBR] Custom body '{customBody.name}' has no renderers; using the built-in body.", this);
                Destroy(model);
                return false;
            }

            // Measure in Body space (with the model's own wheels), scale to the body length, then place it.
            Bounds bounds = LocalBounds(renderers);
            if (bounds.size.z > 1e-4f) model.transform.localScale *= dimensions.bodyLength / bounds.size.z;
            bounds = LocalBounds(renderers);
            var target = new Vector3(0f, 0f, dimensions.bodyOffset);
            var current = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            model.transform.localPosition += target - current + customBodyOffset;

            foreach (var renderer in renderers)
            {
                if (hideCustomBodyWheels && LooksLikeWheel(renderer.transform, model.transform))
                {
                    renderer.enabled = false; // not added to the body list, so the Body toggle won't show it again
                    continue;
                }
                _bodyRenderers.Add(renderer);
            }
            return true;
        }

        private Bounds LocalBounds(Renderer[] renderers)
        {
            var bounds = new Bounds();
            bool first = true;
            foreach (var renderer in renderers)
            {
                var b = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    var local = Body.InverseTransformPoint(corner);
                    if (first)
                    {
                        bounds = new Bounds(local, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(local);
                    }
                }
            }
            return bounds;
        }

        private static bool LooksLikeWheel(Transform part, Transform root)
        {
            for (var t = part; t != null && t != root; t = t.parent)
            {
                string name = t.name.ToLowerInvariant();
                if (name.Contains("wheel") || name.Contains("tire") || name.Contains("tyre") || name.Contains("rim")) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ wheels and struts

        private WheelRig BuildCorner(Corner corner)
        {
            var d = dimensions;
            bool front = corner.IsFront();
            float side = corner.IsLeft() ? -1f : 1f;
            float halfTrack = front ? d.frontHalfTrack : d.rearHalfTrack;
            float axleZ = front ? d.FrontAxleZ : d.RearAxleZ;
            float r = d.wheelRadius;
            float w = d.wheelWidth;

            // The corner sits at the tyre's contact patch, so steering and camber pivot on the
            // ground and the wheel never sinks into it or floats above it.
            var root = Primitives.CreateEmpty("Corner_" + corner.ShortName(), _generated, new Vector3(side * halfTrack, 0, axleZ));
            var steer = Primitives.CreateEmpty("SteerPivot", root, Vector3.zero);
            var camber = Primitives.CreateEmpty("CamberPivot", steer, Vector3.zero);
            var wheel = Primitives.CreateEmpty("Wheel", camber, new Vector3(0, r, 0));

            var lyingDown = Quaternion.Euler(0, 0, 90); // Unity cylinders stand on Y; turn the axle to X
            var tyre = Primitives.Create(PrimitiveType.Cylinder, "Tyre", wheel, Vector3.zero,
                new Vector3(r * 2, w * 0.5f, r * 2), MaterialFactory.Get(tyreColor, 0.1f), lyingDown);
            Primitives.Create(PrimitiveType.Cylinder, "Rim", wheel, Vector3.zero,
                new Vector3(r * 1.25f, w * 0.5f + 0.004f, r * 1.25f), MaterialFactory.Get(rimColor, 0.8f), lyingDown);

            // Markers that make small angles readable: a vertical stripe on the outer face shows
            // camber in the front view, a stripe along the tread top shows toe in the top view.
            var accent = MaterialFactory.Get(accentColor, 0.5f);
            Primitives.Create(PrimitiveType.Cube, "CamberMarker", wheel, new Vector3(side * (w * 0.5f + 0.006f), 0, 0),
                new Vector3(0.008f, r * 1.8f, 0.035f), accent);
            Primitives.Create(PrimitiveType.Cube, "ToeMarker", wheel, new Vector3(0, r + 0.004f, 0),
                new Vector3(0.03f, 0.008f, r * 1.6f), accent);

            // The top mount is bolted to the body, so it moves with ride height, pitch and roll.
            var topMount = Primitives.Create(PrimitiveType.Cube, "TopMount_" + corner.ShortName(), Body,
                new Vector3(side * (halfTrack - d.topMountInset), d.topMountHeight, axleZ),
                new Vector3(0.09f, 0.03f, 0.09f), MaterialFactory.Get(trimColor, 0.3f));
            var strut = Primitives.Create(PrimitiveType.Cylinder, "Strut_" + corner.ShortName(), Suspension,
                Vector3.zero, Vector3.one, MaterialFactory.Get(strutColor, 0.7f));
            var springObject = new GameObject("Spring_" + corner.ShortName(), typeof(MeshFilter), typeof(MeshRenderer), typeof(CoilSpring));
            springObject.transform.SetParent(Suspension, false);
            springObject.GetComponent<MeshRenderer>().sharedMaterial = MaterialFactory.Get(springColor, 0.4f);
            var spring = springObject.GetComponent<CoilSpring>();

            var rig = root.gameObject.AddComponent<WheelRig>();
            // Strut bottom: inboard of the wheel, just above the hub (CamberPivot space).
            rig.Initialize(corner, steer, camber, tyre, strut, spring, topMount,
                new Vector3(-side * (w * 0.5f + 0.04f), r + 0.03f, 0));
            return rig;
        }

        private Transform BuildAntiRollBar(string name, float halfTrack, float z)
        {
            float halfLength = halfTrack - 0.25f;
            var bar = Primitives.Create(PrimitiveType.Cylinder, name, Body, Vector3.zero, Vector3.one,
                MaterialFactory.Get(antiRollBarColor, 0.5f));
            Primitives.StretchBetween(bar, transform.TransformPoint(new Vector3(-halfLength, 0.30f, z)),
                transform.TransformPoint(new Vector3(halfLength, 0.30f, z)), 0.025f);
            return bar;
        }
    }
}
