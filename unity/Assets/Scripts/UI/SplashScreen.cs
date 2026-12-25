using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace RbrSetup.App
{
    /// <summary>
    /// Full-screen splash shown when the app starts: title, version and a loading line.
    /// It adds itself to the scene's UIDocument after load (no scene setup needed), stays for
    /// a short minimum time, fades out, then removes itself. Click or press any key to skip.
    /// </summary>
    public sealed class SplashScreen : MonoBehaviour
    {
        private const float HoldSeconds = 1.6f;
        private const float FadeSeconds = 0.5f;

        private VisualElement _overlay;
        private bool _skip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var document = Object.FindFirstObjectByType<UIDocument>();
            if (document == null || document.GetComponent<SplashScreen>() != null) return;
            document.gameObject.AddComponent<SplashScreen>();
        }

        private void Start()
        {
            var document = GetComponent<UIDocument>();
            if (document == null) { Destroy(this); return; }
            StartCoroutine(Run(document.rootVisualElement));
        }

        private IEnumerator Run(VisualElement root)
        {
            _overlay = Build();
            _overlay.RegisterCallback<PointerDownEvent>(_ => _skip = true);
            root.Add(_overlay);
            _overlay.BringToFront();
            UiFocus.ModalOpen = true; // keep hotkeys and the camera quiet behind the splash

            // Let the first frame render at full opacity before timing the hold.
            yield return null;
            float t = 0f;
            while (t < HoldSeconds && !_skip && !AnyKey())
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            _overlay.style.opacity = 0f; // fades via the USS-style transition set in Build()
            yield return new WaitForSecondsRealtime(FadeSeconds);

            _overlay.RemoveFromHierarchy();
            UiFocus.ModalOpen = false;
            Destroy(this);
        }

        private static bool AnyKey()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            return keyboard != null && keyboard.anyKey.wasPressedThisFrame;
#else
            return Input.anyKeyDown;
#endif
        }

        private static VisualElement Build()
        {
            var overlay = new VisualElement { name = "splash" };
            var s = overlay.style;
            s.position = Position.Absolute;
            s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
            s.alignItems = Align.Center;
            s.justifyContent = Justify.Center;
            s.backgroundColor = new Color(0.11f, 0.12f, 0.14f, 1f);
            s.opacity = 1f;
            s.transitionProperty = new System.Collections.Generic.List<StylePropertyName> { "opacity" };
            s.transitionDuration = new System.Collections.Generic.List<TimeValue> { new TimeValue(FadeSeconds, TimeUnit.Second) };

            overlay.Add(MakeLabel("RBR Setup Editor", 56, FontStyle.Bold, Color.white));
            overlay.Add(MakeLabel("Richard Burns Rally car setups, made visual", 22, FontStyle.Normal,
                new Color(0.70f, 0.73f, 0.78f)));

            var accent = new VisualElement();
            accent.style.width = 120; accent.style.height = 3;
            accent.style.marginTop = 24; accent.style.marginBottom = 24;
            accent.style.backgroundColor = new Color(0.95f, 0.55f, 0.15f);
            overlay.Add(accent);

            overlay.Add(MakeLabel("Loading…", 16, FontStyle.Normal, new Color(0.55f, 0.58f, 0.64f)));
            overlay.Add(MakeLabel("v" + Application.version, 14, FontStyle.Normal, new Color(0.40f, 0.43f, 0.48f)));
            return overlay;
        }

        private static Label MakeLabel(string text, int size, FontStyle fontStyle, Color color)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.unityFontStyleAndWeight = fontStyle;
            label.style.color = color;
            label.style.marginTop = 4;
            return label;
        }
    }
}
