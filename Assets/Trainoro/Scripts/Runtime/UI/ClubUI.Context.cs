using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// UI-014: every tab of the CLUB window is about one club: the one on screen (also a visited computer club, to look at
    /// only), or another of ours picked with the arrows. The main club has the squad; a bought club has its own league team.
    /// </summary>
    public partial class ClubUI
    {
        FacilityState _hall;   // the club the window is about (null while a visited club is still loading)
        MapClub _visit;        // set while visiting: nothing can be hired, sold or changed
        RivalClub _team;       // the hall's own league team (null: none)
        string _picked, _shownId;
        UnityEngine.UI.RawImage _logo;
        GameObject _prev, _next, _renameButton, _logoButton;

        bool IsMain => _visit == null && _hall != null && _hall == _sim.MainFacility;
        /// <summary>League id the League and Clubs tabs are about.</summary>
        int FocusId => !IsMain && _team != null ? _team.Id : League.Us;
        int FocusDivision => !IsMain && _team != null ? _team.Division : _sim.League.Division;
        string HallTitle => _visit != null ? _visit.Name : _hall != null ? _hall.DisplayName : C.Name;

        /// <summary>Another club came on screen (hall button, visit, purchase): the window follows it.</summary>
        void FollowShownHall()
        {
            string id = _hud != null ? _hud.ShownHall?.Id : null;
            if (_shownId == id) return;
            _shownId = id;
            Pick(null);
        }

        void Pick(string hallId)
        {
            _picked = hallId;
            _clubPage = -1; _division = -1; _programFor = NoPicker;
            _scrolledTab = (Tab)(-1); // from the top
            _dirty = true;
        }

        void ResolveClub()
        {
            var shown = _hud != null ? _hud.ShownHall : null;
            _visit = GameBootstrap.Visiting && region != null ? region.Visited : null;
            if (_visit != null)
            {
                _hall = shown != null && shown.Id == GameBootstrap.VisitId(_visit) ? shown : null;
                _team = _visit.Team;
                return;
            }
            if (_picked != null && _sim.TryGetFacility(_picked, out var f)) _hall = f;
            else _hall = shown != null && _sim.TryGetFacility(shown.Id, out var g) ? g : _sim.MainFacility;
            _team = _sim.LeagueEnabled ? _sim.MapClubOf(_hall)?.Team : null;
        }

        /// <summary>The arrows: the previous / next of our clubs.</summary>
        void Step(int by)
        {
            int n = _sim.Facilities.Count, at = 0;
            if (n < 2) return;
            for (int i = 0; i < n; i++) if (_sim.Facilities[i] == _hall) at = i;
            Pick(_sim.Facilities[(at + by + n) % n].Id);
        }

        void RefreshClubHeader()
        {
            bool several = _visit == null && _sim.Facilities.Count > 1;
            if (_prev.activeSelf != several) { _prev.SetActive(several); _next.SetActive(several); }
            if (_renameButton.activeSelf != IsMain) _renameButton.SetActive(IsMain);
            _logo.texture = EmblemArt.Get(_visit != null ? _sim.EmblemOf(_visit) : IsMain || _team == null ? C.Emblem.Design : _sim.EmblemOf(_team), true);
            if (_logoButton.activeSelf != IsMain) _logoButton.SetActive(IsMain); // CLUB-LOGO
        }

        string SubtitleText()
        {
            int money = _sim.Ledger.Money;
            string cash = $"<color=#{Hex(money < 0 ? Negative : Gold)}>{TrainingHallUI.MoneyText(money)}</color>";
            string sep = "   ·   ";
            if (_visit != null)
                return $"<color=#FFFFFF><b>{_visit.Name}</b></color>{sep}visiting, run by the computer{sep}price {TrainingHallUI.MoneyText(_visit.Price)}{sep}you have {cash}";
            if (_hall == null) return cash;
            string name = _hall.DisplayName == C.Name || _sim.Facilities.Count < 2 ? C.Name : _hall.DisplayName;
            return $"<color=#FFFFFF><b>{name}</b></color>{(_sim.Facilities.Count < 2 ? "" : IsMain ? sep + "main club" : sep + "your club")}{sep}{_hall.Members} members{sep}" +
                   $"reputation <color=#{Hex(Gold)}>{C.Reputation:0}</color>{sep}wages ${C.WagesIn(_hall.Id, IsMain):N0}/day{sep}{cash}";
        }

        // ------------------------------------------------------------------ Halls without a team

        /// <summary>True (with a note and a way to the main club) when this hall has no team of its own.</summary>
        bool NoTeam(string title)
        {
            if (IsMain || _team != null) return false;
            Heading(title);
            if (_visit != null) { Note($"{_visit.Name} has no league team."); return true; }
            var main = _sim.MainFacility;
            Note($"{_hall.DisplayName} has no league team of its own. Your squad, with its league, sponsors and transfers, belongs to your main club, {main.DisplayName}.");
            var row = NewRow(50f);
            SmallButton(row, "Show my main club", 290, ButtonBlue, true, () => Pick(main.Id));
            return true;
        }

        // ------------------------------------------------------------------ Staff of a visited club

        void BuildVisitStaff()
        {
            var people = life != null ? life.Guests : null;
            if (_hall == null || people == null) return;
            int wages = 0;
            foreach (var c in people.Coaches) wages += c.Wage;
            Heading($"COACHES  ({people.Coaches.Count})  ·  ${wages:N0}/day");
            if (people.Coaches.Count == 0) Note("No coaches work here.");
            foreach (var c in people.Coaches) PersonRow(c.Name, C.Role(c.Role).title, c.Stars, c.Wage);
            wages = 0;
            foreach (var s in people.Staff) wages += s.Wage;
            Gap(8);
            Heading($"HALL STAFF  ({people.Staff.Count})  ·  ${wages:N0}/day");
            if (people.Staff.Count == 0) Note("No staff work here.");
            foreach (var job in StaffJobs)
                foreach (var s in people.Staff) if (s.Job == job) PersonRow(s.Name, C.StaffJobRules(job).title, s.Stars, s.Wage);
            Note(_visit.Sold != null ? "You sold this club: it stands as you left it, without staff." : "They come with the club if you buy it.");
        }

        void PersonRow(string name, string job, int stars, int wage)
        {
            var row = NewRow(40f);
            Cell(row, name, 260, 18, FontStyle.Bold, Color.white);
            Cell(row, job, 230, 17, FontStyle.Normal, Muted);
            Stars(row, stars);
            Cell(row, $"${wage:N0}/day", 130, 17, FontStyle.Normal, Color.white);
        }

        // ------------------------------------------------------------------ The club's own team

        void BuildTeamSquad(RivalClub r)
        {
            Heading($"TEAM OF {r.Name.ToUpperInvariant()}  ({r.Players.Count} players)  ·  strength {_sim.League.RivalStrength(r):0}");
            var coached = r.OwnedByUs ? _sim.TeamIn(_hall) : null; // MATCH-009: null while the main squad trains in its hall
            Note(r.OwnedByUs ? (coached != null ? "Your second team plays in the league under its own name and trains in this hall. In walk mode you can TRAIN with its players, once a day each."
                                                : "This team plays in the league under its own name. The main squad has its hall, so it trains by itself.")
                             : "You can buy its players for your squad.");
            TeamPlayers(r);
            if (r.OwnedByUs) SendPlayers(r);
        }

        void TeamPlayers(RivalClub r)
        {
            var players = new List<RivalPlayer>(r.Players);
            players.Sort((a, b) => b.Skill.CompareTo(a.Skill));
            var lineup = r.OwnedByUs ? _sim.League.LineupOf(r) : null;
            bool trains = r.OwnedByUs && _sim.TeamIn(_hall) == r;
            foreach (var p in players)
            {
                var row = NewRow(TwoLineRow);
                string about = $"age {p.Age}";
                if (trains)
                {
                    var coach = C.TeamCoach(r.HallId, r.Players.IndexOf(p));
                    about += p.Skill >= p.Potential - 0.01f ? "  ·  can't get better" : coach != null ? $"  ·  trains with {coach.Name}" : "  ·  trains without your coach";
                }
                Cell(row, $"{p.Name}\n<size=15><color=#{Hex(Muted)}>{about}</color></size>", trains ? 330 : 260, 17, FontStyle.Bold, Color.white);
                SkillBar(row, p.Skill, p.Potential);
                if (lineup != null) LineupButton(row, r, lineup, p);
                if (trains)
                {
                    var who = new Trainee(p, r);
                    bool can = _sim.CanTrainWith(who, out _);
                    SmallButton(row, can ? "Train together" : "Trained today", 180, Accent, can, () => TrainTogether(who)).name = "Train";
                }
                BuyButtons(row, r, p, _sim.Day); // REGION-001
            }
        }

        /// <summary>MATCH-009: who plays the league matches: a tap puts a player in, for the weakest of the three.</summary>
        void LineupButton(HorizontalLayoutGroup row, RivalClub r, List<RivalPlayer> lineup, RivalPlayer p)
        {
            int place = lineup.IndexOf(p);
            if (place >= 0) { Cell(row, $"Plays as no. {place + 1}", 150, 16, FontStyle.Bold, Positive, TextAnchor.MiddleCenter); return; }
            SmallButton(row, "Let play", 150, ButtonDark, true, () =>
            {
                var l = new List<RivalPlayer>(lineup);
                RivalPlayer weakest = null;
                foreach (var x in l) if (weakest == null || x.Skill < weakest.Skill) weakest = x;
                if (l.Count >= _sim.League.Settings.teamSize && weakest != null) l[l.IndexOf(weakest)] = p; else l.Add(p);
                _sim.League.SetTeamLineup(r.Id, l.ConvertAll(x => x.Id));
                _dirty = true;
                Toast(weakest != null ? $"{p.Name} plays for {weakest.Name}" : $"{p.Name} plays");
            });
        }

        /// <summary>MATCH-009: tactic and live match of a bought club's team.</summary>
        void TeamMatch(RivalClub r)
        {
            var lg = _sim.League;
            var next = r.OwnedByUs ? lg.NextPairing(r.Id) : null;
            if (!next.HasValue) return;
            int other = next.Value.home == r.Id ? next.Value.away : next.Value.home;
            if (other == League.Us) { Note("Your two teams play each other: you coach your main squad."); return; }
            var opp = lg.Rival(other);
            if (lg.CoachedTeam(next.Value.home, next.Value.away) != r.Id) { Note($"Two of your teams play each other: you coach {opp.Name}, who play at home."); return; }
            if (lg.TicketFor(next.Value.home, next.Value.away) != null) { Note("You have a ticket for this match: you watch it this time."); return; }
            TacticRow(lg, lg.LineupOf(opp), r.Id);
        }

        void BuildTeamTransfers(RivalClub r)
        {
            int day = _sim.Day;
            Heading("TRANSFER MARKET  ·  open every day");
            Note(r.OwnedByUs ? "This club's players can move to your main squad for free, and squad players can be sent here."
                             : $"{r.Name} can spend {TrainingHallUI.MoneyText(Math.Max(0, r.Money))} on players.");
            if (!r.OwnedByUs) { Offers(day, r.Id); Gap(8); }
            Heading($"PLAYERS OF {r.Name.ToUpperInvariant()}");
            TeamPlayers(r);
            if (r.OwnedByUs) SendPlayers(r);
            Gap(8);
            News(r.Name);
        }

        void BuildTeamLeague(RivalClub r)
        {
            var lg = _sim.League;
            var div = lg.Settings.divisions[r.Division];
            Heading($"{r.Name.ToUpperInvariant()}  ·  {League.Ordinal(lg.Position(r.Id))} in the {div.title} league  ·  season {lg.Season}, round {Math.Min(lg.RoundsPlayed + 1, lg.Rounds)} of {lg.Rounds}");
            var next = lg.NextPairing(r.Id);
            if (next.HasValue)
            {
                bool home = next.Value.home == r.Id;
                int other = home ? next.Value.away : next.Value.home;
                var opp = other == League.Us ? null : lg.Rival(other);
                int days = Math.Max(0, lg.RoundDay(lg.RoundsPlayed) - _sim.Day);
                Note($"Next: {(home ? "home vs" : "away at")} {(other == League.Us ? C.Name + " (your squad)" : opp?.Name)} in {Days(days)}  ·  strength: {lg.RivalStrength(r):0} vs {(opp == null ? lg.OurStrength(C) : lg.RivalStrength(opp)):0}" +
                     (r.OwnedByUs ? $"  ·  win bonus ${div.winBonus:N0} for you" : ""));
            }
            else Note($"Season finished. The next season starts in {Days(Math.Max(0, lg.SeasonEndDay - _sim.Day))}.");
            TeamMatch(r);
            BuildDivisionTable(r.Division, false);
            var best = lg.LineupOf(r);
            Gap(8);
            Note($"Lineup: {string.Join(", ", best.ConvertAll(p => $"{p.Name} ({p.Skill:0})"))}  ·  coaches' match bonus +{lg.RivalBonus(r):0}  ·  form {FormText(r.Form)}");
            HeadToHead(r);
        }

        void HeadToHead(RivalClub r)
        {
            int wins = 0, losses = 0;
            foreach (var m in _sim.League.Results)
                if (m.Involves(League.Us) && m.Involves(r.Id)) { if (m.Won(League.Us)) wins++; else losses++; }
            if (wins + losses > 0) Note($"Against your squad this season: you won {wins}, lost {losses}.");
        }

        void BuildTeamSponsors(RivalClub r)
        {
            int count = 0, pay = 0;
            foreach (var c in C.Sponsors.SponsorsOf(r.Id)) { count++; pay += C.Sponsors.PayFor(c.Category, r.Division); }
            Heading($"SPONSORS OF {r.Name.ToUpperInvariant()}  ({count})  ·  ${pay:N0}/day");
            TeamSponsorRows(r);
            Note(r.OwnedByUs ? "They back this club's own team, which keeps the money. Your own sponsor contracts belong to your main club."
                             : "Sponsors follow results: beat this club and some of its sponsors may come to you; lose to it and yours may go there.");
        }

        void TeamSponsorRows(RivalClub r)
        {
            bool any = false;
            foreach (var c in C.Sponsors.SponsorsOf(r.Id))
            {
                any = true;
                var row = NewRow(34f);
                Cell(row, c.Name, 300, 17, FontStyle.Bold, Color.white);
                Cell(row, C.Sponsors.CategoryName(c.Category), 140, 17, FontStyle.Normal, Accent);
                Cell(row, $"${C.Sponsors.PayFor(c.Category, r.Division):N0}/day", 120, 17, FontStyle.Normal, Muted);
            }
            if (!any) Note("No sponsors.");
        }

        /// <summary>Advertising on this hall's own scoreboard (paid to us per hall).</summary>
        void ScoreboardNote()
        {
            if (_visit == null && _hall.ScoreboardSponsor > 0)
                Note($"Advertising on the scoreboard in {_hall.DisplayName}: ${_hall.ScoreboardSponsor:N0}/day.");
        }

        // ------------------------------------------------------------------ Finance

        void BuildFinance()
        {
            if (_visit != null) { BuildVisitFinance(); return; }
            var all = _sim.Ledger.Finance;
            var fin = all.OfHall(_hall.Id);
            bool clubs = _sim.Facilities.Count > 1, several = clubs && fin.Days.Count > 0; // no books yet: the total only
            int n = Mathf.Clamp(several ? fin.Days.Count : all.Days.Count, 1, 7);
            var last = fin.LastDay ?? new DayFinance();
            var week = fin.Total(n);
            var allLast = all.LastDay ?? new DayFinance();
            var allWeek = all.Total(n);
            if (!several) { last = allLast; week = allWeek; }
            string lastDays = n == 1 ? "Last day" : $"Last {n} days";
            Heading(several ? $"INCOME & COSTS OF {_hall.DisplayName.ToUpperInvariant()}" : clubs ? "INCOME & COSTS OF ALL YOUR CLUBS" : "INCOME & COSTS");
            if (clubs && !several) Note("Each club's own books start with the next day; until then only the total of all clubs is known.");

            var head = NewRow();
            Cell(head, "", 280, 16, FontStyle.Bold, Muted);
            Cell(head, "Last day", 150, 16, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
            Cell(head, n == 1 ? "" : lastDays, 170, 16, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
            if (several)
            {
                Cell(head, "All clubs: last day", 230, 16, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
                Cell(head, n == 1 ? "" : $"All clubs: {n} days", 230, 16, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
            }
            foreach (var cats in new[] { FinanceHistory.IncomeCategories, FinanceHistory.ExpenseCategories })
                foreach (var cat in cats) MoneyRow(FinanceHistory.Label(cat), last.Get(cat), week.Get(cat), allLast.Get(cat), allWeek.Get(cat), several, n > 1, false);
            MoneyRow("Net", last.Net, week.Net, allLast.Net, allWeek.Net, several, n > 1, true);
            if (several && IsMain) Note("The squad, sponsor contracts, prizes, transfers and goal rewards are booked on your main club.");

            Gap(8);
            Heading(several ? $"NET PER DAY OF {_hall.DisplayName.ToUpperInvariant()}  (last 30 days)" : clubs ? "NET PER DAY OF ALL YOUR CLUBS  (last 30 days)" : "NET PER DAY  (last 30 days)");
            NetChart(several ? fin : all);
            string costs = $"Running costs {(clubs ? $"of {_hall.DisplayName} " : "")}now: {Costs(_hall)}.";
            if (clubs)
            {
                int sum = 0;
                foreach (var f in _sim.Facilities) sum += RunningCosts(f);
                costs += $" All clubs together: ${sum:N0} per day.";
            }
            Note(costs + " Purchases count on the day they are made.");
        }

        int RunningCosts(FacilityState f) => f.TotalUpkeepPerDay + f.EstimatedMaintenance + (f.Tenure == HallTenure.Rented ? f.RentPerDay : 0) + C.WagesIn(f.Id, f == _sim.MainFacility);

        string Costs(FacilityState f)
        {
            int rent = f.Tenure == HallTenure.Rented ? f.RentPerDay : 0;
            return $"upkeep ${f.TotalUpkeepPerDay + f.EstimatedMaintenance:N0} + wages ${C.WagesIn(f.Id, f == _sim.MainFacility):N0}{(rent > 0 ? $" + rent ${rent:N0}" : "")} = ${RunningCosts(f):N0} per day";
        }

        void MoneyRow(string label, int lastDay, int week, int allLast, int allWeek, bool several, bool days, bool total)
        {
            if (!total && lastDay == 0 && week == 0 && (!several || (allLast == 0 && allWeek == 0))) return;
            var row = NewRow(total ? RowHeight : 32f);
            Cell(row, label, 280, total ? 19 : 17, total ? FontStyle.Bold : FontStyle.Normal, total ? Color.white : Muted);
            Amount(row, lastDay, 150, total, false);
            if (days) Amount(row, week, 170, total, false); else Cell(row, "", 170, 17, FontStyle.Normal, Muted);
            if (!several) return;
            Amount(row, allLast, 230, total, true);
            if (days) Amount(row, allWeek, 230, total, true);
        }

        static void Amount(HorizontalLayoutGroup row, int v, float width, bool total, bool quiet)
        {
            var c = v == 0 ? Muted : v > 0 ? Positive : Negative;
            if (quiet && v != 0) c.a = 0.65f;
            Cell(row, Signed(v), width, total ? 19 : 17, total ? FontStyle.Bold : FontStyle.Normal, c, TextAnchor.MiddleRight);
        }

        /// <summary>A visited club has no books to look into: what its hall would bring at today's members.</summary>
        void BuildVisitFinance()
        {
            var h = _hall;
            var people = life != null ? life.Guests : null;
            int wages = 0;
            if (people != null) { foreach (var c in people.Coaches) wages += c.Wage; foreach (var s in people.Staff) wages += s.Wage; }
            Heading("WHAT THIS CLUB BRINGS IN  ·  estimate per day at its members now, without visitors");
            int net = 0;
            void Line(string label, int v)
            {
                net += v;
                if (v == 0) return;
                var row = NewRow(32f);
                Cell(row, label, 300, 17, FontStyle.Normal, Muted);
                Amount(row, v, 170, false, false);
            }
            Line(FinanceHistory.Label(FinanceCategory.MemberFees), h.MemberIncomePerDay);
            Line(FinanceHistory.Label(FinanceCategory.Vip), h.VipIncomePerDay);
            Line(FinanceHistory.Label(FinanceCategory.Cafe), h.CafeIncome(h.Members, 0));
            Line(FinanceHistory.Label(FinanceCategory.Shop), h.ShopIncome(h.Members, 0));
            Line("Scoreboard advertising", h.ScoreboardSponsor);
            Line(FinanceHistory.Label(FinanceCategory.Television), h.StudioPayPerDay);
            Line(FinanceHistory.Label(FinanceCategory.Upkeep), -h.TotalUpkeepPerDay);
            Line(FinanceHistory.Label(FinanceCategory.Wages), -wages);
            Line("More head office cost", -_sim.HeadOfficeWith(h)); // ECO-003
            var total = NewRow();
            Cell(total, "Net", 300, 19, FontStyle.Bold, Color.white);
            Amount(total, net, 170, true, false);
            Gap(8);
            Note($"Price of the whole club: ${_visit.Price:N0}." + (_visit.StagesPaid > 0 ? $" Left to pay: ${_visit.LeftToPay:N0}." : "") + // ECO-006
                  " The head office runs your further clubs: the best-earning one pays nothing, the others a share of their own income." + (_team != null ? $" Its team can spend {TrainingHallUI.MoneyText(Math.Max(0, _team.Money))} on players." : ""));
        }

        // ------------------------------------------------------------------ Trends and reputation of a visited club

        void BuildVisitTrends()
        {
            Heading("THIS CLUB NOW");
            ShareRow("Members", $"{_hall.Members} of {_hall.Capacity}", _hall.Capacity > 0 ? _hall.Members / (float)_hall.Capacity : 0f, Accent);
            ShareRow("Member happiness", $"{_hall.MemberHappiness:0}", _hall.MemberHappiness / 100f, HappinessColor(_hall.MemberHappiness));
            if (_team != null)
            {
                var lg = _sim.League;
                ShareRow("Team strength", $"{lg.RivalStrength(_team):0}", lg.RivalStrength(_team) / 100f, Gold);
                Note($"{League.Ordinal(lg.Position(_team.Id))} in the {lg.Settings.divisions[_team.Division].title} league  ·  last results {FormText(_team.Form)}");
            }
            Note("Day-by-day charts are kept for your own clubs only: they start on the day you buy one.");
        }

        void ShareRow(string label, string value, float share, Color color)
        {
            var row = NewRow(40f);
            Cell(row, label, 220, 17, FontStyle.Normal, Color.white);
            SetFill(ProgressBar("Bar", row.transform, 520, 14, color, out _), Mathf.Clamp01(share));
            Cell(row, value, 160, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleRight);
        }

        /// <summary>One club by itself: a visited one, or what one of our other clubs adds.</summary>
        void BuildClubAlone()
        {
            IEnumerable<Coach> coaches;
            if (_visit != null) coaches = life != null ? life.Guests?.Coaches : null;
            else { var here = new List<Coach>(); foreach (var c in C.Coaches) if (C.HallOf(c) == _hall.Id) here.Add(c); coaches = here; }
            var b = C.ReputationAlone(_hall, _team, coaches);
            Heading($"{HallTitle.ToUpperInvariant()} BY ITSELF");
            var top = NewRow(56f);
            Cell(top, $"{b.target:0}", 110, 44, FontStyle.Bold, Gold);
            Cell(top, Club.ReputationTitle(b.target), 220, 24, FontStyle.Bold, Color.white);
            SetFill(ProgressBar("Bar", top.transform, 520, 16, Gold, out _), b.target / 100f);
            Note(_visit != null ? "Worked out with the same rules as your own club's reputation."
                                : $"What this club would be known for alone. Your clubs share one reputation: {C.Reputation:0} ({Club.ReputationTitle(C.Reputation)}).");
            Gap(6);
            ReputationPoints(b, false);
        }
    }
}
