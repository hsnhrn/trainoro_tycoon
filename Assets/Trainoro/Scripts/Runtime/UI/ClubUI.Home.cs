using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022: the first page of CLUB: a picture of the team and six tiles that lead to the pages behind them.</summary>
    public partial class ClubUI
    {
        ClubPicture _homePicture;
        string _homeKey;

        void BuildHome()
        {
            float w = PageWidth(false), h = Mathf.Clamp(PageHeight, 600f, 900f);
            float banner = Mathf.Round(h * 0.42f), tileH = Mathf.Floor((h - banner - 8f - 12f) / 2f), tileW = Mathf.Floor((w - 24f) / 3f);

            var top = NewRect("Banner", _into);
            Size(top.gameObject, 0f, banner);
            float plate = Mathf.Min(600f, w * 0.34f);
            HomePlate(top, plate, banner);
            HomePhoto(top, plate + 12f, w - plate - 12f, banner);

            var grid = CardGrid(tileW, tileH);
            if (_visit != null) { VisitTiles(grid, tileW); return; }
            MatchTile(Tile(grid, ClubPage.League, "NEXT MATCH"), tileW);
            SquadTile(Tile(grid, ClubPage.Squad, IsMain || _team == null ? "SQUAD" : "TEAM"), tileW);
            MoneyTile(Tile(grid, ClubPage.Finance, _sim.Facilities.Count > 1 ? "MONEY OF ALL CLUBS" : "MONEY"), tileW, tileH);
            StaffTile(Tile(grid, ClubPages.Waits(ClubPage.HallStaff, _sim, _hall, _team) ? ClubPage.HallStaff : ClubPage.Coaches, "STAFF"), tileW);
            SponsorTile(Tile(grid, ClubPage.Sponsors, "SPONSORS"), tileW);
            FameTile(Tile(grid, ClubPage.Goals, "GOALS & TROPHIES"), tileW);
        }

        // ------------------------------------------------------------------ The picture and the club's name

        void HomePlate(RectTransform top, float w, float h)
        {
            var card = Card("ClubPlate", top, null);
            Place(card, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(w, h));
            var logo = EmblemArt.Logo(card, "Logo", default);
            logo.texture = _logo.texture;
            Place(logo.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20f, -18f), new Vector2(104f, 104f));
            string name = _visit != null ? _visit.Name : IsMain ? C.Name : _hall.DisplayName;
            Label(card, name, 34, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 140f, 20f, w - 160f, 50f);
            Label(card, _visit != null ? "You are visiting this club" : IsMain ? _sim.Facilities.Count > 1 ? "Your main club" : "Your club" : "One of your clubs", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 140f, 70f, w - 160f, 30f);

            float third = (w - 40f) / 3f, y = 134f;
            void Stat(int i, string icon, string value, string label, Color color)
            {
                float x = 20f + third * i;
                IconAt(card, icon, color, x, y + 6f, 32f);
                Label(card, value, 32, TextAnchor.MiddleLeft, FontStyle.Bold, color, x + 40f, y, third - 44f, 44f);
                Label(card, label, 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, y + 44f, third - 8f, 26f);
            }
            if (_visit == null) Stat(0, "reputation", $"{C.Reputation:0}", Club.ReputationTitle(C.Reputation), Gold);
            else Stat(0, "money", TrainingHallUI.MoneyText(_visit.Price), "Price", Gold);
            Stat(1, "members", $"{_hall.Members}", "Members", Color.white);
            Stat(2, _hall.MemberHappiness >= 70f ? "mood_good" : _hall.MemberHappiness >= 45f ? "mood_ok" : "mood_bad", $"{_hall.MemberHappiness:0}", "Happiness", HappinessColor(_hall.MemberHappiness));

            if (!IsMain) return;
            var row = Row("Buttons", card, 10f);
            Place((RectTransform)row.transform, Vector2.zero, Vector2.zero, new Vector2(20f, 22f), new Vector2(w - 40f, 52f));
            WideButton(row, "Rename", "rename", ButtonBlue, true, ShowRename);
            WideButton(row, "Logo & flag", "club", Accent, true, () => EmblemDesignerUI.Show(C, () => Toast("Your club has a new logo and flag"))); // CLUB-LOGO
        }

        void HomePhoto(RectTransform top, float x, float w, float h)
        {
            var frame = Img("PhotoFrame", top, ArcadeKit.Navy);
            Place(frame.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, 0f), new Vector2(w, h));
            bool ours = _visit == null;
            var d = ClubLifeDirector.Instance;
            bool people = (ours || _team != null) && d != null && d.CanMakePictures;
            if (people)
            {
                var cast = PictureCast.Home(_sim, IsMain || _team == null ? null : _team, ours);
                string key = d.PictureKitKey(cast.Team) + string.Join(",", cast.Actors.ConvertAll(a => a.Id)) + Mathf.RoundToInt(w / h * 50f);
                if (_homePicture == null || _homePicture.Lost || key != _homeKey)
                {
                    if (_homePicture != null) Destroy(_homePicture.gameObject);
                    _homeKey = key;
                    _homePicture = ClubPicture.Photo(cast, transform, w / h, 400, close: true);
                }
                people = _homePicture != null;
                if (people) Stretch(ArcadeKit.Photo(frame.transform, _homePicture.Picture).rectTransform);
            }
            if (!people)
            {
                var rays = Img("Rays", frame.transform, Color.white); rays.sprite = Frame("sunburst"); rays.raycastTarget = false; Stretch(rays.rectTransform);
                var logo = EmblemArt.Logo(frame.transform, "Logo", default); logo.texture = _logo.texture;
                Place(logo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(h * 0.8f, h * 0.8f));
            }
            var edge = Skin(Img("Edge", frame.transform, Color.white), "edge");
            edge.fillCenter = false; edge.raycastTarget = false; Stretch(edge.rectTransform, -3f, -3f, -3f, -3f);
        }

        // ------------------------------------------------------------------ Tiles

        RectTransform Tile(Transform grid, ClubPage page, string title)
        {
            var card = Card("Tile_" + page, grid, () => Go(page));
            IconAt(card, ClubPages.Icons[(int)page], Accent, 18f, 14f, 32f);
            Label(card, title, 21, TextAnchor.MiddleLeft, FontStyle.Bold, Accent, 58f, 14f, 330f, 32f);
            if (_visit == null && ClubPages.Waits(page, _sim, _hall, _team)) Dot(card).SetActive(true);
            return card;
        }

        static TMP_Text Foot(Transform card, string text, Color color, float w)
        {
            var t = SingleLine(Txt("Foot", card, 20, TextAnchor.MiddleLeft, FontStyle.Normal, color));
            t.text = text;
            Place(t.rectTransform, Vector2.zero, Vector2.zero, new Vector2(20f, 16f), new Vector2(w - 40f, 30f));
            return t;
        }

        void MatchTile(RectTransform card, float w)
        {
            var lg = _sim.League;
            if (!_sim.LeagueEnabled || !lg.Started) { Foot(card, "The club enters the Local league tomorrow.", Color.white, w); return; }
            int us = !IsMain && _team != null ? _team.Id : League.Us;
            var next = us == League.Us ? lg.NextOpponentPairing() : lg.NextPairing(us);
            if (!next.HasValue) { Foot(card, $"Season finished. The next season starts in {Math.Max(0, lg.SeasonEndDay - _sim.Day)} days.", Color.white, w); return; }
            bool home = next.Value.home == us;
            int them = home ? next.Value.away : next.Value.home;
            var opp = them == League.Us ? null : lg.Rival(them);
            float Strength(int id) => id == League.Us ? lg.OurStrength(C) : lg.RivalStrength(lg.Rival(id));
            void Logo(ClubEmblemDesign d, float x)
            {
                var l = EmblemArt.LogoSoon(card, "Logo", d);
                Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -54f), new Vector2(84f, 84f));
            }
            Logo(us == League.Us ? C.Emblem.Design : _sim.EmblemOf(_team), 20f);
            Logo(opp == null ? C.Emblem.Design : _sim.EmblemOf(opp), w - 104f);
            int days = Math.Max(0, lg.RoundDay(lg.RoundsPlayed) - _sim.Day);
            float a = Strength(us), b = Strength(them), mid = w - 232f;
            Label(card, days == 1 ? "tomorrow" : $"in {days} days", 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white, 116f, 52f, mid, 32f);
            Label(card, $"{(home ? "home vs" : "away at")} {(opp == null ? C.Name : opp.Name)}", 20, TextAnchor.MiddleCenter, FontStyle.Normal, ArcadeKit.OnBlue, 116f, 82f, mid, 28f);
            // Who is stronger: one bar, ours from the left.
            Label(card, $"{a:0}", 22, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 116f, 110f, 50f, 28f);
            Label(card, $"{b:0}", 22, TextAnchor.MiddleRight, FontStyle.Bold, Negative, 116f + mid - 50f, 110f, 50f, 28f);
            BarAt(card, 166f, 117f, mid - 100f, 14f, Gold, 0f).GetComponent<Image>().color = Negative;
            SetFill((RectTransform)card.GetChild(card.childCount - 1).GetChild(0), a / Mathf.Max(1f, a + b));
            if (lg.LiveDoneBy(us)) Foot(card, "Played: the result counts on the match day", Gold, w);
            else if (lg.CanPlayLive(_sim.Day, C, us))
            {
                var btn = Btn("Coach", card, lg.RunningMatchOf(us) != null ? "GO ON COACHING" : "COACH THE MATCH LIVE", 20, Accent, () => PlayLive(us), out var label, Sfx.UiConfirm);
                Place((RectTransform)btn.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(Mathf.Min(360f, w - 60f), 46f));
                IconOn(btn, label, "play_tt", 28f);
            }
            else Foot(card, a >= b ? "You are the favourites" : "You are the underdogs", a >= b ? Positive : Warning, w).alignment = Align(TextAnchor.MiddleCenter);
        }

        void Faces(RectTransform card, List<PictureActor> who, RivalClub team, int most = 3)
        {
            for (int i = 0; i < who.Count && i < most; i++) FaceAt(card, who[i], team, 20f + 86f * i, 52f, 78f, 84f);
        }

        void SquadTile(RectTransform card, float w)
        {
            var faces = new List<PictureActor>(); float sum = 0f; int n; RivalClub team = null;
            if (!IsMain && _team != null)
            {
                team = _team; n = _team.Players.Count;
                foreach (var p in _sim.League.LineupOf(_team)) faces.Add(new PictureActor { Id = p.Id, Name = p.Name, Wear = PictureWear.Ours });
                foreach (var p in _team.Players) sum += p.Skill;
            }
            else
            {
                n = C.Players.Count;
                foreach (var p in _sim.League.OurLineup(C)) faces.Add(Actor(p));
                foreach (var p in C.Players) sum += p.Skill;
            }
            Faces(card, faces, team);
            float x = 20f + 86f * Mathf.Min(3, faces.Count) + 10f;
            Label(card, n == 1 ? "1 player" : $"{n} players", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x, 56f, w - x - 16f, 32f);
            if (n > 0) Label(card, $"average skill {sum / n:0}", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, 90f, w - x - 16f, 28f);
            string say = null; Color col = Positive;
            if (team == null)
                foreach (var p in C.Players)
                {
                    if (p.QuitDay >= 0) { say = $"{p.Name} wants to leave!"; col = Negative; break; }
                    if (p.Morale < C.Settings.career.low) { say = $"{p.Name} is unhappy"; col = Negative; }
                    else if (say == null && p.Freshness < ClubPages.TiredBelow) { say = $"{p.Name} is tired"; col = Warning; }
                }
            if (n < _sim.League.Settings.teamSize) { say = "A team needs three players"; col = Warning; }
            if (say == null && team != null) say = $"{League.Ordinal(_sim.League.Position(team.Id))} in the {_sim.League.Settings.divisions[team.Division].title} league";
            Foot(card, say ?? "Everybody is fit and happy", col, w);
        }

        void MoneyTile(RectTransform card, float w, float h)
        {
            int net = _sim.RunningNet;
            Label(card, $"{Signed(net)} / day", 34, TextAnchor.MiddleLeft, FontStyle.Bold, net >= 0 ? Positive : Negative, 20f, 50f, w - 40f, 46f);
            var days = _sim.Ledger.Finance.Days;
            if (days.Count < 2) { Foot(card, "The chart starts with the next days", ArcadeKit.OnBlue, w); return; }
            var use = IsMain ? _sim.MoneyAdvice.List(_hall) : null; // ECO-010
            bool ready = use != null && use.Count > 0;
            if (ready) Label(card, $"You can afford: {use[0].Title}", 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 20f, 96f, w - 40f, 28f);
            var chart = NewRect("Chart", card);
            chart.anchorMin = Vector2.zero; chart.anchorMax = new Vector2(1f, 0f); chart.pivot = new Vector2(0.5f, 0f);
            chart.offsetMin = new Vector2(20f, 20f); chart.offsetMax = new Vector2(-20f, Mathf.Max(ready ? 40f : 60f, h - (ready ? 134f : 104f)));
            NetBars(chart, _sim.Ledger.Finance, days.Count);
        }

        void StaffTile(RectTransform card, float w)
        {
            var faces = new List<PictureActor>(); int coaches = 0, staff = 0;
            foreach (var c in C.Coaches) if (C.HallOf(c) == _hall.Id) { coaches++; faces.Add(new PictureActor { Id = c.Id, Name = c.Name, Wear = PictureWear.Coach, Coach = c.Role, CoachFace = c.Face }); }
            if (faces.Count > 2) faces.RemoveRange(2, faces.Count - 2);
            foreach (var s in C.Staff.All) if (s.HallId == _hall.Id) { staff++; if (!faces.Exists(f => f.Wear == PictureWear.Staff && f.Job == s.Job)) faces.Add(new PictureActor { Id = s.Id, Name = s.Name, Wear = PictureWear.Staff, Job = s.Job }); }
            Faces(card, faces, null);
            float x = 20f + 86f * Mathf.Min(3, faces.Count) + 10f;
            Label(card, $"{coaches} of {C.CoachSlots(_hall.Level)} coaches", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x, 56f, w - x - 16f, 32f);
            Label(card, $"{staff} hall staff", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, 90f, w - x - 16f, 28f);
            var job = ClubPages.OpenJob(_sim, _hall);
            Foot(card, job.HasValue ? $"Nobody does this job: {Loc.T(C.StaffJobRules(job.Value).title)}" : $"wages ${C.WagesIn(_hall.Id, IsMain):N0}/day", job.HasValue ? Warning : ArcadeKit.OnBlue, w);
        }

        void SponsorTile(RectTransform card, float w)
        {
            var names = new List<string>(); int pay, offers = 0; bool shirtsOnly = false;
            if (!IsMain && _team != null)
            {
                pay = 0;
                foreach (var s in C.Sponsors.SponsorsOf(_team.Id)) { names.Add(s.Name); pay += C.Sponsors.PayFor(s.Category, _team.Division); }
                if (names.Count == 0) // a club in another division: the market knows no contracts, only the names on its shirts
                {
                    foreach (var n in C.Sponsors.ShirtNames(_team.Id, _sim.League)) if (n != null && !names.Contains(n)) names.Add(n);
                    shirtsOnly = names.Count > 0;
                }
            }
            else
            {
                pay = C.Sponsors.DailyIncome;
                foreach (var s in C.Sponsors.Active) names.Add(s.Name);
                foreach (var o in C.Sponsors.Offers) if (!o.Quiet) offers++;
            }
            float half = (w - 52f) / 2f;
            for (int i = 0; i < names.Count && i < 4; i++) // name plates, as on the boards
            {
                var p = Skin(Img("Plate", card, Color.white), "button"); p.raycastTarget = false;
                Place(p.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20f + (half + 12f) * (i % 2), -54f - 46f * (i / 2)), new Vector2(half, 40f));
                var t = SingleLine(Txt("Name", p.transform, 20, TextAnchor.MiddleCenter, FontStyle.Bold, ArcadeKit.Navy), 0.5f);
                t.text = i == 3 && names.Count > 4 ? $"+{names.Count - 3}" : names[i]; Stretch(t.rectTransform, 8f, 0f, 8f, 0f);
            }
            if (names.Count == 0) Label(card, "No sponsors yet", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 20f, 60f, w - 40f, 34f);
            Foot(card, offers > 0 ? offers == 1 ? "1 new offer" : $"{offers} new offers" : shirtsOnly ? "On the team's shirts" : $"${pay:N0}/day", offers > 0 ? Gold : Positive, w);
        }

        void FameTile(RectTransform card, float w)
        {
            IconAt(card, "trophy", Gold, 20f, 58f, 68f);
            Label(card, $"{H.Trophies.Count}", 48, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 98f, 60f, 92f, 62f);
            string title = null, status = null; float share = 0f;
            var g = _sim.CurrentGoal;
            if (g != null) { title = g.Title; status = g.Status(_sim); share = g.Progress(_sim); }
            else foreach (var a in H.Ambitions) if (a != null && (title == null || a.Progress > share)) { title = a.Title; status = a.Status; share = a.Progress; }
            if (title == null) return;
            var t = Label(card, title, 21, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 196f, 52f, w - 214f, 56f);
            t.textWrappingMode = TextWrappingModes.Normal;
            BarAt(card, 196f, 114f, w - 216f, 16f, Accent, share);
            Label(card, status, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 196f, 134f, w - 214f, 26f);
        }

        // ------------------------------------------------------------------ A visited club

        void VisitTiles(Transform grid, float w)
        {
            var people = life != null ? life.Guests : null;
            void Say(ClubPage page, string title, string big, string small)
            {
                var card = Tile(grid, page, title);
                Label(card, big, 32, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 20f, 58f, w - 40f, 44f);
                Label(card, small, 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 20f, 102f, w - 40f, 30f);
            }
            var lg = _sim.League;
            if (_team != null)
            {
                Say(ClubPage.League, "LEAGUE", $"{League.Ordinal(lg.Position(_team.Id))} place", $"{lg.Settings.divisions[_team.Division].title} league");
                var card = Tile(grid, ClubPage.Squad, "TEAM");
                var faces = lg.LineupOf(_team).ConvertAll(p => new PictureActor { Id = p.Id, Name = p.Name, Wear = PictureWear.Theirs });
                Faces(card, faces, _team);
                float x = 30f + 86f * Mathf.Min(3, faces.Count);
                Label(card, $"{_team.Players.Count} players", 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, x, 56f, w - x - 16f, 32f);
                Label(card, $"strength {lg.RivalStrength(_team):0}", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, x, 90f, w - x - 16f, 28f);
            }
            Say(ClubPage.Finance, "MONEY", $"{Signed(_hall.MemberIncomePerDay)} / day", "fees of its members");
            if (people != null) Say(ClubPage.Coaches, "STAFF", $"{people.Coaches.Count} coaches", $"{people.Staff.Count} hall staff");
            Say(ClubPage.Reputation, "REPUTATION", $"{_hall.Members} of {_hall.Capacity} members", "What this club is known for");
            Say(ClubPage.Trends, "THIS CLUB NOW", $"happiness {_hall.MemberHappiness:0}", "Members and team");
        }
    }
}
