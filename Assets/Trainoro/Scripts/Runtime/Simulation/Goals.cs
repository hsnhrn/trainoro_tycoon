using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>One step of the basic tutorial: a target, a hint for how to reach it and a small cash reward.</summary>
    public sealed class Goal
    {
        public string Title;
        public string Hint;
        public int Reward;
        /// <summary>Progress 0–1 (1 = done).</summary>
        public Func<ClubSimulation, float> Progress;
        /// <summary>"3 / 10" style text for the UI.</summary>
        public Func<ClubSimulation, string> Status;
    }

    /// <summary>
    /// Ordered goals that walk a new player through the core loop (UI-002). They complete in order; finishing one
    /// pays its reward and shows the next. Tunable here until a data asset is worth it.
    /// </summary>
    public static class Goals
    {
        public static readonly IReadOnlyList<Goal> All = new List<Goal>
        {
            New("Grow to 8 members", "Members join when they are happy. Keep the fee fair.", 100,
                s => Hall(s)?.Members ?? 0, 8),
            New("Place a second table", "SHOP → choose a table → tap a green spot in the hall.", 150,
                s => Hall(s)?.Tables ?? 0, 2),
            New("Upgrade to Club Hall", "Open the Training Hall panel and press Upgrade.", 250,
                s => Hall(s)?.Level ?? 0, 2),
            New("Hire a club coach", "CLUB → Staff. Coaches make members happier.", 200,
                s => Count(s, CoachRole.Club), 1),
            New("Sign a squad player", "CLUB → Squad. Better players raise reputation.", 200,
                s => s.Club.Players.Count, 1),
            New("Hire a performance coach", "CLUB → Staff. Trains up to 4 squad players faster.", 300,
                s => Count(s, CoachRole.Performance), 1),
            New("Reach reputation 25", "Reputation grows with hall level, happy members, squad skill and coaches.", 500,
                s => (int)s.Club.Reputation, 25),
            New("Train a player to skill 40", "Higher hall level, better tables and coaches speed up training.", 600,
                s => (int)BestSkill(s), 40),
            New("Grow to 40 members", "More tables, a bigger hall and a good reputation bring more members.", 1000,
                s => Hall(s)?.Members ?? 0, 40),
            New("Sign your first sponsor", "CLUB → Sponsors. Companies make offers once the reputation reaches 10.", 300,
                s => s.Club.Sponsors.Active.Count, 1),
        };

        static Goal New(string title, string hint, int reward, Func<ClubSimulation, int> value, int target) => new Goal
        {
            Title = title, Hint = hint, Reward = reward,
            Progress = s => Math.Min(1f, value(s) / (float)target),
            Status = s => $"{Math.Min(value(s), target)} / {target}",
        };

        static FacilityState Hall(ClubSimulation s) => s.MainFacility;

        static int Count(ClubSimulation s, CoachRole role)
        {
            int n = 0;
            foreach (var c in s.Club.Coaches) if (c.Role == role) n++;
            return n;
        }

        static float BestSkill(ClubSimulation s)
        {
            float best = 0f;
            foreach (var p in s.Club.Players) if (p.Skill > best) best = p.Skill;
            return best;
        }
    }
}
