using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// TECH-006: the HUD while the manager plays: the score, what you read off the coming ball, the verdict on your last
    /// stroke, six stroke buttons (keys 1–6; the press is also the timing tap), the serve choice (1–4) and HIT (Space),
    /// and a ring closing on your bat: press as it meets the small ring. Built in code on first use.
    /// </summary>
    public sealed class ManagerPlayUI : MonoBehaviour
    {
        static ManagerPlayUI _instance;

        GameObject _root, _strokes, _serves, _hit;
        Image _hitBg;
        static readonly Color HitColor = Positive * 0.75f + Color.black * 0.25f, HitIdle = new Color(0.25f, 0.3f, 0.36f, 1f);
        TMP_Text _score, _read, _feedback, _demo, _games, _banner; // TECH-012: _games, _banner
        GameObject _bannerBox, _rematch;
        Image _bannerBg;
        readonly Image[] _strokeBg = new Image[6];
        RectTransform _area, _ring, _target;
        Image _ringImage;
        static Sprite _ringSprite;

        static readonly Color StrokeColor = new Color(0.18f, 0.45f, 0.88f, 1f);
        static readonly Color StrokeIdle = new Color(0.2f, 0.23f, 0.3f, 0.85f);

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
            var safe = SafeRoot(canvas);
            _area = safe;
            var root = NewRect("Root", safe);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            _root = root.gameObject;

            // The ring: a fixed small one where the bat meets the ball, a big one closing on it.
            _target = Ring("Target", new Color(1f, 1f, 1f, 0.55f), 70f);
            _ring = Ring("Closing", Color.white, 70f);
            _ringImage = _ring.GetComponent<Image>();

            // Top: score, the read, the verdict.
            var top = Panel(Img("Top", root, PanelBg));
            Place(top.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -100f), new Vector2(560f, 0f)); // top left: the hall's goal line and notices are top centre
            VerticalPanel(top, 16, 6);
            _score = Txt("Score", top.transform, 26, TextAnchor.UpperLeft, FontStyle.Bold, Gold);
            _games = Txt("Games", top.transform, 19, TextAnchor.UpperLeft, FontStyle.Normal, Color.white); // TECH-012
            _read = Txt("Read", top.transform, 28, TextAnchor.UpperLeft, FontStyle.Bold, Color.white);
            _feedback = Txt("Feedback", top.transform, 21, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
            _demo = Txt("Demo", top.transform, 20, TextAnchor.UpperLeft, FontStyle.Italic, Accent);

            // Bottom right: the six strokes.
            _strokes = Grid("Strokes", 3);
            for (int i = 0; i < ManagerRally.Buttons.Length; i++)
            {
                var c = ManagerRally.Buttons[i];
                int key = i + 1;
                var b = Btn(c.ToString(), _strokes.transform, ManagerRally.Label(c), 24, StrokeIdle, () => Press(c), out var label, null);
                if (!PointerInput.TouchMode) label.text = $"{key}  {ManagerRally.Label(c)}";
                Icon(b.transform, label, "icon_stroke_" + c.ToString().ToLowerInvariant()); // ART-016
                _strokeBg[i] = b.targetGraphic as Image;
            }
            // The serves (when it's yours) and HIT.
            _serves = Grid("Serves", 2);
            var cat = SafeCatalog();
            for (int i = 0; i < ManagerRally.Serves.Length; i++)
            {
                int index = i;
                var def = cat != null ? cat.Serve(ManagerRally.Serves[i]) : null;
                string name = def != null ? def.name : ManagerRally.Serves[i];
                var sb = Btn("Serve" + i, _serves.transform, (PointerInput.TouchMode ? "" : $"{i + 1}  ") + name, 20, ButtonBlue,
                    () => ClubLifeDirector.Instance?.MpPickServe(index), out var serveLabel);
                Icon(sb.transform, serveLabel, ServeIcons[i]); // ART-016
            }
            var hit = Btn("Hit", root, PointerInput.TouchMode ? "HIT" : "HIT (Space)", 30, Positive * 0.75f + Color.black * 0.25f,
                () => ClubLifeDirector.Instance?.MpPress(null), out _, null);
            Place((RectTransform)hit.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 120f), new Vector2(360f, 130f));
            _hit = hit.gameObject;
            _hitBg = hit.GetComponent<Image>();

            var stop = Btn("Stop", root, PointerInput.TouchMode ? "STOP PLAYING" : "STOP PLAYING (P)", 22, ButtonDark,
                () => WalkModeController.Instance?.TogglePlay(), out _, Sfx.UiBack);
            Place((RectTransform)stop.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(320f, 64f)); // the walk stick's corner (unused while playing)
            // TECH-012: the match's big moments (game point, a game won, the result) and REMATCH.
            _bannerBg = Panel(Img("Banner", root, PanelBg));
            Place(_bannerBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -230f), new Vector2(760f, 84f));
            _banner = Txt("Text", _bannerBg.transform, 34, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            Stretch(_banner.rectTransform, 16f);
            SingleLine(_banner);
            _bannerBox = _bannerBg.gameObject;
            var re = Btn("Rematch", root, PointerInput.TouchMode ? "REMATCH" : "REMATCH (R)", 24, Accent,
                () => ClubLifeDirector.Instance?.MpRematch(), out var reLabel);
            IconOn(re, reLabel, "new_game", 28);
            Place((RectTransform)re.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 120f), new Vector2(320f, 72f));
            _rematch = re.gameObject;
            _root.SetActive(false);
        }

        static void Stretch(RectTransform rt, float pad)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, 0f); rt.offsetMax = new Vector2(-pad, 0f);
        }

        /// <summary>ART-016 icons, in <see cref="ManagerRally.Serves"/> order.</summary>
        static readonly string[] ServeIcons =
            { "icon_serve_pendulum_backspin", "icon_serve_tomahawk", "icon_serve_no_spin", "icon_serve_fast_long" };

        /// <summary>ART-016: the stroke's / serve's icon on the left of the button, the label beside it.</summary>
        static void Icon(Transform button, TMP_Text label, string file)
        {
            var tex = Resources.Load<Texture2D>("UI/StrokeIcons/" + file);
            if (tex == null) return; // text only
            var img = Img("Icon", button, Color.white);
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(8f, 0f);
            rt.sizeDelta = new Vector2(68f, 68f);
            label.rectTransform.offsetMin = new Vector2(80f, 0f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
        }

        static TechniqueCatalog SafeCatalog()
        {
            try { return TechniqueCatalog.Load(); } catch { return null; }
        }

        RectTransform Ring(string name, Color color, float size)
        {
            if (_ringSprite == null) _ringSprite = MakeRing();
            var img = Img(name, _area, color);
            img.sprite = _ringSprite;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            img.gameObject.SetActive(false);
            return rt;
        }

        GameObject Grid(string name, int columns)
        {
            var bg = Img(name, _root.transform, new Color(0f, 0f, 0f, 0f));
            Place(bg.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 120f), new Vector2(columns * 250f, 0f)); // above the hall's EDIT button
            var g = bg.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(columns == 2 ? 400f : 230f, 84f);
            g.spacing = new Vector2(14f, 14f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = columns;
            g.childAlignment = TextAnchor.LowerRight;
            var fit = bg.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return bg.gameObject;
        }

        static Sprite MakeRing()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float r = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r));
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - (r - 7f)) / 4f); // a 8 px band, soft edges
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static void Press(PlayChoice c) => ClubLifeDirector.Instance?.MpPress(c);

        void Update()
        {
            var d = ClubLifeDirector.Instance;
            bool on = d != null && d.ManagerPlaying;
            if (_root.activeSelf != on) _root.SetActive(on);
            if (!on) { _ring.gameObject.SetActive(false); _target.gameObject.SetActive(false); return; }

            _score.text = $"You  {d.MpYou} : {d.MpThem}  {d.MpOpponent}";
            var m = d.MpMatch; // TECH-012
            _games.gameObject.SetActive(m != null);
            if (m != null)
                _games.text = m.Over ? $"Match over  ·  {m.History}"
                    : $"Game {m.Game + 1} of {m.GamesToWin * 2 - 1}  ·  games {m.GamesYou}-{m.GamesThem}  ·  {(m.YouServe ? "<color=#FFC940>● your serve</color>" : $"{d.MpOpponent} serves")}";
            string banner = d.MpBanner;
            if (_bannerBox.activeSelf != (banner != null)) _bannerBox.SetActive(banner != null);
            if (banner != null) { _banner.text = banner; _banner.color = d.MpBannerGood ? Gold : Color.white; }
            bool over = d.MpMatchOver;
            if (_rematch.activeSelf != over) _rematch.SetActive(over);
            bool choosing = d.MpChoosing, serveChoice = d.MpChooseServe, serving = d.MpServing, serveTurn = d.MpServeTurn;
            _read.text = choosing ? d.MpRead : serveChoice ? "Your serve: pick one" : serving ? "Hit the toss as the ring closes"
                : serveTurn ? "Get ready: the toss goes up…" : "";
            _feedback.text = d.MpFeedback ?? "";
            _feedback.color = d.MpFeedbackGood ? Positive : Negative;
            string demo = d.MpDemoText;
            _demo.text = demo ?? "";
            _demo.gameObject.SetActive(demo != null);

            if (_serves.activeSelf != serveChoice) _serves.SetActive(serveChoice);
            // KI-104: HIT stays up for your whole serve (dimmed until the toss, and once pressed); the strokes come after.
            bool hitShown = serveTurn && !serveChoice;
            if (_hit.activeSelf != hitShown) _hit.SetActive(hitShown);
            if (hitShown) _hitBg.color = serving ? HitColor : HitIdle;
            bool strokes = !serveChoice && !serveTurn && !over;
            if (_strokes.activeSelf != strokes) _strokes.SetActive(strokes);
            for (int i = 0; i < _strokeBg.Length; i++) _strokeBg[i].color = choosing ? StrokeColor : StrokeIdle;

            // The ring on your bat.
            float k = d.MpRing01;
            var cam = Camera.main;
            bool ring = k > -0.6f && cam != null;
            if (ring)
            {
                var sp = cam.WorldToScreenPoint(d.MpContact);
                Vector2 local = default;
                ring = sp.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(_area, sp, null, out local);
                if (ring)
                {
                    _target.anchoredPosition = _ring.anchoredPosition = local + _area.rect.size * (_area.pivot - new Vector2(0.5f, 0.5f));
                    float scale = 1f + 3f * Mathf.Max(0f, k);
                    _ring.localScale = Vector3.one * scale;
                    float err = Mathf.Abs(k);
                    _ringImage.color = k < -0.15f ? Negative : err < 0.15f ? Positive : Color.white;
                }
            }
            if (_ring.gameObject.activeSelf != ring) _ring.gameObject.SetActive(ring);
            if (_target.gameObject.activeSelf != ring) _target.gameObject.SetActive(ring);

            var kb = Keyboard.current;
            if (kb == null || UIKit.IsTyping()) return;
            if (over && kb.rKey.wasPressedThisFrame) { d.MpRematch(); return; } // TECH-012
            if (serveChoice)
            {
                if (kb.digit1Key.wasPressedThisFrame) d.MpPickServe(0);
                else if (kb.digit2Key.wasPressedThisFrame) d.MpPickServe(1);
                else if (kb.digit3Key.wasPressedThisFrame) d.MpPickServe(2);
                else if (kb.digit4Key.wasPressedThisFrame) d.MpPickServe(3);
            }
            else if (serving)
            {
                if (kb.spaceKey.wasPressedThisFrame) d.MpPress(null);
            }
            else
            {
                if (kb.digit1Key.wasPressedThisFrame) Press(ManagerRally.Buttons[0]);
                else if (kb.digit2Key.wasPressedThisFrame) Press(ManagerRally.Buttons[1]);
                else if (kb.digit3Key.wasPressedThisFrame) Press(ManagerRally.Buttons[2]);
                else if (kb.digit4Key.wasPressedThisFrame) Press(ManagerRally.Buttons[3]);
                else if (kb.digit5Key.wasPressedThisFrame) Press(ManagerRally.Buttons[4]);
                else if (kb.digit6Key.wasPressedThisFrame) Press(ManagerRally.Buttons[5]);
            }
        }
    }
}
