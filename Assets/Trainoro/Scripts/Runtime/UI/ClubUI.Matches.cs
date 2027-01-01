using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022 step 3: CLUB → MATCHES: the next match with both teams, the table with its zones, results, and the other clubs.</summary>
    public partial class ClubUI
    {
        static readonly Color Silver = new Color(0.82f, 0.85f, 0.90f), Bronze = new Color(0.86f, 0.54f, 0.30f);

        void BuildLeague()
        {
            var lg = _sim.League;
            if (!_sim.LeagueEnabled || !lg.Started) { Hero("calendar", "LEAGUE", "The club enters the Local league tomorrow."); return; }
            if (NoTeam("LEAGUE")) return;
            DivisionButtons();
            if (_division >= 0 && _division != FocusDivision)
            {
                Heading($"{lg.Settings.divisions[_division].title.ToUpperInvariant()} LEAGUE  ·  season {lg.Season}");
                WhatWaits(_division); // MATCH-007
                NextMatches(_division);
                DivisionTable(_division);
                return;
            }
            int us = FocusId;
            MatchBoard(us);
            if (us == League.Us) { if (lg.NextOpponentPairing().HasValue) TacticRow(lg, League.Us); }
            else TeamMatch(_team);
            if (us != League.Us) NextMatches(FocusDivision);
            Gap(6);
            Columns(Mathf.Floor(PageWidth(false) * 0.62f), () => DivisionTable(FocusDivision), () => LeagueSide(us));
            if (IsMain && _team != null) // the main club can be a bought one, with its own team too
            {
                Gap(8);
                Heading($"{_team.Name}, the bought team of this hall: {League.Ordinal(lg.Position(_team.Id))} in the {lg.Settings.divisions[_team.Division].title} league.");
                TeamMatch(_team);
            }
        }

        /// <summary>Our three, the match, their three.</summary>
        void MatchBoard(int us)
        {
            var lg = _sim.League;
            var next = us == League.Us ? lg.NextOpponentPairing() : lg.NextPairing(us);
            if (!next.HasValue)
            {
                Hero("calendar", "SEASON FINISHED", $"The next season starts in {Days(Math.Max(0, lg.SeasonEndDay - _sim.Day))}.");
                return;
            }
            bool home = next.Value.home == us;
            int them = home ? next.Value.away : next.Value.home;
            const float h = 276f; float w = PageWidth(false), side = Mathf.Min(500f, w * 0.27f), mid = w - 2f * side - 24f;
            var b = Board(h);
            TeamCard(CardAt(b, "Us", 0f, side, h), us, side, us == League.Us && IsMain ? "YOUR LINE-UP" : "LINE-UP");
            TeamCard(CardAt(b, "Them", side + mid + 24f, side, h), them, side, "THEY PLAY", true);

            var c = CardAt(b, "Match", side + 12f, mid, h);
            float Strength(int id) => id == League.Us ? lg.OurStrength(C) : lg.RivalStrength(lg.Rival(id));
            float a = Strength(us), t = Strength(them), logo = 104f, x = logo + 44f, iw = mid - 2f * x;
            LogoAt(c, EmblemOf(us), 24f, 22f, logo); LogoAt(c, EmblemOf(them), mid - 24f - logo, 22f, logo);
            int days = Math.Max(0, lg.RoundDay(lg.RoundsPlayed) - _sim.Day);
            Label(c, $"round {Math.Min(lg.RoundsPlayed + 1, lg.Rounds)} of {lg.Rounds}", 20, TextAnchor.MiddleCenter, FontStyle.Normal, ArcadeKit.OnBlue, x, 14f, iw, 26f);
            Label(c, days == 0 ? "TODAY" : days == 1 ? "tomorrow" : $"in {days} days", 36, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white, x, 40f, iw, 48f);
            Label(c, home ? "at home" : "away", 22, TextAnchor.MiddleCenter, FontStyle.Bold, Accent, x, 88f, iw, 30f);
            float nw = mid * 0.5f - 30f;
            Label(c, ClubName(us), 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 24f, 130f, nw, 32f);
            Label(c, ClubName(them), 22, TextAnchor.MiddleRight, FontStyle.Bold, Color.white, mid - 24f - nw, 130f, nw, 32f);
            Label(c, $"{a:0}", 28, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 24f, 164f, 60f, 36f);
            Label(c, $"{t:0}", 28, TextAnchor.MiddleRight, FontStyle.Bold, Negative, mid - 84f, 164f, 60f, 36f);
            var bar = BarAt(c, 88f, 173f, mid - 176f, 18f, Gold, a / Mathf.Max(1f, a + t)); bar.GetComponent<Image>().color = Negative;
            bool mine = us == League.Us || _team.OwnedByUs;
            string say = a >= t ? "favourites" : "underdogs";
            Label(c, mine ? a >= t ? "You are the favourites" : "You are the underdogs" : say, 20, TextAnchor.MiddleLeft, FontStyle.Bold, a >= t ? Positive : Warning, 24f, 204f, nw, 28f);
            if (mine) Label(c, $"win bonus ${lg.Settings.divisions[us == League.Us ? lg.Division : _team.Division].winBonus:N0}", 20, TextAnchor.MiddleRight, FontStyle.Bold, Gold, mid - 24f - nw, 204f, nw, 28f);
            if (us != League.Us || them == League.Us) return;
            string record = _sim.Stories.RecordText(them); bool arch = them == lg.ArchRivalId; // STORY-001
            if (arch) Label(c, "Your arch-rivals", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 24f, 232f, nw, 28f);
            if (arch || record.Length > 0) Label(c, record.Length > 0 ? record : "never met before", 18, arch ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, arch ? mid - 24f - nw : 24f, 232f, arch ? nw : mid - 48f, 28f);
        }

        /// <summary>The three who play: portraits with their skill, for opponents their style.</summary>
        void TeamCard(RectTransform card, int clubId, float w, string title, bool styles = false)
        {
            var lg = _sim.League; var r = clubId == League.Us ? null : lg.Rival(clubId);
            Label(card, title, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 18f, 12f, w - 36f, 28f);
            var all = new List<(PictureActor who, string name, float skill, int id)>();
            if (r == null) foreach (var p in lg.OurLineup(C)) all.Add((Actor(p), p.Name, p.Skill, p.ProfileId));
            else foreach (var p in lg.LineupOf(r)) all.Add((Actor(p, r), p.Name, p.Skill, p.ProfileId));
            int n = lg.Settings.teamSize; float step = (w - 24f) / n, fw = Mathf.Min(step - 12f, 128f);
            for (int i = 0; i < n; i++)
            {
                float x = 12f + step * i + (step - fw) * 0.5f;
                if (i >= all.Count) { IconAt(card, "members", new Color(1f, 1f, 1f, 0.25f), x + 12f, 66f, fw - 24f); continue; }
                FaceAt(card, all[i].who, r, x, 46f, fw, fw * 1.05f);
                Lines(card, all[i].name, 18, Color.white, 14f + step * i, 184f, step - 4f, 26f, TextAnchor.MiddleCenter, FontStyle.Bold);
                Label(card, $"{all[i].skill:0}", 24, TextAnchor.MiddleCenter, FontStyle.Bold, Gold, 14f + step * i, 206f, step - 4f, 28f);
                if (styles) Label(card, MatchTactics.StyleNames[(int)MatchTactics.StyleOf(all[i].id)], 18, TextAnchor.MiddleCenter, FontStyle.Normal, ArcadeKit.OnBlue, 14f + step * i, 234f, step - 4f, 26f);
            }
            if (r == null && all.Count < n) Lines(card, $"sign {n - all.Count} more player(s): empty places lose their games", 18, Negative, 18f, 230f, w - 36f, 40f, TextAnchor.MiddleLeft, FontStyle.Bold);
            else if (!styles) Label(card, r == null ? $"match bonus +{lg.OurBonus(C):0} from your best performance coach" : $"coaches' match bonus +{lg.RivalBonus(r):0}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 18f, 236f, w - 36f, 26f);
        }

        /// <summary>The table: green stripe = goes up, red = goes down; a tap on a club opens its page.</summary>
        void DivisionTable(int division)
        {
            var lg = _sim.League;
            var head = NewRow(30f); head.padding = new RectOffset(18, 10, 0, 0);
            void H(string text, float w, TextAnchor at = TextAnchor.MiddleCenter) => Cell(head, text, w, 18, FontStyle.Bold, Muted, at);
            H("#", 36); H("", 38);
            var club = Cell(head, "Club", 200, 18, FontStyle.Bold, Muted).GetComponent<LayoutElement>(); club.flexibleWidth = 1f;
            H("P", 40); H("W", 40); H("L", 40); H("Games", 84); H("Pts", 56); H("Form", 112); H("Strength", 92);
            var sorted = lg.Sorted(division);
            for (int i = 0; i < sorted.Count; i++)
            {
                var st = sorted[i]; int id = st.ClubId;
                bool us = id == League.Us, focus = id == FocusId;
                var r = us ? null : lg.Rival(id);
                var row = NewRow(46f); row.padding = new RectOffset(18, 10, 0, 0);
                var back = Skin(row.gameObject.AddComponent<Image>(), "panel_fill", 0.6f);
                back.color = focus ? new Color(1f, 0.58f, 0.15f, 0.34f) : new Color(1f, 1f, 1f, i % 2 == 0 ? 0.08f : 0.04f);
                if (!us)
                {
                    var b = row.gameObject.AddComponent<Button>(); b.targetGraphic = back; row.gameObject.AddComponent<PressSink>();
                    b.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); int shown = _division; Go(ClubPage.Clubs); _division = shown; _clubPage = id; });
                }
                bool up = i < 2, down = i >= sorted.Count - 2;
                if (up || down)
                {
                    var zone = Img("Zone", row.transform, up ? Positive : Negative); zone.raycastTarget = false;
                    zone.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    var z = zone.rectTransform; z.anchorMin = new Vector2(0f, 0f); z.anchorMax = new Vector2(0f, 1f); z.offsetMin = new Vector2(2f, 5f); z.offsetMax = new Vector2(9f, -5f);
                }
                Cell(row, $"{i + 1}", 36, 20, FontStyle.Bold, up ? Positive : down ? Negative : Color.white, TextAnchor.MiddleCenter);
                Size(EmblemArt.LogoSoon(row.transform, "Logo", us ? C.Emblem.Design : _sim.EmblemOf(r)).gameObject, 38, 38); // CLUB-LOGO
                string tag = focus ? "" : us ? $"  <size=18><color=#{Hex(Accent)}>your squad</color></size>" : r.OwnedByUs ? $"  <size=18><color=#{Hex(Accent)}>yours</color></size>" : "";
                var name = SingleLine(Cell(row, (us ? C.Name : r.Name) + tag, 200, 20, focus ? FontStyle.Bold : FontStyle.Normal, Color.white)).GetComponent<LayoutElement>(); name.flexibleWidth = 1f;
                void N(string text, float w, bool bold = false) => Cell(row, text, w, 20, bold ? FontStyle.Bold : FontStyle.Normal, bold ? Gold : Color.white, TextAnchor.MiddleCenter);
                N($"{st.Played}", 40); N($"{st.Won}", 40); N($"{st.Lost}", 40); N($"{st.GamesFor}–{st.GamesAgainst}", 84); N($"{st.Points}", 56, true);
                var dots = NewRect("Form", row.transform); Size(dots.gameObject, 112f, 18f);
                FormDots(dots, us ? lg.OurForm : r.Form, 2f, 14f);
                N($"{(us ? lg.OurStrength(C) : lg.RivalStrength(r)):0}", 92);
            }
            Note($"<color=#{Hex(Positive)}>●</color> top 2 go up   <color=#{Hex(Negative)}>●</color> bottom 2 go down   ·   season {lg.Season}");
        }

        /// <summary>Beside the table: last results, prizes, tournaments.</summary>
        void LeagueSide(int us)
        {
            var lg = _sim.League; var div = lg.Settings.divisions[FocusDivision];
            float w = PageWidth(false) - Mathf.Floor(PageWidth(false) * 0.62f) - 18f;
            var mine = new List<MatchResult>();
            foreach (var m in lg.Results) if (m.Involves(us)) mine.Add(m);
            if (mine.Count > 0)
            {
                int n = Math.Min(5, mine.Count);
                var c = CardAt(Board(56f + 42f * n), "Results", 0f, w, 56f + 42f * n);
                Label(c, "LAST RESULTS", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 18f, 10f, w - 36f, 28f);
                for (int i = 0; i < n; i++)
                {
                    var m = mine[mine.Count - 1 - i]; bool home = m.HomeId == us; float y = 42f + 42f * i;
                    int a = home ? m.HomeGames : m.AwayGames, b = home ? m.AwayGames : m.HomeGames, other = home ? m.AwayId : m.HomeId;
                    DotAt(c, a > b ? Positive : Negative, 20f, y + 9f, 18f);
                    Label(c, $"{a}–{b}", 22, TextAnchor.MiddleLeft, FontStyle.Bold, a > b ? Positive : Negative, 50f, y, 70f, 36f);
                    LogoAt(c, EmblemOf(other), 122f, y, 36f);
                    Label(c, ClubName(other), 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white, 168f, y, w - 168f - 90f, 36f);
                    Label(c, home ? "at home" : "away", 18, TextAnchor.MiddleRight, FontStyle.Normal, ArcadeKit.OnBlue, w - 100f, y, 82f, 36f);
                }
            }
            if (us != League.Us) // what the team has done against the main squad
            {
                int won = 0, lost = 0;
                foreach (var m in lg.Results) if (m.Involves(League.Us) && m.Involves(us)) { if (m.Won(League.Us)) won++; else lost++; }
                if (won + lost > 0) Note($"Against your squad this season: you won {won}, lost {lost}.");
            }
            var p = CardAt(Board(124f), "Prizes", 0f, w, 124f);
            Label(p, "SEASON PRIZES", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 18f, 10f, w - 36f, 28f);
            for (int i = 0; i < 3; i++)
            {
                float step = (w - 30f) / 3f, x = 18f + step * i;
                IconAt(p, "trophy", i == 0 ? Gold : i == 1 ? Silver : Bronze, x, 50f, 50f);
                Label(p, $"${div.prizes[i]:N0}", 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x + 58f, 56f, step - 62f, 36f);
            }
            if (!IsMain) return;
            var tr = lg.LastTournament;
            int every = Math.Max(1, lg.Settings.tournamentEveryDays);
            int nextT = every - (((_sim.Day - lg.Settings.tournamentOffsetDays) % every) + every) % every;
            EventCard(w, "TOURNAMENT", $"in {Days(nextT)}", $"prize ${div.tournamentPrize:N0}", $"your best {lg.Settings.tournamentEntriesPerClub} players enter",
                tr != null ? $"last winner: {tr.WinnerName}{(tr.WinnerClubId == League.Us ? " (yours!)" : "")}" : null);
            if (!C.HostsGrandMasters) return; // REGION-001
            int gm = lg.GrandMastersDay; var g = lg.LastGrandMasters;
            EventCard(w, "GRAND MASTERS", gm > _sim.Day ? $"in {Days(gm - _sim.Day)}" : "next season", $"prize ${lg.Settings.grandMastersPrize:N0}", $"the world's best {lg.Settings.grandMastersPlayers} play at Crown Bay, once a season",
                g != null ? $"last winner: {g.WinnerName}{(g.WinnerClubId == League.Us ? " (yours!)" : "")}" : null);
        }

        void EventCard(float w, string title, string when, string prize, string about, string last)
        {
            float h = last != null ? 150f : 124f;
            var c = CardAt(Board(h), "Event", 0f, w, h);
            IconAt(c, "medal", Gold, 20f, 24f, 76f);
            Label(c, title, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 116f, 10f, w * 0.5f, 28f);
            Label(c, when, 26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 116f, 38f, w * 0.5f - 60f, 36f);
            Label(c, prize, 24, TextAnchor.MiddleRight, FontStyle.Bold, Gold, w * 0.5f, 38f, w * 0.5f - 20f, 36f);
            Label(c, about, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 116f, 78f, w - 136f, 26f);
            if (last != null) Label(c, last, 18, TextAnchor.MiddleLeft, FontStyle.Bold, ArcadeKit.OnBlue, 116f, 106f, w - 136f, 26f);
        }

        // ------------------------------------------------------------------ The other clubs (DR-035)

        void BuildClubs()
        {
            var lg = _sim.League;
            if (!_sim.LeagueEnabled || !lg.Started) { Hero("club", "CLUBS", "Rival clubs appear when the league starts."); return; }
            int ourCoaching = 0;
            foreach (var c in C.Coaches) if (IsMain ? C.TrainsSquad(c) : c.Role == CoachRole.Performance && C.HallOf(c) == _hall?.Id) ourCoaching += c.Wage;
            DivisionButtons();
            int division = _division < 0 ? FocusDivision : _division;
            Note($"Tap a club for its squad and sponsors  ·  your performance coaching ${ourCoaching:N0}/day");
            _cardWidth = FitWidth(PageWidth(false), 440f);
            var grid = CardGrid(_cardWidth, 212f);
            foreach (var st in lg.Sorted(division))
            {
                if (st.ClubId == League.Us || st.ClubId == FocusId) continue; // the others
                var r = lg.Rival(st.ClubId); int id = r.Id, sponsors = 0;
                foreach (var _ in C.Sponsors.SponsorsOf(r.Id)) sponsors++;
                var card = Card("Club", grid, () => { _clubPage = id; _scrolledTab = (ClubPage)(-1); _dirty = true; });
                LogoAt(card, _sim.EmblemOf(r), 18f, 18f, 104f);
                float x = 140f, w = _cardWidth - x - 20f;
                Label(card, r.Name, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x, 14f, w, 34f);
                Label(card, $"{League.Ordinal(lg.Position(r.Id))} place", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, x, 48f, w * 0.5f, 28f);
                FormDots(card, r.Form, x + w - 116f, 53f);
                float s = lg.RivalStrength(r);
                IconAt(card, "play_tt", Accent, x, 82f, 28f); BarAt(card, x + 38f, 89f, w - 84f, 14f, Accent, s / 100f);
                Label(card, $"{s:0}", 22, TextAnchor.MiddleRight, FontStyle.Bold, Color.white, x + w - 42f, 80f, 42f, 32f);
                Label(card, $"{sponsors} sponsor{(sponsors == 1 ? "" : "s")}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, 116f, w, 26f);
                Label(card, $"coaching ${r.CoachBudget}/day", 18, TextAnchor.MiddleLeft, FontStyle.Normal, r.CoachBudget > ourCoaching ? Warning : ArcadeKit.OnBlue, 20f, 160f, _cardWidth * 0.5f, 30f);
                if (r.OwnedByUs) Badge(card, "yours", Accent, 24f, 122f, 92f);
                if (CanShowOnMap(r)) CardButton(card, "Map", "region", ButtonDark, true, () => region.Open(r.MapId), _cardWidth - 166f, 150f);
            }
        }

        /// <summary>REGION-001: the club can be shown on the region map (visit or buy it there).</summary>
        bool CanShowOnMap(RivalClub r) => region != null && _visit == null && !string.IsNullOrEmpty(r.MapId);

        void BuildClubPage(int rivalId)
        {
            var lg = _sim.League;
            var r = lg.Rival(rivalId);
            if (r == null) { _clubPage = -1; BuildClubs(); return; }
            var top = NewRow(50f);
            WithIcon(SmallButton(top, "All clubs", 200, ButtonDark, true, () => { _clubPage = -1; _scrolledTab = (ClubPage)(-1); _dirty = true; }, Sfx.UiBack), "back");
            Flex(top);
            if (CanShowOnMap(r)) WithIcon(SmallButton(top, "Map", 160, ButtonDark, true, () => region.Open(r.MapId)), "region");
            ClubBanner(r);
            Heading("SQUAD");
            TeamPlayers(r);
            if (r.OwnedByUs) SendPlayers(r);
            Gap(6);
            Heading("SPONSORS");
            SponsorPlates(r);
            Note("Sponsors follow results: beat this club and some of its sponsors may come to you; lose to it and yours may go there.");
        }

        void ClubBanner(RivalClub r)
        {
            var lg = _sim.League; float w = PageWidth(false), s = lg.RivalStrength(r), ours = lg.OurStrength(C);
            var c = CardAt(Board(190f), "Banner", 0f, w, 190f);
            LogoAt(c, _sim.EmblemOf(r), 26f, 20f, 142f);
            float x = 196f, half = (w - x) * 0.5f;
            Label(c, r.Name, 36, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x, 16f, half, 50f);
            Label(c, $"{League.Ordinal(lg.Position(r.Id))} in the {lg.Settings.divisions[r.Division].title} league", 22, TextAnchor.MiddleLeft, FontStyle.Normal, Gold, x, 66f, half, 32f);
            FormDots(c, r.Form, x, 112f, 24f);
            Label(c, $"coach budget ${r.CoachBudget}/day (match bonus +{lg.RivalBonus(r):0})", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, 146f, half, 28f);
            float rx = x + half + 10f, rw = half - 40f;
            Label(c, "strength", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, rx, 20f, rw, 28f);
            LogoAt(c, _sim.EmblemOf(r), rx, 52f, 38f); BarAt(c, rx + 50f, 62f, rw - 110f, 18f, Accent, s / 100f); Label(c, $"{s:0}", 24, TextAnchor.MiddleRight, FontStyle.Bold, Color.white, rx + rw - 52f, 54f, 52f, 34f);
            LogoAt(c, C.Emblem.Design, rx, 98f, 38f); BarAt(c, rx + 50f, 108f, rw - 110f, 18f, Gold, ours / 100f); Label(c, $"{ours:0}", 24, TextAnchor.MiddleRight, FontStyle.Bold, Gold, rx + rw - 52f, 100f, 52f, 34f);
            int won = 0, lost = 0;
            foreach (var m in lg.Results) if (m.Involves(League.Us) && m.Involves(r.Id)) { if (m.Won(League.Us)) won++; else lost++; }
            if (won + lost > 0) Label(c, $"Against your squad this season: you won {won}, lost {lost}.", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, rx, 146f, rw, 28f);
        }

        /// <summary>The companies behind another club, as name plates.</summary>
        void SponsorPlates(RivalClub r)
        {
            Transform grid = null; float w = FitWidth(PageWidth(false), 340f);
            foreach (var s in C.Sponsors.SponsorsOf(r.Id))
            {
                if (grid == null) grid = CardGrid(w, 128f);
                var card = Card("Sponsor", grid, null);
                Plate(card, s.Name, 16f, 14f, w - 32f, 56f);
                Label(card, C.Sponsors.CategoryName(s.Category), 20, TextAnchor.MiddleLeft, FontStyle.Bold, CategoryColour(s.Category), 20f, 78f, w * 0.5f - 20f, 32f);
                Label(card, $"${C.Sponsors.PayFor(s.Category, r.Division):N0}/day", 20, TextAnchor.MiddleRight, FontStyle.Bold, Color.white, w * 0.5f, 78f, w * 0.5f - 20f, 32f);
            }
            if (grid == null) Note("No sponsors.");
        }
    }
}
