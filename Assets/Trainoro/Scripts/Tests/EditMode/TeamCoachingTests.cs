using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>MATCH-009 (DR-138): the team of a bought club is coached like the main squad.</summary>
    public class TeamCoachingTests
    {
        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");

        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null || RealHall.rooms.furniture == null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }

        static ClubSimulation Sim(uint seed = 7u)
        {
            var sim = new ClubSimulation(90000000, Find, new ClubSettings(), seed);
            sim.HallFactory = (id, size, town) =>
            {
                var s = Sites.Find(sim.Locality(town).SiteId, size);
                return s != null ? s.CreateEmptyState(id, RealHall) : new FacilityState(id, RealHall, new HallLayout(42, 26), 1, 0);
            };
            sim.AddFacility(new FacilityState("training_hall_1", RealHall, new HallLayout(42, 26), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            return sim;
        }

        static RivalClub Buy(ClubSimulation sim, MapClub c)
        {
            Assert.IsTrue(sim.TryBuyClub(c.Id, out _, out string why), why);
            return c.Team;
        }

        static MapClub Other(ClubSimulation sim, System.Func<MapClub, bool> want) => sim.MapClubs.First(c => !c.Ours && c.Team != null && c.Definition.tier != ClubTier.Crown && want(c));

        static void ToMatch(ClubSimulation sim, int team)
        {
            for (int i = 0; i < 40 && !sim.League.CanPlayLive(sim.Day, sim.Club, team); i++) sim.AdvanceDay();
            Assert.IsTrue(sim.League.CanPlayLive(sim.Day, sim.Club, team));
        }

        static void PlayRound(ClubSimulation sim) { int r = sim.League.RoundsPlayed; while (sim.League.RoundsPlayed == r) sim.AdvanceDay(); }

        static void Reload(ClubSimulation sim) => sim.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData())));

        static string Tables(ClubSimulation sim, params int[] without) =>
            string.Join(" ", Enumerable.Range(0, 4).SelectMany(d => sim.League.Sorted(d)).Where(s => !without.Contains(s.ClubId)).OrderBy(s => s.ClubId).Select(s => $"{s.ClubId}:{s.Won}-{s.Lost}-{s.GamesFor}-{s.GamesAgainst}"));

        static LiveMatch Coach(ClubSimulation sim, int team, bool win)
        {
            var m = sim.League.BeginLive(sim.Club, team);
            while (!m.Over) { if (m.KeyPoint) m.PlayKeyPoint(win ? LiveMatch.Hit.Perfect : LiveMatch.Hit.Miss); else m.PlayPoint(); }
            return m;
        }

        [Test]
        public void ABoughtTeam_IsCoachedLive_AndOnlyItsMatchChanges([Values(true, false)] bool ownDivision)
        {
            ClubSimulation a = Sim(), b = Sim();
            var ta = Buy(a, Other(a, c => (c.Team.Division == a.League.Division) == ownDivision)); var tb = Buy(b, Other(b, c => c.Team.Id == ta.Id));
            for (int round = 0; round < 3; round++)
            {
                var pair = b.League.NextPairing(tb.Id).Value;
                if (pair.home == League.Us || pair.away == League.Us)
                {
                    for (int i = 0; i < 6; i++) { Assert.IsFalse(b.League.CanPlayLive(b.Day, b.Club, tb.Id), "you coach the main squad"); a.AdvanceDay(); b.AdvanceDay(); }
                    PlayRound(a); PlayRound(b); continue;
                }
                ToMatch(b, tb.Id);
                CollectionAssert.Contains(b.League.TeamsToCoach(b.Day, b.Club), tb.Id);
                var m = Coach(b, tb.Id, true);
                b.League.KeepLive(m, tb.Id);
                Assert.IsTrue(b.League.LiveDoneBy(tb.Id)); Assert.IsFalse(b.League.LiveDone);
                Assert.IsFalse(b.League.CanPlayLive(b.Day, b.Club, tb.Id), "no second try");
                Reload(b); tb = b.League.Rival(tb.Id);
                Assert.IsTrue(b.League.LiveDoneBy(tb.Id));
                var row = b.League.Sorted(tb.Division).First(s => s.ClubId == tb.Id);
                int won = row.Won, games = row.GamesFor;
                PlayRound(a); PlayRound(b);
                row = b.League.Sorted(tb.Division).First(s => s.ClubId == tb.Id);
                Assert.AreEqual(won + (m.Won ? 1 : 0), row.Won); Assert.AreEqual(games + m.GamesUs, row.GamesFor);
                Assert.AreEqual(a.League.Rng.State, b.League.Rng.State, "the other matches keep their luck");
                int opp = pair.home == tb.Id ? pair.away : pair.home;
                _opponents.Add(opp);
                Assert.AreEqual(Tables(a, _opponents.Append(tb.Id).ToArray()), Tables(b, _opponents.Append(tb.Id).ToArray()));
            }
        }
        readonly List<int> _opponents = new List<int>();
        [SetUp] public void SetUp() => _opponents.Clear();

        [Test]
        public void AWin_IsPaidOnTheTeamsHall_AndBothTeamsCanBeCoachedInOneRound()
        {
            var sim = Sim();
            sim.Club.AddPlayer("Ann Own", 20, 30f, 40, 1, 0, sim.Day, 0);
            var t = Buy(sim, Other(sim, c => c.Team.Division != sim.League.Division));
            ToMatch(sim, t.Id);
            CollectionAssert.AreEqual(new[] { League.Us, t.Id }, sim.League.TeamsToCoach(sim.Day, sim.Club));
            var mine = Coach(sim, League.Us, true); sim.League.KeepLive(mine);
            LiveMatch m = null;
            foreach (var p in t.Players) p.Skill = 99f;
            m = Coach(sim, t.Id, true); sim.League.KeepLive(m, t.Id);
            Assert.IsTrue(m.Won);
            Assert.IsTrue(sim.League.LiveDone && sim.League.LiveDoneBy(t.Id));
            int live = sim.Honours.LivePlayed;
            PlayRound(sim);
            Assert.AreEqual(live + 2, sim.Honours.LivePlayed, "both count for the goals");
            Assert.AreEqual(mine.Games, sim.League.Results.Last(r => r.Involves(League.Us)).Games);
            Assert.AreEqual(sim.League.Settings.divisions[t.Division].winBonus, sim.Ledger.Finance.OfHall(t.HallId).LastDay.Get(FinanceCategory.Prizes));
        }

        [Test]
        public void AMatchLeftInTheMiddle_GoesOn_OrIsFinishedByTheTeam()
        {
            var sim = Sim();
            var t = Buy(sim, Other(sim, c => c.Team.Division != sim.League.Division));
            ToMatch(sim, t.Id);
            var m = sim.League.BeginLive(sim.Club, t.Id);
            while (m.GameNumber < 2 || m.PointsUs + m.PointsThem < 5) m.PlayPoint();
            Assert.IsNull(sim.League.RunningMatch);
            Reload(sim);
            var again = sim.League.BeginLive(sim.Club, t.Id);
            Assert.AreNotSame(m, again);
            Assert.AreEqual((m.Games, m.PointsUs, m.PointsThem), (again.Games, again.PointsUs, again.PointsThem));
            m.Finish();
            var row = sim.League.Sorted(t.Division).First(s => s.ClubId == t.Id);
            int games = row.GamesFor;
            PlayRound(sim);
            Assert.AreEqual(games + m.GamesUs, sim.League.Sorted(t.Division).First(s => s.ClubId == t.Id).GamesFor);
            Assert.IsNull(sim.League.RunningMatchOf(t.Id));
        }

        [Test]
        public void TwoBoughtTeams_AgainstEachOther_TheHomeOneIsCoached()
        {
            var sim = Sim();
            var first = Other(sim, c => c.Team.Division != sim.League.Division);
            var a = Buy(sim, first);
            var pair = sim.League.NextPairing(a.Id).Value;
            int other = pair.home == a.Id ? pair.away : pair.home;
            var second = sim.MapClubs.FirstOrDefault(c => c.Team != null && c.Team.Id == other);
            Assert.IsNotNull(second);
            Assert.IsTrue(sim.TryBuyClub(second.Id, out _, out string why) || why != null);
            if (!second.Ours) Assert.Ignore(why);
            ToMatch(sim, pair.home);
            Assert.IsFalse(sim.League.CanPlayLive(sim.Day, sim.Club, pair.away));
        }

        [Test]
        public void LineupAndTactic_AreTheTeamsOwn_AndCount_AndAreForgottenWithTheClub()
        {
            var sim = Sim();
            var c = Other(sim, x => x.Team.Division != sim.League.Division && x.Team.Players.Count > 3);
            var t = c.Team;
            sim.League.SetTeamLineup(t.Id, new[] { t.Players[0].Id }); sim.League.SetTactic(t.Id, MatchTactic.Attack);
            Assert.AreEqual(MatchTactic.Balanced, sim.League.TacticOf(t.Id), "not ours yet");
            Buy(sim, c);
            var weakest = t.Players.OrderBy(p => p.Skill).First();
            CollectionAssert.DoesNotContain(sim.League.LineupOf(t), weakest);
            float strength = sim.League.RivalStrength(t);
            sim.League.SetTeamLineup(t.Id, new[] { weakest.Id }); sim.League.SetTactic(t.Id, MatchTactic.Defend);
            Reload(sim); t = sim.League.Rival(t.Id);
            Assert.AreEqual(weakest.Id, sim.League.LineupOf(t)[0].Id);
            Assert.AreEqual(sim.League.Settings.teamSize, sim.League.LineupOf(t).Distinct().Count());
            Assert.Less(sim.League.RivalStrength(t), strength);
            Assert.AreEqual(MatchTactic.Defend, sim.League.TacticOf(t.Id)); Assert.AreEqual(MatchTactic.Balanced, sim.League.Tactic);
            ToMatch(sim, t.Id);
            var m = sim.League.BeginLive(sim.Club, t.Id);
            Assert.AreEqual(weakest.Name, m.Ours[0].Name); Assert.AreEqual(MatchTactic.Defend, m.Tactic);
            Assert.IsTrue(sim.TryLeaveHall(t.HallId, out string why), why);
            Assert.IsFalse(sim.League.CanPlayLive(sim.Day, sim.Club, t.Id)); Assert.IsNull(sim.League.RunningMatchOf(t.Id));
            Assert.AreEqual(strength, sim.League.RivalStrength(t), 1f);
            PlayRound(sim);
        }

        [Test]
        public void OwnMatches_AreNotSoldAsTickets()
        {
            var sim = Sim();
            var t = Buy(sim, Other(sim, c => c.Team.Division != sim.League.Division));
            var p = sim.League.NextPairing(t.Id).Value;
            Assert.IsFalse(sim.TryBuyTicket(t.Division, p.home, p.away, WatchSeat.Stand, true, 0, false, out _, out _));
        }

        [Test]
        public void Training_OnceADay_NeverPastThePotential_AndOnlyInItsOwnHall()
        {
            var sim = Sim();
            var t = Buy(sim, Other(sim, c => c.Team.Division != sim.League.Division));
            var hall = sim.Facilities.First(f => f.Id == t.HallId);
            Assert.AreSame(t, sim.TeamIn(hall)); Assert.IsNull(sim.TeamIn(sim.MainFacility));
            var p = t.Players[0]; p.Age = 20; p.Skill = 30f; p.Potential = 60;
            var who = new Trainee(p, t);
            float three = sim.SessionGain(who, 3);
            Assert.Greater(three, 0.01f); Assert.Less(three, 3f);
            Assert.IsTrue(sim.TryTrainWith(who, 3, out float gained, out _));
            Assert.AreEqual(three, gained, 1e-4f); Assert.AreEqual(30f + gained, p.Skill, 1e-4f);
            Assert.IsFalse(sim.TryTrainWith(who, 3, out _, out string why)); StringAssert.Contains("tomorrow", why);
            Reload(sim); t = sim.League.Rival(t.Id); p = t.Players.First(x => x.Id == p.Id); who = new Trainee(p, t);
            Assert.IsFalse(sim.CanTrainWith(who, out _), "a load is no new day");
            sim.AdvanceDay();
            p.Skill = 59.999f;
            Assert.IsTrue(sim.TryTrainWith(who, 3, out _, out _));
            Assert.LessOrEqual(p.Skill, 60f);
            Assert.IsTrue(sim.TrySetMainHall(t.HallId, out _));
            sim.AdvanceDay();
            Assert.IsFalse(sim.CanTrainWith(who, out _), "the main squad trains there now");
        }

        [Test]
        public void APerformanceCoach_HiredThere_TrainsThatTeamOnly()
        {
            var sim = Sim();
            var t = Buy(sim, Other(sim, c => c.Team.Division != sim.League.Division));
            var hall = sim.Facilities.First(f => f.Id == t.HallId);
            var save = sim.CreateSaveData(); save.club.coaches.Clear(); sim.Restore(save);
            t = sim.League.Rival(t.Id); hall = sim.Facilities.First(f => f.Id == t.HallId);
            sim.Club.AddPlayer("Ann Own", 20, 30f, 40, 1, 0, sim.Day, 0);
            foreach (var p in t.Players) { p.Skill = 40f; p.Potential = 80; p.Age = 20; }
            float alone = sim.League.TeamDailyGain(t, t.Players[0]);
            var c = sim.Club.CoachCandidates.First(x => x.Role == CoachRole.Performance);
            Assert.IsTrue(sim.TryHireCoach(c.Id, hall, out string why), why);
            Reload(sim); t = sim.League.Rival(t.Id);
            Assert.AreEqual(0, sim.Club.Players[0].CoachId, "not the main squad's coach");
            int cap = sim.Club.Settings.performanceCoach.capacity;
            Assert.Greater(sim.League.TeamDailyGain(t, t.Players[0]), alone + 0.01f);
            if (t.Players.Count > cap) Assert.AreEqual(alone, sim.League.TeamDailyGain(t, t.Players[cap]), 1e-4f, "more than they can take");
            float first = t.Players[0].Skill;
            for (int i = 0; i < 7; i++) sim.AdvanceDay();
            Assert.AreEqual(first + 7f * alone * (1f + sim.League.TeamCoachingShare(t, t.Players[0])), t.Players[0].Skill, 0.1f);
        }

        [Test]
        public void AHallWithoutATeam_StillCannotHireOne()
        {
            var sim = Sim();
            var spare = new FacilityState("spare", RealHall, new HallLayout(42, 26), 1, 3);
            sim.AddFacility(spare);
            var c = sim.Club.CoachCandidates.First(x => x.Role == CoachRole.Performance);
            Assert.IsFalse(sim.TryHireCoach(c.Id, spare, out string why)); StringAssert.Contains("team", why);
        }

        [Test]
        public void ADamagedTeamRecord_IsIgnored()
        {
            var sim = Sim();
            var t = Buy(sim, Other(sim, c => c.Team.Division != sim.League.Division));
            ToMatch(sim, t.Id);
            sim.League.BeginLive(sim.Club, t.Id).PlayPoint();
            string json = JsonUtility.ToJson(sim.CreateSaveData());
            foreach (var damage in new System.Action<TeamLiveSaveData>[] { d => d.club = 99999, d => d.club = 0, d => d.liveMatch.pointsUs = 11, d => d.liveMatch.ours.Clear(), d => { d.liveMatch.season = 0; d.liveGames = "HHHHHHH"; d.tactic = 9; } })
            {
                var save = JsonUtility.FromJson<SaveData>(json);
                damage(save.league.teams[0]);
                sim.Restore(save);
                Assert.IsNull(sim.League.RunningMatchOf(t.Id)); Assert.IsFalse(sim.League.LiveDoneBy(t.Id)); Assert.AreEqual(MatchTactic.Balanced, sim.League.TacticOf(t.Id));
                Assert.IsNotNull(sim.League.BeginLive(sim.Club, t.Id));
            }
        }

        /// <summary>What a season's coaching of a top team brings (simulated): the tables of two equal games side by side.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ASeasonCoached_BringsSomeMoreWins_NotAFortune(bool crown)
        {
            int matches = 0, alone = 0, coached = 0, moneyAlone = 0, moneyCoached = 0;
            for (uint seed = 1; seed <= 4; seed++)
                foreach (bool coach in new[] { false, true })
                {
                    var sim = Sim(seed);
                    var t = Buy(sim, sim.MapClubs.Where(c => !c.Ours && c.Team != null && (c.Definition.tier == ClubTier.Crown) == crown).OrderByDescending(c => c.Team.Division).First());
                    int season = sim.League.Season;
                    while (sim.League.Season == season)
                    {
                        if (coach && sim.League.CanPlayLive(sim.Day, sim.Club, t.Id))
                        {
                            var m = sim.League.BeginLive(sim.Club, t.Id);
                            while (!m.Over)
                            {
                                if (m.Them != null) m.SetTactic(MatchTactics.Counter(m.TheirStyle));
                                if (m.PointsUs + 2 < m.PointsThem) m.TakeTimeout(m.FittingTalk, out _);
                                if (m.KeyPoint) m.PlayKeyPoint(LiveMatch.Hit.Good); else m.PlayPoint();
                            }
                            sim.League.KeepLive(m, t.Id);
                        }
                        if (sim.League.RoundsPlayed == sim.League.Rounds - 1 && sim.League.RoundDay(sim.League.RoundsPlayed) == sim.Day + 1)
                        {
                            sim.AdvanceDay();
                            var row = sim.League.Sorted(t.Division).First(s => s.ClubId == t.Id);
                            if (coach) coached += row.Won; else { alone += row.Won; matches += row.Played; }
                            if (coach) moneyCoached += row.Won * sim.League.Settings.divisions[t.Division].winBonus; else moneyAlone += row.Won * sim.League.Settings.divisions[t.Division].winBonus;
                            continue;
                        }
                        sim.AdvanceDay();
                    }
                }
            TestContext.WriteLine($"SEASONS crown {crown} {matches} matches: alone {alone} won (${moneyAlone / 4} a season), coached {coached} won (${moneyCoached / 4} a season)");
            Assert.Greater(coached, alone);
            Assert.Less(coached / (float)matches, alone / (float)matches + 0.35f);
        }

        [TestCase("age 25", "25 Jahre alt")]
        [TestCase("International (here)", "International (hier)")]
        [TestCase("They play: attacker, defender  ·  Defend beats attackers, the backhand beats defenders, Attack beats all-rounders  ·  In a match you coach live they may change their way: watch the sign and your bench", "Abwehr schlägt Angreifer")]
        public void TeamPages_AreGerman(string english, string german)
        {
            var table = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            string said = table.Translate(english);
            StringAssert.Contains(german, said);
            StringAssert.DoesNotContain("They play", said);
        }
    }
}
