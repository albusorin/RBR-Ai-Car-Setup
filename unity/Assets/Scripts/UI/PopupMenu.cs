using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>A drop-down menu under a button. Clicking outside or pressing Escape closes it.</summary>
    public static class PopupMenu
    {
        public sealed class Item
        {
            private Item() { }

            public string Label { get; private set; }
            public string Detail { get; private set; }
            public Action Action { get; private set; }
            public bool Enabled { get; private set; }
            public bool IsSeparator { get; private set; }
            public bool IsHeader { get; private set; }

            /// <param name="detail">Shown dimmed on the right, e.g. a shortcut or a folder.</param>
            public static Item Command(string label, Action action, bool enabled = true, string detail = null) =>
                new Item { Label = label, Action = action, Enabled = enabled, Detail = detail };

            public static Item Header(string label) => new Item { Label = label, IsHeader = true };

            public static Item Separator() => new Item { IsSeparator = true };
        }

        public static void Show(ModalHost host, VisualElement anchor, IEnumerable<Item> items)
        {
            var menu = new VisualElement { focusable = true };
            menu.AddToClassList("popup-menu");

            // Right-align under the anchor; the File button sits at the right edge of the panel.
            var layerBounds = host.Layer.worldBound;
            var anchorBounds = anchor.worldBound;
            menu.style.top = anchorBounds.yMax - layerBounds.yMin + 4;
            menu.style.right = layerBounds.xMax - anchorBounds.xMax;

            foreach (var item in items)
            {
                if (item.IsSeparator)
                {
                    var separator = new VisualElement();
                    separator.AddToClassList("popup-menu__separator");
                    menu.Add(separator);
                    continue;
                }

                if (item.IsHeader)
                {
                    var header = new Label(item.Label);
                    header.AddToClassList("popup-menu__header");
                    menu.Add(header);
                    continue;
                }

                var row = new VisualElement();
                row.AddToClassList("popup-menu__item");
                row.EnableInClassList("popup-menu__item--disabled", !item.Enabled);

                var label = new Label(item.Label);
                label.AddToClassList("popup-menu__label");
                row.Add(label);

                if (!string.IsNullOrEmpty(item.Detail))
                {
                    var detail = new Label(item.Detail);
                    detail.AddToClassList("popup-menu__detail");
                    row.Add(detail);
                }

                var captured = item;
                row.RegisterCallback<ClickEvent>(_ =>
                {
                    if (!captured.Enabled) return;
                    host.Close(menu);
                    captured.Action?.Invoke();
                });
                menu.Add(row);
            }

            menu.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != UnityEngine.KeyCode.Escape) return;
                host.Close(menu);
                evt.StopPropagation();
            });

            host.Open(menu, dim: false, onBackdropClick: () => host.Close(menu));
            menu.schedule.Execute(() => menu.Focus());
        }
    }
}
