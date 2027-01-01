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
        const int HelpHits = 4;
        const float WordSeconds = 0.75f;

        GameObject _root, _bannerBox, _helpBox, _rematch, _lineBox, _flameBox, _card, _starRow;
        readonly Image[] _flames = new Image[6], _cardStars = new Image[Opponents.MaxStars], _wonStars = new Image[Opponents.MaxStars];
        GameObject _how, _drills;
        TMP_Text _drillTitle, _drillAbout;
        readonly TMP_Text[] _drillGoals = new TMP_Text[3], _drillTasks = new TMP_Text[3];
        static readonly DrillKind[] Drills = { DrillKind.Rally, DrillKind.Targets, DrillKind.HardBalls };
        readonly DrillKind[] _offered = { DrillKind.Rally, DrillKind.Targets, DrillKind.HardBalls }; // TRAIN-001: the middle one changes
        readonly GameObject[] _drillButtons = new GameObject[3];
        readonly Image[] _drillIcons = new Image[3];
        readonly TMP_Text[] _drillNames = new TMP_Text[3];
        int _shownScore = -1, _shownLeft = -1;
        string _counter = "";
        TMP_Text _cardName, _cardAbout, _rally;
        int _shownFlames = -1, _shownStars = -1, _shownRally = -1;
        static readonly Color Unlit = new Color(1f, 1f, 1f, 0.18f), Fire = new Color(1f, 0.5f, 0.12f);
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

            // Under it the flames of the power shot, and until the first point who you play.
            var flames = Panel(Img("Flames", root, PanelBg));
            flames.raycastTarget = false;
            Place(flames.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -240f), new Vector2(480f, 62f));
            _flameBox = flames.gameObject;
            for (int i = 0; i < _flames.Length; i++) _flames[i] = IconAt(flames.transform, "flame", new Vector2((i - 2.5f) * 72f, 0f), 46f);

            var card = Panel(Img("Opponent", root, PanelBg));
            card.raycastTarget = false;
            Place(card.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -310f), new Vector2(480f, 156f));
            _card = card.gameObject;
            _cardName = Txt("Name", card.transform, 30, TextAnchor.MiddleCenter, FontStyle.Bold, Gold);
            Band(_cardName, 0.64f, 0.98f);
            _cardAbout = Txt("About", card.transform, 22, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white);
            Band(_cardAbout, 0.38f, 0.66f);
            for (int i = 0; i < _cardStars.Length; i++) _cardStars[i] = IconAt(card.transform, "star", new Vector2((i - 1) * 54f, -47f), 44f);

            var stars = NewRect("Stars", root);
            Place(stars, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(460f, 140f));
            _starRow = stars.gameObject;
            for (int i = 0; i < _wonStars.Length; i++) _wonStars[i] = IconAt(stars, "star", new Vector2((i - 1) * 146f, i == 1 ? 8f : -6f), i == 1 ? 140f : 118f);

            _rally = Txt("Rally", root, 46, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            _rally.outlineWidth = 0.22f; _rally.outlineColor = new Color32(20, 24, 60, 255);
            _rally.raycastTarget = false;
            Place(_rally.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(500f, -30f), new Vector2(620f, 70f));

            _word = Txt("Word", root, 74, TextAnchor.MiddleCenter, FontStyle.Bold, Gold);
            _word.outlineWidth = 0.22f; _word.outlineColor = new Color32(20, 24, 60, 255);
            _word.raycastTarget = false;
            Place(_word.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(500f, 60f), new Vector2(620f, 110f));

            // Once, before the first serve of somebody who hasn't won yet: how it works. The serve swipe takes it away.
            var how = Panel(Img("HowToPlay", root, PanelBg));
            how.raycastTarget = false;
            Place(how.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(860f, 380f));
            _how = how.gameObject;
            HowLine(how.transform, 0, "HOW TO PLAY", 36, Gold);
            HowLine(how.transform, 1, "Swipe when the ball bounces on your side", 28, Color.white);
            HowLine(how.transform, 2, "Swipe left or right to aim, fast to hit hard", 28, Color.white);
            HowLine(how.transform, 3, "Swipe down for a chop: slow, with backspin", 28, Color.white);
            HowLine(how.transform, 4, "Good timing lights the flames: 6 make a power shot", 28, Color.white);

            BuildDrills(root);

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

        /// <summary>PLAY-002: before you train with a squad player: three drills to choose from.</summary>
        void BuildDrills(Transform root)
        {
            var box = Panel(Img("DrillCard", root, PanelBg));
            Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(1180f, 500f));
            _drills = box.gameObject;
            _drillTitle = Txt("Title", box.transform, 36, TextAnchor.MiddleCenter, FontStyle.Bold, Gold);
            Band(_drillTitle, 0.84f, 0.97f);
            _drillAbout = Txt("About", box.transform, 25, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white);
            Band(_drillAbout, 0.74f, 0.84f);
            for (int i = 0; i < Drills.Length; i++)
            {
                int k = i;
                var b = Btn("Drill" + Drills[i], box.transform, "", 24, ButtonBlue, () => ClubLifeDirector.Instance?.MpChooseDrill(_offered[k]), out var label);
                _drillButtons[i] = b.gameObject;
                label.gameObject.SetActive(false);
                Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2((i - 1) * 380f, 28f), new Vector2(360f, 325f));
                _drillIcons[i] = IconAt(b.transform, "play_tt", new Vector2(0f, 105f), 74f);
                var name = Txt("Name", b.transform, 30, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
                Band(name, 0.5f, 0.66f);
                _drillNames[i] = name;
                var task = Txt("Task", b.transform, 22, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white);
                Band(task, 0.24f, 0.5f);
                task.textWrappingMode = TextWrappingModes.Normal;
                _drillTasks[i] = task;
                _drillGoals[i] = Txt("Goal", b.transform, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Gold);
                Band(_drillGoals[i], 0.06f, 0.22f);
            }
            _drills.SetActive(false);
        }

        static string DrillName(DrillKind k)
        {
            switch (k)
            {
                case DrillKind.Targets: return "TARGETS";
                case DrillKind.HardBalls: return "HARD BALLS";
                case DrillKind.ForehandRally: return "FOREHAND RALLY";
                case DrillKind.BackhandRally: return "BACKHAND RALLY";
                case DrillKind.ServeAccuracy: return "SERVE ACCURACY";
                case DrillKind.Footwork: return "FOOTWORK";
                case DrillKind.Reflexes: return "REFLEXES";
                default: return "LONG RALLY";
            }
        }
        static (string, Color) DrillIcon(DrillKind k) => k == DrillKind.Targets || k == DrillKind.ServeAccuracy ? ("star", Gold) : k == DrillKind.HardBalls || k == DrillKind.Reflexes ? ("flame", Fire) : ("play_tt", Color.white);
        /// <summary>The name of a drill as a text in a sentence or on a button.</summary>
        public static string DrillTitle(DrillKind k)
        {
            switch (k)
            {
                case DrillKind.Targets: return "Targets";
                case DrillKind.HardBalls: return "Hard balls";
                case DrillKind.ForehandRally: return "Forehand rally";
                case DrillKind.BackhandRally: return "Backhand rally";
                case DrillKind.ServeAccuracy: return "Serve accuracy";
                case DrillKind.Footwork: return "Footwork";
                case DrillKind.Reflexes: return "Reflexes";
                default: return "Long rally";
            }
        }
        static string DrillTask(DrillKind k, bool machine) => k == DrillKind.ForehandRally || k == DrillKind.BackhandRally ? "Keep the rally on the side with the star. Your best rally counts."
            : k == DrillKind.ServeAccuracy ? "Swipe exactly at the star: every serve has another place."
            : k == DrillKind.Footwork ? "Place the balls left and right in turn, onto the star."
            : k == DrillKind.Reflexes ? "Quick balls to random places: swipe at the right moment."
            : k == DrillKind.Targets ? machine ? "Swipe towards the star on the other half." : "Swipe towards the star on their half."
            : k == DrillKind.HardBalls ? machine ? "The machine shoots fast: bring the balls back." : "They attack: bring the fast balls back."
            : machine ? "Hit ball after ball over the net. It gets faster." : "Keep the ball in play. Your best rally counts.";
        static string DrillGoals(DrillKind k, DrillRules r) => k == DrillKind.ForehandRally || k == DrillKind.BackhandRally ? $"{r.star1} / {r.star2} / {r.star3} on the star"
            : k == DrillKind.Targets || k == DrillKind.ServeAccuracy || k == DrillKind.Footwork ? $"{r.star1} / {r.star2} / {r.star3} stars hit"
            : k == DrillKind.Reflexes ? $"{r.star1} / {r.star2} / {r.star3} hit in time" : k == DrillKind.HardBalls ? $"{r.star1} / {r.star2} / {r.star3} balls back" : $"{r.star1} / {r.star2} / {r.star3} hits";

        /// <summary>PLAY-002: the drill card, and in a drill the counter, its goals and the stars so far.</summary>
        void ShowDrill(ClubLifeDirector d, Simulation.Trainee who)
        {
            bool choose = d.MpChoosingDrill;
            if (choose && !_drills.activeSelf)
            {
                bool machine = who == null; // PLAY-003
                _drillTitle.text = machine ? "BALL MACHINE" : $"TRAINING WITH {who.Name}";
                string fresh = who?.Squad != null ? $"  ·  Fresh {who.Squad.Freshness:0}" : "";
                _drillAbout.text = machine ? "Practise alone: pick a drill. Just for fun, as often as you like." : d.MpGainPerStar < 0.005f ? $"Skill {who.Skill:0.0}{fresh}  ·  at full potential" + (who.Squad != null ? ": each star lifts the mood" : "")
                    : $"Skill {who.Skill:0.0}{fresh}  ·  each star: +{d.MpGainPerStar:0.00} skill";
                var focus = d.MpFocus; // TRAIN-001: one attribute, and so one drill
                if (focus.HasValue) _drillAbout.text = d.MpGainPerStar < 0.05f ? $"{Loc.T(Simulation.Attributes.Name(focus.Value))} {Simulation.Athlete.Of(who.Squad)[focus.Value]:0}{fresh}  ·  almost at the limit"
                    : $"{Loc.T(Simulation.Attributes.Name(focus.Value))} {Simulation.Athlete.Of(who.Squad)[focus.Value]:0}{fresh}  ·  each star: +{d.MpGainPerStar:0.0}";
                for (int i = 0; i < Drills.Length; i++)
                {
                    var kind = _offered[i] = focus.HasValue ? AttributeDrills.For(focus.Value) : Drills[i];
                    _drillButtons[i].SetActive(!focus.HasValue || i == 1);
                    ((RectTransform)_drillButtons[i].transform).sizeDelta = new Vector2(focus.HasValue ? 620f : 360f, 325f);
                    var (icon, color) = DrillIcon(kind);
                    _drillIcons[i].sprite = Icon(icon); _drillIcons[i].color = color;
                    _drillNames[i].text = DrillName(kind);
                    _drillTasks[i].text = DrillTask(kind, machine);
                    _drillGoals[i].text = DrillGoals(kind, machine ? SquadDrill.WithMachine(kind, d.PlayRules).Rules : d.PlayRules.Drill(kind));
                }
            }
            Show(_drills, choose);
            var drill = d.MpDrill;
            Show(_points.transform.parent.gameObject, !choose);
            Show(_flameBox, false); Show(_card, drill != null);
            SetCardY(-240f); // where the flames are in a match
            if (drill == null) { _shownScore = -1; return; }
            if (_shownScore != drill.Score || _shownLeft != drill.Left)
            {
                _shownScore = drill.Score; _shownLeft = drill.Left;
                _points.text = drill.Score.ToString();
                _counter = drill.Kind == DrillKind.Rally ? $"Best rally  ·  tries left: {drill.Left}" : drill.InTries ? $"On the star  ·  tries left: {drill.Left}"
                    : drill.Kind == DrillKind.ServeAccuracy ? $"Stars hit  ·  serves left: {drill.Left}" : drill.Kind == DrillKind.Targets || drill.Kind == DrillKind.Footwork ? $"Stars hit  ·  balls left: {drill.Left}" : drill.Kind == DrillKind.Reflexes ? $"Hit in time  ·  balls left: {drill.Left}" : $"Balls back  ·  balls left: {drill.Left}";
                _shownYou = _shownThem = -1; // a match writes its own score again
                _cardAbout.text = DrillGoals(drill.Kind, drill.Rules);
                Light(_cardStars, drill.Stars);
            }
            Say(_you, ""); Say(_them, ""); Say(_serve, _counter);
            Say(_cardName, DrillName(drill.Kind));
        }

        static void HowLine(Transform parent, int row, string text, int size, Color color)
        {
            var t = Txt("Line" + row, parent, size, TextAnchor.MiddleCenter, row == 0 ? FontStyle.Bold : FontStyle.Normal, color);
            Band(t, 0.79f - row * 0.18f, 0.95f - row * 0.18f);
            t.text = text;
        }

        static Image IconAt(Transform parent, string icon, Vector2 at, float size)
        {
            var img = Img("Icon", parent, Unlit);
            img.sprite = Icon(icon); img.preserveAspect = true; img.raycastTarget = false;
            var c = new Vector2(0.5f, 0.5f);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = c;
            rt.anchoredPosition = at; rt.sizeDelta = Vector2.one * size;
            return img;
        }

        static void Band(TMP_Text t, float from, float to)
        {
            t.raycastTarget = false;
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, from); rt.anchorMax = new Vector2(1f, to);
            rt.offsetMin = new Vector2(14f, 0f); rt.offsetMax = new Vector2(-14f, 0f);
            SingleLine(t);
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
            if (_root.activeSelf != on) { _root.SetActive(on); _reader = null; _shownYou = _shownFlames = _shownStars = _shownRally = -1; Show(_drills, false); } // the next training fills its own card
            if (!on) return;
            if (_reader == null) _reader = new SwipeReader(d.PlayRules);

            var trainee = d.MpTrainee;
            bool training = trainee != null || d.MpMachine;
            if (training) ShowDrill(d, trainee);
            else { Show(_drills, false); Show(_points.transform.parent.gameObject, true); Say(_you, "You"); Say(_them, d.MpOpponent); }
            if (!training && (_shownYou != d.MpYou || _shownThem != d.MpThem))
            {
                _shownYou = d.MpYou; _shownThem = d.MpThem;
                _points.text = $"{_shownYou} : {_shownThem}";
            }
            var m = d.MpMatch;
            string demo = d.MpDemoText;
            if (!training) Say(_serve, demo ?? (m == null || m.Over ? "" : $"First to {m.PointsTo}"));

            bool over = d.MpMatchOver;
            string banner = d.MpBanner;
            Show(_bannerBox, banner != null);
            if (banner != null) { Say(_banner, banner); _banner.color = d.MpBannerGood ? Gold : Color.white; }
            bool line = d.MpShowFeedback && !string.IsNullOrEmpty(d.MpFeedback);
            Show(_lineBox, line);
            if (line) Say(_line, d.MpFeedback ?? "");
            Show(_rematch, over);

            ShowExtras(d, m, over, training);

            bool serve = d.MpCanServe;
            string help = serve ? d.MpDrill?.Kind == DrillKind.ServeAccuracy ? "Swipe exactly at the star" : "Swipe to serve: up, left or right" : d.MpNewcomer && d.MpHits < HelpHits && !over && !training ? "Swipe when the ball bounces on your side"
                : over || d.MpTrainOver || d.MpChoosingDrill ? null
                : training ? d.MpMachine && d.MpHits < HelpHits && d.MpDrill?.Kind != DrillKind.Targets ? "Swipe when the ball bounces on your side" : (d.MpDrill != null && d.MpBonus != BonusTarget.None && d.MpHits < HelpHits ? "Swipe towards the star" : null)
                : d.MpBonus == BonusTarget.Double ? "Aim at the golden star: this point counts double"
                : d.MpBonus == BonusTarget.Flames ? "Aim at the star: more flames"
                : d.MpPowerReady ? "POWER SHOT ready: hit the next ball well!"
                : null;
            Show(_how, serve && d.MpNewcomer && m != null && m.You + m.Them == 0);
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

        void ShowExtras(ClubLifeDirector d, TableMatch m, bool over, bool training)
        {
            bool match = m != null;
            if (!training) Show(_flameBox, match && !over);
            if (match && !over)
            {
                int full = d.PlayRules.flamesFull, lit = Mathf.CeilToInt(d.MpFlames * _flames.Length / (float)Mathf.Max(1, full));
                if (lit != _shownFlames)
                {
                    for (int i = 0; i < _flames.Length; i++) _flames[i].color = i < lit ? Fire : Unlit;
                    _shownFlames = lit;
                }
                float size = d.MpPowerReady ? 1.08f + 0.12f * Mathf.Sin(Time.time * 9f) : 1f;
                foreach (var f in _flames) f.rectTransform.localScale = Vector3.one * size;
            }
            bool card = match && !over && m.You + m.Them == 0;
            if (!training) { Show(_card, card); SetCardY(-310f); }
            if (card)
            {
                Say(_cardName, Opponents.Name(d.MpKind)); Say(_cardAbout, Opponents.About(d.MpKind));
                Light(_cardStars, d.MpBestStars);
            }
            bool won = (over || d.MpTrainOver) && d.MpStars > 0;
            if (won && !_starRow.activeSelf)
            {
                Light(_wonStars, d.MpStars);
                _starRow.SetActive(true);
                foreach (var s in _wonStars) Pop.In(s, 0.5f);
            }
            else if (!won) Show(_starRow, false);

            int hits = d.MpRallyLength;
            bool rally = hits >= d.PlayRules.rallyShown;
            Show(_rally.gameObject, rally || d.MpDoublePoint);
            if (d.MpDoublePoint) Say(_rally, "This point: x2");
            else if (rally && hits != _shownRally) { Say(_rally, $"Rally {hits}"); _rally.color = hits >= d.PlayRules.rallyLong ? Gold : Color.white; }
            _shownRally = d.MpDoublePoint ? -1 : hits;
        }

        void SetCardY(float y)
        {
            var rt = (RectTransform)_card.transform;
            if (rt.anchoredPosition.y != y) rt.anchoredPosition = new Vector2(24f, y);
        }

        static void Light(Image[] row, int stars)
        {
            for (int i = 0; i < row.Length; i++) { var c = i < stars ? Gold : Unlit; if (row[i].color != c) row[i].color = c; }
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
