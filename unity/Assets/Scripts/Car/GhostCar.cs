using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace RbrSetup.App
{
    public enum GhostPlacement
    {
        /// <summary>The ghost sits exactly over the solid car; differences show as offsets.</summary>
        Overlay,

        /// <summary>The ghost stands next to the solid car, for when the overlay gets busy.</summary>
        SideBySide
    }

    /// <summary>
    /// The compare car: a second CarRig + CarVisualizer (showing setup B) drawn with a translucent
    /// ghost material. This component lives on an always-active object and switches the ghost car
    /// on while comparing. It copies the main car's dimensions, exaggeration and body visibility,
    /// so the only differences between the two cars are the setups'.
    /// </summary>
    public sealed class GhostCar : MonoBehaviour
    {
        [SerializeField] private CompareController compare;
        [SerializeField] private CarRig mainCar;
        [SerializeField] private CarVisualizer mainVisualizer;
        [Tooltip("CarRig on the ghost object (inactive in the scene until compare mode starts).")]
        [SerializeField] private CarRig ghostCar;
        [SerializeField] private CarVisualizer ghostVisualizer;
        [SerializeField] private OrbitCamera orbitCamera;

        [Header("Look")]
        [Tooltip("RbrSetup/Ghost. Assigned by the scene menu so builds include it.")]
        [SerializeField] private Shader ghostShader;
        [SerializeField] private Color fillColor = new Color(0.30f, 0.80f, 1.00f, 0.18f);
        [SerializeField] private Color rimColor = new Color(0.55f, 0.92f, 1.00f, 0.85f);

        [Header("Side by side")]
        [Tooltip("Gap between the two cars, metres.")]
        [SerializeField] private float gap = 0.8f;

        private Material _material;
        private bool _showGhost = true;
        private GhostPlacement _placement = GhostPlacement.Overlay;

        /// <summary>Ghost shown or hidden, or placement changed.</summary>
        public event Action StateChanged;

        /// <summary>The colour the UI uses to mark setup B.</summary>
        public Color Tint => new Color(rimColor.r, rimColor.g, rimColor.b, 1f);

        public bool IsVisible => ghostCar != null && ghostCar.gameObject.activeSelf;

        public bool ShowGhost
        {
            get => _showGhost;
            set
            {
                if (_showGhost == value) return;
                _showGhost = value;
                UpdateActive();
            }
        }

        public GhostPlacement Placement
        {
            get => _placement;
            set
            {
                if (_placement == value) return;
                _placement = value;
                UpdatePlacement(reframe: true);
                StateChanged?.Invoke();
            }
        }

        // ------------------------------------------------------------------ lifecycle

        private void OnEnable()
        {
            if (ghostCar == null || mainCar == null)
            {
                Debug.LogError("GhostCar: assign the main car and the ghost car.", this);
                enabled = false;
                return;
            }

            ghostCar.Built += ApplyGhostLook;
            mainCar.Built += OnMainBuilt;
            if (compare != null) compare.Changed += UpdateActive;
            if (mainVisualizer != null) mainVisualizer.ExaggerationChanged += SyncExaggeration;
            UpdateActive();
        }

        private void OnDisable()
        {
            if (ghostCar != null) ghostCar.Built -= ApplyGhostLook;
            if (mainCar != null) mainCar.Built -= OnMainBuilt;
            if (compare != null) compare.Changed -= UpdateActive;
            if (mainVisualizer != null) mainVisualizer.ExaggerationChanged -= SyncExaggeration;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        private void LateUpdate()
        {
            if (!IsVisible) return;
            if (ghostCar.BodyVisible != mainCar.BodyVisible) ghostCar.BodyVisible = mainCar.BodyVisible;
            UpdatePlacement(reframe: false); // follows the main car if it is ever moved
        }

        // ------------------------------------------------------------------ state

        private void UpdateActive()
        {
            bool active = _showGhost && compare != null && compare.IsActive;
            bool wasActive = ghostCar.gameObject.activeSelf;

            if (active && !wasActive)
            {
                CopyDimensions();
                ghostCar.gameObject.SetActive(true); // first time: CarRig.Awake builds it, then ApplyGhostLook runs
            }
            else if (!active && wasActive)
            {
                ghostCar.gameObject.SetActive(false);
            }

            SyncExaggeration(mainVisualizer != null ? mainVisualizer.Exaggeration : 1f);
            UpdatePlacement(reframe: active != wasActive && _placement == GhostPlacement.SideBySide);
            StateChanged?.Invoke();
        }

        private void UpdatePlacement(bool reframe)
        {
            var main = mainCar.transform;
            float offset = _placement == GhostPlacement.SideBySide ? CarWidth() + gap : 0f;

            // To the car's left, which is on screen-left in the default view, away from the panels.
            ghostCar.transform.SetPositionAndRotation(main.position - main.right * offset, main.rotation);

            if (orbitCamera == null) return;
            orbitCamera.ExtraFramedCar = IsVisible && _placement == GhostPlacement.SideBySide ? ghostCar : null;
            if (reframe) orbitCamera.Frame();
        }

        private float CarWidth()
        {
            var d = mainCar.Dimensions;
            return Mathf.Max(d.bodyWidth + 0.24f, 2f * Mathf.Max(d.frontHalfTrack, d.rearHalfTrack) + d.wheelWidth);
        }

        private void SyncExaggeration(float value)
        {
            if (ghostVisualizer != null) ghostVisualizer.Exaggeration = value;
        }

        // ------------------------------------------------------------------ look

        private void OnMainBuilt()
        {
            CopyDimensions();
            if (IsVisible && ghostCar.IsBuilt) ghostCar.Build();
        }

        private void CopyDimensions()
        {
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(mainCar.Dimensions), ghostCar.Dimensions);
            ghostCar.CopyLookFrom(mainCar); // same body shape (built-in or custom model)
        }

        /// <summary>Every part of the ghost gets the translucent material and no shadows.</summary>
        private void ApplyGhostLook()
        {
            var material = GhostMaterial();
            foreach (var renderer in ghostCar.GetComponentsInChildren<Renderer>(true))
            {
                // Bodies can have several material slots (paint, glass, trim): fill them all.
                var slots = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (int i = 0; i < slots.Length; i++) slots[i] = material;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        private Material GhostMaterial()
        {
            if (_material != null) return _material;

            var shader = ghostShader != null ? ghostShader : Shader.Find("RbrSetup/Ghost");
            if (shader != null && shader.isSupported)
            {
                _material = new Material(shader) { name = "Ghost" };
                _material.SetColor("_Color", fillColor);
                _material.SetColor("_RimColor", rimColor);
            }
            else
            {
                // Without the shader the ghost is solid but still in its own colour.
                Debug.LogWarning("[RBR] Ghost shader not found; the compare car is drawn solid.");
                _material = MaterialFactory.CreateUnique(Tint, 0.3f);
            }
            return _material;
        }
    }
}
