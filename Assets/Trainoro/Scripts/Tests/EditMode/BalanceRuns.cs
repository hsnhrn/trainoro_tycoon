using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>
    /// ECO-002: a simulated player plays the real game (real shop, hall, clubs, league) for years and writes down when it
    /// reaches what. Slow and only a report, so [Explicit]: run it with -testFilter BalanceRuns. Results: Logs/Balance/.
    /// </summary>
    [Explicit("Slow balance report")]
    public class BalanceRuns
    {
        static HallSiteCatalog _sites; static FacilityDefinition _hall; // loaded once: the runs can then go side by side on threads
        static HallSiteCatalog Sites => _sites != null ? _sites : _sites = AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static FacilityDefinition RealHall => _hall != null ? _hall : _hall = AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static EquipmentCatalog _shop;
        static EquipmentDefinition Find(string id)
        {
            if (_shop == null) _shop = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
            var d = _shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture?.FirstOrDefault(x => x != null && x.id == id);
        }

        const float DaySeconds = 60f; // GameBootstrap.secondsPerDay
        static string Hours(int day) => $"{day * DaySeconds / 3600f,6:0.0} h at 1x {day * DaySeconds / 14400f,6:0.0} h at 4x";

        static void Report(string name, string text)
        {
            Directory.CreateDirectory("Logs/Balance");
            File.WriteAllText($"Logs/Balance/{name}.txt", text);
            TestContext.WriteLine(text);
        }

        // ---------------------------------------------------------------- The simulated player

        sealed class Bot
        {
            public readonly ClubSimulation Sim;
            public readonly StringBuilder Log = new StringBuilder();
            /// <summary>Acts every this many days (1 = always on the ball).</summary>
            public int Every = 1;
            public bool BuysClubs = true, Trades;
            /// <summary>ECO-006: pays Crown Bay's stages as soon as it can, before other clubs (otherwise after all of them).</summary>
            public bool StagesFirst;
            /// <summary>Hires as many people as fit; FixedFee: sets the first fee by hand and never looks at it again.</summary>
            public bool Careless, FixedFee;
            public bool Finished;
            /// <summary>Takes good bids for its players (keeps four).</summary>
            public bool Sells;
            /// <summary>TRAIN-001: every free performance coach gives a lesson for the player's weakest (or strongest) attribute.</summary>
            public bool Lessons, OnlyBest;
            public long LessonMoney;
            public int LessonCount;
            public TrainingProgram Program = TrainingProgram.Balanced;
            public long Sold;
            public int Day => Sim.Day;
            FacilityState Home => Sim.MainFacility;
            Ledger L => Sim.Ledger;
            readonly List<Vector2Int> _courts; readonly int _turn;
            readonly HashSet<string> _built = new HashSet<string>(), _done = new HashSet<string>();
            readonly Queue<string> _rooms = new Queue<string>(new[] { "cafe", "gym", "showers", "storage", "staffroom", "physio", "office", "tournament" });
            readonly Queue<string> _floor = new Queue<string>(new[] { "bench", "bench", "room.water", "room.vending.drinks", "room.proshop", "room.plant", "lounge", "room.vending.snacks", "room.scoreboard",
                "room.rental", "room.speeddisplay", "room.championswall", "room.fanshop", "room.smoothiebar", "room.presswall" });
            readonly Queue<double> _last = new Queue<double>();
            double _operating; int _division;
            public long Invested;
            public double Net => _last.Count == 0 ? 0 : _last.Average();

            static T Private<T>(string name, params object[] a) =>
                (T)typeof(ClubBlueprints).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, a);

            public Bot(int money, uint seed)
            {
                var s = new ClubSettings();
                var def = RealHall;
                Sim = new ClubSimulation(money, Find, s, seed);
                Sim.HallFactory = (id, size, town) => Sites.Find(Sim.Locality(town).SiteId, size).CreateEmptyState(id, def);
                // The home hall lives in the scene: same floor and plots as the medium suburb hall, plus the starter court.
                var hall = Sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", def);
                foreach (var p in CourtKitLayout.Expand(2, 15, 0)) hall.Layout.TryPlace(Find(p.equipmentId), p.x, p.y, p.rotation, out _, out _);
                Sim.AddFacility(hall);
                Sim.EnsureStarted();
                Sim.GoalsEnabled = true; Sim.LeagueEnabled = true; Sim.BankEnabled = true;
                Sim.BankSpoke += (n, d, c) => Mark($"bank: {n} {d} {c}");
                Sim.GameEnded += () => Log.AppendLine($"day {Day}: GAME OVER, bankrupt {Sim.Bankrupt}, ${L.Money:N0}");
                var args = new object[] { hall, 5, 0 };
                _courts = (List<Vector2Int>)typeof(ClubBlueprints).GetMethod("Courts", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
                _turn = (int)args[2];
                Mark($"start ${money:N0}, room for {_courts.Count + 1} courts");
            }

            public void Mark(string what)
            {
                int fees = Sim.Facilities.Sum(f => f.Members);
                Log.AppendLine($"day {Day,5} {Hours(Day)} | {what,-46} | ${L.Money,11:N0} net {Net,7:0}/day | L{Home.Level} {Home.Tables} tables {fees} members rep {Sim.Club.Reputation:0} div {Sim.League.Division} squad {Sim.Club.BestSquadAverage():0} halls {Sim.Facilities.Count}");
            }
            /// <summary>Where the money of the last days went, and why members are happy or not.</summary>
            void Detail()
            {
                var sum = new Dictionary<FinanceCategory, long>(); int n = 0;
                foreach (var d in L.Finance.Days.Reverse().Take(30)) { n++; foreach (FinanceCategory c in Enum.GetValues(typeof(FinanceCategory))) { sum.TryGetValue(c, out long v); sum[c] = v + d.Get(c); } }
                Log.AppendLine("        a day: " + string.Join(", ", sum.Where(x => x.Value != 0).Select(x => $"{x.Key} {x.Value / Math.Max(1, n):0}")));
                var h = Home;
                Log.AppendLine($"        home: happiness {h.MemberHappiness:0}, members {h.Members}/{h.RatedMemberLimit}/{h.Capacity} town {h.PotentialMembers}, fee {h.MemberFee}, visitors {h.LastDayVisitors}, own net {h.NetPerDay}, problem {h.DiagnoseMembers()}, worn {h.WornOutItems}, squad {string.Join(" ", Sim.Club.Players.Select(p => $"{p.Skill:0}/{p.Potential}"))}, coaches {Sim.Club.Coaches.Count}, staff {Sim.Club.Staff.All.Count}");
            }
            void Once(string key, string what) { if (_done.Add(key)) Mark(what); }

            public void Run(int days)
            {
                for (int i = 0; i < days && !Sim.GameOver && !Finished; i++) Step();
            }

            public void Step()
            {
                int before = L.Money;
                Sim.AdvanceDay();
                _operating = L.Money - before;
                if (Day % Every == 0) Act();
                _last.Enqueue(_operating); if (_last.Count > 105) _last.Dequeue(); // a season: entry fees and prizes even out
                foreach (int m in new[] { 10000, 100000, 1000000, 10000000 }) if (L.Money >= m) Once("m" + m, $"has ${m:N0}");
                if (Sim.League.Division != _division) { _division = Sim.League.Division; Once("d" + _division, $"plays in division {_division} ({Sim.Club.Settings.league.divisions[_division].title})"); }
                foreach (int r in new[] { 25, 50, 75, 95 }) if (Sim.Club.Reputation >= r) Once("r" + r, $"reputation {r}");
                if (Day == 10 || Day == 30 || Day == 60 || Day == 100 || Day == 200 || Day == 500 || Day % 1000 == 0) { Mark("-"); if (Day <= 100 || Day % 1000 == 0) Detail(); }
            }

            /// <summary>Costs that belong to running the club (replacements), not to growing it.</summary>
            void Running(Action a) { int m = L.Money; a(); _operating += L.Money - m; }

            int Reserve => Math.Max(100, (int)(Math.Max(0, Sim.Club.DailyWages + Sim.Facilities.Sum(f => f.TotalUpkeepPerDay)) * 7));
            bool Can(int cost) => L.Money - cost >= Reserve;

            void Act()
            {
                var club = Sim.Club;
                foreach (var h in Sim.Facilities.ToList())
                {
                    if (FixedFee && h == Home) h.SetMemberFee(h.MemberFee); // all other prices follow the fair price
                    Running(() =>
                    {
                        if (h.WornOutItems > 0) foreach (var i in h.AllItems().Where(h.WornOut).ToList()) if (L.Money > h.ReplaceCost(i)) h.TryReplace(i, L, out _);
                    });
                    Staff(h);
                }
                // Walking around and repairing by hand, as a small club's manager does.
                // Tables first, then the most worn (MAINT-009: old items can be repaired too, so list order would spend it all on barriers).
                foreach (var i in Home.AllItems().Where(i => i.Condition < 75f && Home.ManagerCanRepair(i)).OrderByDescending(i => i.Definition.isTable).ThenBy(i => i.Condition).Take(4).ToList()) Home.ManagerRepair(i);
                foreach (var o in club.Sponsors.Offers.OrderByDescending(o => o.Pay).ToList()) if (club.Sponsors.CanSign(o, Day, club.Reputation, out _)) { Sim.TrySignSponsor(o.Id, out _); Once("sponsor", "first sponsor"); }
                Squad();
                GrowHome();
                if (BuysClubs && HomeDone) BuyClub();
            }

            void Staff(FacilityState h)
            {
                bool home = h == Home;
                void Hire(StaffJob job, int want)
                {
                    if (Sim.Club.Staff.Count(h.Id, job) >= want) return;
                    foreach (var c in Sim.Club.Staff.Candidates.Where(c => c.Job == job).OrderByDescending(c => c.Stars).ToList())
                        if (Can(Sim.Club.StaffSigningFee(c)) && Sim.TryHireStaff(c.Id, h, out _)) return;
                }
                void Coach(CoachRole role, int want)
                {
                    if (Sim.Club.Coaches.Count(c => c.Role == role && Sim.Club.HallOf(c) == h.Id) >= want) return;
                    foreach (var c in Sim.Club.CoachCandidates.Where(c => c.Role == role).OrderByDescending(c => c.Stars).ToList())
                        if (Can(Sim.Club.CoachSigningFee(c)) && Sim.TryHireCoach(c.Id, h, out _)) return;
                }
                if (h.Members >= 15) Hire(StaffJob.Maintenance, 1);
                if (h.Members >= 15) Coach(CoachRole.Club, 1);
                if (home && Sim.Club.Players.Count > 0) Coach(CoachRole.Performance, 1);
                if (home && Careless && h.Members >= 20) { Hire(StaffJob.Maintenance, 5); Coach(CoachRole.Club, 2); Coach(CoachRole.Performance, 2); Hire(StaffJob.Physio, 1); Hire(StaffJob.Cleaner, 2); }
                if (h.Members >= 25) Hire(StaffJob.Reception, 1);
                if (h.Members >= 30) Hire(StaffJob.Cleaner, 1);
                if (h.Members >= 30) Hire(StaffJob.Cafe, 1);
                if (h.Members >= 50) Coach(CoachRole.Club, 2);
                if (h.Members >= 75) { Hire(StaffJob.Maintenance, 2); Coach(CoachRole.Club, 3); }
            }

            void Squad()
            {
                var club = Sim.Club;
                if (club.Players.Count == 0 && Home.Members < 12) return;
                foreach (var p in club.PlayerCandidates.OrderByDescending(p => p.Potential).ToList())
                {
                    if (club.Players.Count >= 6)
                    {
                        var worst = club.Players.OrderBy(x => x.Potential).First();
                        if (worst.Potential + 8 > p.Potential || !Can(club.PlayerSigningFee(p) * 3)) continue;
                        Sim.TryReleasePlayer(worst.Id);
                    }
                    if (Can(club.PlayerSigningFee(p) * 2)) { Sim.TrySignPlayer(p.Id, out _); Once("player", "first squad player"); }
                }
                foreach (var p in club.Players) if (club.CanTalk(p, Day, out _) && p.Morale < 50f) Sim.TryTalkToPlayer(p.Id, out _);
                if (Lessons) foreach (var p in club.Players.OrderByDescending(x => x.Potential - x.Skill).ToList())
                {
                    if (p.Lesson != null || p.Freshness < 45f) continue;
                    var who = Athlete.Of(p);
                    foreach (var e in TrainingExercises.For(OnlyBest ? who.Strongest : who.Weakest).OrderByDescending(x => x.Difficulty).OrderBy(x => p.Log.entries.Count(y => y.exercise == x.Id && y.day > Day - 14)))
                    {
                        var c = club.Training.CoachesFor(e).FirstOrDefault(x => club.Training.BusyWith(x) == null);
                        if (c == null || !Can(club.Training.Cost(p, e, c) * 3) || !Sim.TryStartLesson(p.Id, e.Id, c.Id, out _)) continue;
                        LessonMoney += p.Lesson.cost; LessonCount++; break;
                    }
                }
                if (club.SquadProgram != Program) club.SetSquadProgram(Program);
                if (!Sim.Transfers.IsOpen) return;
                if (Sells)
                {
                    foreach (var p in club.Players.ToList()) if (p.AskPrice == 0) Sim.Transfers.TryList(p.Id, Sim.Transfers.ValueOf(p), Day, out _);
                    foreach (var o in Sim.Transfers.Offers.OrderByDescending(o => o.Amount).ToList())
                        if (club.Players.Count > 4 && Sim.Transfers.TryAccept(o.Id, Day, out _)) Sold += o.Amount;
                }
                if (!Trades) return;
                // Buys a player who lifts the team when it costs a small part of the money.
                var better = Sim.League.Clubs.SelectMany(c => c.Players.Select(p => (c, p)))
                    .Where(x => x.p.Skill > club.BestSquadAverage() + 5f && Sim.Transfers.AskingPrice(x.c, x.p) * 6L < L.Money && Sim.Transfers.Interested(x.p, x.c, out _, out _))
                    .OrderByDescending(x => x.p.Skill).Take(1).ToList();
                foreach (var (_, p) in better)
                {
                    if (club.Players.Count >= club.Settings.maxPlayers) Sim.TryReleasePlayer(club.Players.OrderBy(x => x.Skill).First().Id);
                    Sim.Transfers.TryBuy(p.Id, false, Day, out _);
                }
            }

            bool HomeDone => Home.IsMaxLevel && _courts.Count == 0 && _rooms.Count == 0;
            EquipmentDefinition BestTable => Find(Home.Level >= 3 ? "table_competition" : Home.Level >= 2 ? "table_training" : "table_club");

            void GrowHome()
            {
                var h = Home;
                if (h.Id != "training_hall_1" || h.IsUpgrading) return;
                // More courts when the ones there fill up.
                if (_courts.Count > 0 && h.Members >= h.Capacity * 0.5f && Can(BestTable.price + 16 * 25))
                {
                    var at = _courts[0]; _courts.RemoveAt(0);
                    foreach (var p in CourtKitLayout.Expand(at.x, at.y, _turn))
                        h.TryBuy(p.equipmentId == CourtKitLayout.TableId ? BestTable : Find(p.equipmentId), p.x, p.y, p.rotation, L, out _, out _);
                    Once("t" + h.Tables, $"{h.Tables} tables"); 
                }
                if (!h.IsMaxLevel && h.Tables >= Math.Min(h.Level + 1, 4) && Net > 0 && Can(h.Next.upgradeCost) && h.TryUpgrade(L)) { Mark($"starts level {h.Level + 1}"); return; }
                if (h.IsMaxLevel) Once("max", "level 5 ready");
                if (h.Level >= 2 && _rooms.Count > 0)
                {
                    var t = h.RoomRules.FindTemplate(_rooms.Peek());
                    if (t == null) _rooms.Dequeue();
                    else if (!RoomTemplates.CanSell(h, t, out _)) _rooms.Enqueue(_rooms.Dequeue()); // SHOP-001: another one next time
                    else if (Can(RoomTemplates.ListPrice(t, h.RoomRules)))
                    {
                        var purse = new Ledger(100000000);
                        bool ok = Private<bool>("BuildRoom", h, t, 0, purse, (Func<string, EquipmentDefinition>)Find);
                        int price = RoomTemplates.ListPrice(t, h.RoomRules); // the purse also paid for the tries that did not fit
                        if (ok) L.TrySpend(price, "room", FinanceCategory.Equipment);
                        Mark(ok ? $"room: {t.displayName} (${price:N0})" : $"no place for {t.displayName}");
                        _rooms.Dequeue();
                        if (_rooms.Count == 0) Mark("every room built");
                    }
                }
                if (h.Level >= 2 && _floor.Count > 0)
                {
                    var d = Find(_floor.Peek());
                    if (d != null && !h.Unlocked(d)) _floor.Enqueue(_floor.Dequeue());
                    else if (d == null) _floor.Dequeue();
                    else if (Can(d.price * 2))
                    {
                        int n = h.Layout.Items.Count;
                        Private<object>("AgainstWall", h, d);
                        if (h.Layout.Items.Count > n) L.TrySpend(d.price, d.displayName, FinanceCategory.Equipment);
                        if (d.unlockStep > 1) Mark(h.Layout.Items.Count > n ? $"item: {d.displayName} (${d.price:N0})" : $"no place for {d.displayName}");
                        _floor.Dequeue();
                    }
                }
                // Better tables in the same places.
                var old = h.Layout.Items.FirstOrDefault(i => i.Definition.isTable && i.Definition.price < BestTable.price);
                if (old != null && Can(BestTable.price * 2))
                {
                    int x = old.X, y = old.Y, r = old.Rotation;
                    if (h.TrySell(old.Id, L, out _)) { h.TryBuy(BestTable, x, y, r, L, out _, out _); }
                }
            }

            void BuyClub()
            {
                var crown = Sim.MapClubs.First(x => x.HasStages); // ECO-006
                bool others = Sim.MapClubs.Any(x => !x.Ours && !x.Definition.home && !x.HasStages);
                if ((StagesFirst || !others) && !crown.Ours && Can(crown.NextPrice))
                {
                    var stage = crown.NextStage; int price = crown.NextPrice;
                    if (!Sim.TryPayStage(crown.Id, out var hall, out _)) return;
                    Invested += price;
                    Mark($"Crown Bay stage {(hall != null ? crown.StageCount : crown.StagesPaid)}: {stage.title} ${price:N0}");
                    if (hall != null) { Mark("*** CROWN BAY ***"); Finished = true; }
                    return;
                }
                var c = Sim.MapClubs.Where(x => !x.Ours && !x.Definition.home && !x.HasStages && Can(x.Price)).OrderByDescending(x => x.Price).FirstOrDefault();
                if (c == null) return;
                // Waits for a dearer club when that is near, like a player who saves up.
                if (!Sim.TryBuyClub(c.Id, out _, out _)) return;
                Invested += c.Price;
                Once("first", "first club bought: " + c.Name + $" ${c.Price:N0}");
                if (Once2("tier" + c.Definition.tier)) Mark($"first {c.Definition.tier} club: {c.Name} ${c.Price:N0}");
                int left = Sim.MapClubs.Count(x => !x.Ours && x.Definition.tier != ClubTier.Crown && !x.Definition.home);
                if (left == 0) Once("all", "owns every club except Crown Bay");
            }
            bool Once2(string k) => _done.Add(k);
        }

        static void Play(string name, Bot b, int days)
        {
            var t = System.Diagnostics.Stopwatch.StartNew();
            b.Run(days);
            b.Mark("end");
            Report(name, $"{name}  ({t.Elapsed.TotalSeconds:0} s to simulate)\n{b.Log}");
        }

        [Test] public void Play_Efficient() => Play("play_efficient", new Bot(1000, 7u) { Trades = true, Sells = true }, 8000);
        [Test] public void Play_Casual() => Play("play_casual", new Bot(1000, 11u) { Every = 10 }, 8000);
        /// <summary>ECO-006: the same, but Crown Bay's stages come before other clubs.</summary>
        [Test] public void Play_StagesFirst() => Play("play_stagesfirst", new Bot(1000, 11u) { Every = 10, StagesFirst = true }, 8000);
        /// <summary>ECO-003: the casual player, and what each club brings with all of them owned.</summary>
        [Test] public void Check_HeadOffice()
        {
            var b = new Bot(1000, 11u) { Every = 10 };
            var r = b.Sim.Region;
            b.Run(8000);
            b.Mark("end");
            var log = new StringBuilder($"step {r.headOfficeShare:P0}, at most {r.headOfficeMax:P0}\n{b.Log}\nclub, income, net before head office, head office, net lost by selling it (a day, last 30)\n");
            var halls = b.Sim.Facilities.Select(f => (f, d: b.Sim.Ledger.Finance.OfHall(f.Id).Total(30))).Where(x => x.d.Day == 30).ToList();
            var inc = halls.Select(x => x.d.RunningIncome / 30).ToList();
            int all = r.HeadOfficeCosts(inc).Sum();
            for (int i = 0; i < halls.Count; i++)
            {
                var d = halls[i].d;
                int before = (d.Net - d.Get(FinanceCategory.HeadOffice) - d.Get(FinanceCategory.Property)) / 30;
                var rest = inc.ToList(); rest.RemoveAt(i);
                log.AppendLine($"  {halls[i].f.DisplayName,-32} {inc[i],7} {before,7} {-d.Get(FinanceCategory.HeadOffice) / 30,7} {before - (all - r.HeadOfficeCosts(rest).Sum()),7}");
            }
            Report("check_headoffice", log.ToString());
        }

        [Test] public void Play_Careless([Values] bool fixedFee) => Play("play_careless" + (fixedFee ? "_fixedfee" : ""), new Bot(1000, 11u) { Every = 10, Careless = true, FixedFee = fixedFee }, 5000);

        // ---------------------------------------------------------------- Single questions

        /// <summary>Each club's own income after wages, and the days to pay its price back.</summary>
        [Test] public void Check_Payback()
        {
            var log = new StringBuilder($"club, price, a day (own books, last 30 of 200 days), days to pay back\n");
            var defs = RegionClubs.Defaults().Where(c => !c.home).ToList();
            foreach (var g in defs.GroupBy(c => c.tier))
                foreach (var d in new[] { g.First(), g.Last() }.Distinct())
                {
                    var b = new Bot(60000000, 7u);
                    b.BuysClubs = false;
                    b.Run(400); // a known club, reputation settled
                    Assert.IsTrue(b.Sim.TryBuyClub(d.id, out var hall, out string why), why);
                    b.Run(200);
                    var days = b.Sim.Ledger.Finance.OfHall(hall.Id).Days;
                    double net = days.Average(x => x.Net);
                    int price = b.Sim.MapClubById(d.id).Price;
                    log.AppendLine($"  {d.tier,-13} {d.name,-32} ${price,11:N0} {net,8:0}/day {(net > 0 ? price / net : -1),7:0} days  members {hall.Members}");
                }
            Report("check_payback", log.ToString());
        }

        /// <summary>Buys a club, moves its players into the squad for nothing and sells them when that is allowed.</summary>
        [Test] public void Check_Loophole([Values("warehouse", "campus")] string id)
        {
            var log = new StringBuilder();
            var b = new Bot(1000, 7u);
            b.BuysClubs = false;
            var sim = b.Sim;
            sim.Ledger.Add(20000000, "test");
            b.Run(200);
            var club = sim.MapClubById(id);
            log.AppendLine($"{club.Name}: price ${club.Price:N0}, its players are worth ${club.Team.Players.Sum(p => (long)sim.Transfers.ValueOf(p)):N0}");
            foreach (var p in sim.Club.Players.ToList()) sim.TryReleasePlayer(p.Id); // only the bought club's players are counted
            Assert.IsTrue(sim.TryBuyClub(id, out _, out string why), why);
            long sold = 0; int moved = 0, last = sim.Day, start = sim.Day;
            for (int i = 0; i < 105 * 6; i++)
            {
                sim.AdvanceDay();
                if (!sim.Transfers.IsOpen) continue;
                foreach (var p in club.Team.Players.OrderByDescending(x => sim.Transfers.ValueOf(x)).ToList())
                {
                    if (sim.Club.Players.Count >= sim.Club.Settings.maxPlayers) break;
                    if (sim.Transfers.TryBuy(p.Id, false, sim.Day, out _)) moved++;
                }
                foreach (var p in sim.Club.Players.ToList()) if (p.AskPrice == 0) sim.Transfers.TryList(p.Id, sim.Transfers.ValueOf(p), sim.Day, out _);
                foreach (var o in sim.Transfers.Offers.OrderByDescending(o => o.Amount).ToList())
                    if (sim.Transfers.TryAccept(o.Id, sim.Day, out _)) { sold += o.Amount; last = sim.Day; log.AppendLine($"  day +{sim.Day - start}: sold for ${o.Amount:N0}"); }
            }
            log.AppendLine($"moved {moved} players, sold for ${sold:N0} in {last - start} days = {100.0 * sold / club.Price:0} % of the club's price");
            Report("check_loophole_" + id, log.ToString());
        }

        /// <summary>TRAIN-001: what attributes, lessons and selling do to one club in four years.</summary>
        [Test] public void Check_Lessons([Values(7u, 11u)] uint seed)
        {
            var log = new StringBuilder($"one club, 1500 days, seed {seed}\n");
            void One(string name, Action<Bot> set)
            {
                var b = new Bot(1000, seed); b.BuysClubs = false; set(b);
                b.Run(150); float at150 = b.Sim.Club.BestSquadAverage();
                b.Run(250); float at400 = b.Sim.Club.BestSquadAverage();
                b.Run(300); float at700 = b.Sim.Club.BestSquadAverage();
                b.Run(800);
                log.AppendLine($"  {name,-26} money ${b.Sim.Ledger.Money,11:N0}  sold ${b.Sold,10:N0}  lessons {b.LessonCount,5} for ${b.LessonMoney,9:N0}  best four: day 150 {at150:0.0}, 400 {at400:0.0}, 700 {at700:0.0}, 1500 {b.Sim.Club.BestSquadAverage():0.0}  division {b.Sim.League.Division}{(b.Sim.Bankrupt ? " BANKRUPT" : "")}");
                log.AppendLine("      rivals' best three by division: " + string.Join("  ", Enumerable.Range(0, 4).Select(d => b.Sim.League.Clubs.Where(c => c.Division == d).Select(c => c.Players.OrderByDescending(p => p.Skill).Take(3).Average(p => p.Skill)).Average().ToString("0.0"))));
            }
            One("without attributes", b => { });
            One("with attributes", b => b.Sim.Club.AttributesEnabled = true);
            One("lessons", b => { b.Sim.Club.AttributesEnabled = true; b.Lessons = true; });
            One("sells, without", b => b.Sells = true);
            One("sells, lessons", b => { b.Sim.Club.AttributesEnabled = true; b.Sells = b.Lessons = true; });
            One("sells, lessons for best", b => { b.Sim.Club.AttributesEnabled = true; b.Sells = b.Lessons = b.OnlyBest = true; });
            Report("check_lessons_" + seed, log.ToString());
        }

        /// <summary>One club for four years: with and without selling players, and each training program.</summary>
        [Test] public void Check_TradingAndTraining()
        {
            var log = new StringBuilder($"one club, 1500 days\n");
            void One(string name, Action<Bot> set)
            {
                var b = new Bot(1000, 7u); b.BuysClubs = false; set(b);
                b.Run(150); float at150 = b.Sim.Club.BestSquadAverage();
                b.Run(250); float at400 = b.Sim.Club.BestSquadAverage();
                b.Run(1100);
                log.AppendLine($"  {name,-24} money ${b.Sim.Ledger.Money,11:N0}  sold players ${b.Sold,11:N0}  best four: day 150 {at150:0.0}, day 400 {at400:0.0}, day 1500 {b.Sim.Club.BestSquadAverage():0.0}  division {b.Sim.League.Division}{(b.Sim.Bankrupt ? $"  BANKRUPT on day {b.Day}" : "")}");
            }
            One("plain", b => { });
            One("sells players", b => b.Sells = true);
            One("buys and sells", b => { b.Sells = true; b.Trades = true; });
            foreach (var p in new[] { TrainingProgram.Intensive, TrainingProgram.Technique, TrainingProgram.MatchPreparation, TrainingProgram.Fitness, TrainingProgram.TalentCamp }) One(p.ToString(), b => b.Program = p);
            Report("check_trading_training", log.ToString());
        }
    }
}
