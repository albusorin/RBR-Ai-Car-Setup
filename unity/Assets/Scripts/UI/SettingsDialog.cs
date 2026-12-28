using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// General preferences. Changes apply immediately (the interface resizes as you click), so there is
    /// only a Close button.
    /// </summary>
    public sealed class SettingsDialog
    {
        private static readonly (string Name, float Scale)[] Sizes =
        {
            ("Small", 1.0f), ("Medium", 1.25f), ("Large", 1.5f), ("Larger", 1.75f), ("Huge", 2.0f)
        };

        private readonly ModalHost _host;
        private readonly SetupController _controller;
        private readonly Action _chooseRbrFolder;
        private readonly Action _openAiSettings;

        private VisualElement _window;
        private Label _rbrValue;
        private readonly Button[] _sizeButtons = new Button[Sizes.Length];

        private SettingsDialog(ModalHost host, SetupController controller, Action chooseRbrFolder, Action openAiSettings)
        {
            _host = host;
            _controller = controller;
            _chooseRbrFolder = chooseRbrFolder;
            _openAiSettings = openAiSettings;
        }

        /// <param name="openAiSettings">Null hides the AI row.</param>
        public static void Show(ModalHost host, SetupController controller, Action chooseRbrFolder, Action openAiSettings)
        {
            var dialog = new SettingsDialog(host, controller, chooseRbrFolder, openAiSettings);
            dialog.Build();
            host.Open(dialog._window);
        }

        private void Build()
        {
            _window = new VisualElement { focusable = true };
            _window.AddToClassList("dialog");
            _window.AddToClassList("dialog--settings");

            var title = new Label("Settings");
            title.AddToClassList("dialog__title");
            _window.Add(title);

            // Text size
            var sizeRow = Row("Text size");
            var chips = new VisualElement();
            chips.AddToClassList("dialog__chips");
            for (int i = 0; i < Sizes.Length; i++)
            {
                var (name, scale) = Sizes[i];
                var button = new Button(() => _controller.UiScale = scale) { text = name };
                button.AddToClassList("dialog__chip");
                chips.Add(button);
                _sizeButtons[i] = button;
            }
            sizeRow.Add(chips);
            _window.Add(sizeRow);

            var hint = new Label("Makes all text and controls bigger or smaller.");
            hint.AddToClassList("dialog__message");
            _window.Add(hint);

            // RBR folder
            var rbrRow = Row("RBR folder");
            _rbrValue = new Label();
            _rbrValue.AddToClassList("settings__value");
            rbrRow.Add(_rbrValue);
            var change = new Button(() => _chooseRbrFolder?.Invoke()) { text = "Change…" };
            change.AddToClassList("dialog__chip");
            rbrRow.Add(change);
            _window.Add(rbrRow);

            if (_openAiSettings != null)
            {
                var aiRow = Row("AI assistant");
                var ai = new Button(_openAiSettings) { text = "AI settings…" };
                ai.AddToClassList("dialog__chip");
                aiRow.Add(ai);
                _window.Add(aiRow);
            }

            var buttons = new VisualElement();
            buttons.AddToClassList("dialog__buttons");
            var close = new Button(Close) { text = "Close" };
            close.AddToClassList("dialog__button");
            close.AddToClassList("dialog__button--primary");
            buttons.Add(close);
            _window.Add(buttons);

            _window.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                Close();
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            _controller.SettingsChanged += Refresh;
            _window.RegisterCallback<DetachFromPanelEvent>(_ => _controller.SettingsChanged -= Refresh);
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < Sizes.Length; i++)
                _sizeButtons[i].EnableInClassList("dialog__chip--active", Mathf.Approximately(_controller.UiScale, Sizes[i].Scale));
            _rbrValue.text = string.IsNullOrEmpty(_controller.RbrFolder) ? "not set" : _controller.RbrFolder;
        }

        private static VisualElement Row(string label)
        {
            var row = new VisualElement();
            row.AddToClassList("dialog__row");
            var name = new Label(label);
            name.AddToClassList("dialog__label");
            row.Add(name);
            return row;
        }

        private void Close() => _host.Close(_window);
    }
}
