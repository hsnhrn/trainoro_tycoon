using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>DR-035 sponsor market: categories, visibility shares, results-driven offers, transfers both ways, save, balance.</summary>
    public class SponsorTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>A club with a hall, league on, and a squad of <paramref name="squad"/> players.</summary>
        ClubSimulation Club(float skill, int potential = -1, int squad = 3, float reputation = 10f, uint seed = 21u, int money = 100000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.reputation = reputation;
            save.club.players.Clear();
            for (int i = 0; i < squad; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 18, skill = skill, potential = potential < 0 ? (int)skill : potential, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            return sim;
        }

        static void SignEverything(ClubSimulation sim)
        {
            foreach (var o in sim.Club.Sponsors.Offers.ToArray()) sim.TrySignSponsor(o.Id, out _);
        }

        /// <summary>Sets every squad player's skill (and potential) through a save round trip.</summary>
        static void SetSquadSkill(ClubSimulation sim, float skill)
        {
            var save = sim.CreateSaveData();
            foreach (var p in save.club.players) { p.skill = skill; p.potential = (int)skill; }
            sim.Restore(save);
            sim.LeagueEnabled = true;
        }

        [Test]
        public void Categories_PayAndSlots()
        {
            var b = new SponsorBook(new SponsorSettings(), new SimRandom(1), () => 1);
            Assert.AreEqual(60, b.PayFor(SponsorCategory.Title, 0));
            Assert.AreEqual(30, b.PayFor(SponsorCategory.Premium, 0));
            Assert.AreEqual(900, b.PayFor(SponsorCategory.Title, 3));
            Assert.Less(b.PayFor(SponsorCategory.Supporter, 2), b.PayFor(SponsorCategory.Partner, 2));
            Assert.AreEqual(1, b.SlotsFor(SponsorCategory.Title));
            Assert.AreEqual(2, b.SlotsFor(SponsorCategory.Premium));
            Assert.AreEqual(10, b.TotalSlots);
        }

        [Test]
        public void BoardShares_FollowTheCategory_AndSumToOne()
        {
            var sim = Club(80);
            for (int d = 0; d < 70; d++) { sim.AdvanceDay(); SignEverything(sim); }
            var book = sim.Club.Sponsors;
            Assume.That(book.Active.Count, Is.GreaterThanOrEqualTo(2), "a winning club got sponsors");
            var shares = book.BoardShares();
            Assert.AreEqual(1f, shares.Sum(e => e.share), 1e-4);
            float Share(SponsorCategory c) => shares.Where(e => e.sponsor.Category == c).Select(e => e.share).DefaultIfEmpty(-1f).Max();
            if (Share(SponsorCategory.Title) > 0 && Share(SponsorCategory.Partner) > 0) Assert.Greater(Share(SponsorCategory.Title), Share(SponsorCategory.Partner));
        }

        [Test]
        public void NoOffers_WithoutResults()
        {
            var sim = Club(30);
            for (int d = 0; d < 6; d++) sim.AdvanceDay(); // league started, no match yet
            Assert.AreEqual(0, sim.Club.Sponsors.Offers.Count, "no random offers (user, 2026-12-02)");
        }

        // ---------------------------------------------------------------- BRAND-003: Trainoro asks, the player signs; leaving

        static Sponsor Own(ClubSimulation sim) => sim.Club.Sponsors.Active.SingleOrDefault(s => s.IsTrainoro);
        static Sponsor Asks(ClubSimulation sim) => sim.Club.Sponsors.Offers.SingleOrDefault(s => s.IsTrainoro);

        /// <summary>A club some weeks into the league, with Trainoro signed or not.</summary>
        ClubSimulation League3Weeks(bool signed = true)
        {
            var sim = Club(80);
            for (int d = 0; d < 21; d++) sim.AdvanceDay();
            if (signed) Assert.IsTrue(sim.TrySignSponsor(Asks(sim).Id, out string why), why);
            return sim;
        }

        ClubSimulation Reload(ClubSimulation sim)
        {
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            sim.Restore(data);
            sim.LeagueEnabled = true;
            return sim;
        }

        [TestCase(1u)] [TestCase(7u)] [TestCase(20u)]
        public void Trainoro_AsksOnce_AfterTheFirstMatch_AndIsSignedByHand(uint seed)
        {
            var sim = Club(seed % 2 == 0 ? 80 : 20, seed: seed); // also for a weak team
            int asked = 0, signed = 0;
            sim.Club.Sponsors.Offered += o => { if (o.IsTrainoro) { asked++; Assert.Greater(sim.League.RoundsPlayed, 0, "after the first match"); } };
            sim.Club.Sponsors.Signed += (s, _) => signed++;
            for (int d = 0; d < 60 && sim.League.RoundsPlayed == 0; d++) { Assert.IsNull(Asks(sim), $"day {sim.Day}"); sim.AdvanceDay(); }
            sim.AdvanceDay();
            Assert.AreEqual(1, asked);
            for (int d = 0; d < 60; d++) sim.AdvanceDay();
            var b = sim.Club.Sponsors;
            Assert.AreEqual(1, asked, "the news comes once");
            Assert.AreEqual(0, signed, "nothing signs itself");
            Assert.AreSame(b.Offers[0], Asks(sim), "waits, as the first offer");
            Assert.AreSame(Asks(sim), b.TrainoroAsks);
            int pay = b.PayFor(SponsorCategory.Partner, sim.League.Division), money = sim.Ledger.Money, bonus = Asks(sim).SigningBonus;
            Assert.AreEqual(pay, Asks(sim).Pay);
            Assert.AreEqual(5 * pay, bonus);
            Assert.IsTrue(sim.TrySignSponsor(Asks(sim).Id, out string why), why);
            Assert.AreEqual(money + bonus, sim.Ledger.Money);
            Assert.IsNull(Asks(sim)); Assert.IsNull(b.TrainoroAsks);
            Assert.AreEqual(0, b.Count(SponsorCategory.Partner), "the Partner places stay free");
            Assert.AreEqual(0, b.OthersCount); Assert.AreEqual(1, b.Active.Count);
        }

        [Test]
        public void Trainoro_Signed_NeverEnds_AndItsPayFollowsTheDivision()
        {
            var sim = League3Weeks();
            var book = sim.Club.Sponsors;
            book.Left += s => Assert.IsFalse(s.IsTrainoro); book.Warned += s => Assert.IsFalse(s.IsTrainoro); book.Ended += (s, _) => Assert.IsFalse(s.IsTrainoro);
            var divisions = new System.Collections.Generic.HashSet<int>();
            for (int d = 0; d < 60 * 7; d++)
            {
                sim.AdvanceDay();
                divisions.Add(sim.League.Division);
                Assert.IsNotNull(Own(sim), $"day {sim.Day}");
                Assert.AreEqual(book.PayFor(SponsorCategory.Partner, sim.League.Division), Own(sim).Pay);
                Assert.AreEqual(League.Us, book.Companies.Single(c => c.IsTrainoro).ClubId, "never with a rival");
            }
            Assert.Greater(divisions.Count, 1, "the club was promoted in between");
        }

        [Test]
        public void Trainoro_NoThanks_KeepsAQuietOffer()
        {
            var sim = League3Weeks(false);
            int asked = 0; sim.Club.Sponsors.Offered += o => { if (o.IsTrainoro) asked++; };
            sim.DeclineSponsor(Asks(sim).Id);
            for (int i = 0; i < 2; i++)
            {
                for (int d = 0; d < 30; d++) sim.AdvanceDay();
                Assert.IsTrue(Asks(sim).Quiet); Assert.IsNull(sim.Club.Sponsors.TrainoroAsks);
                Assert.IsFalse(ClubTasks.List(sim, sim.MainFacility).Any(t => t.Kind == ClubTaskKind.Sponsor && t.Id == Asks(sim).Id), "no reminder on the desk");
                Reload(sim);
            }
            Assert.AreEqual(0, asked);
            Assert.Greater(Asks(sim).SigningBonus, 0, "never had it: the bonus is still there");
            Assert.IsTrue(sim.TrySignSponsor(Asks(sim).Id, out string why), why);
        }

        [Test]
        public void Trainoro_LeaveAndComeBack_GivesNoSecondBonus()
        {
            var sim = League3Weeks();
            var book = sim.Club.Sponsors;
            int money = sim.Ledger.Money, bonus = Own(sim).SigningBonus;
            Assert.IsTrue(sim.TryLeaveSponsor(Own(sim).Id, out string why), why);
            Assert.AreEqual(money - bonus, sim.Ledger.Money);
            Assert.IsNull(Own(sim));
            Assert.IsTrue(SponsorVisibility.BoardOrder(book.BoardShares(), 16, out var violet).All(s => s == null));
            Assert.IsFalse(violet.Any(x => x), "no violet barriers without the contract");
            CollectionAssert.DoesNotContain(book.ShirtNames(League.Us, sim.League), SponsorBook.Trainoro);
            Reload(sim);
            for (int d = 0; d < 20; d++) sim.AdvanceDay();
            Assert.IsTrue(Asks(sim).Quiet); Assert.AreEqual(0, Asks(sim).SigningBonus);
            money = sim.Ledger.Money;
            Assert.IsTrue(sim.TrySignSponsor(Asks(sim).Id, out why), why);
            Assert.AreEqual(money, sim.Ledger.Money, "the bonus is paid only once");
            Assert.IsTrue(sim.TryLeaveSponsor(Own(sim).Id, out why), why);
            Assert.AreEqual(money, sim.Ledger.Money, "and there is nothing to pay back");
        }

        [TestCase("nothing")] [TestCase("offer")] [TestCase("contract")] [TestCase("full")]
        public void Trainoro_JoinsAnOlderSave(string was)
        {
            var sim = Club(80);
            for (int d = 0; d < 6 * 7; d++) sim.AdvanceDay();
            var save = sim.CreateSaveData(); // as it would have been saved before BRAND-001
            int id = save.club.sponsorCompanies.First(c => c.name == SponsorBook.Trainoro).id;
            save.club.sponsors.Clear(); save.club.sponsorOffers.Clear();
            var old = new SponsorSaveData { id = 60000, companyId = id, name = SponsorBook.Trainoro, category = (int)SponsorCategory.Partner, pay = 7, contractDays = 120, endDay = sim.Day + 3, expiresDay = sim.Day + 5, leaveDay = -1, targetKind = (int)SponsorTargetKind.LeagueWins, targetValue = 8 };
            if (was == "nothing" || was == "full") save.club.sponsorCompanies.RemoveAll(c => c.id == id);
            if (was == "offer") save.club.sponsorOffers.Add(old);
            if (was == "contract") save.club.sponsors.Add(old);
            if (was == "full")
                foreach (var c in save.club.sponsorCompanies.Where(c => c.category == (int)SponsorCategory.Partner).Take(3))
                {
                    c.clubId = 0;
                    save.club.sponsors.Add(new SponsorSaveData { id = 50000 + c.id, companyId = c.id, name = c.name, category = c.category, pay = 40, contractDays = 120, endDay = sim.Day + 60, leaveDay = -1 });
                }
            sim.Restore(save);
            sim.LeagueEnabled = true;
            int asked = 0;
            sim.Club.Sponsors.Offered += o => { if (o.IsTrainoro) asked++; };
            sim.AdvanceDay();
            Assert.AreEqual(was == "contract" ? 0 : 1, asked, "the news comes on the next day; a running contract just goes on");
            for (int d = 0; d < 20; d++) sim.AdvanceDay();
            Reload(sim);
            for (int d = 0; d < 3; d++) sim.AdvanceDay();
            Assert.AreEqual(was == "contract" ? 0 : 1, asked, "once, also after loading");
            var book = sim.Club.Sponsors;
            Assert.AreEqual(was == "contract", Own(sim) != null);
            if (was != "contract") Assert.IsTrue(sim.TrySignSponsor(Asks(sim).Id, out string why), why);
            Assert.AreEqual(book.PayFor(SponsorCategory.Partner, sim.League.Division), Own(sim).Pay);
            Assert.IsNull(Asks(sim));
            Assert.AreEqual(1, book.Companies.Count(c => c.IsTrainoro));
            if (was == "full") Assert.AreEqual(3, book.Count(SponsorCategory.Partner), "nobody had to go");
            Assert.IsTrue(sim.TryLeaveSponsor(Own(sim).Id, out string no), no);
        }

        [Test]
        public void Leaving_PaysTheBonusBack_AndNeedsTheMoney()
        {
            var sim = League3Weeks();
            Give(sim, SponsorCategory.Title);
            void Set(int money, int bonus)
            {
                var save = sim.CreateSaveData();
                save.money = money; save.club.sponsors.First(s => s.name != SponsorBook.Trainoro).signingBonus = bonus;
                sim.Restore(save); sim.LeagueEnabled = true;
            }
            Sponsor Title() => sim.Club.Sponsors.Active.SingleOrDefault(s => s.Category == SponsorCategory.Title);
            Set(299, 300);
            Assert.IsFalse(sim.TryLeaveSponsor(Title().Id, out string why));
            Assert.AreEqual("You need $300 to pay back the signing bonus", why);
            Assert.AreEqual(299, sim.Ledger.Money); Assert.IsNotNull(Title());
            Set(300, 300);
            int company = Title().CompanyId;
            Assert.IsTrue(sim.TryLeaveSponsor(Title().Id, out why), why);
            Assert.AreEqual(0, sim.Ledger.Money);
            Assert.AreEqual(0, sim.Club.Sponsors.Count(SponsorCategory.Title), "the place is free again");
            Assert.AreEqual(-1, sim.Club.Sponsors.Company(company).ClubId, "the company too");
            Assert.IsNotNull(Own(sim), "the others stay");
            Give(sim, SponsorCategory.Title);
            Set(0, 0); // a renewed contract had no bonus
            Assert.IsTrue(sim.TryLeaveSponsor(Title().Id, out why), why);
            Assert.AreEqual(0, sim.Ledger.Money);
            Assert.IsFalse(sim.TryLeaveSponsor(123456, out _));
        }

        [Test]
        public void LeaveTexts_AreInGerman()
        {
            var t = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            Assert.AreEqual("Den Vertrag mit Volt Water beenden? Du zahlst den Bonus von $300 zurück und verlierst $60 am Tag.",
                t.Translate("End the contract with Volt Water? You pay back the signing bonus of $300 and lose $60 a day."));
            Assert.AreEqual("Den Vertrag mit Trainoro beenden? Es kostet nichts, aber du verlierst $15 am Tag.\nDas Angebot bleibt hier, du kannst jederzeit zurückkommen.",
                t.Translate("End the contract with Trainoro? It costs nothing, but you lose $15 a day.\nThe offer stays here, so you can come back at any time."));
            Assert.AreEqual("TRAINORO MÖCHTE TTC SMASH UNTERSTÜTZEN!", t.Translate("TRAINORO WANTS TO SUPPORT TTC SMASH!"));
            Assert.AreEqual("$15/Tag · ohne Ende", t.Translate("$15/day · no end"));
        }

        /// <summary>Signs invented companies of these categories directly.</summary>
        static void Give(ClubSimulation sim, params SponsorCategory[] cats)
        {
            var save = sim.CreateSaveData();
            var free = save.club.sponsorCompanies.Where(c => c.name != SponsorBook.Trainoro).ToList();
            save.club.sponsors.RemoveAll(s => s.name != SponsorBook.Trainoro);
            int n = 0;
            foreach (var cat in cats)
            {
                var c = free.First(x => x.category == (int)cat); free.Remove(c);
                c.clubId = 0;
                save.club.sponsors.Add(new SponsorSaveData { id = 70000 + n++, companyId = c.id, name = c.name, category = c.category, pay = 10 + 20 * (int)cat, contractDays = 120, signedDay = n, endDay = sim.Day + 60, leaveDay = -1 });
            }
            sim.Restore(save);
            sim.LeagueEnabled = true;
        }

        [Test]
        public void Shirts_TrainoroFirst_ThenEverySponsorByPay()
        {
            var sim = League3Weeks();
            string[] Names() => sim.Club.Sponsors.ShirtNames(League.Us, sim.League);
            string Name(SponsorCategory c, int nth = 0) => sim.Club.Sponsors.Active.Where(s => !s.IsTrainoro && s.Category == c).ElementAt(nth).Name;
            const string own = SponsorBook.Trainoro;
            Give(sim);
            Assert.AreEqual(new[] { own, null, own, null }, Names());
            Give(sim, SponsorCategory.Supporter);
            Assert.AreEqual(new[] { own, Name(SponsorCategory.Supporter), own, null }, Names(), "even a small one is printed");
            Give(sim, SponsorCategory.Supporter, SponsorCategory.Premium);
            Assert.AreEqual(new[] { own, Name(SponsorCategory.Premium), own, Name(SponsorCategory.Supporter) }, Names());
            Give(sim, SponsorCategory.Partner, SponsorCategory.Title, SponsorCategory.Premium);
            Assert.AreEqual(new[] { Name(SponsorCategory.Title), Name(SponsorCategory.Premium), own, Name(SponsorCategory.Partner) }, Names(), "the Title sponsor takes the chest, Trainoro keeps the back");
            Give(sim, SponsorCategory.Title, SponsorCategory.Premium, SponsorCategory.Premium, SponsorCategory.Partner, SponsorCategory.Partner, SponsorCategory.Partner, SponsorCategory.Supporter, SponsorCategory.Supporter, SponsorCategory.Supporter);
            var all = Names();
            Assert.AreEqual(4, all.Distinct().Count(), "full: four different names");
            Assert.IsFalse(all.Any(string.IsNullOrEmpty));
        }

        [Test]
        public void Shirts_OfOtherClubs_ShowTheirOwnSponsors_NeverTrainoro()
        {
            var sim = Club(80);
            for (int d = 0; d < 21; d++) sim.AdvanceDay();
            var book = sim.Club.Sponsors;
            int printed = 0, watched = 0;
            foreach (var r in sim.League.Rivals)
            {
                var names = book.ShirtNames(r.Id, sim.League).Where(n => n != null).ToList();
                CollectionAssert.IsSubsetOf(names, book.SponsorsOf(r.Id).Select(c => c.Name));
                Assert.AreEqual(Mathf.Min(4, book.SponsorsOf(r.Id).Count()), names.Count);
                printed += names.Count;
            }
            Assert.Greater(printed, 5);
            for (int id = 1; id < 400; id++)
            {
                if (sim.League.Rival(id) == null || sim.League.InOurDivision(id)) continue;
                var names = book.ShirtNames(id, sim.League);
                Assert.IsNotEmpty(names[0]);
                CollectionAssert.DoesNotContain(names, SponsorBook.Trainoro);
                var filled = names.Where(n => n != null).ToList();
                Assert.AreEqual(filled.Count, filled.Distinct().Count());
                CollectionAssert.AreEqual(names, book.ShirtNames(id, sim.League), "always the same");
                watched++;
            }
            Assert.GreaterOrEqual(watched, 5);
        }

        [Test]
        public void Separators_SomeForTrainoro_TheOthersStayPlain()
        {
            var sim = Club(80);
            var book = sim.Club.Sponsors;
            Assert.IsTrue(SponsorVisibility.BoardOrder(book.BoardShares(), 16, out var before).All(s => s == null));
            Assert.AreEqual(0, before.Count(x => x), "none without the contract");
            sim = League3Weeks();
            Give(sim);
            book = sim.Club.Sponsors;
            SponsorVisibility.BoardOrder(book.BoardShares(), 16, out var alone);
            Assert.That(alone.Count(x => x), Is.InRange(5, 6), "alone one in three");
            for (int i = 1; i < 16; i++) Assert.IsFalse(alone[i] && alone[i - 1], "never side by side");
            Give(sim, SponsorCategory.Title, SponsorCategory.Premium);
            var order = SponsorVisibility.BoardOrder(sim.Club.Sponsors.BoardShares(), 16, out var with);
            Assert.IsTrue(order.All(s => s != null), "with contracts every board is sold");
            Assert.That(with.Count(x => x), Is.InRange(1, 2));
            foreach (int n in new[] { 0, 1, 2 }) Assert.AreEqual(n, SponsorVisibility.BoardOrder(book.BoardShares(), n, out _).Length);
        }

        [Test]
        public void EveryBody_HasFourPrintPlaces_ApartFromEachOther()
        {
            foreach (var body in new[] { "Member_A_v2", "Member_B", "Member_C", "Member_D", "Member_E" })
            {
                var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/Trainoro/Art/Characters/{body}/{body}_Squad.mat");
                var r = new[] { "_PrintRect", "_PrintRect1", "_PrintRect2", "_PrintRect3" }.Select(n => m.GetVector(n)).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    Assert.Greater(r[i].z, r[i].x, $"{body} place {i}"); Assert.Greater(r[i].w, r[i].y, $"{body} place {i}");
                    Assert.IsTrue(r[i].x > 0.5f && r[i].w < 0.5f, $"{body} place {i}: in cut 1's quarter");
                    for (int k = 0; k < i; k++) Assert.IsTrue(r[i].x >= r[k].z || r[k].x >= r[i].z || r[i].y >= r[k].w || r[k].y >= r[i].w, $"{body}: places {k} and {i} overlap");
                }
                var b = m.GetVector("_BadgePlace"); // the badge stays over the heart, clear of the (since BRAND-002 larger) chest name
                Assert.Greater(b.z, b.x, $"{body} badge");
                for (int i = 0; i < 2; i++) Assert.IsTrue(b.x >= r[i].z || r[i].x >= b.z || b.y >= r[i].w || r[i].y >= b.w, $"{body}: badge on place {i}");
            }
        }

        [Test]
        public void ShirtPrint_IsReadableOnEveryColour()
        {
            foreach (var (name, r, g, b) in KitPalette.Colours)
            {
                var ink = ShirtPrints.Ink(new Color(r, g, b));
                float d = Mathf.Abs(0.299f * (ink.r - r) + 0.587f * (ink.g - g) + 0.114f * (ink.b - b));
                Assert.Greater(d, 0.35f, name);
            }
            Assert.AreEqual("RIVERSIDE TABLE\nTENNIS GEAR", ShirtPrints.TwoLines("RIVERSIDE TABLE TENNIS GEAR"));
            Assert.AreEqual("VOLT WATER", ShirtPrints.TwoLines("VOLT WATER"));
            Assert.AreEqual("VOLT\nWATER", ShirtPrints.TwoLines("VOLT WATER", 7), "on the chest in two lines");
        }

        [Test]
        public void SponsorPage_RowsAddUpToTheTotal() // KI-224
        {
            var sim = League3Weeks();
            Give(sim, SponsorCategory.Title, SponsorCategory.Premium, SponsorCategory.Partner);
            var book = sim.Club.Sponsors;
            foreach (float factor in new[] { 1f, 1.07f, 1.5f })
            {
                book.PayFactor = factor;
                Assert.AreEqual(book.DailyIncome, book.Active.Sum(s => book.PaidBy(s)));
            }
            Assert.Greater(book.PaidBy(book.Active[0]), book.Active[0].Pay);
        }

        [Test]
        public void Winning_BringsOffers_SomeTakenFromRivals()
        {
            var sim = Club(80);
            int fromRivals = 0, offers = 0;
            sim.Club.Sponsors.Offered += o => { offers++; if (o.Reason != null && o.Reason.StartsWith("Leaving")) fromRivals++; };
            for (int d = 0; d < 9 * 7; d++) sim.AdvanceDay();
            TestContext.WriteLine($"offers {offers}, from rivals {fromRivals}, position {sim.League.Position(League.Us)}");
            Assert.Greater(offers, 0, "results bring offers");
            Assert.Greater(fromRivals, 0, "rivals' sponsors want a winning club");
            foreach (var o in sim.Club.Sponsors.Offers) Assert.IsFalse(string.IsNullOrEmpty(o.Reason), "every offer says why");
        }

        [Test]
        public void ExpiredOffers_DisappearAlsoAtTheSeasonBreak()
        {
            // KI-158: the weekly market waits for the new season's first match; old offers stayed on the list until then.
            var sim = Club(80);
            int seen = 0;
            sim.Club.Sponsors.Offered += _ => seen++;
            for (int d = 0; d < 20 * 7; d++)
            {
                sim.AdvanceDay();
                foreach (var o in sim.Club.Sponsors.Offers) Assert.GreaterOrEqual(o.ExpiresDay, sim.Day - 1, $"day {sim.Day}: an old offer is still listed");
            }
            Assert.Greater(seen, 0);
        }

        [Test]
        public void LosingStreak_SponsorsMoveToARival()
        {
            var sim = Club(80);
            for (int d = 0; d < 9 * 7; d++) { sim.AdvanceDay(); SignEverything(sim); }
            var book = sim.Club.Sponsors;
            Assume.That(book.Active.Count, Is.GreaterThanOrEqualTo(1));
            int before = book.Active.Count;
            Sponsor left = null;
            int warned = 0, ended = 0;
            SetSquadSkill(sim, 1f); // the squad collapses: every match lost
            book = sim.Club.Sponsors;
            int holder = -1; // at that moment (a season change the same day can take the rival out of our division again, REGION-001)
            book.Left += s => { left = s; holder = book.Company(s.CompanyId).ClubId; };
            book.Warned += _ => warned++;
            book.Ended += (_, __) => ended++;
            int startActive = book.Active.Count;
            TestContext.WriteLine($"day {sim.Day}: end days " + string.Join(",", book.Active.Select(x => x.EndDay)));
            sim.League.MatchPlayed += (m, _) =>
            {
                float best = sim.League.Rivals.Max(r => SponsorBook.Exposure(r.Id, sim.League, sim.Club.Reputation));
                TestContext.WriteLine($"day {sim.Day}: us {SponsorBook.Exposure(League.Us, sim.League, sim.Club.Reputation):0} vs best rival {best:0}, active {book.Active.Count}");
            };
            for (int d = 0; d < 14 * 7; d++) sim.AdvanceDay();
            TestContext.WriteLine($"sponsors {before} (after reload {startActive}) → {book.Active.Count}, warned {warned}, ended {ended}, left {(left != null ? left.Name : "none")}, our wins {sim.League.Row(League.Us).Won}");
            Assert.IsNotNull(left, "a sponsor left");
            Assert.Greater(left.MovingToClubId, 0, "to a rival");
            Assert.AreEqual(left.MovingToClubId, holder, "the rival has it now");
            Assert.Less(book.Active.Count, before);
        }

        [Test]
        public void Save_V10_KeepsMarketContractsAndOffers()
        {
            var sim = Club(80);
            for (int d = 0; d < 6 * 7; d++) { sim.AdvanceDay(); if (d == 30) SignEverything(sim); }
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 21u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(data);
            copy.LeagueEnabled = true;
            var a = sim.Club.Sponsors; var b = copy.Club.Sponsors;
            Assert.AreEqual(a.Companies.Count, b.Companies.Count);
            Assert.AreEqual(a.Active.Count, b.Active.Count);
            Assert.AreEqual(a.Offers.Count, b.Offers.Count);
            for (int i = 0; i < a.Companies.Count; i++) Assert.AreEqual(a.Companies[i].ClubId, b.Companies[i].ClubId, a.Companies[i].Name);
            if (a.Active.Count > 0) Assert.AreEqual(a.Active[0].Category, b.Active[0].Category);
        }

        [Test]
        public void OldTierContracts_BecomeCategories()
        {
            var sim = Club(30);
            var data = sim.CreateSaveData();
            data.version = 9;
            data.club.sponsorCompanies = null;
            data.club.sponsors.Add(new SponsorSaveData { id = 501, name = "Redwood Coffee Roasters", tier = 3, category = -1, pay = 524, contractDays = 120, endDay = 300 });
            data.club.sponsors.Add(new SponsorSaveData { id = 502, name = "Maple Energy Drinks", tier = 2, category = -1, pay = 238, contractDays = 120, endDay = 300 });
            data.club.sponsorOffers.Add(new SponsorSaveData { id = 503, name = "Random Offer Ltd", tier = 3, category = -1, pay = 411, contractDays = 120, expiresDay = 999 });
            Assert.IsTrue(SaveService.TryFromJson(JsonUtility.ToJson(data), out var loaded, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 21u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(loaded);
            var book = copy.Club.Sponsors;
            Assert.AreEqual(2, book.Active.Count, "the user's sponsors are kept");
            Assert.AreEqual(0, book.Offers.Count, "old random offers are dropped (user: no random offers)");
            Assert.AreEqual(SponsorCategory.Title, book.Active.First(s => s.Name.StartsWith("Redwood")).Category);
            Assert.AreEqual(SponsorCategory.Premium, book.Active.First(s => s.Name.StartsWith("Maple")).Category);
            Assert.AreEqual(524, book.Active.First(s => s.Name.StartsWith("Redwood")).Pay);
            foreach (var s in book.Active) Assert.AreEqual(League.Us, book.Company(s.CompanyId).ClubId);
        }

        // ---------------------------------------------------------------- Balance (user: spending drives results → sponsors → money)

        /// <summary>
        /// Two seasons from the same young squad (skill 22, potential 90). One club hires a performance coach, the other
        /// spends nothing on coaching. Investing must win more, attract more sponsors and earn more from prizes + sponsors.
        /// </summary>
        [Test]
        public void Balance_CoachSpending_WinsSponsorsAndMoney()
        {
            int invested = Run(true, out int invWins, out int invSponsors, out int invPos);
            int saver = Run(false, out int savWins, out int savSponsors, out int savPos);
            TestContext.WriteLine($"with performance coach: wins {invWins}, sponsors {invSponsors}, prizes+sponsors ${invested}, last position {invPos}");
            TestContext.WriteLine($"no coaching:           wins {savWins}, sponsors {savSponsors}, prizes+sponsors ${saver}, last position {savPos}");
            Assert.Greater(invWins, savWins, "coaching wins matches");
            Assert.Greater(invested, saver, "and money (prizes + sponsors)");
            Assert.GreaterOrEqual(invSponsors, savSponsors);
        }

        int Run(bool hireCoach, out int wins, out int sponsors, out int position)
        {
            var sim = Club(22f, potential: 90, reputation: 10f, seed: 31u, money: 200000);
            if (hireCoach)
            {
                var c = sim.Club.CoachCandidates.Where(x => x.Role == CoachRole.Performance).OrderByDescending(x => x.Stars).First();
                Assert.IsTrue(sim.TryHireCoach(c.Id, out string r), r);
            }
            int income = 0, won = 0;
            sim.League.MatchPlayed += (m, _) => { if (m.Won(League.Us)) won++; };
            for (int d = 0; d < 2 * 105; d++)
            {
                SignEverything(sim);
                sim.AdvanceDay();
                var last = sim.Ledger.Finance.LastDay;
                income += last.Get(FinanceCategory.Prizes) + last.Get(FinanceCategory.Sponsors);
            }
            wins = won;
            sponsors = sim.Club.Sponsors.Active.Count;
            position = sim.League.Position(League.Us);
            return income;
        }

        /// <summary>KI-202: every wall sign stays on the wall and clear of its neighbour; halls from 21 m on keep their places.</summary>
        [TestCase(26)] [TestCase(42)] [TestCase(58)] [TestCase(70)]
        public void WallSigns_StayOnTheWall(int cells)
        {
            float half = cells * HallLayout.CellSize / 2f;
            foreach (float sign in new[] { 4.8f, 3.2f })
                for (int count = 1; count <= 3; count++)
                {
                    if (sign > 4f && count == 3) continue; // two Premium places
                    for (int i = 0; i < count; i++)
                    {
                        float x = SponsorVisibility.BayX(i, count, half, sign);
                        Assert.LessOrEqual(Mathf.Abs(x) + sign / 2f, half);
                        Assert.AreEqual(-x, SponsorVisibility.BayX(count - 1 - i, count, half, sign), 1e-4f);
                        if (i > 0) Assert.Greater(x - SponsorVisibility.BayX(i - 1, count, half, sign), sign + 0.5f);
                        if (cells >= 42 && count > 1 && i == count - 1) Assert.AreEqual(8f, x, 1e-4f);
                    }
                }
        }
    }
}
