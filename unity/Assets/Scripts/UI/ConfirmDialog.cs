using System;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>A small modal message with a row of buttons. Enter picks the primary button, Escape the cancel one.</summary>
    public static class ConfirmDialog
    {
        public sealed class Choice
        {
            public Choice(string label, Action action = null, bool isPrimary = false, bool isCancel = false)
            {
                Label = label;
                Action = action;
                IsPrimary = isPrimary;
                IsCancel = isCancel;
            }

            public string Label { get; }
            public Action Action { get; }
            public bool IsPrimary { get; }
            public bool IsCancel { get; }
        }

        public static void Show(ModalHost host, string title, string message, params Choice[] choices)
        {
            var window = new VisualElement { focusable = true };
            window.AddToClassList("dialog");
            window.AddToClassList("dialog--confirm");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("dialog__title");
            window.Add(titleLabel);

            var messageLabel = new Label(message);
            messageLabel.AddToClassList("dialog__text");
            window.Add(messageLabel);

            var buttons = new VisualElement();
            buttons.AddToClassList("dialog__buttons");
            window.Add(buttons);

            Choice primary = null, cancel = null;
            foreach (var choice in choices)
            {
                if (choice.IsPrimary) primary = choice;
                if (choice.IsCancel) cancel = choice;

                var button = new Button(() => Pick(host, window, choice)) { text = choice.Label };
                button.AddToClassList("dialog__button");
                if (choice.IsPrimary) button.AddToClassList("dialog__button--primary");
                buttons.Add(button);
            }

            window.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == UnityEngine.KeyCode.Escape)
                {
                    Pick(host, window, cancel);
                    evt.StopPropagation();
                }
                else if ((evt.keyCode == UnityEngine.KeyCode.Return || evt.keyCode == UnityEngine.KeyCode.KeypadEnter) && primary != null)
                {
                    Pick(host, window, primary);
                    evt.StopPropagation();
                }
            });

            host.Open(window);
            window.schedule.Execute(() => window.Focus());
        }

        /// <summary>Shows a message with a single OK button.</summary>
        public static void ShowMessage(ModalHost host, string title, string message) =>
            Show(host, title, message, new Choice("OK", isPrimary: true, isCancel: true));

        private static void Pick(ModalHost host, VisualElement window, Choice choice)
        {
            // Close first, so an action that opens another dialog stacks correctly.
            host.Close(window);
            choice?.Action?.Invoke();
        }
    }
}
