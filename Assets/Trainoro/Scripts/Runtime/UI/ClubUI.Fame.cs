using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022 step 4: CLUB → FAME: goals, the trophy shelf with medals and records, reputation, and how the club develops.</summary>
    public partial class ClubUI
    {
        // ------------------------------------------------------------------ Goals

        void BuildGoals()
        {
            var current = _sim.CurrentGoal;
            float w = FitWidth(PageWidth(false), 560f); const float h = 218f;
            void GoalCard(Transform grid, string tag, Color tagColour, string title, string hint, string status, float share, int reward, Action another, bool canSwap)
            {
                var card = Card("Goal", grid, null);
                IconAt(card, "goal", tagColour, 22f, 24f, 92f);
                float x = 138f, iw = w - x - 22f;
                if (tag != null) Label(card, tag, 18, TextAnchor.MiddleCenter, FontStyle.Bold, tagColour, 14f, 120f, 108f, 26f);
                Lines(card, title, 24, Color.white, x, 14f, iw, 34f, TextAnchor.MiddleLeft, FontStyle.Bold);
                Lines(card, hint, 18, ArcadeKit.OnBlue, x, 50f, iw, 50f);
                BarAt(card, x, 108f, iw, 20f, Accent, share);
                Label(card, status, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, x, 132f, iw * 0.6f, 30f);
                IconAt(card, "money", Positive, x, 168f, 30f);
                Label(card, $"+${reward:N0}", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Positive, x + 38f, 166f, iw * 0.5f - 40f, 34f);
                if (another != null) CardButton(card, "Another", "redo", ButtonDark, canSwap, another, w - 196f, 180f);
            }
            if (current != null) // PACE-002: the current first goal and the open ones beside it
            {
                var top = NewRow(44f);
                HeadCell(top, "FIRST GOALS", 24, FontStyle.Bold, Accent);
                SetFill(ProgressBar("Bar", top.transform, 420, 18, Gold, out var track), C.GoalsDone / (float)Goals.All.Count);
                top.childForceExpandHeight = false;
                HeadCell(top, $"{C.GoalsDone} of {Goals.All.Count} first goals done.", 20, FontStyle.Normal, Muted);
                _sim.OpenGoals(_openGoals);
                _openGoals.Insert(0, current);
                var grid = CardGrid(w, h);
                foreach (var g in _openGoals) GoalCard(grid, null, Accent, g.Title, g.Hint, g.Status(_sim), g.Progress(_sim), g.Reward, null, false);
                Gap(8);
            }
            Heading("YOUR GOALS");
            if (!AnyAmbition) { Note(_sim.RunningGoalsStarted ? "New goals come with the next day." : "From the third hall level on, three goals of your own run beside them."); return; }
            var own = CardGrid(w, h);
            for (int i = 0; i < 3; i++)
            {
                var a = H.Ambitions[i]; var size = (AmbitionSize)i;
                if (a != null) GoalCard(own, SizeNames[i], SizeColors[i], a.Title, a.Hint, a.Status, a.Progress, a.Reward, () => { H.Swap(size); _dirty = true; }, H.CanSwap);
            }
        }

        // ------------------------------------------------------------------ Trophies, records, achievements

        static Color Metal(TrophyKind k) => k == TrophyKind.League2 ? Silver : k == TrophyKind.League3 ? Bronze : Gold;

        void BuildTrophies()
        {
            NumberTiles(("trophy", $"{H.Titles}", "League titles", Gold), ("medal", $"{H.TournamentsWon}", "Tournaments won", Gold), ("star", $"{H.TopThree}", "Top 3 seasons", Silver), ("flame", $"{H.BestStreak}", "Best winning run", Accent));
            Gap(4);
            float w = PageWidth(false);
            int places = Mathf.FloorToInt((w - 40f) / 210f); float step = (w - 40f) / places;
            var shelf = CardAt(Board(232f), "Shelf", 0f, w, 232f);
            var best = TrophyShelf.Best(H.Trophies, places);
            var plank = Skin(Img("Plank", shelf, new Color(0.55f, 0.34f, 0.18f)), "panel_fill", 0.4f); plank.raycastTarget = false;
            Place(plank.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20f, -130f), new Vector2(w - 40f, 18f));
            for (int i = 0; i < Mathf.Max(places, 1); i++)
            {
                float x = 20f + step * i;
                bool has = i < best.Count; float size = has && best[i].Kind != TrophyKind.Tournament ? 112f : 96f;
                IconAt(shelf, "trophy", has ? Metal(best[i].Kind) : new Color(1f, 1f, 1f, 0.1f), x + (step - size) * 0.5f, 132f - size, size);
                if (!has) continue;
                Lines(shelf, best[i].Text, 18, Color.white, x + 6f, 154f, step - 12f, 44f, TextAnchor.UpperCenter, FontStyle.Bold);
                Label(shelf, $"day {best[i].Day:N0}", 18, TextAnchor.MiddleCenter, FontStyle.Normal, ArcadeKit.OnBlue, x + 6f, 198f, step - 12f, 24f);
            }
            if (best.Count == 0) Lines(shelf, "Win a tournament or finish a season in the top 3: the trophy goes on the shelf in your hall.", 22, ArcadeKit.OnBlue, 40f, 160f, w - 80f, 50f, TextAnchor.MiddleCenter);
            else if (H.Trophies.Count > best.Count) Note($"{H.Trophies.Count} trophies in all");

            Gap(4);
            Heading("CLUB RECORDS");
            var book = _sim.SeasonBook;
            if (book.Last == null) Note("The first finished season sets the records.");
            else
            {
                string[] icons = { "trophy", "play_tt", "members", "star", "money" };
                var tiles = new (string, string, string, Color)[SeasonBook.RecordNames.Length];
                for (int i = 0; i < tiles.Length; i++) tiles[i] = (icons[i % icons.Length], i == 4 ? TrainingHallUI.MoneyText(book.Record(i)) : book.Record(i).ToString("N0"), SeasonBook.RecordNames[i], Gold);
                NumberTiles(tiles);
                var row = NewRow(52f);
                Cell(row, "Season reviews", 200, 20, FontStyle.Bold, Muted);
                for (int i = book.Reviews.Count - 1; i >= Math.Max(0, book.Reviews.Count - 6); i--)
                {
                    var r = book.Reviews[i];
                    SmallButton(row, $"Season {r.season}", 170, ButtonDark, true, () => { Close(); NewspaperUI.Show(FindAnyObjectByType<GameBootstrap>(), NewsDesk.SeasonPage(_sim, r)); });
                }
            }

            Gap(4);
            Heading($"ACHIEVEMENTS  ·  {H.AchievementsDone} of {Honours.Achievements.Length}");
            float cw = FitWidth(w, 420f);
            var grid = CardGrid(cw, 118f);
            foreach (var a in Honours.Achievements)
            {
                bool done = H.Has(a.Id);
                int now = done ? a.Target : Math.Max(0, a.Value(_sim));
                var card = Card("Achievement", grid, null);
                if (!done) card.GetComponent<Image>().color = new Color(0.72f, 0.76f, 0.86f);
                IconAt(card, "medal", done ? Gold : new Color(1f, 1f, 1f, 0.22f), 14f, 20f, 74f);
                Label(card, a.Title, 22, TextAnchor.MiddleLeft, FontStyle.Bold, done ? Gold : Color.white, 102f, 10f, cw - 118f, 32f);
                Lines(card, a.Text, 18, ArcadeKit.OnBlue, 102f, 40f, cw - 118f, done || a.Target <= 1 ? 60f : 34f);
                if (done || a.Target <= 1) continue;
                BarAt(card, 102f, 84f, cw - 118f - 150f, 14f, Accent, now / (float)a.Target);
                Label(card, $"{now:N0} / {a.Target:N0}", 18, TextAnchor.MiddleRight, FontStyle.Bold, Gold, cw - 158f, 77f, 142f, 28f);
            }
        }

        // ------------------------------------------------------------------ Reputation

        /// <summary>A round gauge: how full the ring is, and the number in it.</summary>
        static void Gauge(Transform card, float value, Color color, float x, float y, float size)
        {
            Image Ring(Color c, float share)
            {
                var i = DotAt(card, c, x, y, size);
                i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Radial360; i.fillOrigin = (int)Image.Origin360.Top; i.fillAmount = share;
                return i;
            }
            Ring(new Color(0f, 0.03f, 0.12f, 0.55f), 1f); Ring(color, Mathf.Clamp01(value / 100f));
            float rim = size * 0.13f;
            DotAt(card, new Color(0.07f, 0.16f, 0.42f), x + rim, y + rim, size - 2f * rim);
            Label(card, $"{value:0}", Mathf.RoundToInt(size * 0.36f), TextAnchor.MiddleCenter, FontStyle.Bold, color, x + rim, y + size * 0.25f, size - 2f * rim, size * 0.5f);
        }

        void BuildReputation()
        {
            if (!IsMain) { BuildClubAlone(); return; }
            float rep = C.Reputation, w = PageWidth(false), left = Mathf.Min(640f, w * 0.38f);
            var b = C.EvaluateReputation(_sim.MainFacility);
            var board = Board(232f);
            var g = CardAt(board, "Gauge", 0f, left, 232f);
            Gauge(g, rep, Gold, 24f, 22f, 184f);
            Label(g, Club.ReputationTitle(rep), 34, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 232f, 30f, left - 252f, 46f);
            string arrow = b.target > rep + 0.5f ? "rising" : b.target < rep - 0.5f ? "falling" : "steady";
            Label(g, $"target {b.target:0} ({arrow})", 22, TextAnchor.MiddleLeft, FontStyle.Bold, arrow == "rising" ? Positive : arrow == "falling" ? Negative : ArcadeKit.OnBlue, 232f, 80f, left - 252f, 32f);
            Lines(g, $"Reputation moves {C.Settings.reputationDrift * 100f:0}% of the way to its target each day." + (_sim.Facilities.Count > 1 ? " All your clubs share it." : ""), 18, ArcadeKit.OnBlue, 232f, 120f, left - 252f, 94f);

            var e = C.EffectsFor(_sim.MainFacility?.Members ?? 0);
            float rw = w - left - 12f, half = (rw - 12f) * 0.5f;
            void Effect(int i, string icon, string value, string label)
            {
                var c = NumberTile(board, icon, value, label, Positive, left + 12f + (half + 12f) * (i % 2), half, 110f);
                c.anchoredPosition -= new Vector2(0f, 122f * (i / 2));
            }
            Effect(0, "members", $"+{(e.joinMultiplier - 1f) * 100f:0}%", "new members per day");
            Effect(1, "visitor", $"+{(e.visitorMultiplier - 1f) * 100f:0}%", "visitors");
            Effect(2, "money", $"+{(e.priceMultiplier - 1f) * 100f:0}%", "fair fee and visit price: you can ask for more");
            Effect(3, "coach", $"{C.MaxCandidateStars} / 5", "stars of coaches on the market, and better scouted players");

            Gap(4);
            Columns(Mathf.Floor(w * 0.54f), () => ReputationPoints(b, true, Mathf.Floor(w * 0.54f)), Rivals);
        }

        void Rivals() // PLAY-001
        {
            float w = PageWidth(false) - Mathf.Floor(PageWidth(false) * 0.54f) - 18f;
            int played = C.ManagerWins + C.ManagerLosses, open = Opponents.Unlocked(C.ManagerStars);
            Heading("YOUR OPPONENTS");
            Note(played == 0 ? "Your matches: none yet. In walk mode, PLAY a member (or say yes when one asks you)."
                : $"Your matches: {played} played, {C.ManagerWins} won, {C.ManagerLosses} lost.");
            for (int i = 0; i < Opponents.Count; i++)
            {
                bool known = i < open;
                var c = CardAt(Board(78f), "Opponent", 0f, w, 78f);
                IconAt(c, known ? "play_tt" : "lock", known ? Accent : new Color(1f, 1f, 1f, 0.35f), 18f, 15f, 46f);
                Label(c, Opponents.Name((OpponentKind)i), 22, TextAnchor.MiddleLeft, FontStyle.Bold, known ? Color.white : Muted, 82f, 8f, w - 82f - 130f, 30f);
                Lines(c, known ? Opponents.About((OpponentKind)i) : "Beat the one above first.", 18, ArcadeKit.OnBlue, 82f, 38f, w - 82f - 130f, 28f, TextAnchor.MiddleLeft);
                for (int k = 0; k < Opponents.MaxStars; k++) IconAt(c, "star", k < C.ManagerStars(i) ? Gold : new Color(1f, 1f, 1f, 0.18f), w - 122f + 36f * k, 22f, 32f);
            }
            Note("Win: 1 star. Win by 3 points or more: 2. Lose one point at most: 3.");
        }

        void ReputationPoints(ReputationBreakdown b, bool ours, float w)
        {
            var s = C.Settings;
            Heading("WHAT BUILDS IT");
            void Points(string icon, string label, float points, float max, string hint)
            {
                var c = CardAt(Board(78f), "Points", 0f, w, 78f);
                var col = points >= 0f ? Accent : Negative;
                IconAt(c, icon, col, 18f, 15f, 46f);
                Label(c, label, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 82f, 8f, 230f, 30f);
                BarAt(c, 320f, 15f, w - 320f - 110f, 18f, col, max > 0 ? Mathf.Abs(points) / max : 0f);
                Label(c, $"{(points >= 0 ? "+" : "")}{points:0.0}", 24, TextAnchor.MiddleRight, FontStyle.Bold, points >= 0 ? Color.white : Negative, w - 104f, 8f, 84f, 32f);
                Label(c, hint, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 82f, 40f, w - 102f, 26f);
            }
            Points("hall", "Hall level", b.hallLevel, s.pointsPerHallLevel * 5, $"{s.pointsPerHallLevel:0} per level");
            Points("members", "Club size", b.size, s.maxSizePoints, $"full at {s.membersForFullSize} members");
            Points(b.mood >= 0f ? "mood_good" : "mood_bad", "Member mood", b.mood, s.maxMoodPoints, "happy members talk; unhappy ones too (negative below 50)");
            Points("play_tt", ours ? "Squad skill" : "Team skill", b.squad, s.pointsPerSquadSkill * 100f, $"average of {(ours ? "your" : "its")} best {s.squadPlayersCounted} players");
            Points("coach", "Coaches", b.coaches, s.maxCoachPoints, $"{s.pointsPerCoachStar:0.#} per coach rating point");
            if (b.competition != 0f) Points("trophy", "League", b.competition, Mathf.Max(20f, b.competition), "your division and your last results");
            Points("warning", "Overcrowding", b.crowding, 35f, $"members above optimal beyond {s.reputationFreeOverflow * 100f:0}% give the club a bad name");
        }

        /// <summary>One club by itself: a visited one, or what one of our other clubs adds.</summary>
        void BuildClubAlone()
        {
            IEnumerable<Coach> coaches;
            if (_visit != null) coaches = life != null ? life.Guests?.Coaches : null;
            else { var here = new List<Coach>(); foreach (var c in C.Coaches) if (C.HallOf(c) == _hall.Id) here.Add(c); coaches = here; }
            var b = C.ReputationAlone(_hall, _team, coaches);
            float w = PageWidth(false);
            var g = CardAt(Board(208f), "Gauge", 0f, w, 208f);
            Gauge(g, b.target, Gold, 24f, 18f, 168f);
            Label(g, $"{HallTitle.ToUpperInvariant()} BY ITSELF", 22, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 220f, 22f, w - 250f, 32f);
            Label(g, Club.ReputationTitle(b.target), 34, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 220f, 58f, w - 250f, 46f);
            Lines(g, _visit != null ? "Worked out with the same rules as your own club's reputation."
                                    : $"What this club would be known for alone. Your clubs share one reputation: {C.Reputation:0} ({Club.ReputationTitle(C.Reputation)}).", 20, ArcadeKit.OnBlue, 220f, 110f, Mathf.Min(1100f, w - 250f), 72f);
            Gap(4);
            ReputationPoints(b, false, w);
        }

        // ------------------------------------------------------------------ Trends (HAP-003)

        void BuildTrends()
        {
            if (_visit != null) { BuildVisitTrends(); return; }
            var hall = _hall;
            var days = _sim.HistoryOf(hall).Days;
            if (days.Count == 0) { Hero("chart", "TRENDS", $"Charts of {hall.DisplayName} appear after the next day."); return; }
            var last = days[days.Count - 1];
            int joined = 0, left = 0;
            for (int i = Math.Max(0, days.Count - 7); i < days.Count; i++) { joined += days[i].Joined; left += days[i].Left; }

            var p = hall.DiagnoseMembers();
            bool fine = p.cause == HappinessCause.None; float w = PageWidth(false);
            var tip = CardAt(Board(84f), "Tip", 0f, w, 84f);
            IconAt(tip, fine ? "mood_good" : "warning", fine ? Positive : Warning, 20f, 16f, 50f);
            Lines(tip, fine ? "Nothing is holding member happiness back much right now." : $"Biggest drag on member happiness (−{p.impact:0}): {p.advice}.", 20, Color.white, 88f, 10f, w - 110f, 62f, TextAnchor.MiddleLeft, FontStyle.Bold);

            float maxRatio = 1f; // scale so overbooked days show above the optimal line (HAP-006)
            foreach (var d in days) if (d.Capacity > 0) maxRatio = Mathf.Max(maxRatio, d.Members / (float)d.Capacity);
            TrendCard("members", "MEMBERS", $"{last.Members}", Accent, $"optimal {last.Capacity} (line)", $"last 7 days <color=#{Hex(Positive)}>+{joined}</color> / <color=#{Hex(left > 0 ? Negative : Muted)}>-{left}</color>",
                days, d => d.Capacity > 0 ? d.Members / (float)d.Capacity / maxRatio : 0f, d => d.Members > d.Capacity ? Orange : d.Left > 0 ? Warning : Accent, 1f / maxRatio);
            TrendCard(last.MemberHappiness >= 70f ? "mood_good" : last.MemberHappiness >= 45f ? "mood_ok" : "mood_bad", "MEMBER HAPPINESS", $"{last.MemberHappiness:0}", HappinessColor(last.MemberHappiness), "below 50 members start leaving", null,
                days, d => d.MemberHappiness / 100f, d => HappinessColor(d.MemberHappiness), 0.5f);
            TrendCard("reputation", _sim.Facilities.Count > 1 ? "REPUTATION OF ALL YOUR CLUBS" : "REPUTATION", $"{last.Reputation:0}", Gold, Club.ReputationTitle(last.Reputation), null, days, d => d.Reputation / 100f, d => Gold, -1f);
        }

        /// <summary>Today's value large, and one bar per recorded day (oldest left), values 0–1, with an optional line.</summary>
        void TrendCard(string icon, string title, string value, Color color, string line1, string line2, IReadOnlyList<DayStats> days, Func<DayStats, float> of, Func<DayStats, Color> colour, float threshold)
        {
            const float h = 196f, left = 400f; float w = PageWidth(false);
            var c = CardAt(Board(h), "Trend", 0f, w, h);
            Label(c, title, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 24f, 12f, left - 30f, 30f);
            IconAt(c, icon, color, 24f, 52f, 64f);
            Label(c, value, 60, TextAnchor.MiddleLeft, FontStyle.Bold, color, 104f, 44f, left - 120f, 78f);
            Label(c, line1, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 24f, 126f, left - 40f, 26f);
            if (line2 != null) Label(c, line2, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 24f, 152f, left - 40f, 26f);
            var back = Skin(Img("Chart", c, new Color(0f, 0.03f, 0.12f, 0.35f)), "panel_fill", 0.6f); back.raycastTarget = false;
            Stretch(back.rectTransform, left, 22f, 20f, 16f);
            var chart = NewRect("Bars", back.transform); Stretch(chart, 10f, 8f, 10f, 8f);
            float slot = 1f / ClubHistory.MaxDays;
            for (int i = 0; i < days.Count; i++)
            {
                var bar = Img("Bar", chart, colour(days[i])); bar.raycastTarget = false;
                float x = (ClubHistory.MaxDays - days.Count + i) * slot; var rt = bar.rectTransform;
                rt.anchorMin = new Vector2(x + slot * 0.15f, 0f); rt.anchorMax = new Vector2(x + slot * 0.85f, Mathf.Max(0.02f, Mathf.Clamp01(of(days[i]))));
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            if (threshold >= 0f) Line(chart, threshold, new Color(1f, 0.4f, 0.38f, 0.8f));
        }

        void BuildVisitTrends()
        {
            float w = PageWidth(false), third = (w - 24f) / 3f;
            var b = Board(250f);
            void One(int i, string title, float value, Color color, string text, List<int> form = null)
            {
                var c = CardAt(b, "Now", (third + 12f) * i, third, 250f);
                Gauge(c, value, color, 24f, 24f, 170f);
                Lines(c, title, 24, Color.white, 214f, 40f, third - 234f, 62f, TextAnchor.UpperLeft, FontStyle.Bold);
                Lines(c, text, 20, ArcadeKit.OnBlue, 214f, 106f, third - 234f, 56f);
                if (form != null) FormDots(c, form, 214f, 170f, 22f);
            }
            One(0, "Members", _hall.Capacity > 0 ? 100f * _hall.Members / _hall.Capacity : 0f, Accent, $"{_hall.Members} of {_hall.Capacity}");
            One(1, "Member happiness", _hall.MemberHappiness, HappinessColor(_hall.MemberHappiness), "");
            if (_team != null)
            {
                var lg = _sim.League;
                One(2, "Team strength", lg.RivalStrength(_team), Gold, $"{League.Ordinal(lg.Position(_team.Id))} in the {lg.Settings.divisions[_team.Division].title} league", _team.Form);
            }
            Note("Day-by-day charts are kept for your own clubs only: they start on the day you buy one.");
        }
    }
}
