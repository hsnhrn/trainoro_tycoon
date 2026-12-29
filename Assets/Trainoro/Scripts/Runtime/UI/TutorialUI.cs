using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// UI-015: shows the guided tutorial and the one-time hints of <see cref="Tutorial"/>: a card where the goal is
    /// otherwise, a line at the bottom while CLUB or the shop is open, and a ring round the button to press. It never blocks
    /// a tap: the player can always do something else, skip a step or end it.
    /// </summary>
    public sealed class TutorialUI : MonoBehaviour
    {
        const float LookSeconds = 0.2f;   // how often buttons are looked for
        const float HintPause = 25f;      // real seconds between two hints
        const float CameraMoved = 1.5f;   // metres the view moves before "look around" is done
        const float RingMargin = 8f;

        GameBootstrap _boot;
        TrainingHallUI _hud;
        ClubSimulation _sim;
        Tutorial _t;
        RectTransform _root, _ring;
        GameObject _card, _line;
        TMP_Text _title, _text, _lineText, _nextLabel;
        Image _ringImage, _nextImage;
        GameObject _end;
        TutorialStep _hint;
        WalkModeController _walk;
        RectTransform _target;
        string _targetText;
        float _nextLook, _nextHint;
        bool _started, _camSet, _shopWasOpen;
        Vector3 _cam;

        /// <summary>A card is due: the goal and the alert bar make room for it.</summary>
        public static bool Active { get; private set; }

        public void Bind(GameBootstrap boot, TrainingHallUI hud)
        {
            _boot = boot; _hud = hud;
            _sim = boot.Simulation; _t = _sim.Tutorial;
        }

        void Start()
        {
            if (_boot == null || _hud == null) { enabled = false; return; }
            EnsureEventSystem();
            // Above the windows (up to 40), below the toasts (45) and the start screen (60).
            _root = SafeRoot(CreateCanvas("TutorialCanvas", transform, 44));
            BuildCard();
            BuildLine();
            _ringImage = Skin(Img("Ring", _root, Accent), "focus_ring");
            _ringImage.raycastTarget = false;
            _ring = _ringImage.rectTransform;
            _ring.anchorMin = _ring.anchorMax = _ring.pivot = new Vector2(0.5f, 0.5f);
            Show(false, false);
            _sim.League.MatchPlayed += OnMatch;
        }

        void OnDestroy()
        {
            Active = false;
            if (_sim != null) _sim.League.MatchPlayed -= OnMatch;
            if (_walk != null) _walk.Talked -= OnTalked;
        }

        void OnMatch(MatchResult m, int money) => Report("match");
        void OnTalked() => Report("talk");
        void Report(string what) { if (_t.Report(what)) StepDone(); }

        void StepDone()
        {
            ClubAudio.Ui(Sfx.UiGoal);
            _camSet = false; _nextLook = 0f;
        }

        void BuildCard()
        {
            var img = Panel(Img("TutorialCard", _root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.97f)));
            _card = img.gameObject;
            Place(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(660f, 0f));
            VerticalPanel(img, 16, 6);
            _title = SingleLine(Txt("Title", _card.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white));
            Size(_title.gameObject, 628, 30);
            _text = Txt("Text", _card.transform, 20, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            var row = Row("Buttons", _card.transform, 12);
            _end = Btn("EndTutorial", row.transform, "End tutorial", 18, ButtonDark, End, out _, Sfx.UiBack).gameObject;
            Size(_end, 180, 48);
            NewRect("Flex", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var next = Btn("NextStep", row.transform, "NEXT", 20, Accent, Next, out _nextLabel);
            _nextImage = next.GetComponent<Image>();
            Size(next.gameObject, 180, 48);
        }

        void BuildLine()
        {
            var img = Panel(Img("TutorialLine", _root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f)));
            _line = img.gameObject;
            img.raycastTarget = false;
            Place(img.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(1240f, 52f));
            _lineText = SingleLine(Txt("Text", _line.transform, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            var rt = _lineText.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(16, 0); rt.offsetMax = new Vector2(-16, 0);
        }

        void Next()
        {
            if (_hint != null) { CloseHint(); return; }
            _t.Next();
            _camSet = false; _nextLook = 0f;
        }

        void End()
        {
            _t.Finish();
            _nextHint = Time.unscaledTime + HintPause;
            _nextLook = 0f;
            _hud.Toast("Tutorial ended. You can start it again in SETTINGS.");
        }

        void CloseHint()
        {
            _t.MarkSeen(_hint);
            _hint = null; _target = null;
            _nextHint = Time.unscaledTime + HintPause;
        }

        void Show(bool card, bool line)
        {
            if (_card.activeSelf != card) _card.SetActive(card);
            if (_line.activeSelf != line) _line.SetActive(line);
            bool ring = (card || line) && _target != null;
            if (_ring.gameObject.activeSelf != ring) _ring.gameObject.SetActive(ring);
        }

        void Update()
        {
            if (_sim == null || _sim.GameOver) { Active = false; Show(false, false); return; }
            var start = StartScreenUI.Instance;
            if (start != null && start.IsOpen) { Show(false, false); return; }
            if (!_started)
            {
                _started = true;
                if (_t.Current != null) _hud.HidePanel(); // a new player first sees the hall, not a page of numbers
                _nextHint = Time.unscaledTime + 5f;
            }

            var walk = WalkModeController.Instance; // made by the hall UI's Start, which may run after ours
            if (walk != _walk) { if (_walk != null) _walk.Talked -= OnTalked; _walk = walk; if (walk != null) walk.Talked += OnTalked; }
            var step = _t.Current;
            if (step != null)
            {
                if (_t.Check(_sim)) { StepDone(); step = _t.Current; }
                if (step != null) Watch(step, walk);
                step = _t.Current;
            }
            if (_hint != null && (_t.TipsOff || !_t.Finished || !_hint.When(_sim))) CloseHint(); // switched off, or done already

            bool window = _hud.ClubOpen || _hud.ShopOpen;
            // After looking round, the new table would first show up outside the hall: back to the hall behind the shop.
            if (_hud.ShopOpen && !_shopWasOpen && step != null && step.Id == "table") _hud.ShowHallView();
            _shopWasOpen = _hud.ShopOpen;
            bool building = (_hud.build != null && _hud.build.IsActive) || RoomsUI.AnyOpen;
            var life = ClubLifeDirector.Instance;
            bool busy = GameBootstrap.Visiting || (life != null && life.ManagerPlaying) || _hud.OtherWindowOpen;
            if (step == null && _hint == null && !busy && !window && !building && Time.unscaledTime >= _nextHint)
            {
                _hint = _t.DueHint(_sim);
                if (_hint == null) _nextHint = Time.unscaledTime + 1f; // look again in a second
                else { ClubAudio.Ui(Sfx.UiClick); _nextLook = 0f; }
            }
            var shown = step ?? _hint;
            Active = shown != null && !busy;
            if (!Active) { _target = null; Show(false, false); return; }

            if (Time.unscaledTime >= _nextLook)
            {
                _nextLook = Time.unscaledTime + LookSeconds;
                FindTarget(shown, walk, window);
            }
            // A hint waits until windows are closed; a step that needs none of what is open says how to go on.
            bool line = window && step != null && _targetText != null;
            bool card = !window && (!building || (step != null && (step.Id == "table" || _target != null)));
            Fill(shown);
            Show(card, line);
            if (_target != null && (card || line)) MoveRing();
        }

        void Watch(TutorialStep step, WalkModeController walk)
        {
            if (step.Event == "panel") { if (_hud.IsPanelOpen) Report("panel"); }
            else if (step.Event == "talk") { var life = ClubLifeDirector.Instance; if (life != null && life.ManagerPlaying) Report("talk"); }
            else if (step.Event == "walk") { if (walk != null && walk.Active) Report("walk"); }
            else if (step.Event == "camera" && Camera.main != null)
            {
                var at = Camera.main.transform.position;
                if (!_camSet) { _cam = at; _camSet = true; }
                else if ((at - _cam).sqrMagnitude > CameraMoved * CameraMoved && !PointerInput.Current.isDown) Report("camera");
            }
        }

        void Fill(TutorialStep s)
        {
            bool step = _hint == null;
            string title = step ? $"<color=#{Hex(Accent)}>TUTORIAL {_t.StepNumber}/{Tutorial.Steps.Count}</color>  {s.Title}" : $"<color=#{Hex(Accent)}>NEW</color>  {s.Title}";
            string text = _targetText ?? Plain(s);
            if (step && s.Id == "match") text = $"{text} {NextMatch()}";
            Set(_title, title); Set(_text, text); Set(_lineText, text);
            Set(_nextLabel, !step ? "GOT IT" : _t.StepNumber == Tutorial.Steps.Count ? "START" : s.Read ? "NEXT" : "Skip step");
            _nextImage.color = !step || s.Read ? Accent : ButtonDark;
            bool end = step && _t.StepNumber < Tutorial.Steps.Count; // on the last card NEXT does the same
            if (_end.activeSelf != end) _end.SetActive(end);
        }

        static void Set(TMP_Text t, string s) { if (t.text != s) t.text = s; }
        static string Plain(TutorialStep s) => !PointerInput.TouchMode && s.MouseText != null ? s.MouseText : s.Text;

        string NextMatch()
        {
            var l = _sim.League;
            if (!l.Started || l.RoundsPlayed >= l.Rounds) return "";
            int days = Mathf.Max(0, l.RoundDay(l.RoundsPlayed) - _sim.Day);
            return $"<color=#{Hex(Gold)}>Next match in {days} day{(days == 1 ? "" : "s")}.</color>";
        }

        // ---------------------------------------------------------------- The button to press

        void FindTarget(TutorialStep s, WalkModeController walk, bool window)
        {
            _target = null; _targetText = null;
            string over = _hud.ShopOpen ? "BuildCanvas" : _hud.ClubOpen ? "ClubCanvas" : null;
            var life = ClubLifeDirector.Instance;
            // KI-196: agreed already. The same button now says CANCEL, so no ring round it.
            if (s.Id == "play" && over == null && walk != null && walk.Active && life != null && life.MpInvitePending)
            {
                _targetText = "You walk to the table together. The match starts there.";
                return;
            }
            foreach (var t in s.Targets)
            {
                var parts = t.Name.Split('/');
                if (over != null && parts[0] != over) continue; // under the window
                if (parts.Length > 2 && walk != null && walk.Active) continue; // "/tycoon": only in the club view
                if (parts[1] == "Place" && !_hud.PlaceReady)
                {
                    if (Find(parts[0], "Cancel") != null) return; // in hand but not allowed there: the step's text says how to move it
                    continue;
                }
                if (parts[1] == "Speed_4x" && _boot.Clock.Speed > 1f) continue; // fast already
                var rt = Find(parts[0], parts[1]);
                if (rt == null) continue;
                _target = rt; _targetText = t.Text ?? Plain(s);
                return;
            }
            if (!window) return;
            _target = Find(over, "Close");
            _targetText = "Close this window to go on with the tutorial.";
        }

        readonly Dictionary<string, Transform> _canvases = new Dictionary<string, Transform>();

        RectTransform Find(string canvas, string name)
        {
            if (!_canvases.TryGetValue(canvas, out var c) || c == null)
            {
                var go = GameObject.Find(canvas);
                if (go == null) return null;
                _canvases[canvas] = c = go.transform;
            }
            return Search(c, name);
        }

        /// <summary>The first button of that name that is on screen, can be pressed and is not scrolled out of its window.</summary>
        static RectTransform Search(Transform at, string name)
        {
            for (int i = 0; i < at.childCount; i++)
            {
                var c = at.GetChild(i);
                if (!c.gameObject.activeSelf) continue;
                if (c.name == name && c.TryGetComponent<Button>(out var b) && b.interactable && InView((RectTransform)c)) return (RectTransform)c;
                var r = Search(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static bool InView(RectTransform rt)
        {
            var mask = rt.GetComponentInParent<RectMask2D>();
            return mask == null || RectTransformUtility.RectangleContainsScreenPoint(mask.rectTransform, rt.TransformPoint(rt.rect.center), null);
        }

        static readonly Vector3[] Corners = new Vector3[4];

        void MoveRing()
        {
            _target.GetWorldCorners(Corners); // overlay canvases: screen pixels
            Vector2 a = _root.InverseTransformPoint(Corners[0]), b = _root.InverseTransformPoint(Corners[2]);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            float grow = 2f * (RingMargin + 6f * pulse);
            _ring.localPosition = (a + b) * 0.5f;
            _ring.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + grow, Mathf.Abs(b.y - a.y) + grow);
            var col = Accent; col.a = 0.65f + 0.35f * pulse;
            _ringImage.color = col;
        }
    }
}
