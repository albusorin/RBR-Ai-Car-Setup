using System;
using System.IO;
using System.Linq;
using RbrSetup.Core.Parameters;
using RbrSetup.Core.Setup;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RbrSetup.App.EditorTools
{
    /// <summary>
    /// "RBR Setup Editor" menu in the Unity menu bar.
    /// Create Editor Scene builds the whole scene, so it can be recreated at any time instead of
    /// being assembled by hand. Test Core Library checks the RbrSetup.Core DLL works inside Unity.
    /// </summary>
    public static class SceneSetupMenu
    {
        private const string ScenePath = "Assets/Scenes/SetupEditor.unity";
        private const string MainViewPath = "Assets/UI/MainView.uxml";
        private const string PanelSettingsPath = "Assets/UI/MainPanelSettings.asset";
        private const string ThemePath = "Assets/UI/DefaultRuntimeTheme.tss";
        private const string GhostShaderPath = "Assets/Shaders/Ghost.shader";

        [MenuItem("RBR Setup Editor/Create Editor Scene", priority = 0)]
        private static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Replace scene?", $"{ScenePath} already exists. Replace it?", "Replace", "Cancel"))
                return;

            var mainView = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(MainViewPath);
            if (mainView == null)
            {
                EditorUtility.DisplayDialog("UI file missing", $"Could not find {MainViewPath}. Copy the UI folder from the milestone into Assets.", "OK");
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var car = new GameObject("Car").AddComponent<CarRig>();
            CreateGround();
            CreateLight();
            ConfigureAmbientLight();

            var uiObject = new GameObject("UI");
            var document = uiObject.AddComponent<UIDocument>();
            document.panelSettings = GetOrCreatePanelSettings();
            document.visualTreeAsset = mainView;

            var orbitCamera = CreateCamera();
            SetReference(orbitCamera, "car", car);
            SetReference(orbitCamera, "uiDocument", document);

            var toolbar = uiObject.AddComponent<ViewToolbar>();
            SetReference(toolbar, "orbitCamera", orbitCamera);
            SetReference(toolbar, "car", car);

            var controller = new GameObject("Setup").AddComponent<SetupController>();
            var panel = uiObject.AddComponent<SetupPanel>();
            SetReference(panel, "controller", controller);
            SetReference(panel, "orbitCamera", orbitCamera);

            var fileMenu = uiObject.AddComponent<FileMenu>();
            SetReference(fileMenu, "controller", controller);

            var gearing = uiObject.AddComponent<GearingSection>();
            SetReference(gearing, "controller", controller);
            SetReference(gearing, "panel", panel);

            var gauges = uiObject.AddComponent<SetupGauges>();
            SetReference(gauges, "controller", controller);

            var bumpTest = car.gameObject.AddComponent<BumpTestPlayer>();
            SetReference(bumpTest, "controller", controller);

            var visualizer = car.gameObject.AddComponent<CarVisualizer>();
            SetReference(visualizer, "controller", controller);
            SetReference(visualizer, "car", car);
            SetReference(visualizer, "bumpTest", bumpTest);

            var suspension = car.gameObject.AddComponent<SuspensionVisual>();
            SetReference(suspension, "controller", controller);
            SetReference(suspension, "car", car);

            SetReference(toolbar, "visualizer", visualizer);
            SetReference(toolbar, "bumpTest", bumpTest);

            CreateCompareMode(controller, car, visualizer, orbitCamera, uiObject, panel, fileMenu);

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);

            Debug.Log($"[RBR] Created {ScenePath}. Press Play to see the car and the setup panel.");
        }

        [MenuItem("RBR Setup Editor/Test Core Library on a Setup File...", priority = 20)]
        private static void TestCoreLibrary()
        {
            string path = EditorUtility.OpenFilePanel("Choose an RBR setup file", "", "lsp");
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                byte[] original = File.ReadAllBytes(path);
                var file = SetupFile.Parse(original);
                bool identical = file.ToBytes().SequenceEqual(original);
                int present = file.Setup.PresentParameters.Count();
                var warnings = SetupValidator.Validate(file.Setup).Where(i => i.Severity == IssueSeverity.Warning).ToList();

                Debug.Log($"[RBR] {Path.GetFileName(path)}: {present}/{ParameterCatalog.All.Count} known parameters, " +
                          $"round-trip {(identical ? "byte-identical" : "DIFFERENT")}, {warnings.Count} range warning(s). " +
                          $"FL spring rate = {file.Setup.FrontLeft.Springs.Stiffness} N/m.");
                foreach (var warning in warnings) Debug.LogWarning("[RBR] " + warning.Message);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        // ------------------------------------------------------------------ scene objects

        /// <summary>
        /// Compare: CompareController (setup B) + GhostCar. Ghost Car: a second CarRig and CarVisualizer
        /// showing B, inactive until comparing. UI: ComparePanel, and the File menu's compare items.
        /// </summary>
        private static void CreateCompareMode(
            SetupController controller, CarRig car, CarVisualizer visualizer, OrbitCamera orbitCamera,
            GameObject uiObject, SetupPanel panel, FileMenu fileMenu)
        {
            var compareObject = new GameObject("Compare");
            var compare = compareObject.AddComponent<CompareController>();
            SetReference(compare, "controller", controller);

            var ghostRig = new GameObject("Ghost Car").AddComponent<CarRig>();
            var ghostVisualizer = ghostRig.gameObject.AddComponent<CarVisualizer>();
            SetReference(ghostVisualizer, "controller", controller);
            SetReference(ghostVisualizer, "car", ghostRig);
            SetReference(ghostVisualizer, "setupOverride", compare);
            ghostRig.gameObject.SetActive(false);

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GhostShaderPath);
            if (shader == null) Debug.LogWarning($"[RBR] {GhostShaderPath} not found; the ghost car will be drawn solid.");

            var ghost = compareObject.AddComponent<GhostCar>();
            SetReference(ghost, "compare", compare);
            SetReference(ghost, "mainCar", car);
            SetReference(ghost, "mainVisualizer", visualizer);
            SetReference(ghost, "ghostCar", ghostRig);
            SetReference(ghost, "ghostVisualizer", ghostVisualizer);
            SetReference(ghost, "orbitCamera", orbitCamera);
            SetReference(ghost, "ghostShader", shader);

            var comparePanel = uiObject.AddComponent<ComparePanel>();
            SetReference(comparePanel, "compare", compare);
            SetReference(comparePanel, "ghost", ghost);
            SetReference(comparePanel, "setupPanel", panel);
            SetReference(comparePanel, "orbitCamera", orbitCamera);

            SetReference(fileMenu, "compare", compare);
        }

        private static OrbitCamera CreateCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.11f, 0.12f, 0.14f);
            camera.fieldOfView = 35f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 300f;
            go.AddComponent<AudioListener>();
            go.transform.SetPositionAndRotation(new Vector3(5f, 2.5f, -6f), Quaternion.Euler(15f, -40f, 0f));
            return go.AddComponent<OrbitCamera>();
        }

        private static void CreateGround()
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(5f, 1f, 5f); // 50 m x 50 m
            Object.DestroyImmediate(ground.GetComponent<Collider>());
            ground.AddComponent<GroundGrid>();
        }

        private static void CreateLight()
        {
            var go = new GameObject("Sun");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        }

        private static void ConfigureAmbientLight()
        {
            // No skybox: use a simple three-colour ambient so the shaded sides are not black.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.37f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.18f, 0.19f);
        }

        // ------------------------------------------------------------------ UI assets

        private static PanelSettings GetOrCreatePanelSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            }

            settings.themeStyleSheet = GetOrCreateTheme();
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.match = 0.5f;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        /// <summary>
        /// UI Toolkit needs a theme for default fonts and control styles. Reuse one already in the
        /// project, or write the same one-line theme Unity generates for new Panel Settings.
        /// </summary>
        private static ThemeStyleSheet GetOrCreateTheme()
        {
            string existing = AssetDatabase.FindAssets("t:ThemeStyleSheet", new[] { "Assets" })
                                           .Select(AssetDatabase.GUIDToAssetPath)
                                           .FirstOrDefault();
            if (existing != null) return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(existing);

            File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(ThemePath);
            return AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Assigns a private [SerializeField] reference, the same way dragging in the Inspector does.</summary>
        private static void SetReference(Object component, string fieldName, Object value)
        {
            var serialized = new SerializedObject(component);
            var property = serialized.FindProperty(fieldName);
            if (property == null)
            {
                Debug.LogError($"[RBR] {component.GetType().Name} has no serialized field '{fieldName}'.");
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddSceneToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
