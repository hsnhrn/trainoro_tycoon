using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;

namespace Trainoro.Tests
{
    /// <summary>
    /// PACE-001: a new player's first 120 days, day by day, in the real rules. Five kinds of beginner do what the tutorial and
    /// the goals say, not what is best; the Reader also does what the club rating in the hall panel advises. Only a report, so [Explicit]: -testFilter EarlyGameRuns. Results: Logs/Balance/early_*.txt.
    /// </summary>
    [Explicit("Slow balance report")]
    public class EarlyGameRuns
    {
        public enum Kind { Guided, Reader, Casual, Spender, Greedy }
        const int Days = 120;

        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static EquipmentCatalog _shop;
        static EquipmentDefinition Find(string id)
        {
            if (_shop == null) _shop = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
            var d = _shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture?.FirstOrDefault(x => x != null && x.id == id);
        }

        sealed class Beginner
        {
            public readonly ClubSimulation Sim;
            public readonly StringBuilder Log = new StringBuilder();
            public readonly List<int> Busy = new List<int>(); // days on which the player bought, reached or signed something
            public readonly Dictionary<string, int> First = new Dictionary<string, int>();
            readonly Kind _kind;
            readonly List<UnityEngine.Vector2Int> _courts, _bare = new List<UnityEngine.Vector2Int>(); readonly int _turn;
            readonly List<string> _today = new List<string>();
            FacilityState Home => Sim.MainFacility;
            Ledger L => Sim.Ledger;

            public Beginner(Kind kind, uint seed)
            {
                _kind = kind;
                var def = RealHall;
                Sim = new ClubSimulation(1000, Find, new ClubSettings(), seed);
                Sim.HallFactory = (id, size, town) => Sites.Find(Sim.Locality(town).SiteId, size).CreateEmptyState(id, def);
                var hall = Sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", def);
                foreach (var p in CourtKitLayout.Expand(2, 15, 0)) hall.Layout.TryPlace(Find(p.equipmentId), p.x, p.y, p.rotation, out _, out _);
                Sim.AddFacility(hall);
                Sim.EnsureStarted();
                Sim.GoalsEnabled = Sim.LeagueEnabled = Sim.BankEnabled = true;
                Sim.Youth.Enabled = Sim.Stories.Enabled = Sim.Club.TraitsEnabled = true;
                Sim.GoalCompleted += g => Did("GOAL " + g.Title + $" +${g.Reward}");
                Sim.BankSpoke += (n, d, c) => Did($"BANK {n} {d} {c}");
                var args = new object[] { hall, 7, 0 };
                _courts = (List<UnityEngine.Vector2Int>)typeof(ClubBlueprints).GetMethod("Courts", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
                _turn = (int)args[2];
                Row();
                Act(); Row();
            }

            void Did(string what) { _today.Add(what); if (Busy.Count == 0 || Busy[Busy.Count - 1] != Sim.Day) Busy.Add(Sim.Day); if (!First.ContainsKey(what)) First[what] = Sim.Day; }

            void Row()
            {
                var h = Home;
                int coaches = Sim.Club.Coaches.Count;
                Log.AppendLine($"{Sim.Day,4} ${L.Money,6} {h.NetPerDay - Sim.Club.DailyWages,5}/d L{h.Level} t{h.Tables} m{h.Members,3}/{h.Capacity,-3} v{h.LastDayVisitors,2} hap{h.MemberHappiness,3:0} fee{h.MemberFee,3} draws{Home.RatedMemberLimit,3} rep{Sim.Club.Reputation,5:0.0} skill{(Sim.Club.Players.Count > 0 ? Sim.Club.Players.Max(p => p.Skill) : 0),4:0} c{coaches} s{Sim.Club.Staff.All.Count} cond{h.WorstCondition,3:0} goal {(Sim.CurrentGoal == null ? "-" : Sim.CurrentGoal.Title + " " + Sim.CurrentGoal.Status(Sim))} | {string.Join("; ", _today)}");
                _today.Clear();
            }

            public void Run()
            {
                for (int i = 0; i < Days && !Sim.GameOver; i++)
                {
                    Sim.AdvanceDay();
                    if (_kind != Kind.Casual || Sim.Day % 3 == 0) Act();
                    Row();
                }
            }

            int Costs => Math.Max(0, Home.TotalUpkeepPerDay + Sim.Club.DailyWages);
            bool Can(int cost) => L.Money - cost >= (_kind == Kind.Spender ? 0 : Costs * 5);

            bool Table()
            {
                var def = Find(Home.Level >= 2 ? "table_training" : "table_club");
                if (!Can(def.price)) return false;
                if (_courts.Count == 0) return false;
                var at = _courts[0];
                foreach (var p in CourtKitLayout.Expand(at.x, at.y, _turn)) // only the table: a beginner has no money for separators yet
                    if (p.equipmentId == CourtKitLayout.TableId && Home.TryBuy(def, p.x, p.y, p.rotation, L, out var item, out _)) Did($"table {Home.Tables} ({item.Space}) ${def.price}");
                _courts.RemoveAt(0); _bare.Add(at);
                return true;
            }
            /// <summary>The first thing the hall panel's rating advises that there is money for.</summary>
            void FollowRating()
            {
                if (Home.Members < Home.RatedMemberLimit) return;
                foreach (var hint in Home.RatingHints())
                {
                    int before = L.Money;
                    switch (hint.part)
                    {
                        case RatingPart.Separators:
                            if (_bare.Count == 0 || !Can(16 * 25)) continue;
                            foreach (var p in CourtKitLayout.Expand(_bare[0].x, _bare[0].y, _turn))
                                if (p.equipmentId != CourtKitLayout.TableId) Home.TryBuy(Find(p.equipmentId), p.x, p.y, p.rotation, L, out _, out _);
                            _bare.RemoveAt(0);
                            break;
                        case RatingPart.Coaches: Coach(CoachRole.Club); break;
                        case RatingPart.Cleaners: Staff(StaffJob.Cleaner); break;
                        case RatingPart.Reception: Staff(StaffJob.Reception); break;
                        case RatingPart.Condition: Staff(StaffJob.Maintenance); break;
                        case RatingPart.Comfort: Item("bench", "court_basket"); break;
                        case RatingPart.Lounge: Item("room.water", "room.sofa", "lounge"); break;
                        case RatingPart.Showers: Item("room.shower"); break;
                        case RatingPart.Changing: Item("room.locker", "room.lockers"); break;
                    }
                    if (L.Money == before) continue;
                    Did($"rating: {hint.part} ${before - L.Money} -> {Home.Rating * 100:0}% draws {Home.RatedMemberLimit}");
                    return;
                }
            }
            void Item(params string[] ids)
            {
                foreach (var id in ids)
                {
                    var d = Find(id);
                    if (d == null || !Can(d.price) || !Home.Unlocked(d)) continue;
                    if (d.IsAddon) { foreach (var i in Home.Layout.Items.Where(i => i.Definition.isTable).ToList()) if (Home.TryBuyAddon(i.Id, d, L, out _)) return; continue; }
                    int n = Home.AllItems().Count();
                    typeof(ClubBlueprints).GetMethod("AgainstWall", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { Home, d });
                    if (Home.AllItems().Count() > n) { L.TrySpend(d.price, id, FinanceCategory.Equipment); return; }
                }
            }
            void Coach(CoachRole role)
            {
                if (Sim.Club.Coaches.Any(c => c.Role == role)) return;
                foreach (var c in Sim.Club.CoachCandidates.Where(c => c.Role == role).OrderBy(c => c.Wage).ToList())
                    if (Can(Sim.Club.CoachSigningFee(c)) && Sim.TryHireCoach(c.Id, Home, out _)) { Did($"{role} coach, wage {c.Wage}"); return; }
            }
            void Staff(StaffJob job)
            {
                if (Sim.Club.Staff.Count(Home.Id, job) > 0) return;
                foreach (var c in Sim.Club.Staff.Candidates.Where(c => c.Job == job).ToList())
                    if (Can(Sim.Club.StaffSigningFee(c)) && Sim.TryHireStaff(c.Id, Home, out _)) { Did($"{job}, wage {c.Wage}"); return; }
            }
            void Players(int want)
            {
                foreach (var p in Sim.Club.PlayerCandidates.OrderByDescending(p => p.Skill).ToList())
                    if (Sim.Club.Players.Count < want && Can(Sim.Club.PlayerSigningFee(p)) && Sim.TrySignPlayer(p.Id, out _)) Did($"player skill {p.Skill:0}/{p.Potential} wage {p.Wage}");
            }

            void Act()
            {
                if (_kind == Kind.Greedy && Home.AutoPrices) Home.SetMemberFee((int)Math.Round(Home.FairMemberFee * 1.4f));
                if (_kind != Kind.Casual || Sim.Day % 9 == 0)
                    foreach (var i in Home.AllItems().Where(i => i.Definition.isTable && i.Condition < 75f && Home.ManagerCanRepair(i)).OrderBy(i => i.Condition).Take(2).ToList()) Home.ManagerRepair(i);
                if (_kind == Kind.Guided || _kind == Kind.Reader) Home.RegisterManagerChat();
                foreach (var o in Sim.Club.Sponsors.Offers.OrderByDescending(o => o.Pay).ToList())
                    if (Sim.Club.Sponsors.CanSign(o, Sim.Day, Sim.Club.Reputation, out _) && Sim.TrySignSponsor(o.Id, out _)) Did($"sponsor ${o.Pay}/day");
                // The tutorial.
                if (Home.Tables < 2) Table();
                if (Home.Tables >= 2) Players(3);
                if (_kind == Kind.Spender)
                {
                    Coach(CoachRole.Club); Staff(StaffJob.Maintenance); Players(6);
                    foreach (var id in new[] { "bench", "scorer_desk", "room.water", "court_basket" })
                    {
                        var d = Find(id);
                        if (d == null || !Can(d.price) || Home.AllItems().Count(i => i.Definition == d) >= 2) continue;
                        for (int k = 0; k < 900; k++) if (Home.TryBuy(d, k % 30, k / 30, 0, L, out _, out _)) { Did($"{id} ${d.price}"); break; }
                    }
                }
                if (_kind == Kind.Reader) FollowRating();
                // The goal on screen.
                string goal = Sim.CurrentGoal?.Title ?? "";
                if (goal.Contains("table")) Table();
                if (goal.Contains("separators") && _bare.Count > 0 && Can(400))
                {
                    foreach (var p in CourtKitLayout.Expand(_bare[0].x, _bare[0].y, _turn))
                        if (p.equipmentId != CourtKitLayout.TableId) Home.TryBuy(Find(p.equipmentId), p.x, p.y, p.rotation, L, out _, out _);
                    _bare.RemoveAt(0); Did("separators $400");
                }
                if (goal.StartsWith("Hire a club")) Coach(CoachRole.Club);
                if (goal.StartsWith("Hire a perf")) Coach(CoachRole.Performance);
                if (goal.StartsWith("Sign a squad")) Players(3);
                bool saving = goal.StartsWith("Upgrade");
                if (Sim.CurrentGoal == null || (Goals.All.Count == 10 ? Sim.Club.GoalIndex >= 2 : goal.StartsWith("Upgrade") || Sim.Club.GoalIndex >= 12))
                    if (!Home.IsUpgrading && !Home.IsMaxLevel && Can(Home.Next.upgradeCost) && Home.TryUpgrade(L)) Did($"UPGRADE to level {Home.Level + 1}");
                if (Home.Members >= Home.Capacity * 0.95f && (!saving || _kind == Kind.Spender)) Table();
                if (Home.Members >= 20 && !saving) { Coach(CoachRole.Club); Staff(StaffJob.Maintenance); }
            }

            public string Pace()
            {
                int from = 0, at = 0, last = 0;
                foreach (int d in Busy.Concat(new[] { Sim.Day })) { if (d - last > at) { at = d - last; from = last; } last = d; }
                return $"days with something new {Busy.Count(d => d <= 30)} of the first 30, {Busy.Count} of {Sim.Day}; longest wait {at} days from day {from}";
            }
        }

        static void Report(string name, string text)
        {
            Directory.CreateDirectory("Logs/Balance");
            File.WriteAllText($"Logs/Balance/{name}.txt", text);
            TestContext.WriteLine(text);
        }

        [Test] public void Early([Values] Kind kind)
        {
            var b = new Beginner(kind, 11u);
            b.Run();
            Report("early_" + kind, b.Pace() + "\n" + b.Log);
        }

        static Goal G(string title, int reward, Func<ClubSimulation, float> value, float target) =>
            new Goal { Title = title, Hint = "", Reward = reward, Progress = s => Math.Min(1f, value(s) / target), Status = s => $"{value(s):0} / {target}" };

        /// <summary>PACE-001: a denser list of goals to compare with. "Played" stands for things the player does by hand.</summary>
        static List<Goal> Denser()
        {
            Func<ClubSimulation, float> members = s => s.MainFacility.Members, tables = s => s.MainFacility.Tables, level = s => s.MainFacility.Level,
                rep = s => s.Club.Reputation, skill = s => s.Club.Players.Count == 0 ? 0 : s.Club.Players.Max(p => p.Skill);
            Func<CoachRole, Func<ClubSimulation, float>> coach = role => s => s.Club.Coaches.Count(c => c.Role == role);
            return new List<Goal>
            {
                G("Place a second table", 100, tables, 2), G("Sign three squad players", 100, s => s.Club.Players.Count, 3),
                G("Grow to 5 members", 100, members, 5), G("Play a match yourself", 100, s => s.Day, 5), G("Grow to 10 members", 150, members, 10),
                G("Place a third table", 200, tables, 3), G("Train with a squad player", 100, s => s.Day, 9), G("Grow to 15 members", 200, members, 15),
                G("Put separators round a court", 200, s => s.MainFacility.EvaluateHappiness().separators, 60), G("Upgrade to Club Hall", 400, level, 2),
                G("Place a fourth table", 250, tables, 4), G("Hire a club coach", 200, coach(CoachRole.Club), 1), G("Grow to 20 members", 250, members, 20),
                G("Reach reputation 10", 300, rep, 10), G("Sign your first sponsor", 300, s => s.Club.Sponsors.Active.Count, 1),
                G("Hire a performance coach", 300, coach(CoachRole.Performance), 1), G("Place a fifth table", 300, tables, 5), G("Grow to 30 members", 400, members, 30),
                G("Upgrade to Training Center", 800, level, 3), G("Reach reputation 25", 500, rep, 25), G("Grow to 40 members", 1000, members, 40), G("Train a player to skill 40", 600, skill, 40),
            };
        }

        [Test] public void Early_GoalsDenser()
        {
            var list = (List<Goal>)Goals.All; var old = list.ToList();
            try { list.Clear(); list.AddRange(Denser()); Goals_("early_goals_denser"); var b = new Beginner(Kind.Guided, 11u); b.Run(); Report("early_denser", b.Pace() + "\n" + b.Log); }
            finally { list.Clear(); list.AddRange(old); }
        }

        /// <summary>Every goal's day over several clubs.</summary>
        [Test] public void Early_Goals() => Goals_("early_goals");

        static void Goals_(string name)
        {
            var log = new StringBuilder();
            foreach (Kind k in Enum.GetValues(typeof(Kind)))
            {
                var runs = Enumerable.Range(1, 5).Select(s => { var b = new Beginner(k, (uint)(s * 101)); b.Run(); return b; }).ToList();
                log.AppendLine($"{k}: money on day 30/{Days} end {string.Join(", ", runs.Select(r => "$" + r.Sim.Ledger.Money))}, over {runs.Count(r => r.Sim.GameOver)}");
                foreach (var g in Goals.All) log.AppendLine($"   {g.Title,-28} day {string.Join(", ", runs.Select(r => { var x = r.First.Keys.FirstOrDefault(q => q.StartsWith("GOAL " + g.Title)); return x == null ? "never" : r.First[x].ToString(); }))}");
                foreach (var r in runs) log.AppendLine("   " + r.Pace());
            }
            Report(name, log.ToString());
        }
    }
}
