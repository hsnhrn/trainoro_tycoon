using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// PLAY-001: the screen of your own game. The whole screen is the swipe area (buttons keep their fingers); on it only the
    /// score, a word for your last hit, a help line for the first balls, the big moments, STOP and REMATCH. On a PC: drag the
    /// mouse, or the arrow keys / Space. Built in code on first use.
    /// </summary>
    public sealed class ManagerPlayUI : MonoBehaviour
    {
        static ManagerPlayUI _instance;
        /// <summary>The help line shows until this many of your hits went over.</summary>
        const int HelpHits = 4, ChopHelpHits = 10;
        const float WordSeconds = 0.75f;

        GameObject _root, _bannerBox, _helpBox, _rematch, _lineBox;
        TMP_Text _you, _points, _them, _serve, _word, _help, _banner, _line;
        SwipeReader _reader;
        float _wordAt = -9f;

        /// <summary>Makes sure the HUD exists (it shows itself while the manager plays).</summary>
        public static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("ManagerPlayUI");
            _instance = go.AddComponent<ManagerPlayUI>();
            _instance.Build();
        }

        void Build()
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("ManagerPlayCanvas", transform, 35);
            var root = NewRect("Root", SafeRoot(canvas));
            Stretch(root, 0f);
            _root = root.gameObject;

            // The score, top left (the hall's goal line and notices are top centre).
            var top = Panel(Img("Score", root, PanelBg));
            Place(top.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -100f), new Vector2(480f, 132f));
            _you = Part(top.transform, "You", 0f, 0.36f, 26, Color.white);
            _points = Part(top.transform, "Points", 0.34f, 0.66f, 60, Gold);
            _them = Part(top.transform, "Them", 0.64f, 1f, 26, Color.white);
            _serve = Txt("Serve", top.transform, 19, TextAnchor.LowerCenter, FontStyle.Normal, Muted);
            Stretch(_serve.rectTransform, 10f);
            _serve.rectTransform.offsetMin = new Vector2(10f, 8f);

            _word = Txt("Word", root, 74, TextAnchor.MiddleCenter, FontStyle.Bold, Gold);
            _word.outlineWidth = 0.22f; _word.outlineColor = new Color32(20, 24, 60, 255);
            _word.raycastTarget = false;
            Place(_word.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(500f, 60f), new Vector2(620f, 110f));

            _helpBox = Box(root, "Help", 0f, 60f, 860f, 72f, 32, out _help);
            _bannerBox = Box(root, "Banner", 1f, -385f, 760f, 92f, 42, out _banner);
            _lineBox = Box(root, "Line", 1f, -489f, 860f, 56f, 23, out _line);

            var stop = Btn("Stop", root, PointerInput.TouchMode ? "STOP" : "STOP (P)", 22, ButtonDark,
                () => WalkModeController.Instance?.TogglePlay(), out _, Sfx.UiBack);
            Place((RectTransform)stop.transform, Vector2.zero, Vector2.zero, new Vector2(40f, 40f), new Vector2(190f, 64f)); // the walk stick's corner (unused while playing)
            var re = Btn("Rematch", root, PointerInput.TouchMode ? "REMATCH" : "REMATCH (R)", 30, Accent,
                () => ClubLifeDirector.Instance?.MpRematch(), out var reLabel);
            IconOn(re, reLabel, "new_game", 32);
            Place((RectTransform)re.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(380f, 92f));
            _rematch = re.gameObject;
            _root.SetActive(false);
        }

        static TMP_Text Part(Transform parent, string name, float from, float to, int size, Color color)
        {
            var t = Txt(name, parent, size, TextAnchor.MiddleCenter, FontStyle.Bold, color);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(from, 0f); rt.anchorMax = new Vector2(to, 1f);
            rt.offsetMin = new Vector2(8f, 26f); rt.offsetMax = new Vector2(-8f, -4f);
            SingleLine(t);
            return t;
        }

        /// <summary>A text on a panel, centred; <paramref name="edge"/>: 0 from the bottom, 1 from the top. Lets the swipe through.</summary>
        static GameObject Box(Transform root, string name, float edge, float y, float width, float height, int size, out TMP_Text text)
        {
            var bg = Panel(Img(name, root, PanelBg));
            bg.raycastTarget = false;
            Place(bg.rectTransform, new Vector2(0.5f, edge), new Vector2(0.5f, edge), new Vector2(0f, y), new Vector2(width, height));
            text = Txt("Text", bg.transform, size, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            text.raycastTarget = false;
            Stretch(text.rectTransform, 16f);
            SingleLine(text);
            return bg.gameObject;
        }

        static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, 0f); rt.offsetMax = new Vector2(-pad, 0f);
        }

        static void Show(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }
        static void Say(TMP_Text t, string s) { if (t.text != s) t.text = s; }

        int _shownYou = -1, _shownThem = -1;

        void Update()
        {
            var d = ClubLifeDirector.Instance;
            bool on = d != null && d.ManagerPlaying;
            if (_root.activeSelf != on) { _root.SetActive(on); _reader = null; _shownYou = -1; }
            if (!on) return;
            if (_reader == null) _reader = new SwipeReader(d.PlayRules);

            Say(_you, "You"); Say(_them, d.MpOpponent);
            if (_shownYou != d.MpYou || _shownThem != d.MpThem)
            {
                _shownYou = d.MpYou; _shownThem = d.MpThem;
                _points.text = $"{_shownYou} : {_shownThem}";
            }
            var m = d.MpMatch;
            string demo = d.MpDemoText;
            Say(_serve, demo ?? (m == null || m.Over ? "" : $"First to {m.PointsTo}"));

            bool over = d.MpMatchOver;
            string banner = d.MpBanner;
            Show(_bannerBox, banner != null);
            if (banner != null) { Say(_banner, banner); _banner.color = d.MpBannerGood ? Gold : Color.white; }
            bool line = d.MpShowFeedback && !string.IsNullOrEmpty(d.MpFeedback);
            Show(_lineBox, line);
            if (line) Say(_line, d.MpFeedback ?? "");
            Show(_rematch, over);

            bool serve = d.MpCanServe;
            string help = serve ? "Swipe to serve: up, left or right" : d.MpHits < HelpHits && !over ? "Swipe when the ball bounces on your side"
                : d.MpChops == 0 && d.MpHits < ChopHelpHits && !over ? "Swipe down for a chop: slow, with backspin" : null;
            Show(_helpBox, help != null);
            if (help != null) { Say(_help, help); _help.color = d.MpSwipeNow ? Gold : Color.white; }

            // The word for your last hit pops up and fades.
            if (d.MpWordAt != _wordAt) { _wordAt = d.MpWordAt; Say(_word, d.MpWord ?? ""); _word.color = d.MpWordGood ? Gold : Negative; }
            float age = Time.time - _wordAt;
            bool word = d.MpWord != null && age < WordSeconds;
            Show(_word.gameObject, word);
            if (word)
            {
                _word.rectTransform.localScale = Vector3.one * (1f + 0.35f * Mathf.Clamp01(1f - age / 0.12f));
                _word.alpha = Mathf.Clamp01((WordSeconds - age) / 0.25f);
            }
            ReadHits(d, over);
        }

        void ReadHits(ClubLifeDirector d, bool over)
        {
            var p = PointerInput.Current;
            bool pressed = p.pressedThisFrame && !PointerInput.IsOverUI(p.position);
            var read = _reader.Feed(Time.unscaledTime, pressed, p.isDown, p.position, Screen.height);
            if (read != SwipeReader.Read.None) d.MpSwipe(_reader.Last, _reader.Age, read == SwipeReader.Read.Refined);

            var kb = Keyboard.current;
            if (kb == null || IsTyping()) return;
            if (over) { if (kb.rKey.wasPressedThisFrame) d.MpRematch(); return; }
            bool left = kb.leftArrowKey.wasPressedThisFrame, right = kb.rightArrowKey.wasPressedThisFrame;
            if (left || right || kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                d.MpSwipe(new Swipe { aim = left ? -1f : right ? 1f : 0f, power = kb.spaceKey.wasPressedThisFrame ? 0f : 0.5f, chop = kb.downArrowKey.wasPressedThisFrame }, 0f, false);
        }
    }
}
