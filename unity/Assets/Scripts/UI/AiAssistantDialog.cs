using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using RbrSetup.Core.Agent;
using RbrSetup.Core.Library;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simple;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>The conversation with the assistant, kept while the same file is open (so "a bit more" works).</summary>
    public sealed class AiSession
    {
        private const int MaxMessages = 12; // the last 6 exchanges

        public readonly List<ChatMessage> History = new List<ChatMessage>();

        public void Add(string request, string reply)
        {
            History.Add(ChatMessage.FromUser(request));
            History.Add(ChatMessage.FromAssistant(reply));
            if (History.Count > MaxMessages) History.RemoveRange(0, History.Count - MaxMessages);
        }

        public void Clear() => History.Clear();
    }

    /// <summary>
    /// "AI setup assistant": the driver describes what they want, a local Ollama model proposes
    /// changes to the Simple mode controls, and the driver ticks which ones to apply. Nothing changes
    /// until Apply, and applying is one undo step. Afterwards, "Compare with before" shows the old
    /// setup as the ghost car.
    /// </summary>
    public sealed class AiAssistantDialog
    {
        private static readonly string[] Examples =
        {
            "Less understeer in slow corners",
            "More stable at high speed",
            "Softer for rough gravel and jumps",
            "Firmer and lower for smooth tarmac",
            "Front wheels lock too early under braking",
            "Turn in more on the handbrake"
        };

        private readonly ModalHost _host;
        private readonly OllamaClient _client;
        private readonly SetupController _controller;
        private readonly AiSession _session;
        private readonly Action<CarSetup> _compareWithBefore;
        private readonly Action<Action> _openSettings;

        private VisualElement _window;
        private Label _modelLabel;
        private Label _selectionLabel;
        private Toggle _useSelection;
        private TextField _request;
        private Button _askButton;
        private Label _status;
        private ScrollView _results;
        private Button _applyButton;
        private Button _compareButton;
        private readonly List<(ProposedChange Change, Toggle Toggle)> _rows = new List<(ProposedChange, Toggle)>();
        private CancellationTokenSource _pending;
        private float _startedAt;
        private CarSetup _beforeApply;

        private AiAssistantDialog(ModalHost host, OllamaClient client, SetupController controller, AiSession session,
                                  Action<CarSetup> compareWithBefore, Action<Action> openSettings)
        {
            _host = host;
            _client = client;
            _controller = controller;
            _session = session;
            _compareWithBefore = compareWithBefore;
            _openSettings = openSettings;
        }

        /// <param name="compareWithBefore">Shows a snapshot as compare mode's B; null hides the button.</param>
        /// <param name="openSettings">Opens the AI settings on top of this dialog, then runs the given callback after Save.</param>
        public static void Show(ModalHost host, OllamaClient client, SetupController controller, AiSession session,
                                Action<CarSetup> compareWithBefore, Action<Action> openSettings)
        {
            var dialog = new AiAssistantDialog(host, client, controller, session, compareWithBefore, openSettings);
            dialog.Build();
            host.Open(dialog._window);
            UiFocus.FocusWhenReady(dialog._request);
        }

        // ------------------------------------------------------------------ layout

        private void Build()
        {
            _window = new VisualElement { focusable = true };
            _window.AddToClassList("dialog");
            _window.AddToClassList("dialog--ai");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("browser__title-row");
            var title = new Label("AI setup assistant");
            title.AddToClassList("dialog__title");
            titleRow.Add(title);
            _modelLabel = new Label();
            _modelLabel.AddToClassList("browser__root");
            titleRow.Add(_modelLabel);
            var settings = new Button(() => _openSettings?.Invoke(RefreshModelLabel)) { text = "Settings…" };
            settings.AddToClassList("dialog__chip");
            settings.AddToClassList("ai__settings");
            titleRow.Add(settings);
            _window.Add(titleRow);
            RefreshModelLabel();

            var intro = new Label("Describe how the car behaves or what you want. The assistant suggests changes to the " +
                                  "Simple mode settings; you choose which to apply.");
            intro.AddToClassList("dialog__text");
            _window.Add(intro);

            var selectionRow = new VisualElement();
            selectionRow.style.flexDirection = FlexDirection.Row;
            selectionRow.style.alignItems = Align.Center;
            selectionRow.style.flexShrink = 0;
            selectionRow.style.marginBottom = 10;

            _useSelection = new Toggle { value = true };
            _useSelection.tooltip = "Send the car and stage selected in RBR to the AI assistant";
            _useSelection.style.marginRight = 6;
            selectionRow.Add(_useSelection);

            _selectionLabel = new Label();
            _selectionLabel.AddToClassList("ai__selection");
            _selectionLabel.style.marginBottom = 0;
            _selectionLabel.style.flexShrink = 1;
            _selectionLabel.style.flexGrow = 1;
            selectionRow.Add(_selectionLabel);
            _window.Add(selectionRow);
            RefreshSelectionLabel();

            _request = new TextField { multiline = true };
            _request.AddToClassList("dialog__field");
            _request.AddToClassList("ai__request");
            _request.textSelection.selectionColor = new Color(0.31f, 0.55f, 1f, 0.45f);
            _request.textSelection.cursorColor = Color.white;
            _window.Add(_request);

            var examples = new VisualElement();
            examples.AddToClassList("dialog__chips");
            examples.AddToClassList("ai__examples");
            foreach (string example in Examples)
            {
                var chip = new Button(() =>
                {
                    _request.value = example;
                    _request.Focus();
                }) { text = example };
                chip.AddToClassList("dialog__chip");
                examples.Add(chip);
            }
            _window.Add(examples);

            var askRow = new VisualElement();
            askRow.AddToClassList("dialog__row");
            _askButton = new Button(AskOrCancel) { text = "Ask" };
            _askButton.AddToClassList("dialog__button");
            _askButton.AddToClassList("dialog__button--primary");
            _askButton.AddToClassList("ai__ask");
            askRow.Add(_askButton);
            var hint = new Label("Ctrl+Enter");
            hint.AddToClassList("ai__hint");
            askRow.Add(hint);
            _status = new Label();
            _status.AddToClassList("ai__status");
            askRow.Add(_status);
            var reset = new Button(NewConversation) { text = "New conversation" };
            reset.AddToClassList("dialog__chip");
            reset.AddToClassList("ai__reset");
            reset.tooltip = "Forget earlier requests. The conversation also starts over when you open another file.";
            askRow.Add(reset);
            _window.Add(askRow);

            _results = new ScrollView(ScrollViewMode.Vertical);
            _results.AddToClassList("browser__list");
            _results.AddToClassList("ai__results");
            _results.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _window.Add(_results);
            ShowPlaceholder();

            var footer = new VisualElement();
            footer.AddToClassList("dialog__buttons");
            footer.AddToClassList("browser__footer");
            var disclaimer = new Label("Suggestions come from a language model and can be wrong. Every applied change can be undone.");
            disclaimer.AddToClassList("browser__selection");
            disclaimer.AddToClassList("ai__disclaimer");
            footer.Add(disclaimer);

            var close = new Button(Close) { text = "Close" };
            close.AddToClassList("dialog__button");
            footer.Add(close);

            if (_compareWithBefore != null)
            {
                _compareButton = new Button(CompareWithBefore) { text = "Compare with before" };
                _compareButton.AddToClassList("dialog__button");
                _compareButton.tooltip = "Show the setup from before the applied changes as the ghost car, with a list of differences.";
                _compareButton.SetEnabled(false);
                footer.Add(_compareButton);
            }

            _applyButton = new Button(ApplySelected) { text = "Apply" };
            _applyButton.AddToClassList("dialog__button");
            _applyButton.AddToClassList("dialog__button--primary");
            _applyButton.SetEnabled(false);
            footer.Add(_applyButton);
            _window.Add(footer);

            _window.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        }

        private void RefreshModelLabel()
        {
            string model = _controller.AiModel;
            _modelLabel.text = string.IsNullOrEmpty(model) ? "no model chosen" : $"{model}  ·  {_controller.AiEndpoint}";
        }

        private void ShowPlaceholder()
        {
            _results.Clear();
            var text = new Label(_session.History.Count > 0
                ? "Earlier requests are remembered, so you can follow up with things like \"a bit more\" or \"undo the brakes part\"."
                : "Suggestions will appear here.");
            text.AddToClassList("tab-content__message");
            _results.Add(text);
        }

        // ------------------------------------------------------------------ asking

        private void AskOrCancel()
        {
            if (_pending != null) Cancel();
            else Ask();
        }

        /// <summary>Sends the request to Ollama; awaiting returns to Unity's main thread.</summary>
        private async void Ask()
        {
            string request = _request.value?.Trim() ?? "";
            if (request.Length == 0)
            {
                _status.text = "Type what you'd like the setup to do.";
                return;
            }
            if (string.IsNullOrEmpty(_controller.AiModel))
            {
                _status.text = "Choose a model in Settings first.";
                return;
            }

            var pending = new CancellationTokenSource();
            _pending = pending;
            _askButton.text = "Cancel";
            _applyButton.SetEnabled(false);
            _rows.Clear();
            _results.Clear();
            _startedAt = Time.realtimeSinceStartup;
            TickStatus(pending);

            // Re-read on every request: the selection in RBR may have changed since the dialog opened.
            RsfSelection selection = RefreshSelectionLabel();

            if (_useSelection.value)
                request = AddMoreInfoToAiPrompt(request, selection);

            var messages = SetupAgent.BuildMessages(_controller.Setup, _controller.DisplayName, _session.History, request);
            try
            {
                string reply = await _client.ChatAsync(_controller.AiEndpoint, _controller.AiModel, messages, cancellation: pending.Token);
                if (_pending != pending || _window.panel == null) return;

                AgentProposal proposal;
                try
                {
                    proposal = SetupAgent.ParseReply(reply, _controller.Setup);
                }
                catch (FormatException e)
                {
                    ShowUnreadable(e.Message, reply);
                    return;
                }

                _session.Add(request, reply);
                ShowProposal(proposal);
            }
            catch (OperationCanceledException)
            {
                if (_window.panel != null) _status.text = "Cancelled.";
            }
            catch (OllamaException e)
            {
                if (_pending == pending && _window.panel != null)
                {
                    _status.text = "";
                    ShowError(e.Message);
                }
            }
            finally
            {
                if (_pending == pending)
                {
                    _pending = null;
                    if (_window.panel != null) _askButton.text = "Ask";
                }
            }
        }

        private string AddMoreInfoToAiPrompt(string request, RsfSelection selection)
        {
            string description = DescribeSelection(selection);
            return description.Length == 0 ? request : request + "\n\n[Currently selected in the game: " + description + "]";
        }

        /// <summary>"Car: X; Stage: Y (gravel)", or empty when nothing is selected.</summary>
        private static string DescribeSelection(RsfSelection selection)
        {
            if (selection == null) return "";

            var parts = new List<string>();
            if (selection.HasCar)
                parts.Add("Car: " + (selection.CarName ?? "car #" + selection.CarId));
            if (selection.HasStage)
            {
                string stage = selection.StageName ?? "stage #" + selection.StageId;
                if (!string.IsNullOrEmpty(selection.StageSurfaceText))
                    stage += " (" + selection.StageSurfaceText.ToLowerInvariant() + ")";
                parts.Add("Stage: " + stage);
            }
            return string.Join("; ", parts);
        }

        /// <summary>Reads the car and stage from RSF, shows them in the dialog, and returns them.</summary>
        private RsfSelection RefreshSelectionLabel()
        {
            RsfSelection selection = null;
            try
            {
                selection = RsfSelectionReader.Read(_controller.RbrFolder);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read the RSF selection: " + e.Message);
            }

            string description = DescribeSelection(selection);
            _selectionLabel.text = description.Length == 0 ? "Selected in RBR: unknown" : "Selected in RBR — " + description;
            return selection;
        }

        /// <summary>Shows elapsed seconds while waiting; local models can take a while.</summary>
        private void TickStatus(CancellationTokenSource pending)
        {
            if (_pending != pending || _window.panel == null) return;
            int seconds = Mathf.FloorToInt(Time.realtimeSinceStartup - _startedAt);
            _status.text = $"Thinking… {seconds} s";
            _window.schedule.Execute(() => TickStatus(pending)).StartingIn(500);
        }

        private void Cancel()
        {
            _pending?.Cancel();
            _pending = null;
            _askButton.text = "Ask";
            _status.text = "Cancelled.";
        }

        private void NewConversation()
        {
            _session.Clear();
            _status.text = "Started a new conversation.";
            if (_rows.Count == 0) ShowPlaceholder();
        }

        // ------------------------------------------------------------------ results

        private void ShowProposal(AgentProposal proposal)
        {
            _results.Clear();
            _rows.Clear();
            int seconds = Mathf.FloorToInt(Time.realtimeSinceStartup - _startedAt);
            _status.text = $"Answered in {seconds} s.";

            if (!string.IsNullOrEmpty(proposal.Summary))
            {
                var summary = new Label(proposal.Summary);
                summary.AddToClassList("ai__summary");
                _results.Add(summary);
            }

            if (proposal.Changes.Count == 0)
            {
                var none = new Label("No changes suggested.");
                none.AddToClassList("tab-content__message");
                _results.Add(none);
            }

            foreach (var change in proposal.Changes) _results.Add(ChangeRow(change));

            foreach (string warning in proposal.Warnings)
            {
                var label = new Label("• " + warning);
                label.AddToClassList("ai__warning");
                _results.Add(label);
            }

            UpdateApplyButton();
        }

        private VisualElement ChangeRow(ProposedChange change)
        {
            var row = new VisualElement();
            row.AddToClassList("ai-change");

            var toggle = new Toggle { value = true };
            toggle.AddToClassList("ai-change__toggle");
            toggle.RegisterValueChangedCallback(_ => UpdateApplyButton());
            row.Add(toggle);

            var body = new VisualElement();
            body.AddToClassList("ai-change__body");

            var line = new VisualElement();
            line.AddToClassList("ai-change__line");
            var name = new Label(change.Control.Name);
            name.AddToClassList("ai-change__name");
            line.Add(name);

            string format = ValueEditor.FormatFor(change.Control.Step, change.Control.IsInteger);
            string unit = string.IsNullOrEmpty(change.Control.Unit) ? "" : " " + change.Control.Unit;
            var values = new Label($"{Format(change.Current, format)} → {Format(change.Proposed, format)}{unit}");
            values.AddToClassList("ai-change__values");
            line.Add(values);

            double delta = change.Proposed - change.Current;
            var deltaLabel = new Label((delta > 0 ? "+" : "") + Format(delta, format));
            deltaLabel.AddToClassList("ai-change__delta");
            line.Add(deltaLabel);
            body.Add(line);

            if (!string.IsNullOrEmpty(change.Reason))
            {
                var reason = new Label(change.Reason);
                reason.AddToClassList("ai-change__reason");
                body.Add(reason);
            }

            row.Add(body);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target != toggle && !toggle.Contains(evt.target as VisualElement)) toggle.value = !toggle.value;
            });

            _rows.Add((change, toggle));
            return row;
        }

        private void ShowUnreadable(string problem, string reply)
        {
            _status.text = "";
            ShowError(problem + " Try asking again, or try another model in Settings.");

            string excerpt = reply ?? "";
            if (excerpt.Length > 600) excerpt = excerpt.Substring(0, 600) + "…";
            var raw = new Label(excerpt);
            raw.AddToClassList("ai__raw");
            _results.Add(raw);
        }

        private void ShowError(string message)
        {
            _results.Clear();
            var label = new Label(message);
            label.AddToClassList("ai__error");
            _results.Add(label);
        }

        // ------------------------------------------------------------------ apply

        private void UpdateApplyButton()
        {
            int selected = _rows.Count(r => r.Toggle.value);
            _applyButton.text = selected > 0 ? $"Apply {selected} change{(selected == 1 ? "" : "s")}" : "Apply";
            _applyButton.SetEnabled(selected > 0);
        }

        private void ApplySelected()
        {
            var selected = _rows.Where(r => r.Toggle.value).ToList();
            if (selected.Count == 0) return;

            _beforeApply = _controller.Setup.Clone();
            string request = _request.value?.Trim() ?? "";
            string label = "AI: " + (request.Length > 40 ? request.Substring(0, 40) + "…" : request);

            _controller.ApplySimpleChanges(
                selected.Select(r => new KeyValuePair<SimpleControl, double>(r.Change.Control, r.Change.Proposed)), label);

            foreach (var row in _rows) row.Toggle.SetEnabled(false);
            _rows.Clear();
            UpdateApplyButton();
            _compareButton?.SetEnabled(true);
            _status.text = $"Applied {selected.Count} change{(selected.Count == 1 ? "" : "s")}. Ctrl+Z undoes them.";
        }

        private void CompareWithBefore()
        {
            if (_beforeApply == null) return;
            var before = _beforeApply;
            Close();
            _compareWithBefore?.Invoke(before);
        }

        private void Close()
        {
            _pending?.Cancel();
            _pending = null;
            _host.Close(_window);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                Close();
                evt.StopPropagation();
            }
            else if ((evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) && evt.ctrlKey)
            {
                AskOrCancel();
                evt.StopPropagation();
            }
        }

        private static string Format(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);
    }
}
