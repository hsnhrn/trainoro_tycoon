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
        GameObject _prev, _next;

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
            _clubPage = -1; _division = -1; _programFor = NoPicker; _skillsOf = null;
            _scrolledTab = (ClubPage)(-1); // from the top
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
            _logo.texture = EmblemArt.Get(_visit != null ? _sim.EmblemOf(_visit) : IsMain || _team == null ? C.Emblem.Design : _sim.EmblemOf(_team), true);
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
            TacticRow(lg, r.Id);
        }

        /// <summary>Advertising on this hall's own scoreboard (paid to us per hall).</summary>
        void ScoreboardNote()
        {
            if (_visit == null && _hall.ScoreboardSponsor > 0)
                Note($"Advertising on the scoreboard in {_hall.DisplayName}: ${_hall.ScoreboardSponsor:N0}/day.");
        }

    }
}
