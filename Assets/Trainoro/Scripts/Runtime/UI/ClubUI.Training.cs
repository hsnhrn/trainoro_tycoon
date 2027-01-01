using System;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>TRAIN-001: the page of one player: what they can do. It opens over Squad, Youth, Transfers or a club's page.</summary>
    public partial class ClubUI
    {
        /// <summary>Whose page is open: one of our squad or a scouted player, a player of another team, or a child.</summary>
        sealed class SkillsOf
        {
            public ClubPlayer squad; public RivalPlayer player; public RivalClub club; public YouthChild child;
            public Athlete Who => squad != null ? Athlete.Of(squad) : player != null ? Athlete.Of(player) : Athlete.Of(child);
            public string Name => squad?.Name ?? player?.Name ?? child.name;
        }
        SkillsOf _skillsOf;

        int _skillsTab;                                  // 0 overview, 1 training, 2 history
        PlayerAttribute _trainWhat; string _trainHow; int _trainCoach; // what is chosen on the training page

        void OpenSkills(SkillsOf who) { _skillsOf = who; _skillsTab = 0; _trainWhat = who.Who.Weakest; _trainHow = null; _trainCoach = 0; FromTheTop(); }
        void CloseSkills() { _skillsOf = null; FromTheTop(); }
        void FromTheTop() { _scrolledTab = (ClubPage)(-1); _dirty = true; }

        bool Ours(ClubPlayer p) { foreach (var q in C.Players) if (q == p) return true; return false; }
        bool Scouted(ClubPlayer p) { foreach (var q in C.PlayerCandidates) if (q == p) return true; return false; }

        /// <summary>The open player's page; false when none is open (or the player is gone).</summary>
        bool BuildSkills()
        {
            var s = _skillsOf;
            if (s == null) return false;
            if (!C.AttributesEnabled || s.squad != null && !Ours(s.squad) && !Scouted(s.squad)) { _skillsOf = null; return false; }
            var top = NewRow(50f);
            WithIcon(SmallButton(top, "Back", 150, ButtonDark, true, CloseSkills, Sfx.UiBack), "back");
            HeadCell(top, s.Name, 26, FontStyle.Bold, Color.white);
            if (s.squad != null && Ours(s.squad))
            {
                string[] tabs = { "Overview", "Training", "History" };
                for (int i = 0; i < tabs.Length; i++) { int k = i; SmallButton(top, tabs[i], 170, _skillsTab == i ? Accent : ButtonDark, true, () => { _skillsTab = k; FromTheTop(); }).name = "Skills_" + tabs[i]; }
            }
            else _skillsTab = 0;
            Flex(top);
            InfoButton(top, "SKILLS", "The large number is the overall rating: the average of all skills. It decides matches, wage and most of the value.\n\nThe pale area of the chart is what the player can still learn. Everybody has natural strengths; the young are quick, the experienced play cleverly and keep their nerve.\n\nIn matches strengths count a little on top: serve against serve return, nerves when it is close, stamina late, and how the tactic suits the player. Outstanding skills and won games raise the market value.");
            if (_skillsTab == 1) SkillsTraining(s.squad); else if (_skillsTab == 2) SkillsHistory(s.squad); else SkillsOverview(s);
            return true;
        }

        void SkillsOverview(SkillsOf s)
        {
            var who = s.Who;
            float w = PageWidth(false), h = Mathf.Max(640f, PageHeight - 70f);
            float left = Mathf.Clamp(w * 0.22f, 300f, 360f), right = Mathf.Clamp(w * 0.3f, 400f, 560f), mid = w - left - right - 24f;
            var board = Board(h);

            var a = CardAt(board, "Person", 0f, left, h);
            var actor = s.squad != null ? Ours(s.squad) ? Actor(s.squad) : new PictureActor { Id = s.squad.Id, Name = s.squad.Name, Wear = PictureWear.Member }
                      : s.player != null ? Actor(s.player, s.club) : new PictureActor { Id = s.child.id, Name = s.child.name, Wear = PictureWear.Ours };
            float face = h - 400f, iw = left - 36f;
            FaceAt(a, actor, s.club, 18f, 18f, iw, face);
            float y = face + 26f;
            Label(a, $"{who.Skill:0}", 66, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 18f, y, 112f, 76f);
            Label(a, "Overall rating", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 132f, y + 8f, left - 150f, 28f);
            Label(a, $"up to {who.Potential}  ·  age {who.Age}", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 132f, y + 36f, left - 150f, 28f);
            BarAt(a, 18f, y + 84f, iw, 18f, Accent, who.Skill / 100f, who.Potential / 100f);
            y += 118f;
            Fact(a, "Strongest", $"{Attributes.Name(who.Strongest)}", $"{who[who.Strongest]:0}", Positive, y, iw); y += 62f;
            Fact(a, "Weakest", $"{Attributes.Name(who.Weakest)}", $"{who[who.Weakest]:0}", Warning, y, iw); y += 62f;
            if (_sim.LeagueEnabled && s.child == null)
            {
                int value = s.squad != null ? Market.ValueOf(s.squad) : Market.ValueOf(s.player);
                string won = s.squad != null ? s.squad.Singles : s.player.Singles;
                Fact(a, string.IsNullOrEmpty(won) ? "Market value" : $"Market value  ·  won {MatchProfile.Won(won)} of {won.Length} games", $"${value:N0}", null, Gold, y, iw);
            }

            var b = CardAt(board, "Chart", left + 12f, mid, h);
            RadarChart.At(b, who, 0f, 6f, mid, h - 12f, true);

            var c = CardAt(board, "Skills", left + mid + 24f, right, h);
            float line = (h - 36f) / Attributes.Count, nw = 168f;
            for (int i = 0; i < Attributes.Count; i++)
            {
                var at = (PlayerAttribute)i; float v = who[at], ly = 18f + line * i;
                Color col = at == who.Strongest ? Positive : at == who.Weakest ? Warning : Accent;
                Label(c, Attributes.Name(at), 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white, 22f, ly, nw, line);
                BarAt(c, 22f + nw, ly + line * 0.5f - 9f, right - nw - 110f, 18f, col, v / 100f, who.Ceiling(at) / 100f);
                Label(c, $"{v:0}", 24, TextAnchor.MiddleRight, FontStyle.Bold, col == Accent ? Color.white : col, right - 80f, ly, 58f, line);
            }
        }

        static void Fact(Transform card, string name, string text, string value, Color color, float y, float w)
        {
            Label(card, name, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 18f, y, w, 24f);
            Label(card, text, 24, TextAnchor.MiddleLeft, FontStyle.Bold, color, 18f, y + 24f, w - (value == null ? 0f : 64f), 32f);
            if (value != null) Label(card, value, 28, TextAnchor.MiddleRight, FontStyle.Bold, color, 18f + w - 60f, y + 22f, 60f, 34f);
        }

        /// <summary>The small chart on somebody's card: a tap opens their page.</summary>
        void SkillsButton(Transform card, SkillsOf who)
        {
            if (!C.AttributesEnabled) return;
            var b = Btn("Skills", card, "", 20, ButtonBlue, () => OpenSkills(who), out _);
            Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(_cardWidth - 86f, -(Face + 14f - 74f)), new Vector2(66f, 66f));
            RadarChart.At(b.transform, who.Who, 5f, 3f, 56f, 56f, false);
        }

        /// <summary>The side panel's chart, with the way to the whole page.</summary>
        void SkillsRow(ClubPlayer p)
        {
            if (!C.AttributesEnabled) return;
            var who = Athlete.Of(p);
            var box = NewRect("Skills", _into);
            Size(box.gameObject, 0f, 112f);
            RadarChart.At(box, who, 0f, 0f, 116f, 112f, false);
            Label(box, $"{Attributes.Name(who.Strongest)}  {who[who.Strongest]:0}", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Positive, 130f, 2f, 226f, 30f);
            Label(box, $"{Attributes.Name(who.Weakest)}  {who[who.Weakest]:0}", 20, TextAnchor.MiddleRight, FontStyle.Bold, Warning, 360f, 2f, 226f, 30f);
            var b = Btn("SkillsButton", box, "Skills & training", 21, Accent, () => OpenSkills(new SkillsOf { squad = p }), out var t);
            Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(130f, -42f), new Vector2(456f, 62f));
            IconOn(b, t, "chart", 28f);
        }

        // ------------------------------------------------------------------ Training

        string FieldsOf(Coach c) => string.Join(" + ", CoachFields.Of(c).ConvertAll(f => Loc.T(CoachFields.Names[(int)f])));

        void SkillsTraining(ClubPlayer p)
        {
            var who = Athlete.Of(p); var tr = C.Training; int day = _sim.Day;
            float quality = _sim.MainFacility?.TrainingQuality ?? 1f;
            float w = PageWidth(false), h = Mathf.Max(640f, PageHeight - 70f), left = Mathf.Clamp(w * 0.24f, 340f, 430f), right = Mathf.Clamp(w * 0.3f, 430f, 560f), mid = w - left - right - 24f;
            var board = Board(h);

            // What: the 13 attributes.
            var a = CardAt(board, "What", 0f, left, h);
            float line = (h - 24f) / Attributes.Count;
            for (int i = 0; i < Attributes.Count; i++)
            {
                var at = (PlayerAttribute)i; bool on = at == _trainWhat; float v = who[at], y = 12f + line * i;
                var b = Btn("What_" + at, a, "", 20, on ? Accent : new Color(1f, 1f, 1f, 0.05f), () => { _trainWhat = at; _trainHow = null; _dirty = true; }, out _);
                Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10f, -y - 2f), new Vector2(left - 20f, line - 4f));
                Label(b.transform, Attributes.Name(at), 20, TextAnchor.MiddleLeft, on ? FontStyle.Bold : FontStyle.Normal, on ? ArcadeKit.Ink : Color.white, 14f, 0f, 170f, line - 6f);
                BarAt(b.transform, 186f, line * 0.5f - 10f, left - 20f - 186f - 66f, 14f, on ? Color.white : at == who.Strongest ? Positive : at == who.Weakest ? Warning : Accent, v / 100f, who.Ceiling(at) / 100f);
                Label(b.transform, $"{v:0}", 22, TextAnchor.MiddleRight, FontStyle.Bold, on ? ArcadeKit.Ink : Color.white, left - 20f - 60f, 0f, 46f, line - 6f);
            }

            // How: its four exercises.
            var all = TrainingExercises.For(_trainWhat);
            var e = TrainingExercises.Get(_trainHow);
            if (p.Lesson != null) { e = p.Lesson.Exercise; }
            else if (e == null || e.Attribute != _trainWhat) e = all[0];
            var coaches = tr.CoachesFor(e);
            Coach coach = null;
            foreach (var c in coaches) if (c.Id == _trainCoach) coach = c;
            foreach (var c in coaches) if (coach == null && tr.BusyWith(c) == null) coach = c;
            if (coach == null && coaches.Count > 0) coach = coaches[0];
            // Room for four rows a finger can hit: the best, and the chosen one.
            const int shown = 4;
            if (coaches.Count > shown)
            {
                var order = coaches.FindAll(x => x == coach || tr.BusyWith(x) == null); // the best first already
                order.AddRange(coaches.FindAll(x => !order.Contains(x)));
                if (order.IndexOf(coach) >= shown) { order.Remove(coach); order.Insert(shown - 1, coach); }
                coaches = order;
                coaches.RemoveRange(shown, coaches.Count - shown);
            }
            float eh = (h - 36f) / all.Count, col = 168f;
            for (int i = 0; i < all.Count; i++)
            {
                var x = all[i]; bool on = x == e;
                var c = CardAt(board, "How_" + x.Id, left + 12f, mid, eh, () => { _trainHow = x.Id; _dirty = true; }, (eh + 12f) * i);
                Label(c, x.Name, 26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 22f, 12f, mid - col - 50f, 36f);
                var hard = x.Difficulty == 1 ? Positive : x.Difficulty == 2 ? Gold : Negative;
                for (int k = 0; k < 3; k++) DotAt(c, k < x.Difficulty ? hard : new Color(1f, 1f, 1f, 0.15f), 22f + k * 24f, 58f, 18f);
                Label(c, TrainingExercises.DifficultyNames[x.Difficulty], 20, TextAnchor.MiddleLeft, FontStyle.Bold, hard, 100f, 52f, 110f, 30f);
                IconAt(c, "calendar", ArcadeKit.OnBlue, 216f, 54f, 26f);
                Label(c, Days(x.Days), 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white, 250f, 52f, 110f, 30f);
                var with = tr.CanTeach(coach, x) ? coach : tr.CoachesFor(x).Count > 0 ? tr.CoachesFor(x)[0] : null;
                IconAt(c, "money", Gold, 22f, 92f, 26f);
                Label(c, $"${tr.Cost(p, x, with):N0}", 22, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 56f, 90f, 130f, 30f);
                PlayerTraining.RepeatFactor(p, x, day, out int times);
                if (times > 0) Label(c, "Done lately: brings less", 18, TextAnchor.MiddleLeft, FontStyle.Normal, Warning, 190f, 90f, mid - col - 220f, 30f);
                if (with != null)
                {
                    float gain = tr.Gain(p, x, with, day, quality);
                    Label(c, gain >= 0.05f ? $"+{gain:0.0}" : "+0", 40, TextAnchor.MiddleRight, FontStyle.Bold, gain >= 0.05f ? Positive : Warning, mid - col - 18f, 18f, col, 48f);
                    Label(c, $"chance {tr.Chance(p, x, with) * 100f:0} %", 20, TextAnchor.MiddleRight, FontStyle.Normal, ArcadeKit.OnBlue, mid - col - 18f, 70f, col, 28f);
                }
                else Label(c, "No coach", 20, TextAnchor.MiddleRight, FontStyle.Bold, Warning, mid - col - 18f, 30f, col, 30f);
                if (on) Ring(c);
            }

            // Who: the coach, and the start.
            var r = CardAt(board, "Who", left + mid + 24f, right, h);
            WithYou(r, p, _trainWhat, right, h);
            if (p.Lesson != null) { LessonRunning(r, p, right, h); return; }
            Label(r, "WITH A COACH", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 20f, 14f, right - 40f, 34f);
            if (coaches.Count == 0)
                Lines(r, e.Easy ? "Hire a coach for your main club: club coaches give the easy exercises, performance coaches all of them." : "Only a performance coach of your main club can give this exercise.", 20, ArcadeKit.OnBlue, 20f, 58f, right - 40f, 110f);
            const float own = WithYouHeight;
            float ch = Mathf.Min(92f, (h - 64f - (coaches.Count > 3 ? 82f : 130f) - own) / Mathf.Max(1, coaches.Count));
            for (int i = 0; i < coaches.Count; i++)
            {
                var c = coaches[i]; var busy = tr.BusyWith(c); bool on = c == coach, knows = CoachFields.Knows(c, e.Attribute);
                var row = CardAt(r, "Coach", 14f, right - 28f, ch - 8f, () => { _trainCoach = c.Id; _dirty = true; }, 58f + ch * i);
                float f = ch - 20f;
                FaceAt(row, Actor(c), null, 6f, 6f, f, f);
                float half = (ch - 16f) * 0.5f, sw = 5f * 22f; // two lines, however low the row is
                Label(row, c.Name, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, f + 20f, 4f, right - f - 70f, half);
                StarsAt(row, c.Stars, f + 20f, 2f + half + (half - 18f) * 0.5f, 18f);
                string what = busy != null ? $"busy with {busy.Name}" : knows ? "good at this" : c.Role == CoachRole.Club ? "easy exercises only" : FieldsOf(c);
                Label(row, what, 18, TextAnchor.MiddleLeft, knows ? FontStyle.Bold : FontStyle.Normal, busy != null ? Warning : knows ? Positive : ArcadeKit.OnBlue, f + 30f + sw, 2f + half, right - f - 70f - sw, half);
                if (on) Ring(row);
            }
            bool can = tr.CanStart(p, e, coach, day, _sim.Ledger, out string why);
            if (can && tr.Gain(p, e, coach, day, quality) < 0.05f) { can = false; why = $"{p.Name} can't get better at this"; } // no money for nothing
            if (!can && coaches.Count > 0)
            {
                var t = Lines(r, why, 20, Warning, 20f, 0f, right - 40f, 52f, TextAnchor.MiddleCenter);
                Place(t.rectTransform, Vector2.zero, Vector2.zero, new Vector2(20f, 72f + own), new Vector2(right - 40f, 52f));
            }
            int cost = tr.Cost(p, e, coach); string id = e.Id; var teacher = coach;
            CardButton(r, $"Start lesson  ${cost:N0}", "play_tt", Accent, can, () =>
            {
                if (!_sim.TryStartLesson(p.Id, id, teacher.Id, out string bad)) { ClubAudio.Ui(Sfx.UiError); Toast(bad); return; }
                ClubAudio.Ui(Sfx.UiCash);
                StartCoroutine(LessonScene(p, teacher, TrainingExercises.Get(id)));
            }, 18f, right - 36f, 18f + own).name = "StartLesson";
        }

        const float WithYouHeight = 158f;

        /// <summary>The lower part of the card: the drill for this attribute with you, free, in the one session a day.</summary>
        void WithYou(RectTransform r, ClubPlayer p, PlayerAttribute a, float right, float h)
        {
            const float own = WithYouHeight;
            var rule = Img("Rule", r, new Color(1f, 1f, 1f, 0.15f)); rule.raycastTarget = false;
            Place(rule.rectTransform, Vector2.zero, Vector2.zero, new Vector2(20f, own - 2f), new Vector2(right - 40f, 2f));
            var drill = AttributeDrills.For(a); 
            Label(r, "WITH YOU", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 20f, h - own + 6f, 150f, 34f);
            bool play = C.CanTrainWith(p, _sim.Day, out string not);
            float star = _sim.FocusGain(p, a, 1);
            Label(r, ManagerPlayUI.DrillTitle(drill), 20, TextAnchor.MiddleRight, FontStyle.Bold, Color.white, 170f, h - own + 9f, right - 190f, 28f);
            Label(r, star < 0.05f ? "can hardly get better" : $"free  ·  each star +{star:0.0}", 20, TextAnchor.MiddleLeft, FontStyle.Normal, star < 0.05f ? Warning : Positive, 20f, h - own + 42f, right - 40f, 28f);
            CardButton(r, play ? "Train it yourself" : p.LastSessionDay >= _sim.Day ? "Trained today" : "Too tired to train", "play_tt", ButtonBlue, play, () => TrainTogether(new Trainee(p), a), 18f, right - 36f).name = "TrainYourself";
        }

        void LessonRunning(RectTransform card, ClubPlayer p, float w, float h)
        {
            var l = p.Lesson; var c = C.FindCoach(l.coach);
            Label(card, "LESSON RUNNING", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 20f, 14f, w - 40f, 34f);
            if (c != null) FaceAt(card, Actor(c), null, 20f, 60f, 150f, 168f);
            Label(card, c?.Name ?? "Coach", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 188f, 64f, w - 206f, 34f);
            Label(card, Attributes.Name(l.Exercise.Attribute), 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 188f, 100f, w - 206f, 30f);
            Lines(card, l.Exercise.Name, 20, ArcadeKit.OnBlue, 188f, 132f, w - 206f, 60f);
            int left = Math.Max(0, l.endDay - _sim.Day), all = Math.Max(1, l.endDay - l.startDay);
            BarAt(card, 20f, 250f, w - 40f, 20f, Accent, 1f - left / (float)all);
            Label(card, $"{Days(left)} left", 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 20f, 280f, w - 40f, 32f);
            Lines(card, "The result comes at the end. Not every lesson brings something new.", 20, ArcadeKit.OnBlue, 20f, 322f, w - 40f, 90f);
        }

        void OnLessonEnd(ClubPlayer p, TrainingExercise e, LessonEnd end, float before, float after)
        {
            string what = Loc.T(Attributes.Name(e.Attribute));
            ClubAudio.Ui(end == LessonEnd.Nothing || end == LessonEnd.PaidBack ? Sfx.UiClick : Sfx.UiGoal);
            Toast(end == LessonEnd.PaidBack ? $"{p.Name}'s coach is gone: the lesson is paid back"
                : end == LessonEnd.Nothing ? $"{p.Name}: nothing new this time ({what})"
                : end == LessonEnd.MuchBetter ? $"{p.Name}: {what} {before:0.0} → {after:0.0}. Great lesson!" : $"{p.Name}: {what} {before:0.0} → {after:0.0}");
            _dirty = true;
        }

        /// <summary>The coach's side panel: what they are good at, and whom they teach now.</summary>
        void CoachLessons(Coach c, bool hired)
        {
            if (!C.AttributesEnabled) return;
            if (c.Role == CoachRole.Performance) ValueRow("star", "Good at", "", -1f, Gold, FieldsOf(c));
            var with = hired ? C.Training.BusyWith(c) : null;
            if (with != null) ValueRow("play_tt", "Lesson", Days(Math.Max(0, with.Lesson.endDay - _sim.Day)), -1f, Accent, $"{with.Name}: {with.Lesson.Exercise.Name}");
        }

        // ------------------------------------------------------------------ The lesson in the hall

        GameObject _lessonBar;

        /// <summary>The camera goes to the table and back. Where it can't be shown (another hall, no free table), the lesson just runs.</summary>
        System.Collections.IEnumerator LessonScene(ClubPlayer p, Coach c, TrainingExercise e)
        {
            var d = ClubLifeDirector.Instance; var cam = FindAnyObjectByType<OrbitCameraController>();
            var walk = WalkModeController.Instance;
            if (d == null || cam == null || walk != null && walk.Active || _lessonBar != null || !d.ShowLesson(p, c, e)) { Toast($"{p.Name}'s lesson with {c.Name} has begun"); yield break; }
            bool paused = _hud != null && _hud.Paused;
            if (paused) _hud.Unpause();
            Close();
            Vector3 focus = cam.focusPoint; float distance = cam.distance, yaw = cam.yaw;
            var along = d.LessonAlong; float side = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg + 90f;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, side)) > 90f) side += 180f; // the nearer side of the table
            cam.GlideTo(d.LessonAt + Vector3.up * 1.35f, 6.2f); // room for the coach's words above their head
            cam.yaw = yaw + Mathf.DeltaAngle(yaw, side + 20f);
            BuildLessonBar(p, c, e);
            float until = Time.unscaledTime + 40f;
            while (d != null && d.LessonShowing && Time.unscaledTime < until && !IsOpen && !WalkModeController.TouchWalking) yield return null;
            if (d != null) d.EndLessonView();
            if (_lessonBar != null) Destroy(_lessonBar);
            _lessonBar = null;
            if (cam != null) { cam.GlideTo(focus, distance); cam.yaw = cam.yaw + Mathf.DeltaAngle(cam.yaw, yaw); }
            if (paused && _hud != null) _hud.Pause();
            if (IsOpen || _hud != null && _hud.WindowToRead || !C.AttributesEnabled || !Ours(p)) yield break;
            Open(ClubPage.Squad); // back to where the lesson was booked
            OpenSkills(new SkillsOf { squad = p }); _skillsTab = 1; _trainWhat = e.Attribute; _trainHow = e.Id;
        }

        void BuildLessonBar(ClubPlayer p, Coach c, TrainingExercise e)
        {
            var bar = Skin(Img("LessonBar", _window.transform.parent, Color.white), "card_arcade");
            _lessonBar = bar.gameObject;
            Place(bar.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(980f, 142f));
            IconAt(bar.transform, "play_tt", Gold, 26f, 40f, 58f);
            Label(bar.transform, e.Name, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 106f, 14f, 660f, 42f);
            Label(bar.transform, $"{p.Name} with {c.Name}", 22, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 106f, 56f, 660f, 32f);
            Label(bar.transform, ClubLifeDirector.LessonWords(e.Attribute), 22, TextAnchor.MiddleLeft, FontStyle.Italic, Gold, 106f, 90f, 660f, 32f);
            var b = Btn("SkipLesson", bar.transform, "Skip", 24, ButtonDark, () => { var d = ClubLifeDirector.Instance; if (d != null) d.EndLessonView(); }, out _);
            Place((RectTransform)b.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 2f), new Vector2(170f, 68f));
        }

        // ------------------------------------------------------------------ History

        void SkillsHistory(ClubPlayer p)
        {
            var log = p.Log; var who = Athlete.Of(p);
            const float line = 62f;
            float w = PageWidth(false), h = Mathf.Max(640f, PageHeight - 70f), left = Mathf.Clamp(w * 0.38f, 520f, 720f), right = w - left - 12f;
            var board = Board(Mathf.Max(h, 76f + log.entries.Count * line));
            var a = CardAt(board, "Totals", 0f, left, h);
            float half = (left - 40f) * 0.5f;
            Total(a, "play_tt", $"{log.sessions}", "sessions", 20f, half);
            Total(a, "money", $"${log.invested:N0}", "invested", 20f + half, half);
            Label(a, "OVERALL RATING", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 22f, 124f, left - 180f, 30f);
            Label(a, $"{p.Skill:0.0}", 30, TextAnchor.MiddleRight, FontStyle.Bold, Gold, left - 150f, 118f, 128f, 40f);
            var values = new System.Collections.Generic.List<float>(log.skills) { p.Skill };
            var days = new System.Collections.Generic.List<int>(log.days) { _sim.Day };
            LineChart.At(a, days, values, 22f, 166f, left - 44f, h - 226f, out float low, out float high);
            Label(a, $"{high:0}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 30f, 170f, 60f, 24f);
            Label(a, $"{low:0}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 30f, h - 90f, 60f, 24f);
            Label(a, $"day {days[0]}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 22f, h - 52f, 160f, 28f);
            Label(a, $"day {_sim.Day}", 18, TextAnchor.MiddleRight, FontStyle.Normal, ArcadeKit.OnBlue, left - 182f, h - 52f, 160f, 28f);

            if (log.entries.Count == 0)
            {
                var none = CardAt(board, "None", left + 12f, right, 190f);
                IconAt(none, "calendar", new Color(1f, 1f, 1f, 0.5f), 30f, 44f, 90f);
                Label(none, "No training yet", 26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 150f, 40f, right - 180f, 38f);
                Lines(none, "Lessons with a coach and training with you are listed here.", 20, ArcadeKit.OnBlue, 150f, 82f, right - 180f, 70f);
                return;
            }
            var list = CardAt(board, "List", left + 12f, right, 24f + log.entries.Count * line);
            for (int i = 0; i < log.entries.Count; i++)
            {
                var x = log.entries[log.entries.Count - 1 - i]; // the newest first
                float y = 12f + i * line, tx = 118f, vw = 250f;
                if (i % 2 == 1) { var s = Img("Stripe", list, new Color(1f, 1f, 1f, 0.05f)); s.raycastTarget = false; Place(s.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10f, -y), new Vector2(right - 20f, line)); }
                Label(list, $"day {x.day}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 22f, y, 92f, line);
                var e = TrainingExercises.Get(x.exercise);
                Label(list, e != null ? e.Name : x.method == TrainingMethod.Together ? "Train together" : "Trained with you", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, tx, y + 4f, right - tx - vw - 120f, 30f);
                Label(list, x.method == TrainingMethod.Coach ? "with a coach" : "with you", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, tx, y + 32f, right - tx - vw - 120f, 24f);
                Label(list, x.cost > 0 ? $"${x.cost:N0}" : "free", 18, TextAnchor.MiddleRight, FontStyle.Bold, Gold, right - vw - 120f, y, 100f, line);
                Label(list, x.attribute >= 0 ? Attributes.Name((PlayerAttribute)x.attribute) : "Overall rating", 18, TextAnchor.MiddleRight, FontStyle.Normal, ArcadeKit.OnBlue, right - vw - 10f, y + 4f, vw - 12f, 26f);
                bool more = x.Gain >= 0.005f; string f = x.attribute >= 0 ? "0.0" : "0.00";
                Label(list, more ? $"{x.before.ToString(f)} → {x.after.ToString(f)}" : "nothing new", 20, TextAnchor.MiddleRight, FontStyle.Bold, more ? Positive : Muted, right - vw - 10f, y + 29f, vw - 12f, 28f);
            }
        }

        static void Total(Transform card, string icon, string value, string label, float x, float w)
        {
            IconAt(card, icon, Gold, x, 26f, 50f);
            Label(card, value, 32, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x + 64f, 16f, w - 70f, 42f);
            Label(card, label, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x + 64f, 58f, w - 70f, 26f);
        }
    }
}
