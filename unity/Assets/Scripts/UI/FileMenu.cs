using System;
using System.Collections.Generic;
using System.IO;
using RbrSetup.Core.Agent;
using RbrSetup.Core.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// File menu and undo/redo buttons in the panel header, plus their keyboard shortcuts:
    /// Ctrl+O open, Ctrl+S save, Ctrl+Shift+S save as, Ctrl+Z undo, Ctrl+Y or Ctrl+Shift+Z redo.
    /// Opening another file, and quitting, ask first when there are unsaved changes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class FileMenu : MonoBehaviour
    {
        [SerializeField] private SetupController controller;
        [Tooltip("Optional: adds the Compare items.")]
        [SerializeField] private CompareController compare;

        private UIDocument _document;
        private ModalHost _modal;
        private Button _fileButton;
        private Button _undoButton;
        private Button _redoButton;
        private Button _aiToolButton;
        private Button _browseToolButton;
        private bool _quitConfirmed;
        private bool _updateChecked;

        private void ShowUpdateAvailable(string version, string url)
        {
            if (_modal == null) return;
            ConfirmDialog.Show(_modal, "Update available",
                $"A new version ({version}) is available. You are running {Application.version}.",
                new ConfirmDialog.Choice("Download", () => Application.OpenURL(url), isPrimary: true),
                new ConfirmDialog.Choice("Later", isCancel: true));
        }
        private readonly SetupLibraryCache _library = new SetupLibraryCache();
        private readonly AiSession _aiSession = new AiSession();
        private OllamaClient _ollama;

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            var root = _document.rootVisualElement;

            var layer = root.Q<VisualElement>("modal-layer");
            if (layer == null)
            {
                Debug.LogError("FileMenu: MainView.uxml has no element named 'modal-layer'.", this);
                enabled = false;
                return;
            }
            _modal = new ModalHost(layer);

            _fileButton = root.Q<Button>("file-menu");
            _undoButton = root.Q<Button>("undo");
            _redoButton = root.Q<Button>("redo");
            if (_fileButton != null) _fileButton.clicked += ShowMenu;
            if (_undoButton != null) _undoButton.clicked += Undo;
            if (_redoButton != null) _redoButton.clicked += Redo;
            _aiToolButton = root.Q<Button>("tool-ai");
            _browseToolButton = root.Q<Button>("tool-browse");
            if (_aiToolButton != null)
            {
                _aiToolButton.clicked += ShowAiAssistant;
                _aiToolButton.style.display = AppConfig.Current.AiAssistantEnabled ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_browseToolButton != null) _browseToolButton.clicked += BrowseSetups;

            if (controller != null)
            {
                controller.HistoryChanged +=RefreshButtons;
                controller.SettingsChanged += ApplyUiScale;
                controller.Saved += OnSaved;
                controller.SetupLoaded += OnSetupLoaded;
                controller.LoadFailed += OnLoadFailed;
            }
            Application.wantsToQuit += OnWantsToQuit;
            if (!_updateChecked)
            {
                _updateChecked = true;
                StartCoroutine(UpdateChecker.Check(ShowUpdateAvailable));
            }
            RefreshButtons();
            ApplyUiScale();
        }

        private void OnDisable()
        {
            if (_fileButton != null) _fileButton.clicked -= ShowMenu;
            if (_undoButton != null) _undoButton.clicked -= Undo;
            if (_redoButton != null) _redoButton.clicked -= Redo;
            if (_aiToolButton != null) _aiToolButton.clicked -= ShowAiAssistant;
            if (_browseToolButton != null) _browseToolButton.clicked -= BrowseSetups;

            if (controller != null)
            {
                controller.HistoryChanged -= RefreshButtons;
                controller.SettingsChanged -= ApplyUiScale;
                controller.Saved -= OnSaved;
                controller.SetupLoaded -= OnSetupLoaded;
                controller.LoadFailed -= OnLoadFailed;
            }
            Application.wantsToQuit -= OnWantsToQuit;
            _modal?.CloseAll();
            ResetUiScale();
        }

        // ------------------------------------------------------------------ interface size

        private static readonly Vector2Int ReferenceResolution = new Vector2Int(1920, 1080);

        /// <summary>
        /// The UI scales with the screen against a reference resolution; a smaller reference makes
        /// everything (text and layout) proportionally bigger. The panel settings are shared by every
        /// UIDocument, so they all follow.
        /// </summary>
        private void ApplyUiScale()
        {
            var panel = _document != null ? _document.panelSettings : null;
            if (panel == null || controller == null) return;
            float scale = controller.UiScale;
            panel.referenceResolution = new Vector2Int(
                Mathf.RoundToInt(ReferenceResolution.x / scale), Mathf.RoundToInt(ReferenceResolution.y / scale));
        }

        /// <summary>Puts the shared asset back so the editor doesn't keep a changed value.</summary>
        private void ResetUiScale()
        {
            var panel = _document != null ? _document.panelSettings : null;
            if (panel != null) panel.referenceResolution = ReferenceResolution;
        }

        private void Update()
        {
            // Ctrl shortcuts still work while a number field has focus (Enter keeps it focused).
            if (_modal == null || _modal.IsOpen || controller == null) return;

            if (AppInput.WasPressed(HotKey.Open)) Open();
            if (AppInput.WasPressed(HotKey.Save))
            {
                if (AppInput.ShiftHeld) SaveAs();
                else Save();
            }
            if (AppInput.WasPressed(HotKey.Undo))
            {
                if (AppInput.ShiftHeld) Redo();
                else Undo();
            }
            if (AppInput.WasPressed(HotKey.Redo)) Redo();
        }

        // ------------------------------------------------------------------ menu

        private void ShowMenu()
        {
            if (controller == null) return;
            var history = controller.History;

            var items = new List<PopupMenu.Item>
            {
                PopupMenu.Item.Command("Open…", Open, detail: "Ctrl+O"),
                PopupMenu.Item.Command("Browse car setups…", BrowseSetups, HasRbrFolder,
                    HasRbrFolder ? null : "set the RBR folder first"),
                PopupMenu.Item.Command("Save", Save, controller.HasSetup, controller.CanSaveInPlace ? "Ctrl+S" : "Save As…"),
                PopupMenu.Item.Command("Save As…", () => SaveAs(), controller.HasSetup, "Ctrl+Shift+S"),
                PopupMenu.Item.Separator(),
                PopupMenu.Item.Command(history?.CanUndo == true ? "Undo " + history.UndoDescription : "Undo",
                    Undo, history?.CanUndo == true, "Ctrl+Z"),
                PopupMenu.Item.Command(history?.CanRedo == true ? "Redo " + history.RedoDescription : "Redo",
                    Redo, history?.CanRedo == true, "Ctrl+Y"),
                PopupMenu.Item.Separator(),
                PopupMenu.Item.Header("Recent files")
            };

            if (compare != null)
            {
                // After Save As and its separator.
                int at = 5;
                items.Insert(at++, PopupMenu.Item.Command("Compare with file…", CompareWithFile, controller.HasSetup));
                items.Insert(at++, PopupMenu.Item.Command("Compare with file as opened", CompareWithOpened, controller.HasSetup,
                    "see this session's edits"));
                if (compare.IsActive)
                    items.Insert(at++, PopupMenu.Item.Command("Stop comparing", compare.Clear, detail: compare.Label));
                items.Insert(at, PopupMenu.Item.Separator());
            }

            if (AppConfig.Current.AiAssistantEnabled)
            {
                int recentAt = items.FindIndex(i => i.IsHeader);
                items.Insert(recentAt++, PopupMenu.Item.Command("AI assistant…", ShowAiAssistant, controller.HasSetup,
                    string.IsNullOrEmpty(controller.AiModel) ? "set up Ollama first" : controller.AiModel));
                items.Insert(recentAt++, PopupMenu.Item.Command("AI settings…", () => ShowAiSettings(null)));
                items.Insert(recentAt, PopupMenu.Item.Separator());
            }

            if (controller.Recent.Items.Count == 0)
            {
                items.Add(PopupMenu.Item.Command("No recent files", null, enabled: false));
            }
            else
            {
                foreach (string path in controller.Recent.Items)
                {
                    string captured = path;
                    bool isCurrent = string.Equals(path, controller.CurrentPath, StringComparison.OrdinalIgnoreCase);
                    items.Add(PopupMenu.Item.Command(Path.GetFileName(path), () => OpenRecent(captured),
                        !isCurrent, ShortenFolder(Path.GetDirectoryName(path))));
                }
                items.Add(PopupMenu.Item.Command("Clear recent files", controller.ClearRecent));
            }

            items.Add(PopupMenu.Item.Separator());
            items.Add(PopupMenu.Item.Command("Settings…", ShowSettings, detail: "text size, RBR folder"));
            string rbr = controller.RbrFolder;
            items.Add(PopupMenu.Item.Command("Set RBR folder…", SetRbrFolder,
                detail: string.IsNullOrEmpty(rbr) ? "not set" : ShortenFolder(rbr)));

            PopupMenu.Show(_modal, _fileButton, items);
        }

        // ------------------------------------------------------------------ commands

        private void Open()
        {
            GuardUnsaved(() => FileDialog.Show(_modal, FileDialogMode.Open, "Open setup",
                controller.SuggestedFolder, null, Places(), path => controller.Load(path), controller.RememberFolder));
        }

        private void OpenRecent(string path) => GuardUnsaved(() => controller.Load(path));

        private bool HasRbrFolder => !string.IsNullOrEmpty(controller.RbrFolder) && Directory.Exists(controller.RbrFolder);

        /// <summary>Tiles of every setup found in the RBR folder; Open and Compare act on the chosen one.</summary>
        private void BrowseSetups()
        {
            if (!HasRbrFolder) return;

            Action<string> compareWith = null;
            if (compare != null)
            {
                compareWith = path =>
                {
                    if (!compare.Load(path, out string error)) ShowError("Could not compare", error);
                };
            }

            SetupBrowser.Show(_modal, _library, controller.RbrFolder,
                controller.IsBundledSample ? null : controller.CurrentPath,
                path => GuardUnsaved(() => controller.Load(path)),
                compareWith);
        }

        // ------------------------------------------------------------------ AI assistant

        private OllamaClient Ollama => _ollama ?? (_ollama = new OllamaClient());

        /// <summary>Opens the assistant; without a model chosen yet, the settings come first.</summary>
        private void ShowAiAssistant()
        {
            if (!controller.HasSetup) return;
            if (string.IsNullOrEmpty(controller.AiModel))
            {
                ShowAiSettings(ShowAiAssistant);
                return;
            }

            Action<CarSetup> compareWithBefore = null;
            if (compare != null) compareWithBefore = before => compare.UseSnapshot(before, "before the AI changes");

            AiAssistantDialog.Show(_modal, Ollama, controller, _aiSession, compareWithBefore, ShowAiSettings);
        }

        private void ShowSettings() => SettingsDialog.Show(_modal, controller, SetRbrFolder,
            AppConfig.Current.AiAssistantEnabled ? () => ShowAiSettings(null) : (Action)null);

        private void ShowAiSettings(Action afterSave) => AiSettingsDialog.Show(_modal, Ollama, controller, afterSave);

        /// <summary>The conversation was about the previous file, so start over.</summary>
        private void OnSetupLoaded(SetupController _) => _aiSession.Clear();

        private void OnDestroy() => _ollama?.Dispose();

        /// <summary>A save may add or change a setup in the RBR folder, so the next browse searches again.</summary>
        private void OnSaved(SetupController _) => _library.IsStale = true;

        private void Save()
        {
            if (!controller.HasSetup) return;
            if (!controller.CanSaveInPlace)
            {
                SaveAs();
                return;
            }
            if (!controller.Save(out string error)) ShowError("Could not save", error);
        }

        /// <param name="afterSave">Runs only if the file was saved.</param>
        private void SaveAs(Action afterSave = null)
        {
            if (!controller.HasSetup) return;

            string suggested = controller.IsBundledSample ? "my_setup.lsp" : controller.DisplayName;
            FileDialog.Show(_modal, FileDialogMode.Save, "Save setup as", controller.SuggestedFolder, suggested, Places(),
                path =>
                {
                    if (controller.SaveAs(path, out string error)) afterSave?.Invoke();
                    else ShowError("Could not save", error);
                },
                controller.RememberFolder);
        }

        private void SaveThen(Action next)
        {
            if (controller.CanSaveInPlace)
            {
                if (controller.Save(out string error)) next?.Invoke();
                else ShowError("Could not save", error);
            }
            else
            {
                SaveAs(next);
            }
        }

        private void CompareWithFile()
        {
            FileDialog.Show(_modal, FileDialogMode.Open, "Compare with setup", controller.SuggestedFolder, null, Places(),
                path =>
                {
                    if (!compare.Load(path, out string error)) ShowError("Could not compare", error);
                },
                controller.RememberFolder);
        }

        private void CompareWithOpened()
        {
            if (!compare.UseOpenedVersion()) ShowError("Could not compare", "No setup is open.");
        }

        private void Undo()
        {
            if (controller != null) controller.Undo();
        }

        private void Redo()
        {
            if (controller != null) controller.Redo();
        }

        private void SetRbrFolder()
        {
            string start = Directory.Exists(controller.RbrFolder) ? controller.RbrFolder : controller.SuggestedFolder;
            FileDialog.Show(_modal, FileDialogMode.SelectFolder, "Choose the Richard Burns Rally folder", start, null, Places(),
                folder =>
                {
                    if (LooksLikeRbrFolder(folder))
                    {
                        controller.RbrFolder = folder;
                        return;
                    }

                    ConfirmDialog.Show(_modal, "Use this folder?",
                        $"No RichardBurnsRally*.exe was found in {folder}. Use it as the RBR folder anyway?",
                        new ConfirmDialog.Choice("Use anyway", () => controller.RbrFolder = folder),
                        new ConfirmDialog.Choice("Cancel", isPrimary: true, isCancel: true));
                });
        }

        // ------------------------------------------------------------------ unsaved changes

        /// <summary>Runs <paramref name="proceed"/> right away, or after the user saves or discards unsaved changes.</summary>
        private void GuardUnsaved(Action proceed)
        {
            if (controller == null || !controller.IsDirty)
            {
                proceed();
                return;
            }

            int count = controller.ModifiedCount;
            ConfirmDialog.Show(_modal, "Unsaved changes",
                $"{controller.DisplayName} has {count} unsaved change{(count == 1 ? "" : "s")}. Save before continuing?",
                new ConfirmDialog.Choice("Save", () => SaveThen(proceed), isPrimary: true),
                new ConfirmDialog.Choice("Don't save", proceed),
                new ConfirmDialog.Choice("Cancel", isCancel: true));
        }

        private bool OnWantsToQuit()
        {
            if (_quitConfirmed || controller == null || !controller.IsDirty) return true;

            GuardUnsaved(() =>
            {
                _quitConfirmed = true;
                Application.Quit();
            });
            return false;
        }

        // ------------------------------------------------------------------ helpers

        private void RefreshButtons()
        {
            var history = controller != null ? controller.History : null;
            _undoButton?.SetEnabled(history != null && history.CanUndo);
            _redoButton?.SetEnabled(history != null && history.CanRedo);
        }

        private void OnLoadFailed(string message) => ShowError("Could not open", message);

        private void ShowError(string title, string message) => ConfirmDialog.ShowMessage(_modal, title, message);

        /// <summary>Shortcut buttons for the file browser. Folders that don't exist are hidden by the dialog.</summary>
        private IReadOnlyList<(string, string)> Places()
        {
            var places = new List<(string, string)>();
            string rbr = controller.RbrFolder;
            if (!string.IsNullOrEmpty(rbr))
            {
                places.Add(("RBR", rbr));
                places.Add(("SavedGames", Path.Combine(rbr, "SavedGames")));
                places.Add(("Physics", Path.Combine(rbr, "Physics")));
            }
            if (controller.CurrentPath != null && !controller.IsBundledSample)
                places.Add(("This file's folder", Path.GetDirectoryName(controller.CurrentPath)));
            places.Add(("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
            return places;
        }

        private static bool LooksLikeRbrFolder(string folder)
        {
            try
            {
                return Directory.GetFiles(folder, "RichardBurnsRally*.exe").Length > 0;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>Keeps the last two folder names, e.g. "…\Richard Burns Rally\SavedGames".</summary>
        private static string ShortenFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return "";
            var parts = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                              .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return parts.Length <= 3 ? folder : "…" + Path.DirectorySeparatorChar +
                                                parts[parts.Length - 2] + Path.DirectorySeparatorChar + parts[parts.Length - 1];
        }
    }
}
