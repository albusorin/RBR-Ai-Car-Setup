using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// Answers "is the mouse over the UI?" and "is the user typing into a field?", so the camera
    /// ignores drags that start on the panel and hotkeys don't fire while a number is being typed.
    /// </summary>
    public static class UiFocus
    {
        // Every UI Toolkit text-like field (TextField, FloatField, IntegerField...) carries this class.
        private const string TextFieldClass = "unity-base-text-field";

        /// <param name="screenPosition">Pixels, origin bottom-left (as reported by the mouse).</param>
        public static bool IsPointerOverUi(UIDocument document, Vector2 screenPosition)
        {
            var root = document != null ? document.rootVisualElement : null;
            var panel = root?.panel;
            if (panel == null) return false;

            // UI Toolkit panels use a top-left origin.
            var flipped = new Vector2(screenPosition.x, Screen.height - screenPosition.y);
            var picked = panel.Pick(RuntimePanelUtils.ScreenToPanel(panel, flipped));

            // The full-screen root is not "UI" for this purpose; only real controls are.
            return picked != null && picked != root;
        }

        /// <summary>
        /// Focuses the element once it is on a panel, retrying for a short while. A single scheduled
        /// Focus() can be lost when it runs while the previous menu/dialog is still being torn down.
        /// </summary>
        public static void FocusWhenReady(VisualElement element)
        {
            if (element == null) return;
            int attempts = 0;
            element.schedule.Execute(() =>
            {
                attempts++;
                if (element.panel == null) return;
                element.Focus();
            }).Every(50).Until(() =>
            {
                if (element.panel == null || attempts >= 20) return true;
                var focused = element.panel.focusController?.focusedElement as VisualElement;
                for (var e = focused; e != null; e = e.parent)
                    if (e == element) return true;
                return false;
            });
        }

        /// <summary>True while a dialog or menu is open; set by ModalHost. Hotkeys and the camera ignore input then.</summary>
        public static bool ModalOpen { get; internal set; }

        // Static state survives entering Play mode when domain reload is turned off; start clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ModalOpen = false;

        /// <summary>True while a text field has focus, or a dialog is open.</summary>
        public static bool IsTyping(UIDocument document)
        {
            if (ModalOpen) return true;

            var focused = document != null ? document.rootVisualElement?.panel?.focusController?.focusedElement as VisualElement : null;
            for (var element = focused; element != null; element = element.parent)
            {
                if (element.ClassListContains(TextFieldClass)) return true;
            }
            return false;
        }
    }
}
