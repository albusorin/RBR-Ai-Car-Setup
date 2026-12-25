using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using RbrSetup.Core.Agent;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// AI assistant settings: the Ollama address and which installed model to use. Opening it (and
    /// Refresh) asks Ollama for its models, which doubles as a connection test.
    /// </summary>
    public sealed class AiSettingsDialog
    {
        private readonly ModalHost _host;
        private readonly OllamaClient _client;
        private readonly SetupController _controller;
        private readonly Action _onSaved;

        private VisualElement _window;
        private TextField _endpoint;
        private DropdownField _model;
        private Label _status;
        private Button _saveButton;
        private CancellationTokenSource _request;

        private AiSettingsDialog(ModalHost host, OllamaClient client, SetupController controller, Action onSaved)
        {
            _host = host;
            _client = client;
            _controller = controller;
            _onSaved = onSaved;
        }

        /// <param name="onSaved">Runs after Save, e.g. to open the assistant the user was heading for.</param>
        public static void Show(ModalHost host, OllamaClient client, SetupController controller, Action onSaved = null)
        {
            var dialog = new AiSettingsDialog(host, client, controller, onSaved);
            dialog.Build();
            host.Open(dialog._window);
            dialog.RefreshModels();
        }

        private void Build()
        {
            _window = new VisualElement { focusable = true };
            _window.AddToClassList("dialog");
            _window.AddToClassList("dialog--ai-settings");

            var title = new Label("AI assistant settings");
            title.AddToClassList("dialog__title");
            _window.Add(title);

            var intro = new Label("The assistant uses Ollama, which runs language models on your own computer, so setups never " +
                                  "leave it. Install Ollama from ollama.com, then download a model, for example:  ollama pull llama3.1:8b  " +
                                  "Larger models give better advice but answer more slowly.");
            intro.AddToClassList("dialog__text");
            _window.Add(intro);

            var endpointRow = Row("Address");
            _endpoint = new TextField { value = string.IsNullOrEmpty(_controller.AiEndpoint) ? OllamaClient.DefaultEndpoint : _controller.AiEndpoint, isDelayed = true };
            _endpoint.AddToClassList("dialog__field");
            _endpoint.AddToClassList("dialog__field--grow");
            _endpoint.RegisterValueChangedCallback(_ => RefreshModels());
            endpointRow.Add(_endpoint);
            _window.Add(endpointRow);

            var modelRow = Row("Model");
            _model = new DropdownField { choices = new List<string>() };
            _model.AddToClassList("dialog__field");
            _model.AddToClassList("dialog__field--grow");
            _model.AddToClassList("ai__model");
            _model.RegisterValueChangedCallback(_ => UpdateSaveButton());
            modelRow.Add(_model);

            var refresh = new Button(RefreshModels) { text = "Refresh" };
            refresh.AddToClassList("dialog__chip");
            refresh.AddToClassList("ai__refresh");
            modelRow.Add(refresh);
            _window.Add(modelRow);

            _status = new Label();
            _status.AddToClassList("dialog__message");
            _status.AddToClassList("ai__status");
            _window.Add(_status);

            var buttons = new VisualElement();
            buttons.AddToClassList("dialog__buttons");
            var cancel = new Button(Close) { text = "Cancel" };
            cancel.AddToClassList("dialog__button");
            _saveButton = new Button(Save) { text = "Save" };
            _saveButton.AddToClassList("dialog__button");
            _saveButton.AddToClassList("dialog__button--primary");
            buttons.Add(cancel);
            buttons.Add(_saveButton);
            _window.Add(buttons);

            _window.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                Close();
                evt.StopPropagation();
            }, TrickleDown.TrickleDown);

            UpdateSaveButton();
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

        /// <summary>Asks Ollama for its installed models; the awaits return to Unity's main thread.</summary>
        private async void RefreshModels()
        {
            _request?.Cancel();
            var request = new CancellationTokenSource();
            _request = request;

            SetStatus("Connecting to Ollama…", false);
            try
            {
                var models = await _client.ListModelsAsync(_endpoint.value, request.Token);
                if (_request != request || _window.panel == null) return;

                string current = string.IsNullOrEmpty(_model.value) ? _controller.AiModel : _model.value;
                _model.choices = models.ToList();
                _model.SetValueWithoutNotify(models.Contains(current) ? current : models.FirstOrDefault() ?? "");

                SetStatus(models.Count == 0
                    ? "Connected, but no models are installed. Run  ollama pull llama3.1:8b  and press Refresh."
                    : $"Connected. {models.Count} model{(models.Count == 1 ? "" : "s")} installed.", models.Count == 0);
            }
            catch (OperationCanceledException)
            {
            }
            catch (OllamaException e)
            {
                if (_request == request && _window.panel != null) SetStatus(e.Message, true);
            }
            finally
            {
                if (_request == request && _window.panel != null) UpdateSaveButton();
            }
        }

        private void Save()
        {
            if (string.IsNullOrEmpty(_model.value)) return;
            _controller.AiEndpoint = _endpoint.value.Trim();
            _controller.AiModel = _model.value;
            Close();
            _onSaved?.Invoke();
        }

        private void Close()
        {
            _request?.Cancel();
            _request = null;
            _host.Close(_window);
        }

        private void UpdateSaveButton() => _saveButton?.SetEnabled(!string.IsNullOrEmpty(_model?.value));

        private void SetStatus(string text, bool isProblem)
        {
            _status.text = text;
            _status.EnableInClassList("ai__status--ok", !isProblem);
        }
    }
}
