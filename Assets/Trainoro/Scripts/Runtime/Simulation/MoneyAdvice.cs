using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    public enum MoneyUseKind { Tables, Table, Stage, Player, Lesson, Club }

    /// <summary>ECO-010: one thing the club could buy now. The texts are ready to show (English, translated on screen).</summary>
    public sealed class MoneyUse
    {
        public MoneyUseKind Kind;
        public string Title, Effect;
        public int Cost;
        /// <summary>Days until it has earned its price; 0: can't be calculated, so nothing is said.</summary>
        public int PayDays;
        /// <summary>The player (squad or scouted) it is about; 0: none.</summary>
        public int PlayerId;
        /// <summary>The coach of a lesson.</summary>
        public int CoachId;
        /// <summary>The lesson's exercise, or the club on the map.</summary>
        public string Id;
    }

    /// <summary>ECO-010: a hall upgrade the player was told about (saved).</summary>
    [Serializable]
    public class MoneyNews
    {
        public string key;
        /// <summary>The first day the message was on screen; -1: not yet.</summary>
        public int shownDay = -1;
        public bool reminder, tapped;
    }

    /// <summary>
    /// ECO-010: says what the club's money can do. Once per hall stage there is a message when it can be paid, and one reminder;
    /// CLUB → MONEY lists up to three purchases. Silent while money is short. It never buys anything.
    /// </summary>
    public sealed class MoneyAdvice
    {
        /// <summary>Days of running costs that stay in the bank.</summary>
        public const int ReserveDays = 5;
        public const int ShowDays = 3, ReminderAfter = 15, Most = 3;

        readonly ClubSimulation _sim;
        readonly List<MoneyNews> _news = new List<MoneyNews>();
        public MoneyAdvice(ClubSimulation sim) => _sim = sim;

        /// <summary>What all halls and wages cost for <see cref="ReserveDays"/> days.</summary>
        public int Reserve
        {
            get
            {
                int day = 0;
                foreach (var f in _sim.Facilities) { var r = _sim.RunningDayOf(f); day += r.Upkeep + r.Wages + r.Other; }
                return Math.Max(0, day) * ReserveDays;
            }
        }

        /// <summary>Saving is right now: in debt, or every day loses money.</summary>
        public bool Silent => _sim.GameOver || _sim.Ledger.Money <= 0 || _sim.DebtDays > 0 || _sim.RunningNet < 0;

        // ---------------------------------------------------------------- The message about a hall upgrade

        /// <summary>The next payment of this hall; 0: none (built, building, or the first upgrade, which the tutorial's tip announces).</summary>
        static int NextPayment(FacilityState f) =>
            f.IsMaxLevel || f.IsUpgrading || f.Level < 2 ? 0 : f.NextUpgradeStage != null ? f.NextStagePrice : f.UpgradeLeftToPay;

        static string KeyOf(FacilityState f) => $"{f.Id}:{f.Level}:{f.UpgradeStagesPaid}";

        /// <summary>After each day: what can be paid for the first time, and whose reminder is due.</summary>
        internal void AdvanceDay()
        {
            _news.RemoveAll(n => HallOf(n) == null);
            foreach (var n in _news)
                if (!n.reminder && n.shownDay >= 0 && _sim.Day >= n.shownDay + ReminderAfter) { n.reminder = true; n.shownDay = -1; n.tapped = false; }
            int spare = -1;
            foreach (var f in _sim.Facilities)
            {
                int cost = NextPayment(f);
                if (cost <= 0 || cost > _sim.Ledger.Money || _news.Exists(n => n.key == KeyOf(f))) continue; // (cheap checks first)
                if (spare < 0) { if (Silent) return; spare = Math.Max(0, _sim.Ledger.Money - Reserve); }
                if (cost <= spare) _news.Add(new MoneyNews { key = KeyOf(f) });
            }
        }

        FacilityState HallOf(MoneyNews n)
        {
            foreach (var f in _sim.Facilities) if (NextPayment(f) > 0 && KeyOf(f) == n.key) return f;
            return null;
        }

        /// <summary>The message to show now and its hall, or null.</summary>
        public MoneyNews Open(out FacilityState hall)
        {
            hall = null;
            foreach (var n in _news)
            {
                if (n.tapped || n.shownDay >= 0 && _sim.Day >= n.shownDay + ShowDays) continue;
                var f = HallOf(n);
                if (f == null || Silent || NextPayment(f) > _sim.Ledger.Money - Reserve) continue;
                hall = f;
                return n;
            }
            return null;
        }

        /// <summary>It is on screen: its days run from now on.</summary>
        public void Shown(MoneyNews n) { if (n != null && n.shownDay < 0) n.shownDay = _sim.Day; }

        /// <summary>Tapped: gone until the reminder.</summary>
        public void Tapped(MoneyNews n) { if (n == null) return; Shown(n); n.tapped = true; }

        /// <summary>The whole upgrade can be paid and the reserve stays (otherwise a stage is the better offer).</summary>
        public bool CanPayAll(FacilityState f) => f.CanUpgrade(_sim.Ledger, out _) && f.UpgradeLeftToPay <= _sim.Ledger.Money - Reserve;

        // ---------------------------------------------------------------- The list on CLUB → MONEY

        /// <summary>The best purchases for this hall and the club, at most three: first what pays for itself soonest.</summary>
        public List<MoneyUse> List(FacilityState hall)
        {
            var list = new List<MoneyUse>();
            if (hall == null || Silent) return list;
            int spare = _sim.Ledger.Money - Reserve;
            if (spare <= 0) return list;
            void Add(MoneyUse u) { if (u != null && u.Cost > 0 && u.Cost <= spare) list.Add(u); }
            Add(Tables(hall, spare));
            Add(Table(hall, spare));
            list.Sort((a, b) => a.PayDays.CompareTo(b.PayDays));
            Add(Stage(hall));
            if (hall == _sim.MainFacility) { Add(Player()); Add(Lesson(spare)); }
            Add(NextClub(spare));
            if (list.Count > Most) list.RemoveRange(Most, list.Count - Most);
            return list;
        }

        /// <summary>The next payment of the hall's upgrade, for "what to save for"; null: nothing to pay.</summary>
        public MoneyUse Stage(FacilityState f)
        {
            if (f == null || f.IsMaxLevel || f.IsUpgrading) return null;
            var s = f.NextUpgradeStage;
            bool all = s == null || f.UpgradeStagesPaid == f.UpgradeStageCount - 1 || CanPayAll(f);
            return all
                ? new MoneyUse { Kind = MoneyUseKind.Stage, Title = f.Next.title, Effect = "the building work for the next hall level starts", Cost = f.UpgradeLeftToPay }
                : new MoneyUse { Kind = MoneyUseKind.Stage, Title = s.title, Effect = s.BenefitText, Cost = f.NextStagePrice };
        }

        static MoneyUse Tables(FacilityState f, int spare)
        {
            if (!f.BetterTables(spare, out var better, out int n, out int cost, out int gain)) return null;
            return new MoneyUse
            {
                Kind = MoneyUseKind.Tables, Title = n == 1 ? "A better table" : $"{n} better tables", Cost = cost, PayDays = Mathf.CeilToInt(cost / (float)gain),
                Effect = $"{better.displayName}: about +${gain:N0} a day",
            };
        }

        static MoneyUse Table(FacilityState f, int spare)
        {
            int members = f.MembersWithAnotherTable;
            if (members <= 0) return null;
            EquipmentDefinition best = null;
            foreach (var id in new[] { "table_competition", "table_training", "table_club" })
            {
                var d = f.RoomRules.FindItem(id);
                if (d != null && f.Unlocked(d) && d.price <= spare) { best = d; break; }
            }
            int gain = members * f.MemberFee;
            return best == null || gain <= 0 ? null : new MoneyUse
            {
                Kind = MoneyUseKind.Table, Title = "Another table", Cost = best.price, PayDays = Mathf.CeilToInt(best.price / (float)gain),
                Effect = $"{best.displayName}: room for about {members} more members",
            };
        }

        MoneyUse Player()
        {
            var tip = _sim.Club.ScoutTip(_sim.Ledger.Money, out var old);
            return tip == null ? null : new MoneyUse
            {
                Kind = MoneyUseKind.Player, Title = $"Sign {tip.Name}", PlayerId = tip.Id, Cost = _sim.Club.PlayerSigningFee(tip),
                Effect = old != null ? $"Skill {tip.Skill:0}, up to {tip.Potential}: better than {old.Name}" : $"Skill {tip.Skill:0}, up to {tip.Potential}: makes your squad stronger",
            };
        }

        /// <summary>A lesson for the player with the most room to grow: the exercise and coach that bring the most for them.</summary>
        MoneyUse Lesson(int spare)
        {
            var club = _sim.Club; var t = club.Training;
            if (!club.AttributesEnabled || club.Coaches.Count == 0) return null;
            var players = new List<ClubPlayer>(club.Players);
            players.RemoveAll(p => p.Lesson != null || p.Potential - p.Skill <= 5f);
            players.Sort((a, b) => (b.Potential - b.Skill).CompareTo(a.Potential - a.Skill));
            float quality = _sim.MainFacility?.TrainingQuality ?? 1f;
            foreach (var p in players)
            {
                TrainingExercise best = null; Coach by = null; float most = 0f;
                foreach (var e in TrainingExercises.All)
                    foreach (var c in club.Coaches)
                    {
                        if (!t.CanStart(p, e, c, _sim.Day, _sim.Ledger, out _) || t.Cost(p, e, c) > spare) continue;
                        float worth = t.Gain(p, e, c, _sim.Day, quality) * t.Chance(p, e, c) * Attributes.Weight(e.Attribute) / e.Days;
                        if (worth > most) { most = worth; best = e; by = c; }
                    }
                if (best == null) continue;
                return new MoneyUse
                {
                    Kind = MoneyUseKind.Lesson, Title = $"Lesson for {p.Name}", PlayerId = p.Id, CoachId = by.Id, Id = best.Id, Cost = t.Cost(p, best, by),
                    Effect = $"{best.Name} with {by.Name}: {t.Chance(p, best, by) * 100f:0}% chance to get better",
                };
            }
            return null;
        }

        MoneyUse NextClub(int spare)
        {
            MapClub best = null;
            foreach (var c in _sim.MapClubs)
                if (!c.Ours && c.NextStage == null && c.LeftToPay <= spare && (best == null || c.LeftToPay < best.LeftToPay) && _sim.CanBuyClub(c, out _)) best = c;
            return best == null ? null : new MoneyUse { Kind = MoneyUseKind.Club, Title = best.Name, Id = best.Id, Cost = best.LeftToPay, Effect = "One more club, with its own members and team" };
        }

        // ---------------------------------------------------------------- Save

        public List<MoneyNews> ToSaveData()
        {
            var l = new List<MoneyNews>();
            foreach (var n in _news) l.Add(new MoneyNews { key = n.key, shownDay = n.shownDay, reminder = n.reminder, tapped = n.tapped });
            return l;
        }

        internal void Restore(List<MoneyNews> data)
        {
            _news.Clear();
            if (data == null) return;
            foreach (var n in data)
                if (n != null && !string.IsNullOrEmpty(n.key) && !_news.Exists(x => x.key == n.key))
                    _news.Add(new MoneyNews { key = n.key, shownDay = Math.Min(n.shownDay, _sim.Day), reminder = n.reminder, tapped = n.tapped });
        }
    }
}
