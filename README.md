# RBR Setup Editor

A Windows app for viewing and editing Richard Burns Rally car setups (`.lsp` files), with a 3D car
that shows what each change does. It can compare two setups, browse the setups in your RBR folder,
and suggest changes through a language model running on your own computer.

This is an unofficial fan project. It contains no game files.

- **Core library** (`src/`, pure C# netstandard2.1): reads setup files into a lossless tree, writes
  them back byte-for-byte, and maps them to a typed setup model. xUnit tests are in `tests/`.
- **Unity app** (`unity/`): the 3D view and the user interface.

## Getting started

You need Unity **6000.6.9f1** (see `unity/ProjectSettings/ProjectVersion.txt`). To change or test the
core library you also need the .NET 8 SDK, or a newer SDK plus the .NET 8 runtime.

1. Clone this repository.
2. In Unity Hub choose *Add → Add project from disk* and pick the `unity` folder. The first import
   takes a few minutes. The compiled core library is included, so no other build is needed.
3. Open `Assets/Scenes/SetupEditor.unity` and press Play. The bundled sample setup opens.
4. Choose **File → Set RBR folder…** and pick your Richard Burns Rally folder.

To run the core tests, run this from the repository folder:

```
dotnet test tests/RbrSetup.Core.Tests/RbrSetup.Core.Tests.csproj
```

To build the Windows app, choose **Build → Windows Windowed (1920x1080)** in Unity. The result goes to
`unity/Builds/Windows`.

## Features

| Feature | Details in |
|---|---|
| Lossless `.lsp` reading and saving | [How the format is modelled](#how-the-format-is-modelled) |
| 3D car, camera and controls | [Milestone 3](#milestone-3-unity-scene-primitive-car-orbit-camera), [Rally car body](#rally-car-body) |
| Setup panel with all 264 parameters | [Milestone 4](#milestone-4-setup-panel-generated-from-metadata) |
| Live ride height, camber, toe and track | [Milestone 5](#milestone-5-live-ride-height-camber-toe-and-track-width) |
| Springs, dampers and bump test | [Milestone 6](#milestone-6-springs-dampers-anti-roll-bars-and-the-bump-test) |
| Open, save, recent files, undo/redo | [Milestone 7](#milestone-7-save-open-recent-files-rbr-folder-undoredo) |
| Gear chart, brake and diff gauges | [Milestone 8](#milestone-8-gear-chart-brake-and-diff-gauges) |
| Compare mode with a ghost car | [Milestone 9](#milestone-9-compare-mode-with-a-ghost-car) |
| Simple mode with 21 controls | [Simple mode](#simple-mode) |
| Setup browser, Rally Sim Fans filters | [Browse car setups](#browse-car-setups), [November 2026 additions](#november-2026-additions) |
| AI assistant (local Ollama) | [AI setup assistant](#ai-setup-assistant-local-ollama) |

The sections below were written as each part was added. Their "Setup in Unity" steps and "copy the
files" notes describe updating an older copy; with a clone of this repository you can skip them.

## Milestone 2: typed model and parameter metadata

```
src/RbrSetup.Core/
├─ Parameters/
│  ├─ DisplayUnit.cs          file (SI) ↔ display conversion: N/m→N/mm, m→mm, rad→°, Pa→bar, m/s→km/h, 0-1→%
│  ├─ ParameterGroup.cs       UI tabs (Front, Rear, Gearbox, Differential, Brakes, Tyres) + ValueKind
│  ├─ ParameterDefinition.cs  binding (block, key, index) + name, unit, min/max/step, section, corner, notes
│  └─ ParameterCatalog.cs     all 264 parameters in UI order — the UI will be generated from this
└─ Setup/
   ├─ Corner.cs               FL/FR/RL/RR ↔ file suffixes LF/RF/LB/RB
   ├─ LspKeys.cs              every block and key name, in one place
   ├─ CarSetup.cs             values by parameter, clamped Set/SetDisplay, ValueChanged event, Clone
   ├─ SetupSection.cs         base for the typed views
   ├─ Suspension.cs           SuspensionCorner: Alignment, RideHeight, Springs, Dampers, TopMount
   ├─ Drivetrain.cs           Gearbox, Differential, DiffMap
   ├─ Chassis.cs              AntiRollBars, Steering, Brakes (with derived FrontBias), Tyres
   ├─ CarSetupMapper.cs       tree → CarSetup, and CarSetup → tree (only changed numbers rewritten)
   ├─ SetupFile.cs            Load / edit / Save in one object
   └─ SetupValidator.cs       out-of-range warnings and missing-parameter info
```

### Design

- **One source of truth.** `CarSetup` stores values keyed by parameter ID, in file units. The
  typed properties (`setup.FrontLeft.Springs.Stiffness`) and the generic API
  (`setup.SetDisplay(definition, 55)`) read and write the same values, so the UI, undo/redo
  and compare mode can all work generically.
- **Typed properties use file (SI) units**: N/m, m, rad, Pa, N·m, m/s. The UI uses display units
  through `ParameterDefinition.ToDisplay/ToFile`, and Min/Max/Step are in display units.
- **Load never clamps.** Out-of-range values in a file are kept and reported by
  `SetupValidator`. Setting a value clamps it, and rounds integer parameters such as slots and IDs.
- **Only parameters present in the file can be set**, because the writer edits existing
  numbers and never adds keys. That keeps saved files structurally identical to what the game
  wrote.
- **Unknown keys (e.g. `Engine.Dummy`) are untouched.** They stay in the document and are saved
  as they were.

### Assumptions to confirm

These meanings are inferred from key names, and their `Notes` say "Unconfirmed":
`WheelAxisInclination` = camber in radians; `SteeringRodLength` sets toe;
`StrutPlatformHeight` sets ride height; `BumpHighSpeedBreak` = fast-bump threshold;
`MaxSteeringLock` unit; `TopMountSlot`; gear slots 0–7 = R, N, 1st–6th;
`LFCenter*` maps = center diff while left-foot braking. Ranges are wide starting points
around the sample values; tighten them in `ParameterCatalog` as you learn real limits.

## Layout

```
RbrSetupEditor/
├─ src/RbrSetup.Core/
│  ├─ RbrSetup.Core.csproj      netstandard2.1, C# 9, no UnityEngine references
│  └─ Lsp/
│     ├─ LspTokenKind.cs        token kinds: ( ) "string" number symbol EOF
│     ├─ LspToken.cs            token text + leading trivia + line/column
│     ├─ LspTokenizer.cs        text → tokens (whitespace and ; comments kept as trivia)
│     ├─ LspParseException.cs   errors with 1-based line/column
│     ├─ LspNode.cs             tree base class
│     ├─ LspAtom.cs             string / number / symbol; safe value editing
│     ├─ LspList.cs             ( ... ) block: Name, Entries, FindEntry, FindBlock
│     ├─ LspEntry.cs            key + values view (e.g. vecTopMountPosition x y z)
│     ├─ LspDocument.cs         top-level nodes, trailing trivia, BOM flag, FindList
│     ├─ LspParser.cs           tokens → tree
│     ├─ LspWriter.cs           tree → text
│     ├─ LspNumber.cs           invariant-culture parse; style-preserving format
│     └─ LspFile.cs             byte-exact load/save (encoding, BOM, atomic save)
└─ tests/RbrSetup.Core.Tests/
   ├─ RbrSetup.Core.Tests.csproj  net8.0, xUnit
   ├─ Samples/d_gravel.lsp        a sample written for this project; any .lsp added here is tested automatically
   ├─ SampleFiles.cs
   ├─ LspTokenizerTests.cs
   ├─ LspParserTests.cs
   ├─ RoundTripTests.cs
   ├─ EditTests.cs
   └─ LspNumberTests.cs
```

## Setup

To work on the core library in an IDE, create a solution. From the repository folder:

```
dotnet new sln -n RbrSetupEditor
dotnet sln add src/RbrSetup.Core/RbrSetup.Core.csproj
dotnet sln add tests/RbrSetup.Core.Tests/RbrSetup.Core.Tests.csproj
dotnet test
```

Or open the folder in Visual Studio 2022 / Rider, add both projects to a new solution and run
the tests from Test Explorer. If NuGet reports that a package version is unavailable, bump the
three versions in the test `.csproj` to the latest ones; nothing depends on a specific version.

## How the format is modelled

From the sample:

```
(("CarSetup"                         ← outer wrapper list containing the CarSetup block
 Car      ("Car"  MaxSteeringLock 1.4 ...)
 WheelLF  (":-D"  vecTopMountPosition +0.55 -2.550 +0.72 ...)
 ...
 ))
```

- A **list** may start with a **name string** (`"CarSetup"`, `"Car"`, `":-D"`).
- After the name, a **symbol** starts an **entry**; every following number, string or list
  belongs to that entry until the next symbol. This covers single values, multi-value keys
  (`vecTopMountPosition`), nested blocks (`WheelLF (...)`), and two entries on one line
  (`CenterSpeedMapVelocity_00 00.0  CenterSpeedMapFactor_00 0.0`).
- `;` starts a line comment. None appear in the sample, but they are supported and preserved.

### Round-trip guarantee

Each token stores the exact whitespace and comments before it (its *trivia*). The writer just
concatenates trivia + text, so an unedited file is reproduced **byte-identically**, including
CRLF line endings, tabs, trailing whitespace and the missing or present final newline.
`LspFile` reads raw bytes (Latin-1 is lossless for any byte; UTF-8 when a BOM is present) and
saves via a temp file so a crash never leaves a half-written setup.

### Editing

`entry.SetNumber(value)` changes only that number's characters and keeps its style:
`+0.3358` → `+0.3400`, `05.56` → `06.00`, `50000` → `52000`. Numbers are always written with a
decimal **dot**, whatever the Windows regional setting (Romanian Windows uses a comma).
The tree's structure cannot be changed by edits, so a saved file always parses the same way.

## Milestone 3: Unity scene, primitive car, orbit camera

```
unity/Assets/
├─ Plugins/RbrSetup.Core/      RbrSetup.Core.dll (+ .pdb, .xml), copied here by `dotnet build`
├─ Scripts/
│  ├─ Car/
│  │  ├─ CarDimensions.cs      base geometry in metres (wheelbase, track, wheel size, body)
│  │  ├─ CarRig.cs             builds the car from primitives on Play; exposes Body, wheels, struts, bars
│  │  ├─ WheelRig.cs           per corner: SteerPivot (toe) → CamberPivot (camber) → tyre + markers
│  │  ├─ Primitives.cs         create primitives without colliders; stretch a cylinder between points
│  │  └─ MaterialFactory.cs    coloured materials that work in URP and the built-in pipeline
│  ├─ Cameras/OrbitCamera.cs   orbit/pan/zoom, Front/Side/Top/Free presets, orthographic option
│  ├─ Input/AppInput.cs        mouse + keys for both the Input System package and the old Input Manager
│  ├─ UI/
│  │  ├─ ViewToolbar.cs        view buttons ↔ camera and car
│  │  └─ UiFocus.cs            "pointer over UI?" and "typing in a field?" checks
│  ├─ Scene/GroundGrid.cs      1 m grid texture on the ground plane
│  └─ Editor/SceneSetupMenu.cs "RBR Setup Editor" menu: create the scene, test the core DLL
└─ UI/
   ├─ MainView.uxml            toolbar + controls hint (Milestone 4 adds the setup panel here)
   └─ AppTheme.uss             dark theme
```

### Why a DLL instead of copied source

The core library stays in `src/` as the only copy of the code. Its `.csproj` has a `CopyToUnity`
step: every `dotnet build` (or `dotnet test`) copies `RbrSetup.Core.dll` into
`unity/Assets/Plugins/RbrSetup.Core/`, so Unity always runs the code the tests passed. Because the
DLL is compiled outside Unity, it cannot use UnityEngine, which keeps the core pure.

### Setup

1. **Create the Unity project.** In Unity Hub choose *New project* → **Universal 3D** template
   (Unity 6). Set *Project name* to `unity` and *Location* to your `RbrSetupEditor` folder, so the
   project ends up in `RbrSetupEditor/unity`. Hub needs that folder not to exist yet, so do this
   *before* copying this milestone's `unity` folder in.
2. **Copy the milestone files.** Copy this zip's `unity/Assets/*` into your new `unity/Assets`
   (Plugins, Scripts and UI folders). Replace `src`, `tests` and `README.md` with this zip's versions.
3. **Build the core DLL.** From `RbrSetupEditor` run `dotnet build src/RbrSetup.Core -c Release`.
   It should print `RbrSetup.Core copied to ...unity\Assets\Plugins\RbrSetup.Core\`.
4. **Let Unity compile.** Switch to Unity and wait for the progress bar. The Console should have no
   errors, and an **RBR Setup Editor** menu appears in the menu bar.
5. **Build the scene.** Choose *RBR Setup Editor → Create Editor Scene*. This creates and opens
   `Assets/Scenes/SetupEditor.unity` and adds it to the build settings. It contains:
   - `Car` — CarRig (the car is generated when you press Play)
   - `Ground` — 50 m plane with GroundGrid
   - `Sun` — directional light with soft shadows; ambient light is set to Trilight
   - `UI` — UIDocument (MainView.uxml + `Assets/UI/MainPanelSettings.asset`) and ViewToolbar
   - `Main Camera` — OrbitCamera, with its Car and UI Document fields already filled in
6. **Press Play.**

You can delete the template's `SampleScene` and `TutorialInfo` folder. Keep `Assets/Settings`,
which holds the URP pipeline assets. The scripts work with either input backend, so leave
*Player → Active Input Handling* as it is.

### Controls

| Input | Action |
|---|---|
| Left drag | Orbit (switches to Free view) |
| Middle or right drag | Pan |
| Mouse wheel | Zoom |
| 1 / 2 / 3 / 4 | Front / Side / Top / Free |
| F | Frame the car |
| O | Toggle orthographic projection for Front, Side and Top |
| B | Show or hide the body, to see the suspension |

The toolbar has the same actions. Drags that start on the toolbar don't move the camera, and the
hotkeys are ignored while you type in a field (this matters from Milestone 4).

### The car

The car is built from Unity primitives at Play time from `CarDimensions` (Inspector on `Car`), so
nothing generated is saved into the scene. The orange stripes on each wheel are markers: the
vertical one on the outer face shows camber in Front view, and the one along the tread top shows
toe in Top view. Milestone 5 drives `Body` (ride height), `Corner_*` X position (track width),
`SteerPivot` (toe) and `CamberPivot` (camber). Milestone 6 recolours `Spring_*` and the
anti-roll bars.

## Milestone 4: setup panel generated from metadata

```
unity/Assets/
├─ StreamingAssets/Samples/d_gravel.lsp   opened on start when no startup file is set
├─ Scripts/Setup/SetupController.cs       owns the open setup; Load, SetDisplay, ResetToOriginal, change events
└─ Scripts/UI/
   ├─ SetupPanel.cs                       builds tabs, sections and rows from ParameterCatalog
   └─ ValueEditor.cs                      slider + number field for one value
src/RbrSetup.Core/  (additions)
├─ Corner.Mirror(), ParameterDefinition.MirrorNegates/MirrorValue
├─ ParameterCatalog.TryGetMirror()        FL ↔ FR, RL ↔ RR
└─ CarSetup.SetDisplayLinked()            edit both sides at once
tests/RbrSetup.Core.Tests/MirrorTests.cs
```
`MainView.uxml` and `AppTheme.uss` gain the panel. `OrbitCamera` gains `ViewportRightInset`.

### Setup in Unity

1. Copy the new and changed files over your project (the whole `unity/Assets/Scripts`, `UI` and
   `StreamingAssets` folders), and replace `src` and `tests`.
2. Run `dotnet test` (or `dotnet build src/RbrSetup.Core -c Release`) to rebuild and copy the DLL.
3. In Unity choose **RBR Setup Editor → Create Editor Scene** again and replace the scene. It now
   also creates:
   - `Setup` — SetupController (Inspector: *Startup File*, *Bundled Sample*, *Link Sides*)
   - `UI` — SetupPanel added next to ViewToolbar, wired to the controller and the camera
4. Press Play. The bundled sample opens. To open another file in the Editor, use **Open…** in the
   panel header, or set *Startup File* on `Setup` to an absolute path. Milestone 7 adds a proper
   File menu for builds; until then the Open button is hidden in builds.

### How the panel works

- **Generated from the catalog.** One tab per `ParameterGroup`; within a tab, one collapsible
  section per `Section` in catalog order. Per-wheel parameters with both sides present become a
  pair row (FL/FR or RL/RR). Parameters the file lacks are not shown. Diff map sections start
  collapsed, and their open/closed state is remembered while the app runs.
- **Editing.** Dragging a slider snaps to the parameter's step. Typing in the field commits on
  Enter or when it loses focus and is not snapped; the model clamps it to the range. Numbers use a
  **dot** as the decimal separator.
- **Link left / right** (on by default) edits both wheels of an axle together; the lateral top
  mount position is mirrored with the opposite sign.
- **Brake bias** (Brakes tab, *Balance*) is derived from the two pressures; changing it keeps the
  total pressure.
- **Feedback.** Rows changed since opening get an orange bar and label; double-click the name (or
  the FL/FR tag) to reset it. Values outside the range from the file show in yellow, and the
  header counts parameters, out-of-range values and changes. The bar at the bottom shows details
  for the row under the mouse: range, step, the file value if changed, the file key, and notes.
- **Two-way binding.** Edits go `ValueEditor → SetupController.SetDisplay → CarSetup`, and the
  panel refreshes from `SetupController.ParameterChanged`, so it also follows changes made
  elsewhere (linked sides now, undo and compare later).
- The 3D car is not driven by the values yet; that starts in Milestone 5. The camera shifts its
  image so the car stays centred in the area left of the panel.

## Milestone 5: live ride height, camber, toe and track width

```
unity/Assets/Scripts/Car/
├─ CarVisualizer.cs   setup values → wheel and body poses, exaggeration, smoothing   (new)
├─ CarRig.cs          SetBodyPose(height, pitch, roll); top mounts and anti-roll bars now belong to Body
└─ WheelRig.cs        ApplyPose(outward, forward, camber, toeIn); camber now pivots at the contact patch
unity/Assets/Scripts/UI/ViewToolbar.cs   exaggeration slider
unity/Assets/UI/MainView.uxml, AppTheme.uss   "EXAGGERATE" bar under the view toolbar
```

### Setup in Unity

1. Copy the changed files into the project.
2. **RBR Setup Editor → Create Editor Scene** again. `Car` now also has a **CarVisualizer**
   (wired to `Setup` and `Car`), and the toolbar's *Visualizer* field is filled in.
3. Press Play.

### What moves, and how

| Setup value (assumed meaning) | 3D effect | What the exaggeration multiplies |
|---|---|---|
| `WheelAxisInclination` (camber, rad) | wheel rolls about its contact patch | the real angle |
| `SteeringRodLength` (toe) | wheel yaws | the toe change since the file was opened |
| `StrutPlatformHeight` (ride height) | body height, pitch and roll | each corner's difference to the file's four-corner average, so rake in the file shows too |
| `vecTopMountPosition` X (track) | wheel and top mount move sideways | the change since the file was opened |
| `vecTopMountPosition` Y (wheelbase) | wheel and top mount move forward/back | the change since the file was opened |

- Sign conventions: negative camber leans the top of the wheel in; positive toe points the front
  of the wheel in; the body pitches nose up when the front is higher.
- **Toe model.** The file stores a rod length, not an angle. The visualizer uses
  *angle ≈ rod length change / steering arm length*. On `CarVisualizer` you can set the
  *Steering Arm Length* (default 0.12 m) and *Longer Rod Gives Toe Out* (default on). Both are
  guesses: if lengthening the rod in the game gives toe-in, untick it.
- **Exaggeration** (1×–10× in half steps, default 1×) only affects the 3D view, never the setup.
- Changes animate smoothly (*Responsiveness* on `CarVisualizer`, 0 = instant); opening a file
  jumps straight to its pose.
- Caster is not shown yet: the file has no caster value, and deriving it from the strut geometry
  belongs with Milestone 6's suspension visuals.

## Milestone 6: springs, dampers, anti-roll bars and the bump test

```
src/RbrSetup.Core/Simulation/
├─ QuarterCar.cs      one corner as mass + spring + two-stage damper; QuarterCar.FromSetup(setup, corner, mass)
└─ BumpTest.cs        drop test integration → compression over time, settling time, peak, overshoot
tests/RbrSetup.Core.Tests/BumpTestTests.cs
unity/Assets/Scripts/Car/
├─ CoilSpring.cs        procedural coil mesh between two points (rebuilt as it compresses)
├─ SuspensionVisual.cs  spring rate → wire thickness + colour; anti-roll bar → thickness; highlight on edit
├─ BumpTestPlayer.cs    runs the bump test for all four corners and plays it back
├─ CarVisualizer.cs     adds the bump test compression to each corner's height
├─ CarRig.cs, WheelRig.cs   springs are now CoilSpring objects
unity/Assets/Scripts/UI/ViewToolbar.cs, Input/AppInput.cs   "Bump test" button and T key
```

### Setup in Unity

1. Copy the changed files over, and replace `src` and `tests`.
2. Run `dotnet test` to rebuild the DLL (it now contains the simulation).
3. **RBR Setup Editor → Create Editor Scene** again. `Car` now also has **BumpTestPlayer** and
   **SuspensionVisual**, wired to `Setup`, and CarVisualizer and the toolbar point at the player.

### What you see

- **Springs** are coils. Wire thickness and colour follow the spring rate on a log scale between
  20 and 200 N/mm: blue (soft) → yellow → red (stiff). The sample's 50 and 45 N/mm springs sit in
  the blue-to-yellow range, fronts a little stiffer.
- **Anti-roll bars** get thicker with stiffness (log scale, 5–80 N/mm). A bar the file has no
  value for is hidden.
- **Highlight on edit**: changing a spring value flashes that coil, a damper value flashes its
  strut, an anti-roll bar value flashes the bar.
- **Bump test** (toolbar button or **T**): every corner starts at rest height moving down at
  2 m/s, like landing a small jump, and the body plays back the simulated motion in real time. A
  readout lists each corner's settling time (until it stays within ±2 mm), how deep it
  compressed and how far it overshot. Press again to stop. The readout clears when you edit a
  spring or damper, so it never describes values you have since changed.

### The bump test model

Each corner is a mass (320 kg front, 290 kg rear; set on `BumpTestPlayer`) on the corner's
spring, with the wheel held still. The damper uses `DampingBump` while compressing,
`DampingRebound` while extending, and the `DampingBumpHighSpeed` slope above `BumpHighSpeedBreak`
(treated as m/s). It ignores helper springs, anti-roll bars, motion ratios and tyre stiffness, so
compare setups with it rather than reading the numbers as RBR's. With the default masses, the
sample gives: front corners 2.0 Hz, bump damping 0.70 of critical, 71 mm deep, 5 mm overshoot,
settled in 0.55 s; rear corners 2.0 Hz, 0.66 of critical, 73 mm deep, 2 mm overshoot, 0.50 s.

## Milestone 7: save, open, recent files, RBR folder, undo/redo

```
src/RbrSetup.Core/
├─ Editing/UndoHistory.cs     grouped + merged undo/redo over CarSetup.ValueChanged
├─ Editing/RecentFiles.cs     newest-first, de-duplicated, capped list
└─ Setup/CarSetup.cs          + SetExact (unclamped restore for undo and reset)
tests/RbrSetup.Core.Tests/UndoHistoryTests.cs   (also RecentFilesTests)
unity/Assets/Scripts/
├─ Setup/AppSettings.cs       settings.json: RBR folder, recent files, last folder
├─ Setup/SetupController.cs   Save / SaveAs with .bak, history, recent files, startup file choice
├─ UI/FileMenu.cs             File menu, Undo/Redo buttons, Ctrl shortcuts, unsaved-changes and quit prompts
├─ UI/FileDialog.cs           in-app file browser (open / save / choose folder)
├─ UI/ConfirmDialog.cs, PopupMenu.cs, ModalHost.cs
└─ UI/SetupPanel.cs           resets and brake bias as single undo steps; refreshes after save
```

### Setup in Unity

1. Copy the changed files over, and replace `src` and `tests`; run `dotnet test`.
2. **RBR Setup Editor → Create Editor Scene** again (adds **FileMenu** on `UI`).
3. Press Play, then **File → Set RBR folder…** and pick your Richard Burns Rally folder.

### Behaviour

- **File menu** (panel header): Open, Save, Save As, Undo/Redo (with what they will undo),
  Recent files, Clear recent files, Set RBR folder. Shortcuts: **Ctrl+O**, **Ctrl+S**,
  **Ctrl+Shift+S**, **Ctrl+Z**, **Ctrl+Y** / **Ctrl+Shift+Z**.
- **File browser.** Unity builds have no native file dialog, so the app has its own: folders and
  `.lsp` files, chips for *RBR*, *SavedGames* and *Physics* (shown when they exist under the RBR
  folder), the open file's folder and Documents, a path box you can paste into, and *This PC* for
  drives. Folder layouts differ between RBR installs and plugin packs, so check where yours keeps
  setups. Enter accepts, Escape cancels.
- **Saving is safe.** Only changed numbers are rewritten (byte-identical otherwise). The first
  time an existing file is overwritten, the previous version is kept as `name.lsp.bak` next to
  it; later saves leave that backup alone. Replacing an existing file in Save As needs a second
  click on **Replace**.
- **The bundled sample is read-only**: Save on it goes to Save As.
- **Unsaved changes.** Opening another file (or a recent one), and quitting the built app, ask
  *Save / Don't save / Cancel*. The title shows `•` while there are unsaved changes; the changed
  markers and "file value" in the info bar are relative to the last save. (In the Editor, leaving
  Play mode does not ask.)
- **Undo/redo** records every change. A slider drag is one step (same parameter within 1 s); a
  linked left/right edit, a brake bias change and a double-click reset are one step each. Undo
  restores values exactly, even out-of-range values from the file. Loading a file starts a new
  history.
- **Startup** opens, in order: *Startup File* on `Setup` if set, the most recent file that still
  exists, or the bundled sample.
- **Settings** are stored in `settings.json` under `Application.persistentDataPath`
  (`%USERPROFILE%\AppData\LocalLow\<Company>\<Product>\` on Windows).
- The 3D view keeps measuring toe, track and wheelbase changes from the file **as opened**, so
  they stay visible after saving.

## Milestone 8: gear chart, brake and diff gauges

```
src/RbrSetup.Core/Gearing/
├─ GearRatioTable.cs      ratio per (kind, ID): gear, final drive, drop gear
├─ SetupGearing.cs        the setup's GearIdN / FinalDriveId / DropGearId → ratios; names 1st, 2nd…
└─ GearingCalculator.cs   total ratio, speed at redline, km/h per 1000 rpm, rpm after upshift
tests/RbrSetup.Core.Tests/GearingTests.cs
unity/Assets/Scripts/
├─ Setup/GearRatioStore.cs   gear_ratios.json: one profile per car (setup folder name)
├─ UI/GearingSection.cs      "Speed per gear" section in the Gearbox tab
├─ UI/LineChart.cs           Painter2D line chart (+ BalanceBar)
├─ UI/SetupGauges.cs         HUD: brake bias, front/center/rear diff
└─ UI/SetupPanel.cs          + TabBuilt event and AddCustomSection, for sections like the gear chart
```

### Setup in Unity

1. Copy the changed files over, and replace `src` and `tests`; run `dotnet test`.
2. **RBR Setup Editor → Create Editor Scene** again (adds **GearingSection** and **SetupGauges**
   on `UI`).

### Gear chart (Gearbox tab → *Speed per gear*)

Setup files store **ratio IDs** (`GearId2 = 3`, `FinalDriveId = 9`), not ratios; the ratios
live in the car's physics files. So the section has a small table: for each ID the open setup
uses, type the ratio it stands for (comma or dot both work; leave empty to clear). There is also
tyre radius (default 320 mm), redline (default 7500 rpm) and *1st gear is slot* (default 2,
assuming slots 0 and 1 are reverse and neutral).

- Ratios are saved per **car profile**, named after the setup's folder, in `gear_ratios.json`
  next to `settings.json`, so every setup of a car shares them. The bundled sample uses
  "Default".
- **Fill empty ratios with example values** puts typical 6-speed rally ratios (3.15 / 2.30 /
  1.80 / 1.45 / 1.21 / 1.03, final drive 4.10, drop gear 1.0) into the empty fields only, so
  you can see the chart before you have real numbers. They are not your car's ratios.
- The chart plots road speed against engine rpm. Each gear is a line; the bright part is what
  you use when shifting at the redline, and the faint horizontal lines are the rpm drops at
  each upshift. The table lists ratio, total ratio (gear × drop × final), top speed at the
  redline and the rpm after the upshift. Changing a gear ID in the setup updates both.
- No wheelspin, drag or tyre growth is modelled.

### HUD gauges (bottom left of the 3D view)

- **Brake bias**: front (orange) / rear (blue) split of the brake pressures, with a 50% tick.
- **Front / Center / Rear diff**: max locking torque and a mini chart of the lock map: lock 0–100%
  against pedal 0–100%, throttle map in orange, brake map in blue. The center card also shows
  the handbrake release. The speed maps and the left-foot-braking center maps are in the
  Differential tab.
- A card hides itself when the file lacks its values (two-wheel-drive cars).

## Milestone 9: compare mode with a ghost car

```
src/RbrSetup.Core/Editing/SetupComparer.cs   differences A vs B: changed / only in A / only in B, display deltas
tests/RbrSetup.Core.Tests/SetupComparerTests.cs
unity/Assets/
├─ Shaders/Ghost.shader                 translucent fill + bright rim; unlit, works in URP and built-in
├─ Scripts/Setup/CompareController.cs   setup B (another file, or the open file as opened); Take from B
├─ Scripts/Car/GhostCar.cs              second car showing B: ghost look, overlay or side by side
├─ Scripts/Car/CarVisualizer.cs         + Setup Override: show B, measured against A's baseline
├─ Scripts/UI/ComparePanel.cs           differences list, Take / Take all, ghost toggles
├─ Scripts/UI/FileMenu.cs               + Compare with file…, Compare with file as opened, Stop comparing
├─ Scripts/Setup/SetupController.cs     + ApplyValues (one undo step), CloneBaseline
└─ Scripts/Cameras/OrbitCamera.cs       + SetRightInset per panel, ExtraFramedCar
```

### Setup in Unity

1. Copy the changed files over, including the new `Assets/Shaders` folder, and replace `src` and
   `tests`; run `dotnet test`.
2. **RBR Setup Editor → Create Editor Scene** again. It now also creates:
   - `Compare` — CompareController and GhostCar
   - `Ghost Car` — a second CarRig and CarVisualizer (Setup Override = `Compare`), **inactive**
     until you start comparing; leave it inactive
   - `UI` — ComparePanel, and FileMenu's *Compare* field filled in
   The scene menu assigns `Assets/Shaders/Ghost.shader` to GhostCar, which also makes builds
   include it.

### Using it

- **File → Compare with file…** picks setup B in the file browser. **File → Compare with file
  as opened** compares your edits with the file as you opened it. **Stop comparing** (File menu
  or the compare panel) ends it.
- The **compare panel** opens to the left of the setup panel:
  - **A** is the open setup (with unsaved edits), **B** the one you compare with.
  - One group per tab with a count, e.g. *Front (4)*, then a row per differing parameter: A, B
    and **B − A** in display units (e.g. `+2 N/mm`). Brake bias gets an extra derived row.
  - **Take** copies B's value into A; **Take all** in a group's header, or **Take all from B**
    at the top, copies a whole group or everything. Each is one undo step (Ctrl+Z).
  - Click a parameter name to open its tab in the setup panel.
  - Comparing two different cars lists many parameters only one file has; they are hidden
    unless you tick *Also list parameters only one file has*. They can't be taken, because
    saving only changes values the open file already has.
  - The list updates as you edit A, so differences disappear as you match B.
- The **ghost car** shows B in translucent cyan with a bright outline:
  - **Overlay** (default): over the solid car, so differences show as offsets. Same
    exaggeration as the solid car, so turn it up to see small camber or toe differences.
  - **Side by side**: next to the solid car, to its left; the camera frames both.
  - **Ghost car** turns it off and on. Hiding the body (the B key) applies to both cars.
  - Both cars are measured against A's file as opened, so toe, track and wheelbase on the ghost
    show B's difference from A rather than from B's own file.
- Opening another file keeps comparing with the same B file; "as opened" comparisons end, since
  they belonged to the previous file.

## Simple mode

The setup panel has a **Simple / Advanced** switch under the file name. Simple mode (the default)
replaces the six tabs of 264 raw parameters with 21 combined controls; Advanced is the full list
as before. The choice is remembered (`simpleMode` in `settings.json`).

```
src/RbrSetup.Core/Simple/
├─ SimpleControl.cs    MatchedControl (one value for several parameters), DamperControl,
│                      BrakeBiasControl, BrakeForceControl
└─ SimpleCatalog.cs    the 21 controls, in display order
tests/RbrSetup.Core.Tests/SimpleControlTests.cs
unity/Assets/Scripts/UI/SetupPanel.Simple.cs   Simple mode view (SetupPanel is now a partial class)
unity/Assets/Scripts/UI/SetupPanel.cs          mode switch; ShowTab switches to Advanced
unity/Assets/Scripts/Setup/SetupController.cs  + SimpleMode, SetSimple (one undo step per change)
unity/Assets/Scripts/Setup/AppSettings.cs      + simpleMode
unity/Assets/UI/MainView.uxml, AppTheme.uss    mode switch, simple rows, footer
```

No scene changes: copy the files, run `dotnet test`, press Play. (Recreating the scene is not
needed.)

| Section | Controls | What they change |
|---|---|---|
| Ride height | Front, Rear | `StrutPlatformHeight` of both wheels of the axle |
| Alignment | Front/Rear camber, Front/Rear toe (steering rod) | `WheelAxisInclination`, `SteeringRodLength` of both wheels |
| Springs and dampers | Front/Rear springs | `SpringStiffness` of both wheels |
| | Front/Rear damping | shows slow bump; rebound and fast bump scale by the same factor |
| Anti-roll bars | Front, Rear | `FrontRollBarStiffness`, `RearRollBarStiffness` |
| Tyres | Front/Rear tyre pressure | `Pressure` of both tyres |
| Brakes | Brake bias (front), Brake force | both pressures; bias keeps the total, force keeps the bias |
| Differentials | Front/Center/Rear diff lock, Handbrake center release | max locking torque; handbrake release |
| Steering | Steering lock | `MaxSteeringLock` |

- Left and right are always set together. If the file has different values on the two sides,
  the row shows **L≠R** and their average; changing it makes both sides equal.
- Everything else (top mounts, helper springs, diff lock maps, gear IDs) is left exactly as it
  is in the file. The footer button opens Advanced mode.
- Changed markers, double-click to reset, out-of-range warnings, undo/redo, the 3D view and
  compare mode all work the same as in Advanced. The info bar lists the file keys a control
  changes.
- Clicking a parameter in the compare list switches to Advanced and opens its tab.

## Browse car setups

**File → Browse car setups…** opens a popup with every setup in your RBR folder as a tile. The
item is enabled once **File → Set RBR folder…** points at an existing folder.

```
src/RbrSetup.Core/Library/SetupLibrary.cs     finds setups under a folder; tile values
tests/RbrSetup.Core.Tests/SetupLibraryTests.cs
unity/Assets/Scripts/UI/SetupBrowser.cs       the popup (and SetupLibraryCache)
unity/Assets/Scripts/UI/FileMenu.cs           + Browse car setups…
unity/Assets/UI/AppTheme.uss                  tile styles
```

No scene changes: copy the files, run `dotnet test`, press Play.

- **Finding setups.** RBR versions and plugin packs keep setups in different folders, so the
  browser doesn't assume a layout: it searches the whole RBR folder for `.lsp` files that contain
  a `("CarSetup" ...)` block and parse correctly (physics and other `.lsp` files are skipped, as
  are files over 512 KB). The search runs in the background with a live count, stops after 5000
  `.lsp` files, and is kept for the session; **Rescan** searches again, and saving a file makes
  the next opening search again.
- **Tiles** are grouped by the folder they are in (usually the car), default setups (`d_*.lsp`)
  first. Each shows the setup name, a GRAVEL / TARMAC / SNOW badge guessed from the file name, a
  DEFAULT badge, front / rear springs, ride height and tyre pressure, brake bias, and the date.
  The open file has a cyan edge and says "Open now".
- **Search** matches setup, car and folder names; the **All / Gravel / Tarmac / Snow** chips
  filter by surface.
- **Click** selects a tile; **double-click**, **Enter** or **Open** opens it (asking about
  unsaved changes first). **Compare** uses it as compare mode's setup B. **Escape** closes.

## AI setup assistant (local Ollama)

**File → AI assistant…** lets you describe what you want ("less understeer in slow gravel
hairpins", "it bottoms out on jumps") and a language model running on your own computer, through
[Ollama](https://ollama.com), proposes setup changes for you to review and apply.

```
src/RbrSetup.Core/Agent/
├─ MiniJson.cs        small JSON reader/writer (the core has no packages)
├─ OllamaClient.cs    GET /api/tags (models, connection test), POST /api/chat (JSON output, no streaming)
└─ SetupAgent.cs      prompt with the current values and ranges; reply → checked, clamped proposals
tests/RbrSetup.Core.Tests/AgentTests.cs     JSON, prompt, reply parsing, client (fake HTTP server)
unity/Assets/Scripts/UI/AiSettingsDialog.cs  address, model picker, connection test
unity/Assets/Scripts/UI/AiAssistantDialog.cs request, examples, review list, apply, compare with before
unity/Assets/Scripts/UI/FileMenu.cs          + AI assistant…, AI settings…
unity/Assets/Scripts/Setup/                  + aiEndpoint/aiModel settings, ApplySimpleChanges, UseSnapshot
```

No scene changes: copy the files, run `dotnet test`, press Play.

### Setting up Ollama

1. Install Ollama from ollama.com. It runs in the background at `http://localhost:11434`.
2. Download a model, e.g. `ollama pull llama3.1:8b` (about 5 GB). Bigger models (e.g. `qwen2.5:14b`)
   give better advice but answer more slowly; on a CPU without a GPU, expect tens of seconds.
3. In the app, **File → AI settings…**: it connects and lists your installed models. Pick one and
   Save. (Opening the assistant without a model takes you here first.)

### Using the assistant

- Type a request (or click an example) and press **Ask** or **Ctrl+Enter**. While it thinks, the
  seconds count up; **Cancel** stops it.
- The answer is a short summary and a list of proposed changes: setting, current → proposed value,
  the difference, and the reason. Untick any you don't want, then **Apply**. Nothing changes before
  that, and Ctrl+Z undoes the whole set in one step.
- **Compare with before** closes the dialog and shows the setup from before the changes as the
  ghost car, with the differences list.
- Follow-ups work ("a bit more", "keep the springs, just do the dampers"): the last 6 requests are
  remembered until you press **New conversation** or open another file.

### What the model can and can't do

- It may only change the 21 **Simple mode** settings (one per axle, with names and ranges), so it
  can't touch top mounts, diff maps or anything else in the file. Each request includes the current
  values, units, ranges and steps, and the same notes about unconfirmed key meanings.
- Its reply is checked before you see it: unknown settings and missing values are dropped, values
  are clamped to the range and rounded to the step, and anything adjusted or ignored is listed in
  yellow under the changes.
- It runs entirely on your computer: setups are sent only to the Ollama address you set.
- It is a language model, not a physics simulation: treat its suggestions as ideas to try, and
  check them on a stage.

## Rally car body

The car is now a procedural **classic rally saloon**: a boxy two-door, three-box body with wheel arches
cut into it, bolt-on box flares, a four-lamp pod, bumpers, mud flaps, a roof vent, mirrors, door number
plates, and a white/orange/blue livery. Inside there is a roll cage and two seats. The design is original:
it is a 70s-rally style car, not a replica of any real model, and it carries no manufacturer names or logos.

Files:

- `Scripts/Car/RallyBody.cs` (new) builds the body. A loft through 8 cross-sections gives the hood,
  greenhouse and trunk, with submeshes for paint, glass and trim. Everything is sized from `CarDimensions`.
- `Scripts/Car/CarRig.cs` replaces the old box body. It adds livery colours (body, accent, stripe, cage)
  and a **Custom body** slot.
- `Scripts/Car/GhostCar.cs`: the ghost car copies the body (built-in or custom) and makes every material
  slot translucent.

No new packages, and no scene changes. Existing scenes pick it up automatically. The **B** key still
hides the body. The roll cage stays visible, so you can see where the cage sits relative to the suspension.

### Changing the livery

Select **Car** in the Hierarchy. In the *CarRig* component, under **Livery**, set *Body*, *Accent* and
*Stripe* colours, then right-click the component and choose **Rebuild** (or press Play).

### Using a free 3D model instead

Any model with no wheels attached, or with wheels named `wheel`/`tire`/`tyre`/`rim`, works.
Two good CC0 (public domain, free for any use) packs:

- **Kenney – Car Kit**: https://opengameart.org/content/car-kit (also on kenney.nl). It includes sedans,
  hatchbacks and race cars, as FBX/OBJ/GLB.
- **Quaternius – LowPoly Cars**: https://opengameart.org/content/lowpoly-cars (FBX/OBJ).

Steps:

1. Download and unzip the pack. Drag one model file (FBX or OBJ) into `Assets/Models/`.
   For GLB you need a glTF importer such as *glTFast*; FBX/OBJ need nothing extra.
2. Select **Car**. Drag the model onto **CarRig → Custom body → Custom Body**.
3. Press Play. The model is scaled to `bodyLength` (4.0 m) and placed on the ground, centred over the
   wheelbase. Its own wheels are hidden, because the rig draws the setup-driven wheels.
4. If it faces the wrong way, set **Custom Body Rotation** to `(0, 180, 0)` or `(0, 90, 0)`.
   Nudge it with **Custom Body Offset**; for example, Y = 0.05 lifts it 5 cm.
5. To return to the built-in body, clear the slot.

The model's own wheel positions won't exactly match the rig's wheelbase and track. You can adjust them
under **CarRig → Dimensions** (wheelbase, half tracks, wheel radius) to line the wheels up with its arches.
Never use models extracted from the game.

## November 2026 additions

```
src/RbrSetup.Core/Library/RsfSelection.cs    last car and stage chosen in Rally Sim Fans
tests/RbrSetup.Core.Tests/RsfSelectionTests.cs
unity/Assets/StreamingAssets/appconfig.json  app configuration shipped with the build
unity/Assets/Scripts/
├─ Setup/AppConfig.cs        reads appconfig.json
├─ Setup/SingleInstance.cs   allows one running copy of the Windows build
├─ UI/SplashScreen.cs        start screen
├─ UI/SetupBrowser.cs        + Rally Sim Fans filters, search by words
├─ UI/ValueEditor.cs         + − and + step buttons
├─ UI/FileMenu.cs            + Tools bar buttons
├─ UI/ModalHost.cs           + keeps focus in a text field while typing
├─ UI/UiFocus.cs             + FocusWhenReady
└─ Editor/BuildWindowed.cs   Build menu and command-line build
```

- **Rally Sim Fans filters.** If the RBR folder is a Rally Sim Fans (RSF) install, *Browse car setups*
  shows the last car and stage chosen there. **Selected car** shows only that car's setups, and
  **Stage surface** hides setups named for another surface; setups with no surface in their name
  stay visible. Both start switched on when the information is available. It is read from
  `rsfdata\cache\recent.ini`, `cars.json` and `stages_data.json`. RSF writes the selection when a
  stage starts, so it isn't a live view of the RSF menu.
- **Search by words.** Every word must appear in the setup, car or folder name, and spaces, `_`, `-`,
  `.` and slashes count as the same. "Citroen DS3" finds `Citroen_DS3`.
- **Step buttons.** **−** and **+** beside each slider change the value by one step. Hold to repeat.
- **Tools bar.** *AI assistant* and *Browse car setups* also have buttons in the 3D view.
- **App configuration.** `appconfig.json` with `"Mode": "AiAssistant"` shows the AI assistant and AI
  settings. Any other value, or no file, hides them. In a build, the file is in
  `<app name>_Data/StreamingAssets`.
- **Splash screen.** Shown for about two seconds at start; click or press a key to skip it.
- **Single instance.** Starting the Windows build a second time shows a message and closes the new copy.
- **Typing in dialogs.** Arrow keys, gamepads, racing wheels and pedals no longer move the focus out of
  a text field in a dialog. Tab still moves to the next field.
- **Windowed build.** **Build → Windows Windowed (1920x1080)** makes a resizable 1920×1080 build in
  `unity/Builds/Windows`. From the command line, run in the `unity` folder:

  ```
  Unity.exe -batchmode -quit -projectPath . -executeMethod BuildWindowed.BuildCli -buildPath Builds/Windows
  ```

## License

The code is under the [MIT License](LICENSE). Unity packages, and the template files Unity adds to a
new project (such as `unity/Assets/TutorialInfo`), keep Unity's own license terms.
