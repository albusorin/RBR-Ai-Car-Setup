using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// Shows dialogs and menus on top of everything, in the "modal-layer" element of MainView.uxml.
    /// Each one sits on a full-screen backdrop that blocks the 3D view and the panel behind it.
    /// While anything is open, UiFocus.ModalOpen is true so hotkeys and the camera stand down.
    /// </summary>
    public sealed class ModalHost
    {
        private readonly List<VisualElement> _backdrops = new List<VisualElement>();

        public ModalHost(VisualElement layer)
        {
            Layer = layer ?? throw new ArgumentNullException(nameof(layer));
            Layer.pickingMode = PickingMode.Ignore;

            // Unity turns arrow keys, d-pad, gamepad sticks and other axes (a racing wheel or pedals
            // count) into navigation "move" events that shift focus away from a text field. While
            // typing, keep focus where it is; Tab (Next/Previous) still works.
            Layer.RegisterCallback<NavigationMoveEvent>(evt =>
            {
                if (evt.direction == NavigationMoveEvent.Direction.Next ||
                    evt.direction == NavigationMoveEvent.Direction.Previous) return;
                if (IsInTextField(evt.target as VisualElement)) Layer.focusController?.IgnoreEvent(evt);
            }, TrickleDown.TrickleDown);
        }

        private static bool IsInTextField(VisualElement element)
        {
            for (; element != null; element = element.parent)
                if (element.ClassListContains("unity-base-text-field")) return true;
            return false;
        }

        public VisualElement Layer { get; }

        public bool IsOpen => _backdrops.Count > 0;

        /// <param name="content">The dialog or menu.</param>
        /// <param name="dim">Darken what's behind (dialogs) or not (menus).</param>
        /// <param name="onBackdropClick">Called when the user clicks outside the content.</param>
        public void Open(VisualElement content, bool dim = true, Action onBackdropClick = null)
        {
            var backdrop = new VisualElement();
            backdrop.AddToClassList("modal-backdrop");
            if (!dim) backdrop.AddToClassList("modal-backdrop--clear");
            backdrop.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.target == backdrop) onBackdropClick?.Invoke();
            });

            backdrop.Add(content);
            Layer.Add(backdrop);
            _backdrops.Add(backdrop);
            UpdateState();
        }

        public void Close(VisualElement content)
        {
            var backdrop = content?.parent;
            if (backdrop == null || !_backdrops.Remove(backdrop)) return;
            backdrop.RemoveFromHierarchy();
            UpdateState();
        }

        public void CloseAll()
        {
            foreach (var backdrop in _backdrops) backdrop.RemoveFromHierarchy();
            _backdrops.Clear();
            UpdateState();
        }

        private void UpdateState()
        {
            UiFocus.ModalOpen = IsOpen;
        }
    }
}
