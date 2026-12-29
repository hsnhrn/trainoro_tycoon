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
        /// <summary>PACE-002: what a club starts doing on day 40, on top of the goals.</summary>
        [Flags] public enum Habit { None = 0, Scout = 1, Rooms = 2, Drills = 4, Tables = 8, All = 15, Staff = 16, ScoutStaff = 17, Everything = 31, Tip = 32, Better = 64, Club = 128, Stages = 256 }
        const int MidDays = 150, MidFrom = 40;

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

            public Beginner(Kind kind, uint seed, FacilityDefinition rules = null)
            {
                _kind = kind;
                var def = rules ?? RealHall;
                Sim = new ClubSimulation(1000, Find, new ClubSettings(), seed);
                Sim.HallFactory = (id, size, town) => Sites.Find(Sim.Locality(town).SiteId, size).CreateEmptyState(id, def);
                var hall = Sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", def);
                foreach (var p in CourtKitLayout.Expand(2, 15, 0)) hall.Layout.TryPlace(Find(p.equipmentId), p.x, p.y, p.rotation, out _, out _);
                Sim.AddFacility(hall);
                Sim.EnsureStarted();
                Sim.GoalsEnabled = Sim.LeagueEnabled = Sim.BankEnabled = true;
                Sim.Youth.Enabled = Sim.Stories.Enabled = Sim.Club.TraitsEnabled = true;
                Sim.GoalCompleted += g => Did("GOAL " + g.Title + $" +${g.Reward}");
                Sim.Honours.AmbitionDone += a => Did($"OWN GOAL {a.Title} +${a.Reward}");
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

            public Habit Habits;
            public int Won, Lost, WonLate, LostLate;
            public readonly Dictionary<int, string> At = new Dictionary<int, string>();
            readonly HashSet<string> _built = new HashSet<string>();

            public void Watch() => Sim.League.MatchPlayed += (m, money) =>
            {
                if (!m.Involves(League.Us)) return;
                bool won = m.Won(League.Us), late = Sim.Day >= 80;
                if (won) Won++; else Lost++;
                if (late) { if (won) WonLate++; else LostLate++; }
            };

            void MidGame()
            {
                var c = Sim.Club;
                foreach (var a in Sim.Honours.Ambitions) // one that the script can't do: another one, once a day as in the game
                    if (a != null && (a.Id == "live" || a.Id == "manager" || a.Id == "tables" || a.Id == "clubs") && Sim.Honours.Swap(a.Size)) break;
                if ((Habits & Habit.Tip) != 0 && c.ScoutTip(L.Money, out var old) is ClubPlayer tip && Can(c.PlayerSigningFee(tip)) && Sim.TryReplacePlayer(tip.Id, old?.Id ?? 0, out _))
                    Did($"tip {tip.Skill:0}/{tip.Potential} for {(old == null ? "nobody" : $"{old.Skill:0}/{old.Potential}")}");
                if ((Habits & Habit.Scout) != 0) // each week: the best scouted player in place of the weakest of five
                    foreach (var p in c.PlayerCandidates.OrderByDescending(p => p.Skill).ToList())
                    {
                        var weakest = c.Players.OrderBy(x => x.Skill).FirstOrDefault();
                        if (weakest != null && p.Skill < weakest.Skill + 3 && c.Players.Count >= 5 || !Can(c.PlayerSigningFee(p) * 2)) continue;
                        if (c.Players.Count >= 5 && !Sim.TryReleasePlayer(weakest.Id)) continue;
                        if (Sim.TrySignPlayer(p.Id, out _)) Did($"scouted {p.Skill:0}/{p.Potential}");
                    }
                if ((Habits & Habit.Drills) != 0) foreach (var p in c.Players.ToList()) Sim.TryTrainWithPlayer(p.Id, 1, out _, out _);
                if ((Habits & Habit.Rooms) != 0)
                    foreach (var id in new[] { "cafe", "showers", "changing" })
                    {
                        var t = Home.RoomRules.Templates.FirstOrDefault(x => x.id == id);
                        if (t == null || _built.Contains(id) || !RoomTemplates.CanSell(Home, t, out _) || !Can(RoomTemplates.ListPrice(t, Home.RoomRules) * 5 / 4)) continue;
                        int before = L.Money;
                        string why = PlaceRoom(t);
                        _built.Add(id); Did($"room {id} {why ?? "built"} ${before - L.Money}");
                        if (why == null || why.StartsWith("built")) _roomCheck[id] = Sim.Day + 10;
                        break;
                    }
                if ((Habits & Habit.Staff) != 0) // more coaches and cleaners while the members they draw pay the wage; one a day
                    foreach (var h in Home.RatingHints())
                    {
                        float income = Home.AdmissionLimit * 0.8f * h.points / 100f * Home.MemberFee;
                        if (h.part == RatingPart.Cleaners)
                        {
                            var w = c.Staff.Candidates.Where(x => x.Job == StaffJob.Cleaner).OrderBy(x => x.Wage).FirstOrDefault();
                            if (w != null && w.Wage < income && Can(c.StaffSigningFee(w)) && Sim.TryHireStaff(w.Id, Home, out _)) { Did($"more cleaners ${w.Wage}"); break; }
                        }
                        if (h.part == RatingPart.Coaches)
                        {
                            var k = c.CoachCandidates.Where(x => x.Role == CoachRole.Club).OrderByDescending(x => x.Stars).FirstOrDefault();
                            if (k != null && k.Wage < income && Can(c.CoachSigningFee(k)) && c.Coaches.Count(x => x.Role == CoachRole.Club) * 25 < Home.AdmissionLimit && Sim.TryHireCoach(k.Id, Home, out _)) { Did($"more coaches {k.Stars}* ${k.Wage}"); break; }
                        }
                    }
                foreach (var id in _roomCheck.Where(x => x.Value == Sim.Day).Select(x => x.Key).ToList())
                    foreach (var z in Home.PlotLayouts) foreach (var r in z.Rooms)
                        if (r.Purpose.ToString().Equals(id, StringComparison.OrdinalIgnoreCase)) Did($"{id} {(z.Status(r).Works ? "works" : "BROKEN: " + string.Join("; ", z.Status(r).Problems))}, draws {Home.RatedMemberLimit}, rating {Home.Rating:0.00}");
                if ((Habits & Habit.Tables) != 0 && Home.RoomForTable && Home.Members >= Home.RatedMemberLimit) Table();
            }

            /// <summary>ECO-007: stands in for a hall upgrade paid in stages: a club no beginner buys gets the stages, the hall's own
            /// upgrade costs only the rest. Benefits as in Crown Bay's stages.</summary>
            public static readonly (string title, int price, ClubStageBenefit benefit, float amount)[] HallStages =
            {
                ("Sports floor", 3000, ClubStageBenefit.Training, 0.1f), ("Bright lamps", 4500, ClubStageBenefit.Visitors, 0.15f),
                ("Spectator stand", 6000, ClubStageBenefit.Sponsors, 0.15f), ("New front", 7500, ClubStageBenefit.Joins, 0.2f),
            };
            const string StageClub = "vesper2";
            public void AddStages()
            {
                var d = Sim.MapClubById(StageClub).Definition;
                d.stages = HallStages.Select(x => new ClubStage { title = x.title, price = x.price, benefit = x.benefit, amount = x.amount }).Append(new ClubStage { title = "Rest", price = 9000 }).ToArray();
                d.price = 30000;
            }
            public int NetAll => Sim.Facilities.Sum(f => f.NetPerDay) - Sim.Club.DailyWages;
            public readonly List<(int day, int cost, string what)> Big = new List<(int, int, string)>();
            int _swapped;

            void SpendLate()
            {
                if ((Habits & Habit.Better) != 0) // one table a day against the best the shop sells
                {
                    var best = Find(Home.Unlocked(Find("table_competition")) ? "table_competition" : "table_training");
                    var old = Home.AllItems().FirstOrDefault(i => i.Definition.isTable && i.Definition.quality < best.quality - 0.01f);
                    if (old != null && Can(best.price))
                    {
                        int x = old.X, y = old.Y, rot = old.Rotation;
                        if (Home.TrySell(old.Id, L, out int back) && Home.TryBuy(best, x, y, rot, L, out _, out _)) Did($"better table {++_swapped} ${best.price - back}");
                    }
                }
                if ((Habits & Habit.Club) != 0 && Sim.Facilities.Count < 2 && Home.Level >= 3)
                {
                    var c = Sim.MapClubById("willow");
                    if (Can(c.Price) && Sim.TryBuyClub(c.Id, out _, out _)) Did($"BOUGHT {c.Name} ${c.Definition.price}");
                }
                if ((Habits & Habit.Stages) != 0 && Home.Level == 3 && !Home.IsUpgrading)
                {
                    var c = Sim.MapClubById(StageClub);
                    if (c.StagesPaid < HallStages.Length && Can(c.NextPrice)) { string t = c.NextStage.title; int cost = c.NextPrice; if (Sim.TryPayStage(c.Id, out _, out _)) Did($"STAGE {t} ${cost}"); }
                }
            }

            public void RunLong(int days)
            {
                Watch();
                if ((Habits & Habit.Stages) != 0) AddStages();
                for (int i = 0; i < days && !Sim.GameOver; i++)
                {
                    Sim.AdvanceDay();
                    int before = L.Money;
                    if ((Habits & Habit.Stages) == 0 || Home.Level != 3 || Sim.MapClubById(StageClub).StagesPaid == HallStages.Length) Act(); else { Hold = true; Act(); Hold = false; }
                    if (Sim.Day >= MidFrom) { MidGame(); SpendLate(); }
                    if (before - L.Money >= 300) Big.Add((Sim.Day, before - L.Money, ""));
                    if (Sim.Day % 20 == 0) At[Sim.Day] = $"${L.Money} {NetAll}/d m{Home.Members} L{Home.Level} t{Home.Tables} rep{Sim.Club.Reputation:0} fee{Home.MemberFee} halls{Sim.Facilities.Count}";
                    Row();
                }
            }
            /// <summary>No hall upgrade while its stages are not all paid.</summary>
            public bool Hold;

            readonly Dictionary<string, int> _roomCheck = new Dictionary<string, int>();

            /// <summary>As a player does it: the shop's first place and its building command. Null: built.</summary>
            string PlaceRoom(RoomTemplate t)
            {
                if (!RoomTemplates.FirstSpot(Home, t, L, out var z, out int x, out int y, out int rot)) return "NOT built: no place";
                var working = Home.PlotLayouts.SelectMany(q => q.Rooms.Where(r => q.Status(r).Works).Select(r => (q, r.Id))).ToList();
                if (!RoomTemplates.TryBuild(Home, z, t, x, y, rot, L, Find, out _, out bool door, out string why)) return "NOT built: " + why;
                Did($"{t.id} at {z.Plot.side} {x},{y} r{rot}");
                return !door ? "built without a door" : working.All(o => o.q.Status(o.q.Find(o.Id)).Works) ? null : "built BUT stops another room";
            }

            public string State() => $"m{Home.Members} L{Home.Level} t{Home.Tables} rep{Sim.Club.Reputation:0} best{(Sim.Club.Players.Count > 0 ? Sim.Club.Players.Max(p => p.Skill) : 0):0} ${L.Money} {Home.NetPerDay - Sim.Club.DailyWages}/d sp{Sim.Club.Sponsors.Active.Count} goal{Sim.Club.GoalsDone} own{Sim.Honours.AmbitionsDone} [{string.Join(" | ", Sim.Honours.Ambitions.Select(a => a == null ? "-" : a.Title + " " + a.Status))}]";

            public void RunMid()
            {
                Watch();
                for (int i = 0; i < MidDays && !Sim.GameOver; i++)
                {
                    Sim.AdvanceDay();
                    Act();
                    if (Sim.Day >= MidFrom) MidGame();
                    if (Sim.Day % 30 == 0) At[Sim.Day] = State();
                    Row();
                }
                At[Sim.Day] = State() + $" admit{Home.AdmissionLimit} area{Home.PotentialMembers} rating{Home.Rating * 100:0}% missing: " + string.Join(", ", Home.RatingHints().Select(h => $"{h.part} {h.points:0}%")) + $" advice: {Home.JoinHint()} | fee {Home.MemberFee} staff cost {Sim.Club.DailyWages} coaches {string.Join(",", Sim.Club.Coaches.Select(c => $"{c.Role} {c.Stars}* ${c.Wage}"))}";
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
                if (_courts.Count == 0) // the court finder has no more: any place the game itself shows as good
                {
                    if (!Home.RoomForTable) return false;
                    var hall = Home.Layout;
                    for (int turn = 0; turn < 2; turn++) for (int y = 0; y < hall.Depth; y++) for (int x = 0; x < hall.Width; x++)
                        if (hall.SpaceTierAt(def, x, y, turn) >= SpaceTier.Medium && hall.PreviewDowngrades(def, x, y, turn) == 0 && Home.TryBuy(def, x, y, turn, L, out var extra, out _))
                        { Did($"table {Home.Tables} ({extra.Space}) ${def.price}"); return true; }
                    return false;
                }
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
                if ((Home.JoinHint() ?? "").Contains("another table")) { Table(); return; }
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
                        case RatingPart.Lounge: if (hint.text.StartsWith("Add a water")) Item("room.water"); else Item("room.sofa", "room.water"); break;
                        // Showers and lockers need a room of their own: these beginners build none.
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
                if (_kind == Kind.Reader || (Sim.CurrentGoal?.Hint ?? "").StartsWith("The hall panel")) FollowRating(); // the goal says where to look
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
                if (goal.StartsWith("Sign three")) Players(3);
                if (goal.StartsWith("Play a match")) { Sim.Club.RecordManagerMatch(false); Sim.CheckGoals(); }
                if (goal.StartsWith("Train with") && Sim.Club.Players.Count > 0) Sim.TryTrainWithPlayer(Sim.Club.Players[0].Id, 1, out _, out _);
                if (goal.StartsWith("Add a sofa")) { int n = L.Money; Item(Home.EvaluateHappiness().loungeSofas > 0 ? "room.water" : "room.sofa"); if (L.Money < n) Did($"lounge ${n - L.Money}"); }
                bool saving = goal.StartsWith("Upgrade");
                if (Sim.CurrentGoal == null || (goal.StartsWith("Upgrade") || Sim.Club.GoalsDone >= 13))
                    if (!Hold && !((Habits & Habit.Club) != 0 && Sim.Facilities.Count < 2 && Home.Level == 3) && !Home.IsUpgrading && !Home.IsMaxLevel && Can(Home.Next.upgradeCost) && Home.TryUpgrade(L)) Did($"UPGRADE to level {Home.Level + 1}");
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
            var b = new Beginner(kind, 101u);
            b.Run();
            Report("early_" + kind, b.Pace() + "\n" + b.Log);
        }

        /// <summary>PACE-002: days 40 to 150, one habit at a time.</summary>
        [Test] public void Mid([Values(Habit.None, Habit.Scout, Habit.Rooms, Habit.Drills, Habit.Tables, Habit.All, Habit.Staff, Habit.ScoutStaff, Habit.Everything, Habit.Tip)] Habit habit)
        {
            var log = new StringBuilder(); string first = null;
            foreach (uint seed in new[] { 101u, 202u, 303u, 404u })
            {
                var b = new Beginner(Kind.Guided, seed) { Habits = habit };
                b.RunMid();
                first ??= b.Log.ToString();
                log.AppendLine($"seed {seed}: won {b.Won} lost {b.Lost} (from day 80: {b.WonLate}:{b.LostLate}), next goal {b.Sim.CurrentGoal?.Title ?? "all done"}; {b.Pace()}");
                foreach (var kv in b.At.Where(k => k.Key >= 60)) log.AppendLine($"   day {kv.Key}: {kv.Value}");
                log.AppendLine("   goals: " + string.Join(", ", b.First.Where(k => k.Key.StartsWith("GOAL") && k.Value > MidFrom).Select(k => $"{k.Value} {k.Key.Substring(5)}")));
                log.AppendLine("   did: " + string.Join(", ", b.First.Where(k => !k.Key.StartsWith("GOAL") && k.Value >= MidFrom && !k.Key.StartsWith("scouted")).Select(k => $"{k.Value} {k.Key}")));
            }
            Report("mid_" + habit, log + "\n" + first);
        }

        /// <summary>ECO-007: what the money saved up before the $30,000 hall could be used for.</summary>
        [Test] public void Money([Values(Habit.Tip, Habit.Tip | Habit.Better, Habit.Tip | Habit.Club, Habit.Tip | Habit.Stages, Habit.Tip | Habit.Stages | Habit.Better, Habit.Tip | Habit.Rooms, Habit.Tip | Habit.Rooms | Habit.Better)] Habit habit)
        {
            const int until = 240;
            var log = new StringBuilder(); string first = null;
            var rules = UnityEngine.Object.Instantiate(RealHall);
            if ((habit & Habit.Stages) != 0) rules.levels[3].upgradeCost -= Beginner.HallStages.Sum(x => x.price);
            foreach (uint seed in new[] { 101u, 202u, 303u, 404u })
            {
                var b = new Beginner(Kind.Guided, seed, rules) { Habits = habit };
                b.RunLong(until);
                first ??= b.Log.ToString();
                int l3 = b.First.Where(k => k.Key == "UPGRADE to level 3").Select(k => k.Value).FirstOrDefault(), l4 = b.First.Where(k => k.Key == "UPGRADE to level 4").Select(k => k.Value).DefaultIfEmpty(until).First();
                var days = b.Big.Select(x => x.day).Where(d => d > l3 && d <= l4).Prepend(l3).Append(l4).ToList();
                log.AppendLine($"seed {seed}: level 3 day {l3}, level 4 day {l4}, longest without a purchase of $300 between them {days.Zip(days.Skip(1), (x, y) => y - x).Max()} days, purchases {days.Count - 2}; {b.Pace()}; over {b.Sim.GameOver}");
                foreach (var kv in b.At.Where(k => k.Key >= 80)) log.AppendLine($"   day {kv.Key}: {kv.Value}");
                log.AppendLine("   did: " + string.Join(", ", b.First.Where(k => k.Value >= MidFrom && (k.Key.StartsWith("UPGR") || k.Key.StartsWith("BOUGHT") || k.Key.StartsWith("STAGE") || k.Key.StartsWith("better") || k.Key.StartsWith("room"))).Select(k => $"{k.Value} {k.Key}")));
            }
            UnityEngine.Object.DestroyImmediate(rules);
            Report("money_" + habit.ToString().Replace(", ", "_"), log + "\n" + first);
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
