using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    public enum CameraView
    {
        Front,
        Side,
        Top,
        Free
    }

    /// <summary>
    /// Orbit camera around the car, with preset views.
    /// Left drag orbits, middle or right drag pans, the wheel zooms. Keys 1-4 pick Front, Side, Top
    /// and Free; F frames the car; O toggles orthographic projection for the preset views.
    /// Orbiting from a preset switches to Free. Free remembers its own angle, so returning to it
    /// picks up where you left off.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class OrbitCamera : MonoBehaviour
    {
        [SerializeField] private CarRig car;
        [Tooltip("Pointer input over this document's controls is ignored by the camera.")]
        [SerializeField] private UIDocument uiDocument;

        [Header("Controls")]
        [SerializeField] private float orbitDegreesPerPixel = 0.3f;
        [SerializeField] private float panSpeed = 1f;
        [Tooltip("Fraction of the distance moved per wheel notch.")]
        [SerializeField] private float zoomStep = 0.12f;
        [SerializeField] private float minDistance = 1.0f;
        [SerializeField] private float maxDistance = 30f;
        [SerializeField] private float minPitch = -5f;
        [SerializeField] private float maxPitch = 89.5f;
        [Tooltip("Seconds to settle after a change; 0 = instant.")]
        [SerializeField] private float smoothTime = 0.12f;

        [Header("Views")]
        [Tooltip("Front, Side and Top use orthographic projection, which makes small angles easier to compare.")]
        [SerializeField] private bool orthographicPresets = true;
        [SerializeField] private float freeYaw = 140f;
        [SerializeField] private float freePitch = 18f;

        private Camera _camera;

        // Where the camera is heading...
        private Vector3 _target;
        private float _yaw, _pitch, _distance;

        // ...and where it is now (smoothed towards the above).
        private Vector3 _currentTarget, _targetVelocity;
        private float _currentYaw, _currentPitch, _currentDistance;
        private float _yawVelocity, _pitchVelocity, _distanceVelocity;

        private Vector3 _framedTarget;
        private float _framedDistance = 8f;
        private OrbitState _freeState;

        private Vector2 _lastPointer;
        private PointerButton? _dragButton;

        public event Action<CameraView> ViewChanged;

        public CameraView CurrentView { get; private set; } = CameraView.Free;

        /// <summary>
        /// Fraction of the screen width covered by UI on the right (0-0.9). The image is shifted so
        /// the car stays centred in the visible area instead of behind the panels.
        /// </summary>
        public float ViewportRightInset
        {
            get
            {
                float inset = 0f;
                foreach (float value in _rightInsets.Values) inset = Mathf.Max(inset, value);
                return inset;
            }
            set => SetRightInset(this, value);
        }

        private readonly System.Collections.Generic.Dictionary<object, float> _rightInsets =
            new System.Collections.Generic.Dictionary<object, float>();

        /// <summary>
        /// Each panel reports how much of the right side it covers; the largest wins, so the setup
        /// panel and the compare panel don't overwrite each other. 0 removes the owner's inset.
        /// </summary>
        public void SetRightInset(object owner, float fraction)
        {
            if (owner == null) return;
            fraction = Mathf.Clamp(fraction, 0f, 0.9f);
            if (fraction <= 0f) _rightInsets.Remove(owner);
            else _rightInsets[owner] = fraction;
        }

        /// <summary>A second car to keep in frame (the ghost car when it is placed side by side).</summary>
        public CarRig ExtraFramedCar { get; set; }

        public bool OrthographicPresets
        {
            get => orthographicPresets;
            set
            {
                orthographicPresets = value;
                ApplyProjection();
                ViewChanged?.Invoke(CurrentView); // lets toolbars refresh their toggle state
            }
        }

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            _yaw = freeYaw;
            _pitch = freePitch;
        }

        private void Start()
        {
            // CarRig builds in Awake, so its bounds are ready here.
            Frame();
            _freeState = Capture();
            SnapToGoal();
            _lastPointer = AppInput.PointerPosition;
        }

        private void LateUpdate()
        {
            HandleKeys();
            HandlePointer();
            Smooth(Time.unscaledDeltaTime);
            Apply();
        }

        // ------------------------------------------------------------------ public API

        public void SetView(CameraView view)
        {
            if (CurrentView == CameraView.Free) _freeState = Capture();
            CurrentView = view;

            if (view == CameraView.Free)
            {
                Restore(_freeState);
            }
            else
            {
                (_yaw, _pitch) = PresetAngles(view);
                _target = _framedTarget;
                _distance = _framedDistance;
            }

            ApplyProjection();
            ViewChanged?.Invoke(view);
        }

        /// <summary>Centres the car and fits it in view, keeping the current angle.</summary>
        public void Frame()
        {
            if (car == null) return;

            var bounds = car.CalculateBounds();
            if (ExtraFramedCar != null && ExtraFramedCar.isActiveAndEnabled && ExtraFramedCar.IsBuilt)
                bounds.Encapsulate(ExtraFramedCar.CalculateBounds());
            float radius = bounds.extents.magnitude;
            float halfFov = Mathf.Max(1f, _camera.fieldOfView * 0.5f) * Mathf.Deg2Rad;

            _framedTarget = bounds.center;
            _framedDistance = Mathf.Clamp(radius / Mathf.Sin(halfFov) * 1.05f, minDistance, maxDistance);
            _target = _framedTarget;
            _distance = _framedDistance;
        }

        // ------------------------------------------------------------------ input

        private void HandleKeys()
        {
            if (UiFocus.IsTyping(uiDocument)) return;

            if (AppInput.WasPressed(HotKey.View1)) SetView(CameraView.Front);
            if (AppInput.WasPressed(HotKey.View2)) SetView(CameraView.Side);
            if (AppInput.WasPressed(HotKey.View3)) SetView(CameraView.Top);
            if (AppInput.WasPressed(HotKey.View4)) SetView(CameraView.Free);
            if (AppInput.WasPressed(HotKey.Frame)) Frame();
            if (AppInput.WasPressed(HotKey.ToggleOrthographic)) OrthographicPresets = !OrthographicPresets;
        }

        private void HandlePointer()
        {
            Vector2 position = AppInput.PointerPosition;
            Vector2 delta = position - _lastPointer;
            _lastPointer = position;

            bool overUi = UiFocus.IsPointerOverUi(uiDocument, position);

            // A drag belongs to the camera only if it started outside the UI.
            if (_dragButton == null && !overUi)
            {
                if (AppInput.WasPressed(PointerButton.Left)) _dragButton = PointerButton.Left;
                else if (AppInput.WasPressed(PointerButton.Middle)) _dragButton = PointerButton.Middle;
                else if (AppInput.WasPressed(PointerButton.Right)) _dragButton = PointerButton.Right;
            }
            else if (_dragButton != null && !AppInput.IsHeld(_dragButton.Value))
            {
                _dragButton = null;
            }

            if (_dragButton == PointerButton.Left && delta != Vector2.zero) Orbit(delta);
            else if (_dragButton != null && _dragButton != PointerButton.Left) Pan(delta);

            if (!overUi)
            {
                float notches = AppInput.ScrollNotches;
                if (notches != 0f)
                    _distance = Mathf.Clamp(_distance * Mathf.Pow(1f - zoomStep, notches), minDistance, maxDistance);
            }
        }

        private void Orbit(Vector2 delta)
        {
            if (CurrentView != CameraView.Free)
            {
                // Leave the preset from where we are, without jumping back to the stored free angle.
                CurrentView = CameraView.Free;
                ApplyProjection();
                ViewChanged?.Invoke(CurrentView);
            }

            _yaw = Mathf.Repeat(_yaw + delta.x * orbitDegreesPerPixel, 360f);
            _pitch = Mathf.Clamp(_pitch - delta.y * orbitDegreesPerPixel, minPitch, maxPitch);
        }

        private void Pan(Vector2 delta)
        {
            // Move the pivot so the point under the cursor follows the cursor.
            float worldPerPixel = 2f * _currentDistance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
            _target -= (transform.right * delta.x + transform.up * delta.y) * worldPerPixel * panSpeed;
        }

        // ------------------------------------------------------------------ movement

        private void Smooth(float deltaTime)
        {
            if (smoothTime <= 0f)
            {
                SnapToGoal();
                return;
            }

            _currentYaw = Mathf.SmoothDampAngle(_currentYaw, _yaw, ref _yawVelocity, smoothTime, Mathf.Infinity, deltaTime);
            _currentPitch = Mathf.SmoothDamp(_currentPitch, _pitch, ref _pitchVelocity, smoothTime, Mathf.Infinity, deltaTime);
            _currentDistance = Mathf.SmoothDamp(_currentDistance, _distance, ref _distanceVelocity, smoothTime, Mathf.Infinity, deltaTime);
            _currentTarget = Vector3.SmoothDamp(_currentTarget, _target, ref _targetVelocity, smoothTime, Mathf.Infinity, deltaTime);
        }

        private void SnapToGoal()
        {
            _currentYaw = _yaw;
            _currentPitch = _pitch;
            _currentDistance = _distance;
            _currentTarget = _target;
        }

        private void Apply()
        {
            var rotation = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            transform.SetPositionAndRotation(_currentTarget + rotation * new Vector3(0f, 0f, -_currentDistance), rotation);

            // Same visible size as the perspective view at this distance, so toggling doesn't jump.
            if (_camera.orthographic)
                _camera.orthographicSize = _currentDistance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);

            ApplyViewportShift();
        }

        /// <summary>
        /// Off-centre projection: moves the image left by the inset without changing the camera's
        /// position, so orbiting still pivots around the car. The visible area spans NDC -1 to
        /// 1 - 2·inset, so its centre is at -inset.
        /// </summary>
        private void ApplyViewportShift()
        {
            _camera.ResetProjectionMatrix();
            float inset = ViewportRightInset;
            if (inset <= 0f) return;

            var projection = _camera.projectionMatrix;
            if (_camera.orthographic) projection.m03 -= inset; // x_ndc = m00·x + m03
            else projection.m02 += inset;                    // x_ndc = (m00·x + m02·z) / -z
            _camera.projectionMatrix = projection;
        }

        private void ApplyProjection()
        {
            if (_camera != null)
                _camera.orthographic = orthographicPresets && CurrentView != CameraView.Free;
        }

        /// <summary>
        /// The car faces +Z. Yaw 180 puts the camera in front looking back; yaw 90 looks from the
        /// left side; pitch 90 looks straight down with the car's nose at the top of the screen.
        /// </summary>
        private static (float yaw, float pitch) PresetAngles(CameraView view)
        {
            switch (view)
            {
                case CameraView.Front: return (180f, 0f);
                case CameraView.Side: return (90f, 0f);
                case CameraView.Top: return (0f, 90f);
                default: throw new ArgumentOutOfRangeException(nameof(view));
            }
        }

        private OrbitState Capture() => new OrbitState(_target, _yaw, _pitch, _distance);

        private void Restore(OrbitState state)
        {
            _target = state.Target;
            _yaw = state.Yaw;
            _pitch = state.Pitch;
            _distance = state.Distance;
        }

        private readonly struct OrbitState
        {
            public OrbitState(Vector3 target, float yaw, float pitch, float distance)
            {
                Target = target;
                Yaw = yaw;
                Pitch = pitch;
                Distance = distance;
            }

            public Vector3 Target { get; }
            public float Yaw { get; }
            public float Pitch { get; }
            public float Distance { get; }
        }
    }
}
