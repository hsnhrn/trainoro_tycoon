using System;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>MATCH-007 (DR-134): another league's page: what waits there, its next matches, and the ticket window.</summary>
    public partial class ClubUI
    {
        /// <summary>Compares a higher league with ours, and says what is still missing.</summary>
        void WhatWaits(int division)
        {
            var lg = _sim.League;
            if (division <= lg.Division) return;
            var there = lg.Settings.divisions[division]; var here = lg.Current;
            float strength = 0f; int n = 0;
            foreach (var s in lg.Sorted(division)) if (lg.Rival(s.ClubId) is RivalClub r) { strength += lg.RivalStrength(r); n++; }

            var box = Panel(Img("WhatWaits", _content, new Color(0.10f, 0.22f, 0.50f, 1f)));
            box.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            VerticalPanel(box, 18, 8);
            var head = Txt("Head", box.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Gold);
            head.text = $"WHAT WAITS FOR YOU HERE  ·  your matches are played in the {there.title} arena";
            var row = Row("Tiles", box.transform, 14);
            void Tile(string title, string value, string ours)
            {
                var t = Txt("Tile", row.transform, 18, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
                t.text = $"<color=#{Hex(Muted)}>{title}</color>\n<size=28><b>{value}</b></size>\n<color=#{Hex(Muted)}>{ours}</color>";
                t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            }
            int Of(int[] a, int d) => a[Mathf.Clamp(d, 0, a.Length - 1)];
            var k = lg.Settings;
            Tile("Win bonus", $"${there.winBonus:N0}", $"now ${here.winBonus:N0}");
            Tile("Prize for the champions", $"${there.prizes[0]:N0}", $"now ${here.prizes[0]:N0}");
            Tile("Tournament prize", $"${there.tournamentPrize:N0}", $"now ${here.tournamentPrize:N0}");
            Tile("Title sponsor", $"${C.Sponsors.PayFor(SponsorCategory.Title, division):N0}/day", $"now ${C.Sponsors.PayFor(SponsorCategory.Title, lg.Division):N0}/day");
            Tile("Fans at a home match", $"{Of(k.spectatorDemand, division)} × ${Of(k.ticketPrice, division)}", $"now {Of(k.spectatorDemand, lg.Division)} × ${Of(k.ticketPrice, lg.Division)}");
            Tile("Strength of the clubs", $"{strength / Mathf.Max(1, n):0}", $"your team {lg.OurStrength(C):0}");

            var way = Txt("Way", box.transform, 20, TextAnchor.UpperLeft, FontStyle.Bold, Color.white);
            string reputation = $"<color=#{Hex(C.Reputation >= there.minReputation ? Positive : Warning)}>reputation {C.Reputation:0} of {there.minReputation}</color>";
            way.text = division == lg.Division + 1
                ? $"The way here: be one of the first two of your league at the season's end. You are {League.Ordinal(lg.Position(League.Us))}, {reputation}"
                : $"The way here goes one league at a time: first {lg.Settings.divisions[lg.Division + 1].title}. You need {reputation}";
        }

        /// <summary>The coming round of a league we don't play in: each match can be visited.</summary>
        void NextMatches(int division)
        {
            var lg = _sim.League;
            if (division == lg.Division) return;
            var matches = lg.NextMatches(division);
            if (matches.Count == 0)
            {
                Note($"The season is over. New matches to watch in {Days(Math.Max(0, lg.SeasonEndDay - _sim.Day))}.");
                return;
            }
            Gap(6);
            Heading($"NEXT MATCHES  ·  in {Days(Math.Max(0, lg.RoundDay(lg.RoundsPlayed) - _sim.Day))}  ·  sit in the hall and watch  ·  seats ${lg.SeatPrice(division, WatchSeat.Stand)} or ${lg.SeatPrice(division, WatchSeat.Court)}"
                    + (lg.Guesses > 0 ? $"  ·  {lg.GuessesRight} of {lg.Guesses} guesses right" : ""));
            foreach (var (home, away) in matches)
            {
                RivalClub h = lg.Rival(home), a = lg.Rival(away);
                var row = NewRow(48f);
                Side(row, h, true);
                Cell(row, "–", 40, 20, FontStyle.Bold, Muted, TextAnchor.MiddleCenter);
                Side(row, a, false);
                Flex(row);
                int ours = lg.CoachedTeam(home, away); // MATCH-009: our own teams are coached, not watched
                var t = lg.TicketFor(home, away);
                if (t == null && ours > League.Us)
                {
                    if (lg.CanPlayLive(_sim.Day, C, ours)) SmallButton(row, "COACH", 160, Accent, true, () => PlayLive(ours)).name = "Coach";
                    else Cell(row, lg.LiveDoneBy(ours) ? "Played" : $"Coach it from {League.LiveDays} days before", 260, 17, FontStyle.Normal, lg.LiveDoneBy(ours) ? Gold : Muted, TextAnchor.MiddleRight);
                    continue;
                }
                if (t != null && t.Seen) { Cell(row, $"You saw it: {t.HomeGames} : {t.AwayGames}", 260, 18, FontStyle.Bold, Gold, TextAnchor.MiddleRight); continue; }
                if (t != null) { SmallButton(row, t.Begun ? $"GO ON at {t.HomeSoFar} : {t.AwaySoFar}" : "YOUR TICKET: GO IN", 260, Accent, true, () => Watch(t)).name = "Watch"; continue; }
                if (IsPass(home, away)) { SmallButton(row, "FREE PASS", 200, PassGold, true, () => AskTicket(division, home, away)).name = "Watch"; continue; }
                SmallButton(row, "WATCH", 160, ButtonBlue, true, () => AskTicket(division, home, away)).name = "Watch";
            }
            Gap(8);
        }

        /// <summary>One team of a match: logo, name, strength.</summary>
        void Side(HorizontalLayoutGroup row, RivalClub r, bool logoFirst)
        {
            void Logo() => Size(EmblemArt.LogoSoon(row.transform, "Logo", _sim.EmblemOf(r)).gameObject, 42, 42);
            string name = $"{r.Name}  <size=16><color=#{Hex(r.OwnedByUs ? Accent : Muted)}>{(r.OwnedByUs ? "yours" : $"strength {_sim.League.RivalStrength(r):0}")}</color></size>";
            if (!logoFirst) Logo();
            Cell(row, name, 400, 19, FontStyle.Bold, Color.white, logoFirst ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
            if (logoFirst) Logo();
        }

        // ------------------------------------------------------------------ The ticket window

        static readonly Color PassGold = new Color(0.72f, 0.50f, 0.05f, 1f);
        /// <summary>MATCH-008: is our free pass for this match?</summary>
        bool IsPass(int home, int away) => _sim.League.OpenPass is FreePass p && p.HomeId == home && p.AwayId == away;

        GameObject _ticket;
        WatchSeat _seat;
        bool _forHome = true, _squadComes;
        int _guess;

        void CloseTicket() { if (_ticket != null) Destroy(_ticket); _ticket = null; }

        void AskTicket(int division, int home, int away)
        {
            if (_ticket != null) return;
            _forHome = true; _guess = 0;
            var lg = _sim.League;
            var pass = IsPass(home, away) ? lg.OpenPass : null;
            var shade = Img("Ticket", _rename.transform.parent, new Color(0f, 0f, 0f, 0.6f));
            _ticket = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            RivalClub h = lg.Rival(home), a = lg.Rival(away);
            RectTransform panel = null;
            Fill();

            // Every choice draws the window again: prices and marks follow.
            void Fill()
            {
                bool first = panel == null;
                if (!first) { panel.gameObject.SetActive(false); Destroy(panel.gameObject); }
                var img = ArcadeKit.Window(Img("Panel", shade.transform, Color.white), pop: first);
                panel = img.rectTransform;
                Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240, 0));
                VerticalPanel(img, 30, 14);
                ArcadeKit.HeaderRibbon(Row("Header", panel, 0).transform, pass != null ? "FREE PASS" : "TICKET", 360, 80, 30, 26);

                var teams = Row("Teams", panel, 14);
                TMP_Text Name(string text, TextAnchor side)
                {
                    var t = SingleLine(Txt("Name", teams.transform, 28, side, FontStyle.Bold, Color.white));
                    t.text = text; t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                    Size(t.gameObject, 440, 64); return t;
                }
                Name(h.Name, TextAnchor.MiddleRight);
                Size(EmblemArt.LogoSoon(teams.transform, "Home", _sim.EmblemOf(h)).gameObject, 64, 64);
                var dash = Txt("Dash", teams.transform, 28, TextAnchor.MiddleCenter, FontStyle.Bold, Muted); dash.text = "–"; Size(dash.gameObject, 30, 64);
                Size(EmblemArt.LogoSoon(teams.transform, "Away", _sim.EmblemOf(a)).gameObject, 64, 64);
                Name(a.Name, TextAnchor.MiddleLeft);

                HorizontalLayoutGroup Line(string label)
                {
                    var r = Row(label, panel, 12);
                    var l = Txt("Label", r.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
                    l.text = label; Size(l.gameObject, 230, 62);
                    return r;
                }
                void Choice(HorizontalLayoutGroup r, string name, string label, float width, bool on, Action pick)
                {
                    var b = Btn(name, r.transform, label, 21, on ? Accent : ButtonDark, () => { pick(); Fill(); }, out var text);
                    SingleLine(text);
                    Size(b.gameObject, width, 62);
                }
                void Fixed(HorizontalLayoutGroup r, string text)
                {
                    var t = SingleLine(Txt("Fixed", r.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Gold));
                    t.text = text; Size(t.gameObject, 890, 62);
                }
                var seat = Line("Your seat");
                if (pass != null) Fixed(seat, pass.Seat == WatchSeat.Court ? "At the court: free" : "In the stand: free");
                else Choice(seat, "Stand", $"In the stand  ${lg.SeatPrice(division, WatchSeat.Stand)}", 440, _seat == WatchSeat.Stand, () => _seat = WatchSeat.Stand);
                if (pass == null) Choice(seat, "Court", $"At the court  ${lg.SeatPrice(division, WatchSeat.Court)}", 440, _seat == WatchSeat.Court, () => _seat = WatchSeat.Court);
                var cheer = Line("You cheer for");
                Choice(cheer, "ForHome", h.Name, 440, _forHome, () => _forHome = true);
                Choice(cheer, "ForAway", a.Name, 440, !_forHome, () => _forHome = false);
                var guess = Line("Who wins?");
                Choice(guess, "GuessHome", h.Name, 330, _guess == 1, () => _guess = 1);
                Choice(guess, "GuessAway", a.Name, 330, _guess == 2, () => _guess = 2);
                Choice(guess, "NoGuess", "No guess", 208, _guess == 0, () => _guess = 0);

                var squad = _sim.WatchSquad();
                if (pass != null) Fixed(Line("Your squad"), pass.Squad && squad.Count > 0 ? $"{string.Join(", ", squad.ConvertAll(p => p.Name))}: free" : "This pass is for you alone");
                else if (squad.Count == 0) _squadComes = false;
                else
                {
                    var with = Line("Your squad");
                    Choice(with, "Alone", "You go alone", 330, !_squadComes, () => _squadComes = false);
                    Choice(with, "Along", $"{string.Join(", ", squad.ConvertAll(p => p.Name))}  +${lg.SeatPrice(division, _seat) * squad.Count}", 550, _squadComes, () => _squadComes = true);
                }
                int ready = 0; foreach (var p in squad) if (lg.CanLearn(p, _sim.Day)) ready++;
                var hint = Txt("Hint", panel, 19, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
                hint.text = pass != null && !pass.Squad ? "The guess is just for fun." : division < lg.Division ? "The guess is just for fun. This league is below yours: your players enjoy it, but learn nothing here."
                    : ready == 0 && squad.Count > 0 ? "The guess is just for fun. Your players learned from a match this week already: they learn again next week."
                    : $"The guess is just for fun. Players who see {lg.Settings.watchGames} games learn as much as on a day of training and are happier, once a week.";

                int price = pass != null ? 0 : _sim.WatchPrice(division, _seat, _squadComes);
                bool can = _sim.Ledger.CanAfford(price);
                var buttons = Row("Buttons", panel, 16);
                var why = Txt("Why", buttons.transform, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Warning);
                why.text = can ? "" : "Not enough money"; why.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
                Size(Btn("Cancel", buttons.transform, "Cancel", 22, ButtonDark, CloseTicket, out _, Sfx.UiBack).gameObject, 200, 70);
                var buy = Btn("Buy", buttons.transform, pass != null ? "GO IN FREE" : $"BUY AND GO IN  ${price:N0}", 24, ButtonBlue, () =>
                {
                    WatchTicket t; string reason;
                    if (!(pass != null ? _sim.TryUsePass(_forHome, _guess, out t, out reason) : _sim.TryBuyTicket(division, home, away, _seat, _forHome, _guess, _squadComes, out t, out reason))) { ClubAudio.Ui(Sfx.UiError); Toast(reason); return; }
                    ClubAudio.Ui(pass != null ? Sfx.UiConfirm : Sfx.UiCash);
                    CloseTicket();
                    Watch(t);
                }, out _, null);
                Size(buy.gameObject, 420, 70);
                buy.interactable = can;
            }
        }

        /// <summary>Into the hall; the club window closes for it.</summary>
        void Watch(WatchTicket t)
        {
            _dirty = true;
            Close();
            WatchMatchUI.Show(FindAnyObjectByType<GameBootstrap>(), _hud, t);
        }

        /// <summary>Back from the hall: the same league's page again.</summary>
        public void OpenLeague(int division)
        {
            Open(ClubPage.League);
            _division = division; _dirty = true;
        }
    }
}
