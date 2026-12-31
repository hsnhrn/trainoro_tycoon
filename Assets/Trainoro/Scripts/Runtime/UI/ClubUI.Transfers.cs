using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>REGION-001: training programs (second line of a squad player) and the Transfers tab.</summary>
    public partial class ClubUI
    {
        const int NoPicker = -1, SquadPicker = 0;
        int _programFor = NoPicker; // whose program choices are open (0 = the squad's, else a player id)
        enum MarketFilter { CanCome, Talents, FreeAgents, All }
        MarketFilter _filter;
        int _marketPage;
        const int MarketRows = 10;
        int _buyAsked;
        float _buyAskedUntil;

        TransferMarket Market => _sim.Transfers;

        void SubscribeTransfers(bool on)
        {
            if (on) { Market.Changed += MarkDirty; Market.Notice += Toast; }
            else { Market.Changed -= MarkDirty; Market.Notice -= Toast; }
        }

        // ---------------------------------------------------------------- Squad tab: programs and the transfer list

        void SquadProgramRow()
        {
            var row = NewRow(44f);
            Cell(row, "Squad training", 140, 17, FontStyle.Bold, Color.white);
            ProgramButton(row, SquadPicker, TrainingPrograms.Rules(C.SquadProgram).title);
            Cell(row, C.SquadProgram == TrainingProgram.TalentCamp ? SquadCampText() : TrainingPrograms.Rules(C.SquadProgram).effect, 640, 15, FontStyle.Normal, Muted);
            if (_programFor == SquadPicker) ProgramChoices(null);
        }

        void ProgramButton(HorizontalLayoutGroup row, int who, string label) =>
            SmallButton(row, label, 170, _programFor == who ? Accent : ButtonBlue, true, () => { _programFor = _programFor == who ? NoPicker : who; _dirty = true; });

        /// <summary>The programs to choose from, one line each (what it does, what it costs).</summary>
        void ProgramChoices(ClubPlayer p)
        {
            if (p != null) ChoiceRow("As the squad", "follows the squad's program", 0, !p.OwnProgram.HasValue, () => C.SetProgram(p.Id, null));
            int now = Cost(p != null ? C.ProgramOf(p) : C.SquadProgram);
            foreach (var r in TrainingPrograms.All)
            {
                int cost = Cost(r.id);
                string effect = r.effect;
                bool useless = false; // ECO-008: no money for a camp that can't help
                if (r.id == TrainingProgram.TalentCamp)
                {
                    if (p == null) { effect = SquadCampText(); useless = cost == 0; }
                    else if (C.CampWorks(p, out string why)) effect = $"can raise the potential (+{p.CampGain} of +{TrainingPrograms.CampMaxGain} so far)";
                    else { effect = $"<color=#{Hex(Warning)}>{why}</color>"; useless = true; }
                }
                bool loses = cost > now && _sim.RunningNet - (cost - now) < 0;
                if (loses) effect = $"<color=#{Hex(Warning)}>The club would lose money</color>  ·  {effect}";
                bool chosen = p != null ? p.OwnProgram == r.id : C.SquadProgram == r.id;
                ChoiceRow(r.title, effect, useless ? -1 : cost, chosen, () => { if (p != null) C.SetProgram(p.Id, r.id); else C.SetSquadProgram(r.id); });
            }

            int Cost(TrainingProgram t)
            {
                if (p != null) return C.CostOf(t, p);
                int sum = 0;
                foreach (var q in C.Players) if (!q.OwnProgram.HasValue) sum += C.CostOf(t, q);
                return sum;
            }
        }

        /// <summary>ECO-008: how many of those who follow the squad's program a talent camp can help.</summary>
        string SquadCampText()
        {
            int all = 0, helped = 0;
            foreach (var q in C.Players) if (!q.OwnProgram.HasValue) { all++; if (C.CampWorks(q, out _)) helped++; }
            string text = $"helps {helped} of {all} players now (21 or younger, {TrainingPrograms.CampCoachStars}-star performance coach); the others train normally, free";
            return helped > 0 ? text : $"<color=#{Hex(Warning)}>{text}</color>";
        }

        void ChoiceRow(string title, string effect, int cost, bool now, Action choose)
        {
            var row = NewRow(44f);
            Cell(row, "", 30, 15, FontStyle.Normal, Muted);
            SmallButton(row, title, 170, now ? Accent : ButtonDark, true, () => { _programFor = NoPicker; _dirty = true; choose(); });
            Cell(row, cost > 0 ? $"${cost:N0}/day" : cost < 0 ? "–" : "free", 100, 16, FontStyle.Normal, Color.white);
            Cell(row, effect, 800, 16, FontStyle.Normal, Muted);
        }

        /// <summary>A squad player's second line: program, freshness, market value, transfer list.</summary>
        void PlayerSecondRow(ClubPlayer p)
        {
            var row = NewRow(44f);
            Cell(row, "", 14, 15, FontStyle.Normal, Muted);
            ProgramButton(row, p.Id, p.OwnProgram.HasValue ? TrainingPrograms.Rules(p.OwnProgram.Value).title : $"Squad: {TrainingPrograms.Rules(C.SquadProgram).title}");
            Cell(row, $"Fresh {p.Freshness:0}", 90, 16, FontStyle.Normal, p.Freshness < 40f ? Negative : p.Freshness < 65f ? Warning : Positive);
            bool train = C.CanTrainWith(p, _sim.Day, out string later); // PLAY-002
            SmallButton(row, train ? "Train together" : p.LastSessionDay >= _sim.Day ? "Trained today" : "Too tired to train", 190, Accent, train, () => TrainTogether(p)).name = "Train";
            if (_sim.LeagueEnabled)
            {
                int value = Market.ValueOf(p), id = p.Id;
                Cell(row, $"Worth ${value:N0}", 150, 16, FontStyle.Normal, Color.white);
                Flex(row);
                if (p.AskPrice > 0)
                {
                    Cell(row, $"For sale: ${p.AskPrice:N0}", 180, 16, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
                    SmallButton(row, "-10%", 74, ButtonDark, true, () => SetPrice(id, p.AskPrice * 0.9f));
                    SmallButton(row, "+10%", 74, ButtonDark, true, () => SetPrice(id, p.AskPrice * 1.1f));
                    SmallButton(row, "Keep", 90, ButtonBlue, true, () => SetPrice(id, 0f), Sfx.UiBack);
                }
                else
                {
                    bool can = Market.CanSell(p, _sim.Day, out string why);
                    if (!can) Cell(row, why, 330, 15, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
                    SmallButton(row, "List for transfer", 180, ButtonDark, can, () => SetPrice(id, value));
                }
            }
            if (C.ProgramOf(p) == TrainingProgram.TalentCamp && !C.CampWorks(p, out string campOff)) // ECO-008
            {
                var off = NewRow(26f);
                Cell(off, "", 14, 15, FontStyle.Normal, Muted);
                Cell(off, $"<color=#{Hex(Warning)}>{campOff}</color>  ·  trains normally instead of the talent camp, free", 1000, 16, FontStyle.Normal, Muted);
            }
            var trait = C.TraitOf(p); // STORY-001
            if (trait != PlayerTrait.None)
            {
                var about = NewRow(26f);
                Cell(about, "", 14, 15, FontStyle.Normal, Muted);
                Cell(about, $"<b><color=#{Hex(Gold)}>{PlayerTraits.Title(trait)}</color></b>  ·  {PlayerTraits.Text(trait)}", 1000, 16, FontStyle.Normal, Muted);
            }
            if (_programFor == p.Id) ProgramChoices(p);
        }

        /// <summary>PLAY-002: closes the window, goes to the first hall in walk mode, and calls the player to a table.</summary>
        void TrainTogether(ClubPlayer p)
        {
            Close();
            StartCoroutine(GoTraining(p));
        }

        System.Collections.IEnumerator GoTraining(ClubPlayer p)
        {
            var hall = _sim.MainFacility;
            var stage = FindAnyObjectByType<HallStage>();
            if (stage != null && stage.Hall != hall)
            {
                if (_hud != null) _hud.ShowHall(hall);
                float until = Time.unscaledTime + 20f;
                yield return null;
                while ((stage.Busy || stage.Hall != hall) && Time.unscaledTime < until) yield return null;
                yield return null;
            }
            var walk = WalkModeController.Instance;
            if (walk == null) yield break;
            string why = walk.Enter();
            if (why != null) { Toast(why); yield break; }
            yield return null;
            if (_hud != null) _hud.Unpause();
            walk.Train(p);
        }

        void SetPrice(int playerId, float price)
        {
            int step = price >= 100000f ? 1000 : price >= 10000f ? 100 : 10;
            int ask = price <= 0f ? 0 : Math.Max(step, Mathf.RoundToInt(price / step) * step);
            if (!Market.TryList(playerId, ask, _sim.Day, out string r)) { ClubAudio.Ui(Sfx.UiError); Toast(r); }
        }

        // ---------------------------------------------------------------- Transfers tab

        static string Days(int n) => $"{n} day{(n == 1 ? "" : "s")}";

        void BuildTransfers()
        {
            var lg = _sim.League;
            if (!_sim.LeagueEnabled || !lg.Started) { Heading("TRANSFERS"); Note("Players can be bought and sold once the league has started."); return; }
            if (NoTeam("TRANSFERS")) return;
            if (!IsMain) { BuildTeamTransfers(_team); return; }
            int day = _sim.Day;
            bool open = WindowHeading(day);
            Note(open ? "Clubs bid for the players you list in the Squad tab, and bigger clubs may ask for your best ones."
                      : "Two windows a season: around the season break and at half time. List players in the Squad tab now; bids come when the window opens.");
            Offers(day);
            Gap(8);
            PlayersToBuy(day);
            Gap(8);
            News(null);
        }

        /// <summary>Whether the window is open, with the days to its change.</summary>
        bool WindowHeading(int day)
        {
            bool open = Market.IsOpen(day);
            Heading(open ? $"TRANSFER WINDOW OPEN  ·  closes in {Days(Market.DaysToChange(day))}" : $"TRANSFER WINDOW CLOSED  ·  opens in {Days(Market.DaysToChange(day))}");
            return open;
        }

        /// <summary>Transfer news (<paramref name="about"/>: only one club's).</summary>
        void News(string about)
        {
            Heading("TRANSFER NEWS");
            bool any = false;
            foreach (var (d, text) in Market.News)
            {
                if (about != null && !text.Contains(about)) continue;
                any = true;
                var row = NewRow(28f);
                Cell(row, $"Day {d}", 90, 15, FontStyle.Normal, Muted);
                Cell(row, text, 1000, 16, FontStyle.Normal, Color.white);
            }
            if (!any) Note("No transfers yet.");
        }

        void Offers(int day, int from = -1)
        {
            var lg = _sim.League;
            int listed = 0;
            foreach (var p in C.Players) if (p.AskPrice > 0) listed++;
            Heading(from < 0 ? $"OFFERS FOR YOUR PLAYERS  ({listed} on the list)" : "ITS OFFERS FOR YOUR PLAYERS");
            bool any = false;
            foreach (var o in Market.Offers)
            {
                ClubPlayer p = null;
                foreach (var q in C.Players) if (q.Id == o.PlayerId) p = q;
                var c = lg.Rival(o.ClubId);
                if (p == null || c == null || (from >= 0 && c.Id != from)) continue;
                any = true;
                int value = Market.ValueOf(p), id = o.Id;
                var row = NewRow(TwoLineRow);
                Cell(row, $"{p.Name}\n<size=15><color=#{Hex(Muted)}>skill {p.Skill:0}/{p.Potential}, age {p.Age}</color></size>", 200, 18, FontStyle.Bold, Color.white);
                Cell(row, $"{c.Name}\n<size=15><color=#{Hex(Muted)}>{lg.Settings.divisions[c.Division].title} league</color></size>", 220, 17, FontStyle.Normal, Color.white);
                Cell(row, $"${o.Amount:N0}\n<size=15><color=#{Hex(o.Amount >= value ? Positive : Warning)}>{o.Amount * 100f / Math.Max(1, value):0}% of value</color></size>", 130, 18, FontStyle.Bold, Gold);
                Cell(row, Market.UpsetsPlayer(o) ? $"{Days(Math.Max(0, o.ExpiresDay - day))} left\n<color=#{Hex(Warning)}>wants to go</color>" : $"{Days(Math.Max(0, o.ExpiresDay - day))} left", 120, 15, FontStyle.Normal, Muted);
                Flex(row);
                SmallButton(row, "Refuse", 100, ButtonDark, true, () => Market.Refuse(id), Sfx.UiBack);
                SmallButton(row, "Ask more", 110, ButtonDark, !o.Countered, () => { Market.TryAskMore(id, out string answer); Toast(answer); });
                SmallButton(row, "Sell", 110, ButtonBlue, true, () =>
                {
                    if (Market.TryAccept(id, _sim.Day, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"{p.Name} sold for ${o.Amount:N0}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
            if (!any) Note("No offers.");
        }

        void PlayersToBuy(int day)
        {
            Heading($"PLAYERS TO BUY  ·  squad {C.Players.Count}/{C.Settings.maxPlayers}");
            var tabs = NewRow(44f);
            string[] names = { "Would join you", "Talents", "No club", "Everybody" };
            for (int i = 0; i < names.Length; i++)
            {
                var f = (MarketFilter)i;
                SmallButton(tabs, names[i], 170, f == _filter ? Accent : ButtonDark, true, () => { _filter = f; _marketPage = 0; _dirty = true; });
            }
            var list = new List<(RivalClub club, RivalPlayer player)>();
            if (_filter != MarketFilter.FreeAgents)
                foreach (var c in _sim.League.Clubs)
                    foreach (var p in c.Players)
                    {
                        if (c.OwnedByUs && _filter != MarketFilter.All) continue;
                        if (_filter == MarketFilter.Talents && (p.Age > 21 || p.Potential < p.Skill + 8f)) continue;
                        if (_filter != MarketFilter.All && !Market.Interested(p, c, out _, out _)) continue;
                        list.Add((c, p));
                    }
            foreach (var p in Market.FreeAgents) if (_filter != MarketFilter.CanCome || Market.Interested(p, null, out _, out _))
                if (_filter != MarketFilter.Talents || p.Age <= 21 && p.Potential >= p.Skill + 8f) list.Add((null, p));
            bool talents = _filter == MarketFilter.Talents;
            list.Sort((a, b) => talents ? b.player.Potential.CompareTo(a.player.Potential) : b.player.Skill.CompareTo(a.player.Skill));
            int pages = Math.Max(1, (list.Count + MarketRows - 1) / MarketRows);
            _marketPage = Mathf.Clamp(_marketPage, 0, pages - 1);
            Flex(tabs);
            Cell(tabs, $"{_marketPage + 1} / {pages}", 70, 16, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
            SmallButton(tabs, "<", 60, ButtonDark, _marketPage > 0, () => { _marketPage--; _dirty = true; });
            SmallButton(tabs, ">", 60, ButtonDark, _marketPage < pages - 1, () => { _marketPage++; _dirty = true; });
            if (list.Count == 0) Note("Nobody here at the moment.");
            for (int i = _marketPage * MarketRows; i < Math.Min(list.Count, (_marketPage + 1) * MarketRows); i++)
            {
                var (c, p) = list[i];
                var row = NewRow(TwoLineRow);
                Cell(row, $"{p.Name}\n<size=15><color=#{Hex(Muted)}>age {p.Age}</color></size>", 170, 17, FontStyle.Bold, Color.white);
                SkillBar(row, p.Skill, p.Potential);
                Cell(row, c == null ? "No club" : $"{c.Name}\n<size=15><color=#{Hex(Muted)}>{_sim.League.Settings.divisions[c.Division].title}</color></size>", 260, 16, FontStyle.Normal, Color.white);
                BuyButtons(row, c, p, day);
            }
        }

        /// <summary>Price, wage and the buttons to get a player (also on a club's page).</summary>
        void BuyButtons(HorizontalLayoutGroup row, RivalClub c, RivalPlayer p, int day)
        {
            int price = c != null ? Market.AskingPrice(c, p) : Market.FreeAgentFee(p), id = p.Id;
            bool own = c != null && c.OwnedByUs, can = Market.CanBuy(c, p, day, out string why);
            Market.Interested(p, c, out int wage, out _);
            Cell(row, own ? "Your club" : $"${price:N0}\n<size=15><color=#{Hex(Muted)}>wage ${wage:N0}/day</color></size>", 120, 17, FontStyle.Bold, Gold);
            Flex(row);
            if (!can) { Cell(row, why, 230, 15, FontStyle.Normal, Warning, TextAnchor.MiddleRight); return; }
            if (c != null && !own) SmallButton(row, "Offer 85%", 120, ButtonDark, true, () => Buy(id, p.Name, true));
            bool sure = _buyAsked == id && Time.unscaledTime < _buyAskedUntil; // two taps: it can be a lot of money
            SmallButton(row, own ? "To my squad" : sure ? "Sure?" : "Buy", own ? 140 : 100, sure ? Accent : ButtonBlue, true, () =>
            {
                if (own || sure) { _buyAsked = 0; Buy(id, p.Name, false); }
                else { _buyAsked = id; _buyAskedUntil = Time.unscaledTime + 5f; _dirty = true; }
            });
        }

        void Buy(int playerId, string name, bool haggle)
        {
            float best = 0f;
            foreach (var p in C.Players) best = Mathf.Max(best, p.Skill);
            if (Market.TryBuy(playerId, haggle, _sim.Day, out string r))
            {
                ClubAudio.Ui(Sfx.UiCash);
                var who = C.Players[C.Players.Count - 1];
                if (best > 0f && who.Name == name && who.Skill > best) Desk.Post(NewsDesk.StarSigned(_sim, who)); // UI-018: when the club window is closed
                Toast($"{name} joins your squad");
            }
            else { ClubAudio.Ui(Sfx.UiError); Toast(r); _dirty = true; }
        }

        /// <summary>On the page of a club we own: squad players who could play for it.</summary>
        void SendPlayers(RivalClub to)
        {
            Heading("SEND A SQUAD PLAYER HERE");
            if (!Market.IsOpen(_sim.Day)) { Note($"Players move between clubs only in a transfer window (opens in {Days(Market.DaysToChange(_sim.Day))})."); return; }
            foreach (var p in C.Players)
            {
                int id = p.Id;
                var row = NewRow();
                Cell(row, p.Name, 260, 17, FontStyle.Bold, Color.white);
                SkillBar(row, p.Skill, p.Potential);
                Flex(row);
                SmallButton(row, "Send", 110, ButtonBlue, true, () =>
                {
                    if (Market.TrySendTo(id, to, _sim.Day, out string r)) Toast($"{p.Name} now plays for {to.Name}");
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
        }
    }
}
