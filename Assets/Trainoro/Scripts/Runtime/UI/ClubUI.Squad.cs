using System;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022: CLUB → TEAM → Squad: a card for every player, and the chosen one in the side panel.</summary>
    public partial class ClubUI
    {
        int _chosen; // the squad player in the side panel

        static PictureActor Actor(ClubPlayer p) => new PictureActor { Id = p.Id, Name = p.Name, Wear = PictureWear.Ours };

        /// <summary>True when a player stands in the side panel.</summary>
        bool BuildSquad()
        {
            if (NoTeam("SQUAD")) return false;
            if (!IsMain) { BuildTeamSquad(_team); return false; }
            float quality = _sim.MainFacility?.TrainingQuality ?? 1f;
            var top = NewRow(50f);
            HeadCell(top, $"SQUAD  {C.Players.Count} / {C.Settings.maxPlayers}", 24, FontStyle.Bold, Accent);
            HeadCell(top, $"hall training quality ×{quality:0.00}", 20, FontStyle.Normal, Muted);
            Flex(top);
            WithIcon(SmallButton(top, "DESIGN KITS", 220, Accent, true, () => KitDesignerUI.Open(KitRole.Squad)), "paint");

            ScoutTipRow(); // PACE-002
            if (C.Players.Count > 0) SquadProgramRow();
            else Note("No squad players yet. Skilled players raise the club's reputation, which brings more members and higher fair prices.");

            ClubPlayer chosen = null;
            foreach (var p in C.Players) if (p.Id == _chosen) chosen = p;
            if (chosen == null && C.Players.Count > 0) chosen = C.Players[0];
            _cardWidth = FitWidth(PageWidth(C.Players.Count > 0), 264f);
            var grid = CardGrid(_cardWidth);
            foreach (var p in C.Players) PlayerCard(grid, p, p == chosen);
            if (C.Players.Count < C.Settings.maxPlayers) FreePlace(grid, C.Settings.maxPlayers - C.Players.Count);

            if (_team != null) { Gap(10); BuildTeamSquad(_team); } // the main club can be a bought one, with its own team too
            if (chosen == null) return false;
            _into = _sideContent;
            PlayerDetails(chosen, quality);
            return true;
        }

        static void WithIcon(Button b, string icon) => IconOn(b, b.GetComponentInChildren<TMPro.TMP_Text>(), icon, 26f);

        void PlayerCard(Transform grid, ClubPlayer p, bool chosen)
        {
            int id = p.Id;
            var card = Card("Player", grid, () => { if (_chosen != id) { _chosen = id; _programFor = NoPicker; _sideContent.anchoredPosition = Vector2.zero; } _dirty = true; });
            FaceAt(card, Actor(p), null, 14f, 14f, _cardWidth - 28f, 178f);
            if (p.QuitDay >= 0) Badge(card, $"Leaves day {p.QuitDay}!", Negative, 20f, 20f, 176f);
            else if (p.RetireDay >= 0) Badge(card, $"Retires day {p.RetireDay}", Warning, 20f, 20f, 186f);
            else if (p.Lesson != null) Badge(card, $"Lesson: {Days(Math.Max(0, p.Lesson.endDay - _sim.Day))}", Accent, 20f, 20f, 160f); // TRAIN-001
            else if (p.Freshness < ClubPages.TiredBelow) Badge(card, "Tired", Warning, 20f, 20f, 110f);
            else if (p.AskPrice > 0) Badge(card, "For sale", Gold, 20f, 20f, 126f);
            else if (_sim.League.OurLineup(C).Contains(p)) Badge(card, "In the team", Positive, 20f, 20f, 146f);
            IconAt(card, MoodIcon(p.Morale, C.Settings), MoraleColour(p) == Color.white ? Warning : MoraleColour(p), _cardWidth - 62f, 20f, 42f);
            Label(card, p.Name, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 16f, 198f, _cardWidth - 32f, 32f);
            Label(card, $"{p.Skill:0}", 42, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 16f, 230f, 76f, 50f);
            Label(card, $"up to {p.Potential}  ·  age {p.Age}", 18, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 94f, 230f, _cardWidth - 110f, 26f);
            BarAt(card, 94f, 260f, _cardWidth - 112f, 16f, Accent, p.Skill / 100f, p.Potential / 100f);
            IconAt(card, "energy", FreshColour(p), 16f, 284f, 24f);
            BarAt(card, 46f, 291f, _cardWidth - 64f, 10f, FreshColour(p), p.Freshness / 100f);
            if (chosen) Ring(card);
        }

        static Color FreshColour(ClubPlayer p) => p.Freshness < 40f ? Negative : p.Freshness < 65f ? Warning : Positive;

        void FreePlace(Transform grid, int places)
        {
            var card = Card("FreePlace", grid, () => Go(ClubPage.Transfers));
            card.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.35f);
            IconAt(card, "plus", new Color(1f, 1f, 1f, 0.7f), _cardWidth * 0.5f - 40f, 90f, 80f);
            Label(card, places == 1 ? "1 free place" : $"{places} free places", 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white, 16f, 196f, _cardWidth - 32f, 32f);
            Label(card, "Find a player", 18, TextAnchor.MiddleCenter, FontStyle.Normal, ArcadeKit.OnBlue, 16f, 228f, _cardWidth - 32f, 28f);
        }

        /// <summary>Everything about one player, and everything the manager can do.</summary>
        void PlayerDetails(ClubPlayer p, float quality)
        {
            int id = p.Id;
            var head = NewRect("Head", _into);
            Size(head.gameObject, 0f, 218f);
            FaceAt(head, Actor(p), null, 2f, 2f, 190f, 212f);
            Label(head, p.Name, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 210f, 0f, 380f, 40f);
            Label(head, p.HomeGrown ? $"Age {p.Age}  ·  <color=#{Hex(Positive)}>own youth</color>" : $"Age {p.Age}", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 210f, 40f, 380f, 28f);
            Label(head, $"{p.Skill:0}", 66, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 210f, 66f, 110f, 76f);
            Label(head, $"up to {p.Potential}", 20, TextAnchor.MiddleLeft, FontStyle.Normal, ArcadeKit.OnBlue, 322f, 78f, 260f, 28f);
            BarAt(head, 322f, 110f, 258f, 20f, Accent, p.Skill / 100f, p.Potential / 100f);
            var trait = C.TraitOf(p); // STORY-001
            if (trait != PlayerTrait.None)
            {
                Label(head, PlayerTraits.Title(trait), 20, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 210f, 146f, 380f, 26f);
                var t = Label(head, PlayerTraits.Text(trait), 18, TextAnchor.UpperLeft, FontStyle.Normal, ArcadeKit.OnBlue, 210f, 172f, 376f, 46f);
                t.textWrappingMode = TMPro.TextWrappingModes.Normal;
            }

            var coach = p.CoachId != 0 ? C.FindCoach(p.CoachId) : null;
            bool done = p.Skill >= p.Potential - 0.01f;
            ValueRow("income", "Training", $"<color=#{Hex(Positive)}>+{C.DailyGain(p, quality):0.00}</color>/day", -1f, coach != null ? Positive : Warning,
                coach != null ? $"with {coach.Name}" : done ? "Can't get better" : "Trains alone (slow)");
            MoodRow(p);
            ValueRow("energy", "Freshness", $"{p.Freshness:0}", p.Freshness / 100f, FreshColour(p));
            ValueRow("money", "Wage", WageText(p.Wage, C.MarketWage(p), p.ContractEndDay), -1f, Gold, _sim.LeagueEnabled ? $"Worth ${Market.ValueOf(p):N0}" : null);

            var row = ButtonRow();
            bool train = C.CanTrainWith(p, _sim.Day, out _); // PLAY-002
            WideButton(row, train ? "Train together" : p.LastSessionDay >= _sim.Day ? "Trained today" : "Too tired to train", "play_tt", Accent, train, () => TrainTogether(new Trainee(p))).name = "Train";
            bool canTalk = C.CanTalk(p, _sim.Day, out int wait);
            WideButton(row, canTalk ? "Talk" : $"Talk {wait}d", "talk", ButtonBlue, canTalk, () =>
            {
                if (_sim.TryTalkToPlayer(id, out string r)) Toast($"You talk with {p.Name}: morale {p.Morale:0}");
                else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
            });
            SkillsRow(p); // TRAIN-001

            row = ButtonRow();
            bool picking = _programFor == id;
            WideButton(row, p.OwnProgram.HasValue ? $"Program: {TrainingPrograms.Rules(p.OwnProgram.Value).title}" : $"Squad: {TrainingPrograms.Rules(C.SquadProgram).title}", "quality", picking ? Accent : ButtonBlue, true,
                () => { _programFor = picking ? NoPicker : id; _dirty = true; });
            if (C.ProgramOf(p) == TrainingProgram.TalentCamp && !C.CampWorks(p, out string campOff)) // ECO-008
                Note($"<color=#{Hex(Warning)}>{campOff}</color>  ·  trains normally instead of the talent camp, free");
            if (picking) ProgramChoices(p);

            row = ButtonRow();
            if (_sim.LeagueEnabled && p.AskPrice > 0)
            {
                Cell(row, $"For sale: ${p.AskPrice:N0}", 200, 20, FontStyle.Bold, Gold);
                WideButton(row, "-10%", null, ButtonDark, true, () => SetPrice(id, p.AskPrice * 0.9f));
                WideButton(row, "+10%", null, ButtonDark, true, () => SetPrice(id, p.AskPrice * 1.1f));
                WideButton(row, "Keep", null, ButtonBlue, true, () => SetPrice(id, 0f), Sfx.UiBack);
                row = ButtonRow();
            }
            else if (_sim.LeagueEnabled)
            {
                bool can = Market.CanSell(p, _sim.Day, out string why);
                WideButton(row, "List for transfer", "transfer", ButtonDark, can, () => SetPrice(id, Market.ValueOf(p)));
                if (!can) Note(why);
            }
            WideButton(row, "Release", "close", ButtonDark, true, () => AskOver("RELEASE PLAYER", p.Lesson != null ? $"{p.Name} leaves the club at once. You get no money for it, and the running lesson is lost." : $"{p.Name} leaves the club at once. You get no money for it.", "Stay", "Release", ArcadeKit.CloseRed * 0.9f, true, () => _sim.TryReleasePlayer(id)));
        }
    }
}
