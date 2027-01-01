using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    public enum TrainingMethod { Coach = 0, You = 1, Together = 2 }

    /// <summary>TRAIN-001: one finished piece of training (saved as it is).</summary>
    [Serializable]
    public class TrainingEntry
    {
        public int day, cost;
        /// <summary>The attribute; −1: all of them ("Train together").</summary>
        public int attribute = -1;
        public TrainingMethod method;
        /// <summary>The exercise's id; empty for training with the manager.</summary>
        public string exercise;
        public float before, after;
        public float Gain => after - before;
    }

    /// <summary>TRAIN-001: a player's training history: the last entries, the totals, and the overall rating over time (saved as it is).</summary>
    [Serializable]
    public class TrainingLog
    {
        public const int MaxEntries = 60, MaxPoints = 60, FirstStep = 7;
        public int sessions, invested;
        public List<TrainingEntry> entries = new List<TrainingEntry>();
        public List<int> days = new List<int>();
        public List<float> skills = new List<float>();
        public int step = FirstStep;

        internal void Add(TrainingEntry e)
        {
            entries.Add(e);
            if (entries.Count > MaxEntries) entries.RemoveAt(0);
            sessions++; invested += Math.Max(0, e.cost);
        }

        /// <summary>A point of the curve once a week; when there are too many, every second one goes and they come half as often.</summary>
        internal void Note(int day, float skill)
        {
            if (days.Count > 0 && day < days[days.Count - 1] + step) return;
            days.Add(day); skills.Add(skill);
            if (days.Count <= MaxPoints) return;
            for (int i = days.Count - 2; i > 0; i -= 2) { days.RemoveAt(i); skills.RemoveAt(i); }
            step *= 2;
        }

        /// <summary>A log from a save, without what can't be true.</summary>
        internal static TrainingLog Checked(TrainingLog l)
        {
            if (l == null) return new TrainingLog();
            l.entries = l.entries ?? new List<TrainingEntry>();
            l.entries.RemoveAll(e => e == null || e.attribute < -1 || e.attribute >= Attributes.Count || float.IsNaN(e.before) || float.IsNaN(e.after) || !Enum.IsDefined(typeof(TrainingMethod), e.method));
            if (l.days == null || l.skills == null || l.days.Count != l.skills.Count) { l.days = new List<int>(); l.skills = new List<float>(); }
            l.step = Mathf.Clamp(l.step, FirstStep, FirstStep * 4096); l.sessions = Math.Max(0, l.sessions); l.invested = Math.Max(0, l.invested);
            return l;
        }
    }

    /// <summary>TRAIN-001: a lesson a player is having (saved as it is).</summary>
    [Serializable]
    public class TrainingLesson
    {
        public string exercise;
        public int coach, startDay, endDay, cost;
        public TrainingExercise Exercise => TrainingExercises.Get(exercise);
        internal static TrainingLesson Checked(TrainingLesson l) => l == null || l.Exercise == null || l.endDay <= l.startDay ? null : l;
    }

    /// <summary>How a lesson ended.</summary>
    public enum LessonEnd { Nothing, Better, MuchBetter, PaidBack }

    /// <summary>
    /// TRAIN-001 (DR-141): lessons with a coach for one attribute. Paid at the start, decided at the end: coach, field, hall,
    /// age, mood, freshness and the way still to go count. Its luck comes from player and day, so the club's own random
    /// numbers stay as they are and loading again changes nothing.
    /// </summary>
    public sealed class PlayerTraining
    {
        /// <summary>A day of a lesson is worth this many normal training days (on top of them).</summary>
        public const float WorthPerDay = 0.4f;
        public const float FieldGain = 1.35f, FieldChance = 0.1f, ClubCoachShare = 0.6f, MuchBetterGain = 1.6f, MuchBetterShare = 0.2f;
        public const int RepeatDays = 14;
        public const float RepeatShare = 0.8f, RepeatLeast = 0.3f;
        public const float MinFreshness = 30f, FreshnessPerDay = 2f;
        /// <summary>A session with the manager for one attribute is worth this share of "Train together".</summary>
        public const float YouShare = 0.6f;

        readonly Club _club;
        internal PlayerTraining(Club club) => _club = club;

        /// <summary>A lesson is over: player, exercise, how it ended, the attribute before and after.</summary>
        public event Action<ClubPlayer, TrainingExercise, LessonEnd, float, float> Ended;

        /// <summary>Gives this coach lessons to our squad: performance coaches of the main hall all, club coaches there the easy ones.</summary>
        public bool CanTeach(Coach c, TrainingExercise e) => c != null && e != null && (_club.TrainsSquad(c) || c.Role == CoachRole.Club && e.Easy && _club.InMainHall(c));

        /// <summary>The player this coach has a lesson with (null: free).</summary>
        public ClubPlayer BusyWith(Coach c)
        {
            foreach (var p in _club.Players) if (p.Lesson != null && p.Lesson.coach == c.Id) return p;
            return null;
        }

        /// <summary>Everybody who can give this exercise, the best first.</summary>
        public List<Coach> CoachesFor(TrainingExercise e)
        {
            var l = new List<Coach>();
            foreach (var c in _club.Coaches) if (CanTeach(c, e)) l.Add(c);
            l.Sort((a, b) => { int k = Strength(b, e).CompareTo(Strength(a, e)); return k != 0 ? k : a.Id.CompareTo(b.Id); });
            return l;
        }

        float Strength(Coach c, TrainingExercise e) =>
            (_club.Settings.coachFactorBase + _club.Settings.coachFactorPerStar * c.Stars) * (c.Role == CoachRole.Club ? ClubCoachShare : 1f) * (CoachFields.Knows(c, e.Attribute) ? FieldGain : 1f);

        /// <summary>High values rise slowly: 1 up to 70, 0.6 at 85, 0.25 at 100.</summary>
        public static float LevelFactor(float value) => value <= 70f ? 1f : value <= 85f ? Mathf.Lerp(1f, 0.6f, (value - 70f) / 15f) : Mathf.Lerp(0.6f, 0.25f, (value - 85f) / 15f);

        /// <summary>The same exercise again within two weeks brings less each time.</summary>
        public static float RepeatFactor(ClubPlayer p, TrainingExercise e, int day, out int times)
        {
            times = 0;
            foreach (var x in p.Log.entries) if (x.exercise == e.Id && x.day > day - RepeatDays) times++;
            return Mathf.Max(RepeatLeast, Mathf.Pow(RepeatShare, times));
        }

        /// <summary>The fee. It rises with the attribute, steeply from 70 on, and with the coach's stars.</summary>
        public int Cost(ClubPlayer p, TrainingExercise e, Coach c)
        {
            float v = Athlete.Of(p)[e.Attribute], over = Mathf.Max(0f, v - 70f) / 12f;
            float perDay = (12f + v * v * 0.02f) * (1f + Mathf.Pow(over, 1.5f));
            float cost = perDay * e.Days * (0.8f + 0.2f * e.Difficulty) * (0.7f + 0.1f * (c?.Stars ?? 3));
            float step = cost >= 1000f ? 50f : cost >= 200f ? 10f : 5f;
            return Mathf.Max(5, Mathf.RoundToInt(cost / step) * (int)step);
        }

        /// <summary>The chance that the lesson brings something.</summary>
        public float Chance(ClubPlayer p, TrainingExercise e, Coach c)
        {
            float v = Athlete.Of(p)[e.Attribute];
            return Mathf.Clamp(0.56f + 0.06f * c.Stars - 0.1f * (e.Difficulty - 1) - 0.006f * Mathf.Max(0f, v - 70f) + 0.002f * (p.Freshness - 60f)
                               + (CoachFields.Knows(c, e.Attribute) ? FieldChance : 0f), 0.25f, 0.95f);
        }

        /// <summary>Points the attribute rises by when the lesson works.</summary>
        public float Gain(ClubPlayer p, TrainingExercise e, Coach c, int day, float hallQuality)
        {
            float own = _club.TrainingFactor(p);
            if (own <= 0f) return 0f;
            var who = Athlete.Of(p);
            float v = who[e.Attribute], room = Mathf.Clamp01((who.Ceiling(e.Attribute) - v) / 10f);
            float points = _club.DailyGain(p, hallQuality) / own * Strength(c, e) * WorthPerDay * e.Days * (0.6f + 0.2f * e.Difficulty)
                / Attributes.Weight(e.Attribute) * LevelFactor(v) * room * RepeatFactor(p, e, day, out _);
            return Mathf.Max(0f, who.Improve(e.Attribute, points)); // (a copy: how much of it there is room for)
        }

        /// <summary>A session with the manager for one attribute: the points <paramref name="stars"/> stars bring now. Again within two weeks brings less.</summary>
        public float YouGain(ClubPlayer p, PlayerAttribute a, int stars, int day, float hallQuality)
        {
            int times = 0;
            foreach (var x in p.Log.entries) if (x.method == TrainingMethod.You && x.attribute == (int)a && x.day > day - RepeatDays) times++;
            var who = Athlete.Of(p);
            float v = who[a], room = Mathf.Clamp01((who.Ceiling(a) - v) / 10f);
            float points = _club.DailyGain(p, hallQuality) * _club.Settings.managerTraining.daysPerStar * stars * YouShare / Attributes.Weight(a)
                * LevelFactor(v) * room * Mathf.Max(RepeatLeast, Mathf.Pow(RepeatShare, times));
            return Mathf.Max(0f, who.Improve(a, points));
        }

        public bool CanStart(ClubPlayer p, TrainingExercise e, Coach c, int day, Ledger ledger, out string reason)
        {
            reason = !_club.AttributesEnabled || p == null || e == null || !_club.Has(p) ? "Unknown player"
                : p.Lesson != null ? $"{p.Name} has a lesson until day {p.Lesson.endDay}"
                : p.RetireDay >= 0 ? $"{p.Name} is about to stop playing"
                : p.Freshness < MinFreshness ? $"{p.Name} is too tired for a lesson: a rest helps"
                : p.Skill >= p.Potential - 0.01f || Athlete.Of(p).Ceiling(e.Attribute) - Athlete.Of(p)[e.Attribute] < 0.05f ? LittleRoom(p, e.Attribute)
                : !CanTeach(c, e) ? "No coach for this exercise"
                : BusyWith(c) is ClubPlayer other ? $"{c.Name} is busy with {other.Name}"
                : ledger == null || !ledger.CanAfford(Cost(p, e, c)) ? "Not enough money" : null;
            return reason == null;
        }

        /// <summary>Why training <paramref name="a"/> brings (almost) nothing, and what to do instead.</summary>
        public static string LittleRoom(ClubPlayer p, PlayerAttribute a) =>
            NearPotential(p) ? $"{p.Name}: {p.Skill:0} of {p.Potential} at most. Train a player with more room to grow."
            : NearCeiling(p, a) ? $"{p.Name}: at most {Athlete.Of(p).Ceiling(a):0} here. Train another skill."
            : $"{p.Name}: this brings almost nothing now. Try another exercise or skill.";
        /// <summary>The same in a few words, for a session with the manager.</summary>
        public static string LittleRoomShort(ClubPlayer p, PlayerAttribute a) =>
            NearPotential(p) ? $"almost nothing  ·  {p.Skill:0} of {p.Potential} at most"
            : NearCeiling(p, a) ? $"almost nothing  ·  at most {Athlete.Of(p).Ceiling(a):0} here" : "almost nothing now";
        static bool NearPotential(ClubPlayer p) => p.Potential - p.Skill <= 5f;
        static bool NearCeiling(ClubPlayer p, PlayerAttribute a) { var who = Athlete.Of(p); return who.Ceiling(a) - who[a] <= 3f; }

        internal bool TryStart(ClubPlayer p, TrainingExercise e, Coach c, int day, Ledger ledger, out string reason)
        {
            if (!CanStart(p, e, c, day, ledger, out reason)) return false;
            int cost = Cost(p, e, c);
            if (!ledger.TrySpend(cost, $"Lesson for {p.Name}", FinanceCategory.Training)) { reason = "Not enough money"; return false; }
            p.Lesson = new TrainingLesson { exercise = e.Id, coach = c.Id, startDay = day, endDay = day + e.Days, cost = cost };
            p.Freshness = TrainingPrograms.Clamp(p.Freshness - FreshnessPerDay * e.Days);
            return true;
        }

        /// <summary>Lessons whose coach is gone end at once; the fee comes back.</summary>
        internal void CheckCoaches(Ledger ledger)
        {
            foreach (var p in new List<ClubPlayer>(_club.Players))
            {
                var l = p.Lesson;
                if (l == null || CanTeach(_club.FindCoach(l.coach), l.Exercise)) continue;
                p.Lesson = null;
                ledger.Add(l.cost, $"Lesson for {p.Name} paid back", FinanceCategory.Training);
                float v = Athlete.Of(p)[l.Exercise.Attribute];
                Ended?.Invoke(p, l.Exercise, LessonEnd.PaidBack, v, v);
            }
        }

        internal void AdvanceDay(int day, Ledger ledger, float hallQuality)
        {
            if (!_club.AttributesEnabled) return;
            CheckCoaches(ledger);
            foreach (var p in new List<ClubPlayer>(_club.Players))
            {
                if (p.Lesson != null && day >= p.Lesson.endDay) Finish(p, day, hallQuality);
                p.Log.Note(day, p.Skill);
            }
        }

        void Finish(ClubPlayer p, int day, float hallQuality)
        {
            var l = p.Lesson; var e = l.Exercise; var c = _club.FindCoach(l.coach);
            p.Lesson = null;
            var luck = new SimRandom((uint)(p.Id * 73856093 ^ l.startDay * 19349663) | 1u);
            luck.NextUInt(); luck.NextUInt();
            float roll = luck.NextFloat(), chance = Chance(p, e, c), before = Athlete.Of(p)[e.Attribute];
            var end = roll >= chance ? LessonEnd.Nothing : roll < chance * MuchBetterShare ? LessonEnd.MuchBetter : LessonEnd.Better;
            if (end != LessonEnd.Nothing) Improve(p, e.Attribute, Gain(p, e, c, day, hallQuality) * (end == LessonEnd.MuchBetter ? MuchBetterGain : 1f));
            float after = Athlete.Of(p)[e.Attribute];
            p.Log.Add(new TrainingEntry { day = day, cost = l.cost, attribute = (int)e.Attribute, method = TrainingMethod.Coach, exercise = e.Id, before = before, after = after });
            Ended?.Invoke(p, e, end, before, after);
        }

        /// <summary>One attribute of a squad player gets better. Returns the points.</summary>
        internal static float Improve(ClubPlayer p, PlayerAttribute a, float by)
        {
            var who = Athlete.Of(p);
            by = who.Improve(a, by);
            if (by > 0f) { p.Skill = who.Skill; p.Trained = who.Trained; }
            return by;
        }
    }
}
