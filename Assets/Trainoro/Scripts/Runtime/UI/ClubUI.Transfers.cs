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
            if (_into == _sideContent) // UI-022: narrow
            {
                var r = NewRow(70f);
                SmallButton(r, title, 176, now ? Accent : ButtonDark, true, () => { _programFor = NoPicker; _dirty = true; choose(); });
                var le = Cell(r, $"<b><color=#FFFFFF>{(cost > 0 ? $"${cost:N0}/day" : cost < 0 ? "–" : "free")}</color></b>  {effect}", 0f, 16, FontStyle.Normal, ArcadeKit.OnBlue).GetComponent<LayoutElement>();
                le.flexibleWidth = 1; le.minWidth = 0;
                return;
            }
            var row = NewRow(44f);
            Cell(row, "", 30, 15, FontStyle.Normal, Muted);
            SmallButton(row, title, 170, now ? Accent : ButtonDark, true, () => { _programFor = NoPicker; _dirty = true; choose(); });
            Cell(row, cost > 0 ? $"${cost:N0}/day" : cost < 0 ? "–" : "free", 100, 16, FontStyle.Normal, Color.white);
            Cell(row, effect, 800, 16, FontStyle.Normal, Muted);
        }

        /// <summary>PLAY-002: closes the window, goes to the player's hall in walk mode, and calls the player to a table.</summary>
        void TrainTogether(Trainee p, PlayerAttribute? focus = null)
        {
            _goingToTrain = true; // before the window closes: waiting news would open now and call the training off
            Close();
            StartCoroutine(TrainingWay(p, focus));
        }

        bool _goingToTrain;
        System.Collections.IEnumerator TrainingWay(Trainee p, PlayerAttribute? focus)
        {
            try { yield return GoTraining(p, focus); }
            finally { _goingToTrain = false; }
        }

        System.Collections.IEnumerator GoTraining(Trainee p, PlayerAttribute? focus)
        {
            var hall = _sim.MainFacility;
            if (p.Squad == null && _sim.TryGetFacility(p.Club.HallId, out var own)) hall = own; // MATCH-009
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
            walk.Train(p, focus);
        }

        void SetPrice(int playerId, float price)
        {
            int step = price >= 100000f ? 1000 : price >= 10000f ? 100 : 10;
            int ask = price <= 0f ? 0 : Math.Max(step, Mathf.RoundToInt(price / step) * step);
            if (!Market.TryList(playerId, ask, _sim.Day, out string r)) { ClubAudio.Ui(Sfx.UiError); Toast(r); }
        }

        // ---------------------------------------------------------------- Transfers tab

        static string Days(int n) => $"{n} day{(n == 1 ? "" : "s")}";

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

    }
}
