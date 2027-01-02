using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// WARN-001: a warning sign at every place that doesn't work (red: can't be used, orange: could be better), and a button
    /// with their number. A tap says what is wrong and how to put it right, and opens the tool for it. The list comes from
    /// <see cref="ClubProblems"/>; signs that would cover each other share one with a number.
    /// </summary>
    public sealed class ProblemSigns : MonoBehaviour
    {
        const float Every = 1.5f, SignSize = 62f, Apart = 58f;
        static readonly Color Red = new Color(0.86f, 0.16f, 0.13f), Amber = new Color(0.95f, 0.55f, 0.08f), Navy = new Color(0.10f, 0.20f, 0.47f); // the icon has its own orange: dark behind it

        sealed class Sign
        {
            public GameObject go; public RectTransform rt; public Image back; public GameObject badge; public TMP_Text count;
            public readonly List<ClubProblem> about = new List<ClubProblem>();
            public Vector3 at; public Vector2 pos; public bool lead;
        }

        GameBootstrap _boot; TrainingHallUI _hud; ClubUI _club; BuildUI _build; ClubLifeDirector _life;
        OrbitCameraController _orbit;
        readonly List<ClubProblem> _all = new List<ClubProblem>(), _here = new List<ClubProblem>();
        readonly Dictionary<FacilityState, List<ClubProblem>> _elsewhere = new Dictionary<FacilityState, List<ClubProblem>>();
        readonly List<Sign> _signs = new List<Sign>();
        int _used, _turn, _stamp, _lastCount;
        float _next, _nextGroups, _punch;
        FacilityState _shown;

        Canvas _signCanvas; RectTransform _signRoot; CanvasGroup _signGroup;
        GameObject _counter; Image _counterBack; TMP_Text _counterText;
        GameObject _card; Image _cardIcon; TMP_Text _title, _what, _fix, _page, _actionText; GameObject _nextButton, _actionButton;
        readonly List<ClubProblem> _pages = new List<ClubProblem>();
        int _pageAt;

        public static bool CardOpen { get; private set; }
        /// <summary>What is wrong in the shown hall and the others, the worst first.</summary>
        public IReadOnlyList<ClubProblem> All => _all;

        public void Bind(GameBootstrap boot, TrainingHallUI hud, ClubUI club, BuildUI build, ClubLifeDirector life)
        {
            _boot = boot; _hud = hud; _club = club; _build = build; _life = life;
            _signCanvas = CreateCanvas("ProblemSignCanvas", transform, 8); // under the HUD (10)
            _signRoot = (RectTransform)_signCanvas.transform;
            _signGroup = _signCanvas.gameObject.AddComponent<CanvasGroup>();
            BuildCounter(SafeRoot(CreateCanvas("ProblemCanvas", transform, 18))); // over the HUD, under the club window (20)
        }

        void OnDestroy() => CardOpen = false;

        // ---------------------------------------------------------------- Frame

        void LateUpdate()
        {
            if (_boot == null || _boot.Simulation == null) return;
            var hall = _life != null && _life.ShownHall != null ? _life.ShownHall : _boot.ActiveHall;
            bool quiet = hall == null || GameBootstrap.Visiting || _boot.Simulation.GameOver || HallHidden.Now || _hud.WindowToRead || BannerUI.IsOpen
                || StartScreenUI.Instance != null && StartScreenUI.Instance.IsOpen || _life != null && _life.ManagerPlaying || LiveMatchUI.IsOpen;
            bool editing = RoomsUI.AnyOpen || _hud.build != null && _hud.build.IsActive;
            if (_signCanvas.enabled == quiet) _signCanvas.enabled = !quiet;
            if (quiet) { if (_card.activeSelf) Close(); Show(_counter, false); return; }

            if (hall != _shown) { _shown = hall; _next = 0f; if (_card.activeSelf && _pages.Count > 0 && _pages[_pageAt].Hall != hall) Close(); }
            if (hall.HallStamp != _stamp) { _stamp = hall.HallStamp; _next = Mathf.Min(_next, Time.unscaledTime + 0.3f); }
            if (Time.unscaledTime >= _next) { _next = Time.unscaledTime + Every; Look(hall); }

            // While you edit, signs only show: the finger belongs to what you move.
            _signGroup.blocksRaycasts = !editing;
            if (editing && _card.activeSelf) Close();
            Show(_counter, !editing && _all.Count > 0);
            PlaceSigns();
            if (_punch > 0f)
            {
                _punch = Mathf.Max(0f, _punch - Time.unscaledDeltaTime);
                _counter.transform.localScale = Vector3.one * (1f + 0.22f * Mathf.Abs(Mathf.Sin(_punch * Mathf.PI * 2f)) * Mathf.Min(1f, _punch));
            }
        }

        static void Show(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

        /// <summary>Collects the problems again: the shown hall each time, the others by turns.</summary>
        void Look(FacilityState hall)
        {
            var sim = _boot.Simulation;
            _here.Clear();
            _here.AddRange(ClubProblems.Find(sim, hall));
            if (_life != null) _life.AddCutOff(_here);
            if (sim.Facilities.Count > 1)
            {
                var other = sim.Facilities[_turn++ % sim.Facilities.Count];
                if (other != hall) _elsewhere[other] = ClubProblems.Find(sim, other);
            }
            _all.Clear();
            foreach (var p in _here) if (p.Stops) _all.Add(p);
            foreach (var p in _here) if (!p.Stops) _all.Add(p);
            foreach (var f in sim.Facilities) if (f != hall && _elsewhere.TryGetValue(f, out var l)) _all.AddRange(l);

            int stops = 0;
            foreach (var p in _all) if (p.Stops) stops++;
            _counterBack.color = stops > 0 ? Red : Navy;
            _counterText.text = _all.Count.ToString();
            if (_all.Count > _lastCount) _punch = 2f;
            _lastCount = _all.Count;
            Group();
            RefreshCard(hall);
        }

        // ---------------------------------------------------------------- Signs

        void Group()
        {
            _nextGroups = Time.unscaledTime + 0.25f;
            int n = 0;
            foreach (var p in _here)
            {
                if (_life == null || !_life.PlaceOf(p, out var at, out float h)) continue;
                while (_signs.Count <= n) _signs.Add(NewSign());
                var s = _signs[n++];
                s.about.Clear(); s.about.Add(p);
                s.at = at + Vector3.up * h; s.lead = true;
            }
            _used = n;
            var cam = Camera.main;
            if (cam != null)
            {
                for (int i = 0; i < n; i++) OnScreen(cam, _signs[i]);
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < i; j++)
                    {
                        if (!_signs[j].lead || (_signs[i].pos - _signs[j].pos).sqrMagnitude > Apart * Apart) continue;
                        _signs[i].lead = false; _signs[j].about.Add(_signs[i].about[0]);
                        break;
                    }
            }
            for (int i = 0; i < _signs.Count; i++)
            {
                var s = _signs[i];
                bool on = i < n && s.lead;
                if (!on) { Show(s.go, false); continue; }
                s.back.color = s.about[0].Stops ? Red : Navy; // the worst comes first
                Show(s.badge, s.about.Count > 1);
                if (s.about.Count > 1) s.count.text = s.about.Count.ToString();
            }
        }

        /// <summary>Where the sign is on the canvas; false: behind the camera or too far off in walk mode.</summary>
        bool OnScreen(Camera cam, Sign s)
        {
            var p = cam.WorldToScreenPoint(s.at);
            if (p.z < 0.3f) { s.pos = new Vector2(-9999f, -9999f); return false; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_signRoot, p, null, out s.pos);
            var walk = WalkModeController.Instance;
            return walk == null || !walk.Active || p.z < 14f;
        }

        void PlaceSigns()
        {
            var cam = Camera.main;
            if (cam == null) return;
            if (Time.unscaledTime >= _nextGroups) Group();
            bool editing = !_signGroup.blocksRaycasts;
            float size = editing ? 0.75f : 1f, beat = size * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 4f)); // KI-227: smaller while editing, never see-through
            for (int i = 0; i < _used; i++)
            {
                var s = _signs[i];
                if (!s.lead) continue;
                bool seen = OnScreen(cam, s);
                Show(s.go, seen);
                if (!seen) continue;
                s.rt.anchoredPosition = s.pos;
                s.rt.localScale = s.about[0].Stops ? new Vector3(beat, beat, 1f) : new Vector3(size, size, 1f);
            }
        }

        Sign NewSign()
        {
            var s = new Sign();
            var b = Btn("Problem", _signRoot, "", 20, Red, () => Open(s.about), out var label);
            label.gameObject.SetActive(false);
            s.go = b.gameObject; s.rt = (RectTransform)b.transform; s.back = (Image)b.targetGraphic;
            var round = Frame("circle");
            if (round != null) { s.back.sprite = round; s.back.type = Image.Type.Simple; }
            s.rt.anchorMin = s.rt.anchorMax = new Vector2(0.5f, 0.5f); s.rt.pivot = new Vector2(0.5f, 0f);
            s.rt.sizeDelta = new Vector2(SignSize, SignSize);
            var ring = s.go.AddComponent<Outline>(); ring.effectColor = Color.white; ring.effectDistance = new Vector2(2.5f, -2.5f);
            IconOn(b, null, "warning", 38f);
            var badge = Img("Count", s.rt, Color.white);
            if (round != null) badge.sprite = round;
            badge.raycastTarget = false;
            Place(badge.rectTransform, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-4f, -4f), new Vector2(30f, 30f));
            s.count = SingleLine(Txt("N", badge.transform, 18, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(0.1f, 0.12f, 0.3f)));
            Place(s.count.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 30f));
            s.badge = badge.gameObject;
            s.go.SetActive(false);
            return s;
        }

        // ---------------------------------------------------------------- Number and card

        void BuildCounter(RectTransform root)
        {
            var b = Btn("ProblemCounter", root, "0", 26, Red, () => { if (_card.activeSelf) Close(); else Open(_all); }, out _counterText);
            _counter = b.gameObject; _counterBack = (Image)b.targetGraphic;
            Place((RectTransform)_counter.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-250f, -72f), new Vector2(112f, 64f));
            IconOn(b, _counterText, "warning", 34f);
            _counter.SetActive(false);

            var panel = Panel(Img("ProblemCard", root, PanelBg));
            _card = panel.gameObject;
            var rt = panel.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 30f); rt.sizeDelta = new Vector2(860f, 0f);
            VerticalPanel(panel, 22, 8);

            var head = Row("Head", rt, 12);
            _cardIcon = IconIn(head.transform, "warning", 40f, Red);
            _title = Txt("Title", head.transform, 28, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            _title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _page = SingleLine(Txt("Page", head.transform, 20, TextAnchor.MiddleRight, FontStyle.Bold, Muted)); Size(_page.gameObject, 90f, 40f);
            Size(Btn("Close", head.transform, "X", 24, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 54f, 54f);

            Txt("WhatHead", rt, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Gold).text = "WHAT IS WRONG";
            _what = Txt("What", rt, 22, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            Txt("FixHead", rt, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Positive).text = "HOW TO PUT IT RIGHT";
            _fix = Txt("Fix", rt, 22, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);

            var foot = Row("Foot", rt, 14); foot.childAlignment = TextAnchor.MiddleRight;
            var next = Btn("NextProblem", foot.transform, "Next", 22, ButtonBlue, () => { _pageAt = (_pageAt + 1) % Mathf.Max(1, _pages.Count); ShowPage(true); }, out _);
            _nextButton = next.gameObject; Size(_nextButton, 200f, 62f);
            var act = Btn("FixProblem", foot.transform, "ROOMS", 24, Accent, Act, out _actionText);
            _actionButton = act.gameObject; Size(_actionButton, 260f, 62f);
            _card.SetActive(false);
        }

        void Open(List<ClubProblem> about)
        {
            if (about.Count == 0) return;
            bool all = about == _all;
            _pages.Clear(); _pages.AddRange(about);
            _pageAt = 0;
            _card.SetActive(true); CardOpen = true;
            ShowPage(all);
        }

        void Close() { _card.SetActive(false); CardOpen = false; _pages.Clear(); }

        /// <param name="go">Also shows the place (not for a sign you tapped: you see it).</param>
        void ShowPage(bool go)
        {
            if (_pages.Count == 0) { Close(); return; }
            var p = _pages[_pageAt];
            bool other = p.Hall != _shown;
            _title.text = other ? $"{p.Hall.DisplayName}: {p.Title}" : p.Title;
            _what.text = p.What; _fix.text = p.Fix;
            _cardIcon.color = p.Stops ? Red : Amber;
            _page.text = _pages.Count > 1 ? $"{_pageAt + 1} / {_pages.Count}" : "";
            Show(_nextButton, _pages.Count > 1);
            Show(_actionButton, other || p.Action != ProblemFix.None);
            _actionText.text = other ? "Show" : p.Action == ProblemFix.Rooms ? "ROOMS" : p.Action == ProblemFix.EditHall ? "EDIT HALL" : p.Action == ProblemFix.Staff ? "STAFF" : "Hall panel";
            if (go && !other) Look(p);
        }

        void Look(ClubProblem p)
        {
            var walk = WalkModeController.Instance;
            if (walk != null && walk.Active || _life == null || !_life.PlaceOf(p, out var at, out _)) return;
            if (_orbit == null) _orbit = FindAnyObjectByType<OrbitCameraController>();
            if (_orbit != null) _orbit.GlideTo(at + Vector3.up * 0.8f, 11f);
        }

        void Act()
        {
            if (_pages.Count == 0) return;
            var p = _pages[_pageAt];
            if (p.Hall != _shown) { Close(); _hud.ShowHall(p.Hall); return; }
            Close();
            switch (p.Action)
            {
                case ProblemFix.Rooms: if (_build != null) { if (p.Room != null) _build.OpenRoomsFor(p.Room.Id); else { _build.StartEdit(); _build.ToggleRooms(); } } break;
                case ProblemFix.EditHall: Look(p); if (_build != null) _build.StartEdit(); break;
                case ProblemFix.Staff: if (_club != null) _club.Open(ClubPage.HallStaff); break;
                case ProblemFix.HallPanel: _hud.ShowPanel(); break;
            }
        }

        /// <summary>The card follows the list: what is solved goes, with a word of praise.</summary>
        void RefreshCard(FacilityState hall)
        {
            if (!_card.activeSelf) return;
            var open = _pages.Count > 0 ? _pages[_pageAt].Key : null;
            for (int i = _pages.Count - 1; i >= 0; i--)
            {
                var now = _all.Find(x => x.Key == _pages[i].Key);
                if (now != null) { _pages[i] = now; continue; }
                if (_pages[i].Key == open) _hud.Toast($"Solved: {_pages[i].Title}");
                _pages.RemoveAt(i);
            }
            if (_pages.Count == 0) { Close(); return; }
            int at = _pages.FindIndex(x => x.Key == open);
            _pageAt = at >= 0 ? at : Mathf.Min(_pageAt, _pages.Count - 1);
            ShowPage(false);
        }
    }
}
