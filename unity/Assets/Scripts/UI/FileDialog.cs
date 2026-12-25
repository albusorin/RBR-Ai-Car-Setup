using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    public enum FileDialogMode
    {
        Open,
        Save,
        SelectFolder
    }

    /// <summary>
    /// An in-app file browser for .lsp setups (Unity standalone builds have no built-in file dialog).
    /// Shows folders and .lsp files; shortcut buttons jump to the RBR folder and friends; the path box
    /// accepts a typed or pasted folder. In Save mode, replacing an existing file needs a second click.
    /// Enter accepts, Escape cancels.
    /// </summary>
    public sealed class FileDialog
    {
        private const string Extension = ".lsp";
        private const string ThisPc = "This PC";

        private readonly ModalHost _host;
        private readonly FileDialogMode _mode;
        private readonly IReadOnlyList<(string Label, string Path)> _places;
        private readonly Action<string> _onAccept;
        private readonly Action<string> _onFolderShown;

        private VisualElement _window;
        private TextField _pathField;
        private ScrollView _list;
        private TextField _nameField;
        private Label _message;
        private Button _acceptButton;
        private string _folder;            // null = list of drives
        private string _selectedFolder;    // SelectFolder mode: a highlighted subfolder
        private VisualElement _selectedRow;
        private bool _confirmReplace;

        private FileDialog(ModalHost host, FileDialogMode mode, IReadOnlyList<(string, string)> places,
                           Action<string> onAccept, Action<string> onFolderShown)
        {
            _host = host;
            _mode = mode;
            _places = places ?? Array.Empty<(string, string)>();
            _onAccept = onAccept;
            _onFolderShown = onFolderShown;
        }

        /// <param name="places">Shortcut buttons (label, folder); folders that don't exist are left out.</param>
        /// <param name="onAccept">Called with the chosen file or folder path.</param>
        /// <param name="onFolderShown">Called whenever a folder is shown, to remember it for next time.</param>
        public static void Show(
            ModalHost host, FileDialogMode mode, string title, string startFolder, string suggestedName,
            IReadOnlyList<(string Label, string Path)> places, Action<string> onAccept, Action<string> onFolderShown = null)
        {
            var dialog = new FileDialog(host, mode, places, onAccept, onFolderShown);
            dialog.Build(title, suggestedName);
            host.Open(dialog._window);
            dialog.Navigate(Directory.Exists(startFolder) ? startFolder : null);

            var focusTarget = (VisualElement)dialog._nameField ?? dialog._window;
            focusTarget.schedule.Execute(() => focusTarget.Focus());
        }

        // ------------------------------------------------------------------ layout

        private void Build(string title, string suggestedName)
        {
            _window = new VisualElement { focusable = true };
            _window.AddToClassList("dialog");
            _window.AddToClassList("dialog--files");

            var titleLabel = new Label(title);
            titleLabel.AddToClassList("dialog__title");
            _window.Add(titleLabel);

            var places = new VisualElement();
            places.AddToClassList("dialog__chips");
            places.Add(Chip("↑ Up", GoUp));
            places.Add(Chip(ThisPc, () => Navigate(null)));
            foreach (var (label, path) in _places)
            {
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                    places.Add(Chip(label, () => Navigate(path)));
            }
            _window.Add(places);

            _pathField = new TextField { isDelayed = true };
            _pathField.AddToClassList("dialog__field");
            _pathField.RegisterValueChangedCallback(evt =>
            {
                string typed = evt.newValue?.Trim().Trim('"');
                if (Directory.Exists(typed)) Navigate(typed);
                else ShowMessage($"Folder not found: {typed}");
            });
            _window.Add(_pathField);

            _list = new ScrollView(ScrollViewMode.Vertical);
            _list.AddToClassList("file-list");
            _window.Add(_list);

            if (_mode != FileDialogMode.SelectFolder)
            {
                var nameRow = new VisualElement();
                nameRow.AddToClassList("dialog__row");
                var nameLabel = new Label("File name");
                nameLabel.AddToClassList("dialog__label");
                nameRow.Add(nameLabel);

                _nameField = new TextField { value = suggestedName ?? "" };
                _nameField.AddToClassList("dialog__field");
                _nameField.AddToClassList("dialog__field--grow");
                _nameField.RegisterValueChangedCallback(_ => ResetReplaceConfirmation());
                nameRow.Add(_nameField);
                _window.Add(nameRow);
            }

            _message = new Label();
            _message.AddToClassList("dialog__message");
            _window.Add(_message);

            var buttons = new VisualElement();
            buttons.AddToClassList("dialog__buttons");
            var cancel = new Button(Cancel) { text = "Cancel" };
            cancel.AddToClassList("dialog__button");
            _acceptButton = new Button(Accept) { text = AcceptLabel };
            _acceptButton.AddToClassList("dialog__button");
            _acceptButton.AddToClassList("dialog__button--primary");
            buttons.Add(cancel);
            buttons.Add(_acceptButton);
            _window.Add(buttons);

            // TrickleDown: see keys before the text fields do.
            _window.RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
        }

        private string AcceptLabel =>
            _mode == FileDialogMode.Open ? "Open" : _mode == FileDialogMode.Save ? "Save" : "Select folder";

        private static Button Chip(string text, Action action)
        {
            var chip = new Button(action) { text = text };
            chip.AddToClassList("dialog__chip");
            return chip;
        }

        // ------------------------------------------------------------------ navigation

        private void Navigate(string folder)
        {
            List<string> folders;
            List<string> files;

            try
            {
                if (folder == null)
                {
                    folders = DriveInfo.GetDrives().Where(IsReady).Select(d => d.RootDirectory.FullName).ToList();
                    files = new List<string>();
                }
                else
                {
                    folder = Path.GetFullPath(folder);
                    folders = Directory.GetDirectories(folder).Where(IsVisible)
                                       .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase).ToList();
                    files = _mode == FileDialogMode.SelectFolder
                        ? new List<string>()
                        : Directory.GetFiles(folder, "*" + Extension)
                                   .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase).ToList();
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                ShowMessage($"Can't open {folder ?? ThisPc}: {e.Message}");
                return;
            }

            _folder = folder;
            _selectedFolder = null;
            _selectedRow = null;
            _pathField.SetValueWithoutNotify(folder ?? ThisPc);
            _list.Clear();
            _list.scrollOffset = Vector2.zero;
            ShowMessage("");
            ResetReplaceConfirmation();

            foreach (string path in folders) _list.Add(CreateRow(path, isFolder: true, isDrive: folder == null));
            foreach (string path in files) _list.Add(CreateRow(path, isFolder: false, isDrive: false));

            if (folders.Count == 0 && files.Count == 0)
            {
                var empty = new Label(_mode == FileDialogMode.SelectFolder ? "No subfolders." : "No folders or .lsp files here.");
                empty.AddToClassList("file-list__empty");
                _list.Add(empty);
            }

            if (folder != null) _onFolderShown?.Invoke(folder);
        }

        private void GoUp()
        {
            if (_folder == null) return;
            Navigate(Directory.GetParent(_folder)?.FullName); // the root of a drive goes up to the drive list
        }

        private VisualElement CreateRow(string path, bool isFolder, bool isDrive)
        {
            var row = new VisualElement();
            row.AddToClassList("file-row");
            row.EnableInClassList("file-row--folder", isFolder);

            var icon = new VisualElement();
            icon.AddToClassList(isFolder ? "file-row__icon--folder" : "file-row__icon--file");
            icon.AddToClassList("file-row__icon");
            row.Add(icon);

            var name = new Label(isDrive ? path : Path.GetFileName(path));
            name.AddToClassList("file-row__name");
            row.Add(name);

            if (!isFolder)
            {
                var date = new Label(SafeLastWrite(path));
                date.AddToClassList("file-row__date");
                row.Add(date);
            }

            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (isFolder)
                {
                    // Choosing a folder: one click selects, two open. Otherwise one click opens.
                    if (_mode == FileDialogMode.SelectFolder && evt.clickCount < 2) Select(row, null, path);
                    else Navigate(path);
                    return;
                }

                Select(row, path, null);
                if (evt.clickCount >= 2) Accept();
            });
            return row;
        }

        private void Select(VisualElement row, string file, string folder)
        {
            _selectedRow?.RemoveFromClassList("file-row--selected");
            _selectedRow = row;
            row.AddToClassList("file-row--selected");

            _selectedFolder = folder;
            if (file != null) _nameField?.SetValueWithoutNotify(Path.GetFileName(file));
            ResetReplaceConfirmation();
        }

        // ------------------------------------------------------------------ accept / cancel

        private void Accept()
        {
            switch (_mode)
            {
                case FileDialogMode.SelectFolder:
                {
                    string folder = _selectedFolder ?? _folder;
                    if (folder == null) ShowMessage("Choose a folder.");
                    else Finish(folder);
                    return;
                }
                case FileDialogMode.Open:
                {
                    string path = ResolveTypedName(out string problem);
                    if (path == null) ShowMessage(problem);
                    else if (!File.Exists(path)) ShowMessage($"File not found: {Path.GetFileName(path)}");
                    else Finish(path);
                    return;
                }
                default:
                {
                    string path = ResolveTypedName(out string problem);
                    if (path == null)
                    {
                        ShowMessage(problem);
                        return;
                    }

                    if (File.Exists(path) && !_confirmReplace)
                    {
                        _confirmReplace = true;
                        _acceptButton.text = "Replace";
                        ShowMessage($"{Path.GetFileName(path)} already exists. Press Replace to overwrite it " +
                                    "(the first time, the old file is kept as .bak).");
                        return;
                    }
                    Finish(path);
                    return;
                }
            }
        }

        /// <summary>Turns the name box into a full .lsp path, or explains why it can't.</summary>
        private string ResolveTypedName(out string problem)
        {
            problem = null;
            string name = _nameField?.value?.Trim().Trim('"') ?? "";
            if (name.Length == 0)
            {
                problem = _mode == FileDialogMode.Save ? "Type a file name." : "Choose a file.";
                return null;
            }

            bool rooted = Path.IsPathRooted(name);
            if (!rooted && name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                problem = "The name contains characters Windows doesn't allow in file names.";
                return null;
            }
            if (!rooted && _folder == null)
            {
                problem = "Choose a folder first.";
                return null;
            }

            string path = rooted ? name : Path.Combine(_folder, name);
            if (!Path.HasExtension(path)) path += Extension;
            return path;
        }

        private void Finish(string path)
        {
            _host.Close(_window);
            _onAccept?.Invoke(path);
        }

        private void Cancel() => _host.Close(_window);

        private void OnKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Escape)
            {
                Cancel();
                evt.StopPropagation();
                return;
            }

            bool enter = evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter;
            if (!enter) return;

            // Enter in the path box navigates (the field handles it); anywhere else it accepts.
            if (evt.target is VisualElement target && (target == _pathField || _pathField.Contains(target))) return;
            Accept();
            evt.StopPropagation();
        }

        // ------------------------------------------------------------------ helpers

        private void ResetReplaceConfirmation()
        {
            _confirmReplace = false;
            if (_acceptButton != null) _acceptButton.text = AcceptLabel;
        }

        private void ShowMessage(string text) => _message.text = text ?? "";

        private static bool IsReady(DriveInfo drive)
        {
            try
            {
                return drive.IsReady;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static bool IsVisible(string folder)
        {
            try
            {
                var attributes = new DirectoryInfo(folder).Attributes;
                return (attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static string SafeLastWrite(string path)
        {
            try
            {
                return File.GetLastWriteTime(path).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return "";
            }
        }
    }
}
