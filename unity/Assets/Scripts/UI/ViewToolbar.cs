using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// Connects the view buttons in MainView.uxml to the orbit camera and the car,
    /// and highlights the current view and active toggles.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ViewToolbar : MonoBehaviour
    {
        private const string ActiveClass = "toolbar__button--active";

        [SerializeField] private OrbitCamera orbitCamera;
        [SerializeField] private CarRig car;
        [SerializeField] private CarVisualizer visualizer;
        [SerializeField] private BumpTestPlayer bumpTest;

        private readonly Dictionary<CameraView, Button> _viewButtons = new Dictionary<CameraView, Button>();
        private readonly List<(Button Button, Action Handler)> _registrations = new List<(Button, Action)>();
        private UIDocument _document;
        private Button _orthoButton;
        private Button _bodyButton;
        private Slider _exaggerationSlider;
        private Label _exaggerationValue;
        private Button _bumpButton;
        private Label _bumpResult;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            var root = _document.rootVisualElement;

            // UIDocument's root fills the screen; let clicks on empty areas reach the 3D view.
            root.pickingMode = PickingMode.Ignore;

            BindView(root, "view-front", CameraView.Front);
            BindView(root, "view-side", CameraView.Side);
            BindView(root, "view-top", CameraView.Top);
            BindView(root, "view-free", CameraView.Free);
            _orthoButton = Bind(root, "toggle-ortho", ToggleOrthographic);
            _bodyButton = Bind(root, "toggle-body", ToggleBody);
            Bind(root, "frame-car", FrameCar);
            _bumpButton = Bind(root, "bump-test", RunBumpTest);
            _bumpResult = root.Q<Label>("bump-result");

            _exaggerationSlider = root.Q<Slider>("exaggeration-slider");
            _exaggerationValue = root.Q<Label>("exaggeration-value");
            if (_exaggerationSlider != null)
            {
                _exaggerationSlider.lowValue = CarVisualizer.MinExaggeration;
                _exaggerationSlider.highValue = CarVisualizer.MaxExaggeration;
                _exaggerationSlider.RegisterValueChangedCallback(OnExaggerationSlider);
            }

            if (orbitCamera != null) orbitCamera.ViewChanged += OnViewChanged;
            if (visualizer != null)
            {
                visualizer.ExaggerationChanged += ShowExaggeration;
                ShowExaggeration(visualizer.Exaggeration);
            }
            if (bumpTest != null)
            {
                bumpTest.StateChanged += OnBumpTestChanged;
            }
            Refresh();
        }

        private void OnDisable()
        {
            foreach (var (button, handler) in _registrations) button.clicked -= handler;
            _registrations.Clear();
            _viewButtons.Clear();
            _exaggerationSlider?.UnregisterValueChangedCallback(OnExaggerationSlider);

            if (orbitCamera != null) orbitCamera.ViewChanged -= OnViewChanged;
            if (visualizer != null) visualizer.ExaggerationChanged -= ShowExaggeration;
            if (bumpTest != null)
            {
                bumpTest.StateChanged -= OnBumpTestChanged;
            }
        }

        private void RunBumpTest()
        {
            if (bumpTest == null) return;
            if (bumpTest.IsPlaying) bumpTest.Stop();
            else if (!bumpTest.Play()) ShowBumpResult("Bump test needs spring rate and bump/rebound damping in the file.");
        }

        private void OnBumpTestChanged(BumpTestPlayer player)
        {
            if (_bumpButton != null) _bumpButton.text = player.IsPlaying ? "Stop" : "Bump test";
            _bumpButton?.EnableInClassList(ActiveClass, player.IsPlaying);
            ShowBumpResult(player.Summary());
        }

        private void ShowBumpResult(string text)
        {
            if (_bumpResult == null) return;
            _bumpResult.text = text;
            _bumpResult.EnableInClassList("bump-result--visible", !string.IsNullOrEmpty(text));
        }

        private void OnExaggerationSlider(ChangeEvent<float> evt)
        {
            // Half steps keep the label readable (1×, 1.5×, 2×...).
            float snapped = Mathf.Round(evt.newValue * 2f) / 2f;
            if (visualizer != null) visualizer.Exaggeration = snapped;
            ShowExaggeration(snapped);
        }

        private void ShowExaggeration(float value)
        {
            _exaggerationSlider?.SetValueWithoutNotify(value);
            if (_exaggerationValue != null)
                _exaggerationValue.text = value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "×";
        }

        private void Update()
        {
            if (UiFocus.IsTyping(_document)) return;
            if (AppInput.WasPressed(HotKey.ToggleBody)) ToggleBody();
            if (AppInput.WasPressed(HotKey.BumpTest)) RunBumpTest();
        }

        private void BindView(VisualElement root, string name, CameraView view)
        {
            var button = Bind(root, name, () =>
            {
                if (orbitCamera != null) orbitCamera.SetView(view);
            });
            if (button != null) _viewButtons[view] = button;
        }

        private void FrameCar()
        {
            if (orbitCamera != null) orbitCamera.Frame();
        }

        private Button Bind(VisualElement root, string name, Action handler)
        {
            var button = root.Q<Button>(name);
            if (button == null)
            {
                Debug.LogWarning($"ViewToolbar: no button named '{name}' in the UXML.", this);
                return null;
            }

            button.clicked += handler;
            _registrations.Add((button, handler));
            return button;
        }

        private void ToggleOrthographic()
        {
            if (orbitCamera != null) orbitCamera.OrthographicPresets = !orbitCamera.OrthographicPresets;
            Refresh();
        }

        private void ToggleBody()
        {
            if (car != null) car.BodyVisible = !car.BodyVisible;
            Refresh();
        }

        private void OnViewChanged(CameraView _) => Refresh();

        private void Refresh()
        {
            var current = orbitCamera != null ? orbitCamera.CurrentView : CameraView.Free;
            foreach (var pair in _viewButtons) pair.Value.EnableInClassList(ActiveClass, pair.Key == current);

            _orthoButton?.EnableInClassList(ActiveClass, orbitCamera != null && orbitCamera.OrthographicPresets);
            _bodyButton?.EnableInClassList(ActiveClass, car == null || car.BodyVisible);
        }
    }
}
