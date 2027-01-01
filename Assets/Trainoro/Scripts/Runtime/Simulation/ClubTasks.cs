using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    public enum ClubTaskKind { Supplies, Hire, Wish, Talk, Sponsor, Transfer, Letter, Room }

    /// <summary>HR-001: one line of the club computer's list. The texts are ready to show (English, translated on screen).</summary>
    public sealed class ClubTask
    {
        public ClubTaskKind Kind;
        /// <summary>What it is about: the same piece of work keeps its key, so it counts once a day for the bonus.</summary>
        public string Key;
        /// <summary>Staff candidate, squad player, sponsor or transfer offer, room (0: none).</summary>
        public int Id;
        public string Title, Detail;
        /// <summary>The button; the second one says no (null: none).</summary>
        public string Action, Decline;
        /// <summary>The money it costs now (0: free).</summary>
        public int Cost;
        /// <summary>Not possible now: why (null: possible).</summary>
        public string Blocked;
        /// <summary>It can't wait: at the top of the list.</summary>
        public bool Urgent;
        /// <summary>Gives something away for good: the button asks once more.</summary>
        public bool AskTwice;
        /// <summary>Done somewhere else (the shop, the letter): the button only opens it.</summary>
        public bool Elsewhere => Kind == ClubTaskKind.Wish || Kind == ClubTaskKind.Letter || Kind == ClubTaskKind.Room;
        /// <summary>KI-219: the shop item a wish is about (null: none in particular).</summary>
        public EquipmentDefinition Item;
    }

    /// <summary>
    /// HR-001: the club's pending work for the manager at a computer: too few staff, staff wishes, unhappy squad players,
    /// offers, a letter, balls and nets. Only collects what the club's systems know already and does it by their own rules.
    /// </summary>
    public static class ClubTasks
    {
        static readonly StaffJob[] RoomJobs = { StaffJob.Reception, StaffJob.Cafe, StaffJob.Physio };

        public static List<ClubTask> List(ClubSimulation sim, FacilityState hall)
        {
            var list = new List<ClubTask>();
            if (sim == null || hall == null || sim.GameOver) return list;
            Shut(hall, list);
            Hiring(sim, hall, list);
            Wishes(sim, hall, list);
            Players(sim, list);
            Offers(sim, list);
            if (sim.Stories.Open != null)
                list.Add(new ClubTask { Kind = ClubTaskKind.Letter, Key = LetterKey(sim), Title = sim.Stories.OpenKind.Title, Detail = $"Answer until day {sim.Stories.Open.ExpiresDay}.", Action = "Read" });
            Supplies(hall, list);
            var urgent = list.FindAll(t => t.Urgent);
            urgent.AddRange(list.FindAll(t => !t.Urgent));
            return urgent;
        }

        // ---------------------------------------------------------------- What there is to do

        /// <summary>KI-218: something stands in a door and shuts rooms.</summary>
        static void Shut(FacilityState hall, List<ClubTask> list)
        {
            var shut = new List<Room>();
            if (!hall.ShutRooms(shut, out string problem)) return;
            list.Add(new ClubTask { Kind = ClubTaskKind.Room, Key = $"room:{hall.Id}:{shut[0].Id}", Id = shut[0].Id, Urgent = true, Title = hall.ShutTitle(shut), Detail = problem, Action = "Rooms" });
        }

        static void Hiring(ClubSimulation sim, FacilityState hall, List<ClubTask> list)
        {
            var club = sim.Club; var staff = club.Staff;
            int more = hall.WorkersShort;
            if (more > 0) Hire(StaffJob.Maintenance, $"Too few maintenance staff: {more} more needed.", hall.TableTrouble.level >= TableLevel.Broken);
            foreach (var job in RoomJobs)
            {
                if (staff.Count(hall.Id, job) > 0 || !hall.HasWorkingRoom(StaffSettings.RoomFor(job).Value)) continue;
                if (job == StaffJob.Physio && club.Players.Count == 0) continue;
                Hire(job, job == StaffJob.Reception ? "Nobody works at the reception." : job == StaffJob.Cafe ? "Nobody serves in the café." : "Nobody treats your players.", false);
            }
            if (staff.Count(hall.Id, StaffJob.Cleaner) == 0 && hall.Members + hall.LastDayVisitors > club.StaffSettings.visitsCleanedPerStar)
                Hire(StaffJob.Cleaner, "Nobody cleans the hall.", false);

            // The best applicant you can pay, else the cheapest.
            void Hire(StaffJob job, string why, bool urgent)
            {
                if (staff.Count(hall.Id, job) >= club.StaffJobRules(job).maxPerHall) return;
                StaffMember pick = null; string blocked = null;
                foreach (var c in staff.Candidates)
                {
                    if (c.Job != job) continue;
                    bool can = club.CanHireStaff(c, hall, sim.Ledger, out string reason);
                    if (pick != null && (can ? blocked == null && c.Stars <= pick.Stars : blocked == null || c.Wage >= pick.Wage)) continue;
                    pick = c; blocked = can ? null : reason;
                }
                if (pick == null) return;
                list.Add(new ClubTask
                {
                    Kind = ClubTaskKind.Hire, Key = $"hire:{hall.Id}:{job}", Id = pick.Id, Cost = club.StaffSigningFee(pick), Blocked = blocked, Urgent = urgent,
                    Title = why, Detail = $"{pick.Name} · {club.StaffJobRules(job).title} · {(pick.Stars == 1 ? "1 star" : pick.Stars + " stars")} · ${pick.Wage:N0}/day", Action = "Hire",
                });
            }
        }

        static void Wishes(ClubSimulation sim, FacilityState hall, List<ClubTask> list)
        {
            var shut = new List<Room>();
            hall.ShutRooms(shut, out _);
            var seen = new HashSet<string>();
            foreach (var m in sim.Club.Staff.All)
            {
                if (m.HallId != hall.Id || !seen.Add("job " + m.Job)) continue;
                foreach (var wish in StaffWishes.For(hall, m.Job))
                {
                    if (NeedsLevel(wish) || !seen.Add(wish)) continue; // nothing you can do about it here
                    if (wish.StartsWith("I've nowhere") && shut.Contains(RoomOf(hall, m.Job, wish))) continue; // KI-218: the room is there, only shut: it has its own line
                    var item = ItemOf(hall, wish);
                    string who = sim.Club.StaffJobRules(m.Job).title;
                    list.Add(new ClubTask
                    {
                        Item = item, Kind = ClubTaskKind.Wish, Key = WishKey(hall, m.Job, wish), Id = RoomOf(hall, m.Job, wish)?.Id ?? 0,
                        Title = wish, Detail = item == null ? who : $"{who} · In the shop under {ShopCatalog.TitleOf(ShopCatalog.GroupOf(item))}", Action = "Shop",
                    });
                    break; // one thing at a time from each job
                }
            }
        }

        /// <summary>KI-219: what to buy for a wish (null: a room, or nothing the shop sells).</summary>
        static EquipmentDefinition ItemOf(FacilityState hall, string wish) =>
            wish.StartsWith("A staff chair") ? hall.RoomRules?.FindItem("room.staffchair")
            : wish.StartsWith("An office table") ? hall.RoomRules?.FindItem(hall.Unlocked("room.worktable.paper") ? "room.worktable.paper" : "room.officedesk") : null;

        static bool NeedsLevel(string wish) => wish.Contains("This hall needs level");
        static string WishKey(FacilityState hall, StaffJob job, string wish) => $"wish:{hall.Id}:{job}:{wish}";

        /// <summary>The room the wish is about: the job's own, or the staff room (null: the hall has none).</summary>
        static Room RoomOf(FacilityState hall, StaffJob job, string wish)
        {
            var purpose = wish.StartsWith("A staff room") || wish.StartsWith("A staff kitchen") ? RoomType.StaffRoom : StaffSettings.RoomFor(job);
            Room any = null;
            if (purpose.HasValue)
                foreach (var l in hall.RoomLayouts)
                    foreach (var r in l.Rooms)
                    {
                        if (!r.HasPurpose || r.Purpose != purpose.Value) continue;
                        if (l.Status(r).Works) return r;
                        any = any ?? r;
                    }
            return any;
        }

        /// <summary>The room of a wish on the list (null: there is none yet).</summary>
        public static Room RoomFor(FacilityState hall, ClubTask t)
        {
            if (hall != null && t != null && t.Elsewhere && t.Id != 0)
                foreach (var l in hall.RoomLayouts)
                    foreach (var r in l.Rooms) if (r.Id == t.Id) return r;
            return null;
        }

        static void Players(ClubSimulation sim, List<ClubTask> list)
        {
            var club = sim.Club;
            foreach (var p in club.Players)
            {
                bool leaving = p.QuitDay >= 0;
                if (p.RetireDay >= 0 || !leaving && p.Morale >= club.Settings.career.low || !club.CanTalk(p, sim.Day, out _)) continue;
                list.Add(new ClubTask
                {
                    Kind = ClubTaskKind.Talk, Key = $"talk:{p.Id}", Id = p.Id, Urgent = leaving, Action = "Talk",
                    Title = leaving ? $"{p.Name} wants to leave on day {p.QuitDay}." : $"{p.Name} is unhappy.",
                    Detail = $"Mood {p.Morale:0}. A talk gives +{club.Settings.career.talkBoost:0}.",
                });
            }
        }

        static void Offers(ClubSimulation sim, List<ClubTask> list)
        {
            var club = sim.Club; int day = sim.Day;
            foreach (var o in club.Sponsors.Offers)
            {
                if (o.Quiet) continue; // BRAND-003: already answered, it only waits on the sponsor page
                bool can = club.Sponsors.CanSign(o, day, club.Reputation, out string reason);
                list.Add(new ClubTask
                {
                    Kind = ClubTaskKind.Sponsor, Key = $"sponsor:{o.Id}", Id = o.Id, Blocked = can ? null : reason,
                    Title = o.Renewal ? $"{o.Name} wants to stay your sponsor." : $"{o.Name} wants to be your sponsor.",
                    Detail = $"${club.Sponsors.PaidBy(o):N0}/day · {(o.IsTrainoro ? "no end" : $"{o.ContractDays} days")}" + (o.SigningBonus > 0 ? $" · +${o.SigningBonus:N0} now" : ""),
                    Action = "Sign", Decline = "No thanks",
                });
            }
            foreach (var o in sim.Transfers.Offers)
            {
                ClubPlayer p = null;
                foreach (var q in club.Players) if (q.Id == o.PlayerId) p = q;
                var buyer = sim.League.Rival(o.ClubId);
                if (p == null || buyer == null) continue;
                string blocked = null;
                if (!sim.Transfers.CanSell(p, day, out string reason)) blocked = reason;
                list.Add(new ClubTask
                {
                    Kind = ClubTaskKind.Transfer, Key = $"transfer:{o.Id}", Id = o.Id, Blocked = blocked, AskTwice = true,
                    Title = $"{buyer.Name} offers ${o.Amount:N0} for {p.Name}.",
                    Detail = $"{o.Amount * 100f / Math.Max(1, sim.Transfers.ValueOf(p)):0}% of value" + (sim.Transfers.UpsetsPlayer(o) ? " · wants to go" : ""),
                    Action = "Sell", Decline = "Refuse",
                });
            }
        }

        static void Supplies(FacilityState hall, List<ClubTask> list)
        {
            var m = hall.Upkeep;
            int nets = hall.TablesWithoutNet - hall.Nets;
            if (nets > 0)
                list.Add(new ClubTask
                {
                    Kind = ClubTaskKind.Supplies, Key = $"nets:{hall.Id}", Id = 1, Cost = nets * m.netPrice, Urgent = true, Action = "Order",
                    Title = nets == 1 ? "1 table has no net." : $"{nets} tables have no net.", Detail = "Nobody can play there.",
                });
            if (hall.Tables > 0 && hall.Balls < m.restockBelowBalls)
                list.Add(new ClubTask
                {
                    Kind = ClubTaskKind.Supplies, Key = $"balls:{hall.Id}", Cost = m.ballBoxPrice, Urgent = hall.OutOfBalls, Action = "Order",
                    Title = hall.OutOfBalls ? "There are no balls left." : $"Only {hall.Balls} balls left.", Detail = $"A box of {m.ballBox} balls.",
                });
        }

        // ---------------------------------------------------------------- Doing it

        /// <summary>
        /// Does the task (<paramref name="yes"/> false: says no to the offer) by the club's usual rules and counts it for the
        /// day's bonus. False: not possible, <paramref name="said"/> is why.
        /// </summary>
        public static bool Do(ClubSimulation sim, FacilityState hall, ClubTask t, bool yes, out string said, out float bonus)
        {
            said = null; bonus = 0f;
            if (sim == null || hall == null || t == null || t.Elsewhere) return false;
            // The list may be a moment old: only what is still on it.
            var now = List(sim, hall).Find(x => x.Key == t.Key);
            if (now == null || now.Id != t.Id) { said = "That is settled already."; return false; }
            if (!yes)
            {
                if (t.Kind == ClubTaskKind.Sponsor) sim.DeclineSponsor(t.Id);
                else if (t.Kind == ClubTaskKind.Transfer) sim.Transfers.Refuse(t.Id);
                else return false;
                said = "You said no.";
            }
            else
            {
                string why = null; bool ok;
                switch (t.Kind)
                {
                    case ClubTaskKind.Hire:
                        string name = sim.Club.Staff.FindCandidate(t.Id)?.Name;
                        ok = sim.TryHireStaff(t.Id, hall, out why);
                        said = $"{name} starts today.";
                        break;
                    case ClubTaskKind.Talk:
                        ok = sim.TryTalkToPlayer(t.Id, out why);
                        said = "You had a good talk.";
                        break;
                    case ClubTaskKind.Sponsor: ok = sim.TrySignSponsor(t.Id, out why); said = "The contract is signed."; break;
                    case ClubTaskKind.Transfer: ok = sim.Transfers.TryAccept(t.Id, sim.Day, out why); said = "The transfer is done."; break;
                    default:
                        bool nets = t.Id == 1;
                        ok = true;
                        for (int i = nets ? hall.TablesWithoutNet - hall.Nets : 1; i > 0 && ok; i--) ok = hall.TryBuySupplies(nets, sim.Ledger, out why);
                        said = "Ordered: it is here already.";
                        break;
                }
                if (!ok) { said = why; return false; }
            }
            bonus = sim.Club.Desk.Finish(t.Key, sim.Day, hall);
            return true;
        }

        // ---------------------------------------------------------------- Done elsewhere (the shop, the letter)

        static string LetterKey(ClubSimulation sim) => $"letter:{sim.Stories.Open.Id}:{sim.Stories.Open.ExpiresDay}";

        /// <summary>Whether a task opened from the computer is done meanwhile.</summary>
        public static bool DoneElsewhere(ClubSimulation sim, FacilityState hall, string key)
        {
            if (key.StartsWith("letter:")) return sim.Stories.Open == null || LetterKey(sim) != key;
            var p = key.Split(new[] { ':' }, 4);
            if (p.Length < 4 || p[0] != "wish" || p[1] != hall.Id || !Enum.TryParse(p[2], out StaffJob job)) return false;
            if (sim.Club.Staff.Count(hall.Id, job) == 0) return false;
            foreach (var w in StaffWishes.For(hall, job)) if (w == p[3] || w.StartsWith("I've nowhere")) return false; // a room taken away fulfils nothing
            return true;
        }
    }

    /// <summary>
    /// HR-001: the day's bonus for work at the computer: every finished task lifts the hall's mood a little through
    /// <see cref="FacilityState.AddManagerBoost"/>, a few a day. The same piece of work counts once a day. Plain C#, saved.
    /// </summary>
    public sealed class DeskWork
    {
        readonly List<string> _done = new List<string>();
        readonly List<string> _open = new List<string>();
        int _day = -1;

        /// <summary>Tasks finished on this day.</summary>
        public int DoneOn(int day) => day == _day ? _done.Count : 0;

        /// <summary>A finished task; returns the happiness it gave (0: counted already, the day's bonus or the boost is full).</summary>
        public float Finish(string key, int day, FacilityState hall)
        {
            if (day != _day) { _day = day; _done.Clear(); }
            if (_done.Contains(key)) return 0f;
            _done.Add(key);
            var rules = hall.HappinessRules;
            float before = rules.managerDeskHappiness * (_done.Count - 1);
            float points = Math.Min(rules.managerDeskHappiness, rules.managerDeskMaxPerDay - before);
            if (points <= 0f) return 0f;
            float had = hall.ManagerBoost;
            return hall.AddManagerBoost(points) - had;
        }

        /// <summary>You went to do this one elsewhere (not saved: after loading it simply counts for nothing).</summary>
        public void Opened(string key) { if (!_open.Contains(key)) _open.Add(key); }
        public bool Waiting => _open.Count > 0;

        /// <summary>One that is done by now; false when there is none.</summary>
        public bool FinishOpened(ClubSimulation sim, FacilityState hall, out float bonus)
        {
            bonus = 0f;
            for (int i = 0; i < _open.Count; i++)
            {
                if (!ClubTasks.DoneElsewhere(sim, hall, _open[i])) continue;
                bonus = Finish(_open[i], sim.Day, hall);
                _open.RemoveAt(i);
                return true;
            }
            return false;
        }

        internal int SavedDay => _day;
        internal string[] SavedDone => _done.ToArray();
        internal void Restore(int day, string[] done)
        {
            _done.Clear(); _open.Clear();
            _day = done != null && done.Length > 0 ? day : -1;
            if (_day >= 0) _done.AddRange(done);
        }
    }
}
