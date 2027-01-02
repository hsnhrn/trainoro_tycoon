using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>YOUTH-001: a child of the youth group.</summary>
    [Serializable]
    public class YouthChild
    {
        public int id, age, birthDay;      // birthDay: the club day of the next birthday
        public string name;
        public float skill, joinedSkill;
        public int potential, joinedDay, lastLessonDay = -9999;
        public float[] trained; // TRAIN-001
        public int face; // CHAR-011
        public PlayerTrait Trait => PlayerTraits.Of(id);
    }

    /// <summary>
    /// YOUTH-001 (DR-103): the youth group. Children of 9 and older join by themselves, learn every day, grow a year older
    /// every <see cref="YearDays"/> days, play a youth cup, and can move up to the squad from 13. A squad player can be their
    /// mentor, and the manager gives lessons. At 17 they leave if nobody took them. Off by default (tests).
    /// </summary>
    public sealed class Youth
    {
        public const int Places = 6, OpenPrice = 1500, CostPerChild = 4, YearDays = 60, CupEvery = 60, CupClubs = 8;
        public const int SquadAge = 13, LeaveAge = 17, LessonEvery = 5;
        public const float BaseGain = 0.115f, MentorGain = 1.35f, MentorSlowdown = 0.85f, LessonSkill = 1f, LessonPoints = 4f;

        readonly ClubSimulation _sim;
        readonly SimRandom _rng;
        readonly List<YouthChild> _children = new List<YouthChild>();
        int _nextArrival;

        public bool Enabled { get; set; }
        public bool IsOpen { get; private set; }
        public IReadOnlyList<YouthChild> Children => _children;
        public int MentorId { get; private set; }
        public int NextCupDay { get; private set; }
        public int CupsWon { get; private set; }
        public int Graduates { get; private set; }
        /// <summary>The last youth cup: 0 = none yet, else our place.</summary>
        public int LastCupPlace { get; private set; }

        public event Action Changed;
        /// <summary>Something to tell (text, is it a success to celebrate).</summary>
        public event Action<string, bool> News;

        public Youth(ClubSimulation sim, uint seed) { _sim = sim; _rng = new SimRandom(seed); }

        public int DayCost => IsOpen ? CostPerChild * _children.Count : 0;
        public ClubPlayer Mentor => MentorId == 0 ? null : Squad(MentorId);
        ClubPlayer Squad(int id) { foreach (var p in _sim.Club.Players) if (p.Id == id) return p; return null; }
        YouthChild Find(int id) => _children.Find(c => c.id == id);

        public bool TryOpen()
        {
            if (IsOpen || !Enabled || !_sim.Ledger.TrySpend(OpenPrice, "Youth group", FinanceCategory.Training)) return false;
            IsOpen = true;
            for (int i = 0; i < 2; i++) Arrive(null); // two children wait at the door already
            _nextArrival = _sim.Day + _rng.Range(8, 15);
            NextCupDay = _sim.Day + CupEvery;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Skill a child gains a day: less near the potential, more with a mentor.</summary>
        public float DailyGain(YouthChild c)
        {
            float gap = Mathf.Clamp01((c.potential - c.skill) / 20f);
            var t = _sim.Club.TraitsEnabled ? c.Trait : PlayerTrait.None;
            return BaseGain * gap * (Mentor != null ? MentorGain : 1f) * (t == PlayerTrait.TrainsHard ? PlayerTraits.HardGain : t == PlayerTrait.EasyGoing ? PlayerTraits.EasyGain : 1f);
        }

        /// <summary>A squad player looks after the children (and has less time for the own training); 0: nobody.</summary>
        public void SetMentor(int playerId)
        {
            MentorId = playerId != 0 && Squad(playerId) != null ? playerId : 0;
            Changed?.Invoke();
        }

        /// <summary>Training speed of a squad player who is the mentor.</summary>
        internal float SquadFactor(ClubPlayer p) => IsOpen && MentorId == p.Id ? MentorSlowdown : 1f;

        public int LessonWait(YouthChild c) => Math.Max(0, c.lastLessonDay + LessonEvery - _sim.Day);
        /// <summary>The manager plays with a child for an hour.</summary>
        public bool TryLesson(int id)
        {
            var c = Find(id);
            if (c == null || LessonWait(c) > 0 || c.skill >= c.potential) return false;
            c.lastLessonDay = _sim.Day;
            float goal = Mathf.Min(c.potential, c.skill + LessonSkill);
            if (_sim.Club.AttributesEnabled) // TRAIN-001: what they can least gets the most of it; the overall rating rises as ever
            {
                var who = Athlete.Of(c); var a = who.Weakest;
                if (who.Improve(a, LessonPoints) > 0f) { c.skill = Mathf.Min(goal, who.Skill); c.trained = who.Trained; }
            }
            c.skill = goal;
            Changed?.Invoke();
            return true;
        }

        public bool CanMoveUp(YouthChild c, out string reason)
        {
            if (c.age < SquadAge) { reason = $"From {SquadAge} years"; return false; }
            if (_sim.Club.Players.Count >= _sim.Club.Settings.maxPlayers) { reason = $"Squad full ({_sim.Club.Settings.maxPlayers})"; return false; }
            reason = null;
            return true;
        }

        /// <summary>From the youth group into the squad: no signing fee, a small first wage and a happy player.</summary>
        public ClubPlayer TryMoveUp(int id)
        {
            var c = Find(id);
            if (c == null || !CanMoveUp(c, out _)) return null;
            _children.Remove(c);
            var p = _sim.Club.TakeHomeGrown(c, _sim.Day);
            Graduates++;
            Changed?.Invoke();
            return p;
        }

        /// <summary>A child of a letter (STORY-001) joins the group; false without a group or a free place.</summary>
        internal YouthChild TakeIn(string name, int age)
        {
            if (!IsOpen || _children.Count >= Places) return null;
            var c = Arrive(name);
            c.age = age; c.potential = _rng.Range(62, 90);
            Changed?.Invoke();
            return c;
        }

        YouthChild Arrive(string name)
        {
            int rep = Mathf.RoundToInt(_sim.Club.Reputation);
            var c = new YouthChild
            {
                id = _sim.Club.NewId(), name = name ?? NameGenerator.Next(_rng), age = _rng.Range(9, 12), skill = _rng.Range(2, 9),
                potential = Math.Min(97, _rng.Range(38, 71) + rep / 4), joinedDay = _sim.Day, birthDay = _sim.Day + _rng.Range(15, YearDays + 1),
            };
            c.joinedSkill = c.skill;
            _children.Add(c);
            return c;
        }

        internal void AdvanceDay()
        {
            if (!Enabled || !IsOpen) return;
            int day = _sim.Day;
            if (DayCost > 0) _sim.Ledger.Add(-DayCost, "Youth group", FinanceCategory.Training);
            if (MentorId != 0 && Mentor == null) { MentorId = 0; News?.Invoke("The youth group has lost its mentor", false); }
            for (int i = _children.Count - 1; i >= 0; i--)
            {
                var c = _children[i];
                c.skill = Mathf.Min(c.potential, c.skill + DailyGain(c));
                if (day < c.birthDay) continue;
                c.birthDay += YearDays;
                c.age++;
                if (c.age == SquadAge) News?.Invoke($"{c.name} is {SquadAge} now and may join the squad", false);
                else if (c.age == LeaveAge - 1) News?.Invoke($"{c.name} is {c.age}: take them into the squad within {YearDays} days, or they leave", false);
                else if (c.age >= LeaveAge)
                {
                    _children.RemoveAt(i);
                    int fee = Honours.Round(20f * c.skill);
                    _sim.Ledger.Add(fee, $"Training fee for {c.name}", FinanceCategory.Transfers);
                    News?.Invoke($"{c.name} leaves the youth group for another club, which pays ${fee:N0}", false);
                }
            }
            if (day >= _nextArrival)
            {
                _nextArrival = day + _rng.Range(12, 23);
                if (_children.Count < Places) { var c = Arrive(null); News?.Invoke($"{c.name} joins the youth group", false); }
            }
            if (day >= NextCupDay) PlayCup();
            Changed?.Invoke();
        }

        /// <summary>Strength of our cup team: the best three children (a missing one counts 3).</summary>
        public float CupStrength
        {
            get
            {
                var s = new List<float>();
                foreach (var c in _children) s.Add(c.skill);
                while (s.Count < 3) s.Add(3f);
                s.Sort((a, b) => b.CompareTo(a));
                return (s[0] + s[1] + s[2]) / 3f;
            }
        }

        void PlayCup()
        {
            NextCupDay = _sim.Day + CupEvery;
            if (_children.Count == 0) return;
            float ours = CupStrength + _rng.Range(-30, 31) / 10f;
            int place = 1;
            for (int i = 0; i < CupClubs - 1; i++) if (_rng.Range(80, 330) / 10f + _rng.Range(-30, 31) / 10f > ours) place++;
            LastCupPlace = place;
            if (place == 1) CupsWon++;
            int prize = place == 1 ? 600 : place == 2 ? 300 : place == 3 ? 150 : 0;
            if (prize > 0) _sim.Ledger.Add(prize, "Youth cup", FinanceCategory.Prizes);
            if (place <= 3) _sim.Club.NudgeReputation(place == 1 ? 1f : 0.4f);
            News?.Invoke(place == 1 ? $"Your children win the youth cup! +${prize:N0}" : $"Youth cup: place {place} of {CupClubs}" + (prize > 0 ? $", +${prize:N0}" : ""), place == 1);
        }

        // ---------------------------------------------------------------- Save

        public YouthSaveData ToSaveData() => new YouthSaveData
        {
            open = IsOpen, rngState = _rng.State, nextArrival = _nextArrival, nextCup = NextCupDay, mentor = MentorId, cupsWon = CupsWon, graduates = Graduates,
            lastPlace = LastCupPlace, children = new List<YouthChild>(_children),
        };

        public void Restore(YouthSaveData d)
        {
            _children.Clear();
            d ??= new YouthSaveData();
            IsOpen = d.open;
            if (d.rngState != 0) _rng.Restore(d.rngState);
            _nextArrival = IsOpen ? Mathf.Clamp(d.nextArrival, _sim.Day, _sim.Day + 30) : 0;
            NextCupDay = IsOpen ? Mathf.Clamp(d.nextCup, _sim.Day, _sim.Day + CupEvery) : 0;
            MentorId = d.mentor; CupsWon = Math.Max(0, d.cupsWon); Graduates = Math.Max(0, d.graduates); LastCupPlace = Mathf.Clamp(d.lastPlace, 0, CupClubs);
            if (d.children != null)
                foreach (var c in d.children)
                {
                    if (c == null || c.id <= 0 || _children.Count >= Places || Find(c.id) != null) continue;
                    if (string.IsNullOrEmpty(c.name)) c.name = "Kim";
                    if (float.IsNaN(c.skill)) c.skill = 5f;
                    c.potential = Mathf.Clamp(c.potential, 10, 98); c.skill = Mathf.Clamp(c.skill, 1f, c.potential); c.age = Mathf.Clamp(c.age, 8, LeaveAge - 1);
                    c.birthDay = Mathf.Clamp(c.birthDay, _sim.Day, _sim.Day + YearDays);
                    c.face = PlayerFaces.Checked(c.face);
                    _children.Add(c);
                }
            Changed?.Invoke();
        }
    }
}
