using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>One step of the basic tutorial: a target, a hint for how to reach it and a small cash reward.</summary>
    public sealed class Goal
    {
        /// <summary>Kept in saves: never change one.</summary>
        public string Id;
        public string Title;
        public string Hint;
        public int Reward;
        /// <summary>PACE-002: takes time or luck. Once its turn has come it stays open while the list goes on.</summary>
        public bool Open;
        /// <summary>Progress 0–1 (1 = done).</summary>
        public Func<ClubSimulation, float> Progress;
        /// <summary>"3 / 10" style text for the UI.</summary>
        public Func<ClubSimulation, string> Status;
    }

    /// <summary>
    /// Ordered goals that walk a new player through the core loop (UI-002). They come up in order; finishing one
    /// pays its reward and shows the next. The open ones (PACE-002) never hold up the others. Tunable here until a data asset is worth it.
    /// </summary>
    public static class Goals
    {
        /// <summary>Saved with the club: a save with an older list is carried over by <see cref="PaidBefore"/>.</summary>
        public const int ListVersion = 3;

        /// <summary>PACE-001 (DR-116): many small steps, so that something is reached every few days. PACE-002 (DR-117): the open goals.</summary>
        public static readonly IReadOnlyList<Goal> All = new List<Goal>
        {
            New("table2", "Place a second table", "SHOP → choose a table → tap a green spot in the hall.", 100, Tables, 2),
            New("squad3", "Sign three squad players", "CLUB → TEAM → Transfers. A team needs three players for a league match.", 100, s => s.Club.Players.Count, 3),
            New("members5", "Grow to 5 members", "Members join when they are happy. Keep the fee fair.", 100, Members, 5),
            New("play", "Play a match yourself", "Walk into the hall and press PLAY at a table. Winning isn't needed.", 100, s => s.Club.ManagerWins + s.Club.ManagerLosses, 1),
            New("members10", "Grow to 10 members", "Members join when they are happy. Keep the fee fair.", 150, Members, 10),
            New("table3", "Place a third table", "Every table gives room for more members.", 200, Tables, 3),
            New("train", "Train with a squad player", "CLUB → TEAM → Train together. It makes the player better.", 100, Trained, 1),
            Later(New("win1", "Win a league match", "CLUB → TEAM → Transfers. Stronger players win more: look at the scouted players every week.", 200, s => s.League.TotalWins, 1)),
            New("members15", "Grow to 15 members", "The hall panel says what would bring more members.", 200, Members, 15),
            New("courts2", "Enclose two courts with separators", "SHOP → Barriers. Put them round a table, so that balls stay on the court.", 200, Enclosed, 2),
            New("hall2", "Upgrade to Club Hall", "Open the Training Hall panel and press Upgrade.", 400, Level, 2),
            New("table4", "Place a fourth table", "Every table gives room for more members.", 250, Tables, 4),
            New("coach", "Hire a club coach", "CLUB → Staff. Coaches make members happier.", 200, s => Count(s, CoachRole.Club), 1),
            New("members20", "Grow to 20 members", "The hall panel says what would bring more members.", 250, Members, 20),
            Later(New("talent45", "Sign a player who can reach skill 45", "CLUB → TEAM → Transfers. \"Up to\" shows how good they can get.", 300, BestPotential, 45)),
            New("perfcoach", "Hire a performance coach", "CLUB → Staff. Trains up to 4 squad players faster.", 300, s => Count(s, CoachRole.Performance), 1),
            New("lounge", "Add a sofa and a water cooler", "SHOP → Seating and Café & shop. A place to rest draws more members.", 300, Lounge, 2),
            New("members30", "Grow to 30 members", "The hall panel says what would bring more members.", 400, Members, 30),
            New("rep10", "Reach reputation 10", "Reputation grows with hall level, happy members, squad skill and coaches.", 300, s => (int)s.Club.Reputation, 10),
            New("hall3", "Upgrade to Training Center", "Open the Training Hall panel and press Upgrade.", 800, Level, 3),
            Later(New("comptables", "Put in two competition tables", "EDIT HALL → tap a table → the button with the better table. Members pay more to play on it.", 500, CompetitionTables, 2)), // ECO-007
            Later(New("sponsor", "Sign your first sponsor", "The offers are in CLUB → MONEY → Sponsors. Win league matches: sponsors follow results.", 300, s => s.Club.Sponsors.Active.Count, 1)),
            Later(New("rep25", "Reach reputation 25", "Reputation grows with hall level, happy members, squad skill and coaches.", 500, s => (int)s.Club.Reputation, 25)),
            Later(New("members40", "Grow to 40 members", "More tables, a bigger hall and a good reputation bring more members.", 1000, Members, 40)),
            Later(New("skill40", "Train a player to skill 40", "Sign players who can get that far. Coaches and better tables speed up training.", 600, s => (int)BestSkill(s), 40)),
        };

        /// <summary>The ten goals of the first list, in their order: what a club that had finished each one was paid for.</summary>
        static readonly string[][] FirstList =
        {
            new[] { "members5" }, new[] { "table2" }, new[] { "hall2" }, new[] { "coach" }, new[] { "squad3" }, new[] { "perfcoach" },
            new[] { "rep10", "rep25" }, new[] { "skill40" }, new[] { "members10", "members15", "members20", "members30", "members40" }, new[] { "sponsor" },
        };

        /// <summary>The goals an older save has already been paid for; all of them once it had finished its list.</summary>
        public static IEnumerable<string> PaidBefore(int oldIndex)
        {
            if (oldIndex >= FirstList.Length) { foreach (var g in All) yield return g.Id; yield break; }
            for (int i = 0; i < oldIndex; i++) foreach (var id in FirstList[i]) yield return id;
        }

        /// <summary>The 22 goals of the second list, in their order (its saves know a place in it).</summary>
        static readonly string[] SecondList =
        {
            "table2", "squad3", "members5", "play", "members10", "table3", "train", "members15", "courts2", "hall2", "table4", "coach", "members20",
            "perfcoach", "lounge", "members30", "rep10", "hall3", "sponsor", "rep25", "members40", "skill40",
        };

        /// <summary>The goals a save of the second list has done at this place; all of today's once it had finished it.</summary>
        public static IEnumerable<string> DoneInSecondList(int index)
        {
            if (index >= SecondList.Length) { foreach (var g in All) yield return g.Id; yield break; }
            for (int i = 0; i < index; i++) yield return SecondList[i];
        }

        /// <summary>Goals that came after the third list (24 goals), whose saves know a place in it.</summary>
        public static bool IsNewInFourthList(string id) => id == "comptables";

        /// <summary>The goals a save of the third list has done at this place; all of today's once it had finished it.</summary>
        public static IEnumerable<string> DoneInThirdList(int index)
        {
            var old = new List<string>();
            foreach (var g in All) if (!IsNewInFourthList(g.Id)) old.Add(g.Id);
            if (index >= old.Count) { foreach (var g in All) yield return g.Id; yield break; }
            for (int i = 0; i < index; i++) yield return old[i];
        }

        /// <summary>Goals that came with the third list or later.</summary>
        public static bool IsNewInThirdList(string id) => Array.IndexOf(SecondList, id) < 0;

        static Goal Later(Goal g) { g.Open = true; return g; }

        static Goal New(string id, string title, string hint, int reward, Func<ClubSimulation, int> value, int target) => new Goal
        {
            Id = id, Title = title, Hint = hint, Reward = reward,
            Progress = s => Math.Min(1f, value(s) / (float)target),
            Status = s => $"{Math.Min(value(s), target)} / {target}",
        };

        static int Members(ClubSimulation s) => Hall(s)?.Members ?? 0;
        static int Tables(ClubSimulation s) => Hall(s)?.Tables ?? 0;
        static int CompetitionTables(ClubSimulation s)
        {
            int n = 0;
            if (Hall(s) != null) foreach (var t in Hall(s).TrainingTables()) if (t.Definition.quality >= 1.2f) n++;
            return n;
        }

        static int Level(ClubSimulation s) => Hall(s)?.Level ?? 0;
        static int Enclosed(ClubSimulation s) => Hall(s)?.EnclosedCourts ?? 0;

        static int Lounge(ClubSimulation s)
        {
            if (Hall(s) == null) return 0;
            var b = Hall(s).EvaluateHappiness();
            return Math.Min(1, b.loungeSofas) + Math.Min(1, b.waterCoolers);
        }

        static int Trained(ClubSimulation s)
        {
            int n = 0;
            foreach (var p in s.Club.Players) if (p.LastSessionDay > 0) n++;
            return n;
        }

        static FacilityState Hall(ClubSimulation s) => s.MainFacility;

        static int Count(ClubSimulation s, CoachRole role)
        {
            int n = 0;
            foreach (var c in s.Club.Coaches) if (c.Role == role) n++;
            return n;
        }

        static int BestPotential(ClubSimulation s)
        {
            int best = 0;
            foreach (var p in s.Club.Players) if (p.Potential > best) best = p.Potential;
            return best;
        }

        static float BestSkill(ClubSimulation s)
        {
            float best = 0f;
            foreach (var p in s.Club.Players) if (p.Skill > best) best = p.Skill;
            return best;
        }
    }
}
