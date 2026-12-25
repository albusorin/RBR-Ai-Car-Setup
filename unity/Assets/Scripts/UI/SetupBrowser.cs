using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RbrSetup.Core.Library;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>Scan results kept between openings of the browser, so it opens instantly the second time.</summary>
    public sealed class SetupLibraryCache
    {
        public string Root;
        public IReadOnlyList<SetupLibraryEntry> Entries;
        public DateTime ScannedAt;

        /// <summary>Set when a file was saved, so the next opening scans again.</summary>
        public bool IsStale;

        public bool IsValidFor(string root) =>
            Entries != null && !IsStale && string.Equals(Root, root, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// "Browse car setups": every setup found in the RBR folder as a tile, grouped by folder (usually
    /// the car), with search and a surface filter. Click a tile to select it, double-click (or Open) to
    /// open it, or Compare to use it as setup B. The folder is scanned in the background.
    /// </summary>
    public sealed class SetupBrowser
    {
        private enum SurfaceFilter
        {
            All,
            Gravel,
            Tarmac,
            Snow
        }

        private readonly ModalHost _host;
        private readonly SetupLibraryCache _cache;
        private readonly string _root;
        private readonly string _currentPath;
        private readonly Action<string> _open;
        private readonly Action<string> _compare;

        private VisualElement _window;
        private TextField _search;
        private ScrollView _list;
        private Label _status;
        private Label _selectionLabel;
        private Button _openButton;
        private Button _compareButton;
        private Button _rescanButton;
        private readonly Dictionary<SurfaceFilter, Button> _filterButtons = new Dictionary<SurfaceFilter, Button>();
        private SurfaceFilter _filter = SurfaceFilter.All;
        private SetupLibraryEntry _selected;
        private VisualElement _selectedTile;
        private CancellationTokenSource _scan;

        // What RSF last had selected (null when the RBR folder isn't an RSF install).
        private readonly RsfSelection _rsf;
        private Button _carChip;
        private Button _stageChip;
        private bool _onlySelectedCar;
        private bool _onlyStageSurface;

        private SetupBrowser(ModalHost host, SetupLibraryCache cache, string root, string currentPath,
                             Action<string> open, Action<string> compare)
        {
            _host = host;
            _cache = cache;
            _root = root;
            _currentPath = currentPath;
            _open = open;
            _compare = compare;

            try
            {
                _rsf = RsfSelectionReader.Read(root);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read the RSF selection: " + e.Message);
            }
            _onlySelectedCar = _rsf != null && !string.IsNullOrEmpty(_rsf.CarFolder);
            _onlyStageSurface = _rsf != null && _rsf.StageSurface != Surface.Unknown;
        }

        /// <param name="open">Opens a setup (the caller handles unsaved changes).</param>
        /// <param name="compare">Uses a setup as compare mode's B; null hides the Compare button.</param>
        public static void Show(ModalHost host, SetupLibraryCache cache, string rbrFolder, string currentPath,
                                Action<string> open, Action<string> compare)
        {
            var browser = new SetupBrowser(host, cache, rbrFolder, currentPath, open, compare);
            browser.Build();
            host.Open(browser._window);

            if (cache.IsValidFor(rbrFolder)) browser.ShowEntries();
            else browser.StartScan();

            UiFocus.FocusWhenReady(browser._search);
        }

        // ------------------------------------------------------------------ layout

        private void Build()
        {
            _window = new VisualElement { focusable = true };
            _window.AddToClassList("dialog");
            _window.AddToClassList("dialog--browser");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("browser__title-row");
            var title = new Label("Car setups");
            title.AddToClassList("dialog__title");
            titleRow.Add(title);
            var root = new Label(_root);
            root.AddToClassList("browser__root");
            titleRow.Add(root);
            _window.Add(titleRow);

            var toolbar = new VisualElement();
            toolbar.AddToClassList("browser__toolbar");

            var searchLabel = new Label("Search");
            searchLabel.AddToClassList("dialog__label");
            searchLabel.AddToClassList("browser__search-label");
            toolbar.Add(searchLabel);

            _search = new TextField();
            _search.AddToClassList("dialog__field");
            _search.AddToClassList("browser__search");
            _search.RegisterValueChangedCallback(_ => ShowEntries());            toolbar.Add(_search);

            foreach (SurfaceFilter filter in Enum.GetValues(typeof(SurfaceFilter)))
            {
                var chip = new Button(() => SetFilter(filter)) { text = filter.ToString() };
                chip.AddToClassList("dialog__chip");
                chip.AddToClassList("browser__filter");
                toolbar.Add(chip);
                _filterButtons[filter] = chip;
            }

            _rescanButton = new Button(StartScan) { text = "Rescan" };
            _rescanButton.AddToClassList("dialog__chip");
            _rescanButton.AddToClassList("browser__rescan");
            toolbar.Add(_rescanButton);
            _window.Add(toolbar);

            if (_rsf != null)
            {
                var banner = new VisualElement();
                banner.AddToClassList("browser__toolbar");
                var info = new Label(SelectionText(_rsf));
                info.AddToClassList("browser__status");
                info.tooltip = "Last car and stage chosen in Rally Sim Fans (from rsfdata\\cache\\recent.ini).";
                banner.Add(info);

                if (!string.IsNullOrEmpty(_rsf.CarFolder))
                {
                    _carChip = new Button(() => { _onlySelectedCar = !_onlySelectedCar; RefreshFilterChips(); ShowEntries(); }) { text = "Selected car" };
                    _carChip.AddToClassList("dialog__chip");
                    _carChip.AddToClassList("browser__filter");
                    banner.Add(_carChip);
                }
                if (_rsf.StageSurface != Surface.Unknown)
                {
                    _stageChip = new Button(() => { _onlyStageSurface = !_onlyStageSurface; RefreshFilterChips(); ShowEntries(); }) { text = "Stage surface" };
                    _stageChip.AddToClassList("dialog__chip");
                    _stageChip.AddToClassList("browser__filter");
                    banner.Add(_stageChip);
                }
                _window.Add(banner);
            }

            _status = new Label();
            _status.AddToClassList("browser__status");
            _window.Add(_status);

            _list = new ScrollView(ScrollViewMode.Vertical);
            _list.AddToClassList("browser__list");
            _list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _window.Add(_list);

            var footer = new VisualElement();
            footer.AddToClassList("dialog__buttons");
            footer.AddToClassList("browser__footer");

            _selectionLabel = new Label("Click a setup to select it, double-click to open it.");
            _selectionLabel.AddToClassList("browser__selection");
            footer.Add(_selectionLabel);

            var close = new Button(Close) { text = "Close" };
            close.AddToClassList("dialog__button");
            footer.Add(close);

            if (_compare != null)
            {
                _compareButton = new Button(CompareSelected) { text = "Compare" };
                _compareButton.AddToClassList("dialog__button");
                _compareButton.tooltip = "Show the differences between the open setup and this one, with a ghost car.";
                footer.Add(_compareButton);
            }

            _openButton = new Button(OpenSelected) { text = "Open" };
            _openButton.AddToClassList("dialog__button");
            _openButton.AddToClassList("dialog__button--primary");
            footer.Add(_openButton);
            _window.Add(footer);

            _window.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            RefreshFilterChips();
            UpdateSelection(null, null);
        }
        // ------------------------------------------------------------------ scanning

        /// <summary>Scans the RBR folder on a worker thread; awaiting returns to Unity's main thread.</summary>
        private async void StartScan()
        {
            _scan?.Cancel();
            var scan = new CancellationTokenSource();
            _scan = scan;

            _list.Clear();
            _rescanButton.SetEnabled(false);
            _status.text = "Searching the RBR folder for setups…";

            // Created here, on the main thread, so its reports arrive on the main thread.
            var progress = new Progress<int>(found =>
            {
                if (_scan == scan) _status.text = $"Searching the RBR folder for setups… {found} found";
            });

            string root = _root;
            try
            {
                var entries = await Task.Run(() => SetupLibrary.Scan(root, scan.Token, progress), scan.Token);
                if (_scan != scan || _window.panel == null) return; // replaced by a rescan, or closed

                _cache.Root = root;
                _cache.Entries = entries;
                _cache.ScannedAt = DateTime.Now;
                _cache.IsStale = false;
                ShowEntries();
            }
            catch (OperationCanceledException)
            {
                // Closed or rescanned; nothing to show.
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (_window.panel != null) _status.text = "Could not search the folder: " + e.Message;
            }
            finally
            {
                if (_scan == scan && _window.panel != null) _rescanButton.SetEnabled(true);
            }
        }

        // ------------------------------------------------------------------ tiles

        private void ShowEntries()
        {
            var all = _cache.Entries ?? Array.Empty<SetupLibraryEntry>();
            string query = _search.value?.Trim() ?? "";
            var shown = all.Where(e => MatchesFilter(e) && MatchesSearch(e, query)).ToList();

            _list.Clear();
            _selectedTile = null;
            if (_selected != null && !shown.Contains(_selected)) UpdateSelection(null, null);

            _status.text = StatusText(all.Count, shown.Count);

            if (all.Count == 0)
            {
                AddMessage("No setups were found in this folder. Check the RBR folder (File → Set RBR folder…), " +
                           "or open a setup from another place with File → Open.");
                return;
            }
            if (shown.Count == 0)
            {
                AddMessage("No setups match the search and filter." +
                           (_onlySelectedCar || _onlyStageSurface ? " Try switching off “Selected car” or “Stage surface”." : ""));
                return;
            }

            foreach (var group in shown.GroupBy(e => (e.CarName, e.RelativeFolder)))
            {
                var header = new VisualElement();
                header.AddToClassList("browser__group");
                var name = new Label(group.Key.CarName);
                name.AddToClassList("browser__group-name");
                header.Add(name);
                var detail = new Label($"{group.Key.RelativeFolder}   ·   {group.Count()} setup{(group.Count() == 1 ? "" : "s")}");
                detail.AddToClassList("browser__group-detail");
                header.Add(detail);
                _list.Add(header);

                var tiles = new VisualElement();
                tiles.AddToClassList("browser__tiles");
                foreach (var entry in group) tiles.Add(CreateTile(entry));
                _list.Add(tiles);
            }
        }

        private VisualElement CreateTile(SetupLibraryEntry entry)
        {
            var tile = new VisualElement { tooltip = entry.Path };
            tile.AddToClassList("setup-tile");
            bool isCurrent = string.Equals(entry.Path, _currentPath, StringComparison.OrdinalIgnoreCase);
            tile.EnableInClassList("setup-tile--current", isCurrent);

            var top = new VisualElement();
            top.AddToClassList("setup-tile__top");
            var name = new Label(entry.SetupName);
            name.AddToClassList("setup-tile__name");
            top.Add(name);
            if (entry.Surface != Surface.Unknown)
                top.Add(Badge(entry.Surface.ToString().ToUpperInvariant(), "setup-tile__badge--" + entry.Surface.ToString().ToLowerInvariant()));
            if (entry.IsDefault) top.Add(Badge("DEFAULT", "setup-tile__badge--default"));
            tile.Add(top);

            tile.Add(Stat("Springs", Pair(entry.FrontSprings, entry.RearSprings, "0.#"), "N/mm"));
            tile.Add(Stat("Height", Pair(entry.FrontRideHeight, entry.RearRideHeight, "0.#"), "mm"));
            tile.Add(Stat("Tyres", Pair(entry.FrontTyres, entry.RearTyres, "0.0#"), "bar"));
            tile.Add(Stat("Brake bias", entry.BrakeBias.HasValue ? entry.BrakeBias.Value.ToString("0.#", CultureInfo.InvariantCulture) : null, "% front"));

            var bottom = new Label(isCurrent ? "Open now" : FormatDate(entry.LastWriteUtc));
            bottom.AddToClassList("setup-tile__date");
            tile.Add(bottom);

            tile.RegisterCallback<ClickEvent>(evt =>
            {
                UpdateSelection(entry, tile);
                if (evt.clickCount >= 2) OpenSelected();
            });
            return tile;
        }

        private static Label Badge(string text, string modifier)
        {
            var badge = new Label(text);
            badge.AddToClassList("setup-tile__badge");
            badge.AddToClassList(modifier);
            return badge;
        }

        private static VisualElement Stat(string label, string value, string unit)
        {
            var row = new VisualElement();
            row.AddToClassList("setup-tile__stat");
            var name = new Label(label);
            name.AddToClassList("setup-tile__stat-name");
            row.Add(name);
            var text = new Label(value == null ? "—" : value + " " + unit);
            text.AddToClassList("setup-tile__stat-value");
            row.Add(text);
            return row;
        }

        /// <summary>"50 / 45" for front / rear; just one number when both are equal.</summary>
        private static string Pair(double? front, double? rear, string format)
        {
            if (!front.HasValue && !rear.HasValue) return null;
            string f = front?.ToString(format, CultureInfo.InvariantCulture) ?? "—";
            string r = rear?.ToString(format, CultureInfo.InvariantCulture) ?? "—";
            return f == r ? f : f + " / " + r;
        }

        private void AddMessage(string text)
        {
            var label = new Label(text);
            label.AddToClassList("tab-content__message");
            _list.Add(label);
        }

        // ------------------------------------------------------------------ filter, selection, actions

        private void SetFilter(SurfaceFilter filter)
        {
            _filter = filter;
            RefreshFilterChips();
            ShowEntries();
        }

        private void RefreshFilterChips()
        {
            foreach (var pair in _filterButtons) pair.Value.EnableInClassList("browser__filter--active", pair.Key == _filter);
            _carChip?.EnableInClassList("browser__filter--active", _onlySelectedCar);
            _stageChip?.EnableInClassList("browser__filter--active", _onlyStageSurface);
        }

        private static string SelectionText(RsfSelection s)
        {
            string car = s.HasCar ? (s.CarName ?? "car #" + s.CarId) : "no car";
            string stage = s.HasStage ? (s.StageName ?? "stage #" + s.StageId) : "no stage";
            if (!string.IsNullOrEmpty(s.StageSurfaceText)) stage += " (" + s.StageSurfaceText.ToLowerInvariant() + ")";
            return "Selected in RSF:  " + car + "   ·   " + stage;
        }

        private bool MatchesFilter(SetupLibraryEntry entry)
        {
            if (_onlySelectedCar && !_rsf.MatchesCarFolder(entry.CarName)) return false;
            // Setups whose name doesn't say gravel/tarmac/snow stay visible: they may suit any stage.
            if (_onlyStageSurface && entry.Surface != Surface.Unknown && entry.Surface != _rsf.StageSurface) return false;

            switch (_filter)
            {
                case SurfaceFilter.Gravel: return entry.Surface == Surface.Gravel;
                case SurfaceFilter.Tarmac: return entry.Surface == Surface.Tarmac;
                case SurfaceFilter.Snow: return entry.Surface == Surface.Snow;
                default: return true;
            }
        }

        // Separators (space, underscore, dash, dot, slash) are treated alike, and every word of the query must
        // appear somewhere in the name/car/folder, so "Citroen DS3" finds "Citroen_DS3".
        private static string NormalizeForSearch(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] == '_' || chars[i] == '-' || chars[i] == '.' || chars[i] == '/' || chars[i] == '\\') chars[i] = ' ';
            return new string(chars);
        }

        private static bool MatchesSearch(SetupLibraryEntry entry, string query)
        {
            if (query.Length == 0) return true;
            string hay = NormalizeForSearch(entry.SetupName) + " " + NormalizeForSearch(entry.CarName) + " " + NormalizeForSearch(entry.RelativeFolder);
            foreach (var word in NormalizeForSearch(query).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (hay.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        private void UpdateSelection(SetupLibraryEntry entry, VisualElement tile)
        {
            _selectedTile?.RemoveFromClassList("setup-tile--selected");
            _selected = entry;
            _selectedTile = tile;
            tile?.AddToClassList("setup-tile--selected");

            _openButton?.SetEnabled(entry != null);
            _compareButton?.SetEnabled(entry != null);
            if (_selectionLabel != null)
                _selectionLabel.text = entry != null
                    ? System.IO.Path.Combine(entry.RelativeFolder, entry.FileName)
                    : "Click a setup to select it, double-click to open it.";
        }

        private void OpenSelected()
        {
            if (_selected == null) return;
            string path = _selected.Path;
            Close();
            _open?.Invoke(path);
        }

        private void CompareSelected()
        {
            if (_selected == null) return;
            string path = _selected.Path;
            Close();
            _compare?.Invoke(path);
        }

        private void Close()
        {
            _scan?.Cancel();
            _scan = null;
            _host.Close(_window);
        }

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                Close();
                evt.StopPropagation();
            }
            else if ((evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter) && _selected != null)
            {
                OpenSelected();
                evt.StopPropagation();
            }
        }

        private string StatusText(int total, int shown)
        {
            if (total == 0) return "";
            string text = shown == total ? $"{total} setups" : $"{shown} of {total} setups";
            if (_cache.ScannedAt != default) text += $"   ·   searched at {_cache.ScannedAt:HH:mm}";
            return text;
        }

        private static string FormatDate(DateTime utc) =>
            utc == DateTime.MinValue ? "" : utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }
}
