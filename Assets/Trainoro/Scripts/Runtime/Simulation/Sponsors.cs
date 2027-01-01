using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>DR-035: what a sponsor buys. Higher categories pay more and are shown more (shirt, banners, boards).</summary>
    public enum SponsorCategory { Supporter = 0, Partner = 1, Premium = 2, Title = 3 }

    /// <summary>Sponsor market rules (DR-035, user answers 2026-12-02). Lives on <see cref="ClubSettings"/>.</summary>
    [Serializable]
    public class SponsorSettings
    {
        public string[] categoryNames = { "Supporter", "Partner", "Premium", "Title" };
        [Tooltip("Slots per club, by category (Supporter, Partner, Premium, Title).")]
        public int[] slots = { 4, 3, 2, 1 };
        [Tooltip("Share of the separator boards each sponsor of the category gets (Supporters share what is left).")]
        public float[] boardShare = { 0f, 0.05f, 0.2f, 0.4f };
        [Tooltip("Title sponsor pay per day by division (Local, Regional, National, International).")]
        public int[] titlePayByDivision = { 60, 160, 400, 900 };
        [Tooltip("Pay as a share of the title pay (Supporter, Partner, Premium, Title).")]
        public float[] categoryPayShare = { 0.1f, 0.25f, 0.5f, 1f };
        public int signingBonusDays = 5;
        public int contractDays = 120;
        [Tooltip("Days of warning before a sponsor moves to a better-performing club.")]
        public int warningDays = 14;
        [Tooltip("A met bonus target pays this many days of pay once.")]
        public int targetBonusDays = 10;
        [Tooltip("Exposure lead another club needs before a sponsor considers moving.")]
        public float moveThreshold = 20f;
        [Tooltip("New offers to the club per week at most.")]
        public int maxOffersPerWeek = 2;
        public int offerDays = 7;
        [Tooltip("Companies in the market per division level.")]
        public int companiesPerDivision = 9;

        [Tooltip("BRAND-001: share of the separator boards while Trainoro is the only sponsor (the rest stay plain).")]
        public float trainoroAloneShare = 1f / 3f;

        [Header("Fictional names (never real companies; the one exception is Trainoro, the maker's own app: DR-133)")]
        public string[] nameFirst =
        {
            "Riverside", "Harbor", "Northgate", "Maple", "Silverline", "Bluewater", "Oakridge", "Crestview", "Redwood",
            "Lakeside", "Sunfield", "Ironbridge", "Westbrook", "Greenhill", "Starling", "Brightwater", "Volt", "Summit",
        };
        public string[] nameSecond =
        {
            "Sports Shop", "Savings Bank", "Energy Drinks", "Table Tennis Gear", "Bakery", "Motors", "Insurance",
            "Fitness", "Pharmacy", "Electronics", "Logistics", "Coffee Roasters", "Dental Care", "Print Shop", "Telecom", "Water",
        };
    }

    public enum SponsorTargetKind { None = 0, Members = 1, SquadSkill = 2, Reputation = 3, LeagueWins = 4, TournamentWin = 5 }

    /// <summary>A company in the sponsor market. ClubId: −1 free, 0 = the player's club, &gt;0 a rival.</summary>
    public sealed class SponsorCompany
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public SponsorCategory Category { get; internal set; }
        /// <summary>Highest division whose rates the company can pay.</summary>
        public int MaxDivision { get; internal set; }
        public int ClubId { get; internal set; } = -1;
        public int ColorIndex { get; internal set; }
        public bool IsTrainoro => Name == SponsorBook.Trainoro;
    }

    /// <summary>One of our contracts, or an offer to us.</summary>
    public sealed class Sponsor
    {
        public int Id { get; internal set; }
        public int CompanyId { get; internal set; }
        public string Name { get; internal set; }
        public SponsorCategory Category { get; internal set; }
        public int Pay { get; internal set; }
        public int ContractDays { get; internal set; }
        public int SigningBonus { get; internal set; }
        public SponsorTargetKind TargetKind { get; internal set; }
        public int TargetValue { get; internal set; }
        public bool TargetDone { get; internal set; }
        public bool Renewal { get; internal set; }
        public int ExpiresDay { get; internal set; }
        public int SignedDay { get; internal set; }
        public int EndDay { get; internal set; }
        /// <summary>Day the sponsor leaves for <see cref="MovingToClubId"/> (−1 = no warning).</summary>
        public int LeaveDay { get; internal set; } = -1;
        public int MovingToClubId { get; internal set; } = -1;
        /// <summary>Why the offer came / why the sponsor wants to leave.</summary>
        public string Reason { get; internal set; }
        public int ColorIndex { get; internal set; }

        /// <summary>BRAND-003: an offer that stays on the page but doesn't ask any more.</summary>
        public bool Quiet { get; internal set; }

        public bool Warned => LeaveDay >= 0;
        public bool IsTrainoro => Name == SponsorBook.Trainoro;
        public int TargetBonus(SponsorSettings s) => Pay * Math.Max(0, s.targetBonusDays);
    }

    /// <summary>What sponsors see of the club today.</summary>
    public struct SponsorContext
    {
        public float reputation;
        public int members;
        public float bestSkill;
        public int leagueWins;
        public bool wonTournament;

        public float Value(SponsorTargetKind kind) =>
            kind == SponsorTargetKind.Members ? members : kind == SponsorTargetKind.SquadSkill ? bestSkill : kind == SponsorTargetKind.Reputation ? reputation
            : kind == SponsorTargetKind.LeagueWins ? leagueWins : kind == SponsorTargetKind.TournamentWin ? (wonTournament ? 1 : 0) : 0f;
    }

    /// <summary>
    /// DR-035 sponsor market. A fixed pool of fictional companies sponsors clubs in the league (us or rivals) in four
    /// categories. Every week each club's <see cref="Exposure"/> (division, table position, form, tournaments) is
    /// compared: companies make us offers only when our results beat their club's, and our sponsors warn and move to a
    /// clearly better rival. No random offers. Daily pay, bonus targets and renewals as before. Plain C#; owned by
    /// <see cref="Club"/>; the market runs only with the league (<see cref="MarketStep"/>).
    /// </summary>
    public sealed class SponsorBook
    {
        /// <summary>
        /// SPON-002 (DR-133), BRAND-003 (DR-137): the maker's own app, the only real company. It is the first to offer, after the
        /// first league match, with a Partner's pay, a place of its own and no end (<see cref="KeepTrainoro"/>). Never with a rival. Invented names always have two words.
        /// </summary>
        public const string Trainoro = "Trainoro";

        public SponsorSettings Settings { get; }
        public IReadOnlyList<Sponsor> Active => _active;
        public IReadOnlyList<Sponsor> Offers => _offers;
        public IReadOnlyList<SponsorCompany> Companies => _companies;

        public event Action<Sponsor, int> Signed;
        public event Action<Sponsor> Warned;
        public event Action<Sponsor> Recovered;
        /// <summary>A sponsor left us (moved to a rival or let its contract lapse).</summary>
        public event Action<Sponsor> Left;
        public event Action<Sponsor, bool> Ended;
        public event Action<Sponsor, int> TargetMet;
        /// <summary>A new offer arrived (with its reason).</summary>
        public event Action<Sponsor> Offered;

        readonly SimRandom _rng;
        readonly Func<int> _nextId;
        readonly List<Sponsor> _active = new List<Sponsor>();
        readonly List<Sponsor> _offers = new List<Sponsor>();
        readonly List<SponsorCompany> _companies = new List<SponsorCompany>();

        public SponsorBook(SponsorSettings settings, SimRandom rng, Func<int> nextId)
        {
            Settings = settings ?? new SponsorSettings();
            _rng = rng;
            _nextId = nextId;
        }

        // ---------------------------------------------------------------- Categories

        public string CategoryName(SponsorCategory c) => Settings.categoryNames[Mathf.Clamp((int)c, 0, Settings.categoryNames.Length - 1)];
        public int SlotsFor(SponsorCategory c) => Settings.slots[Mathf.Clamp((int)c, 0, Settings.slots.Length - 1)];
        public int TotalSlots { get { int n = 0; foreach (var s in Settings.slots) n += s; return n; } }
        public int Count(SponsorCategory c) { int n = 0; foreach (var s in _active) if (s.Category == c && !s.IsTrainoro) n++; return n; }
        /// <summary>The sponsors without Trainoro, which has a place of its own.</summary>
        public int OthersCount { get { int n = 0; foreach (var s in _active) if (!s.IsTrainoro) n++; return n; } }

        public bool AnyOtherOffer => _offers.Exists(o => !o.IsTrainoro);

        public int PayFor(SponsorCategory c, int division)
        {
            int title = Settings.titlePayByDivision[Mathf.Clamp(division, 0, Settings.titlePayByDivision.Length - 1)];
            return Mathf.Max(1, Mathf.RoundToInt(title * Settings.categoryPayShare[Mathf.Clamp((int)c, 0, Settings.categoryPayShare.Length - 1)]));
        }

        public int DailyIncome { get { int sum = 0; foreach (var s in _active) sum += PaidBy(s); return sum; } }
        /// <summary>REGION-001: a TV studio makes every sponsor pay more.</summary>
        public float PayFactor { get; internal set; } = 1f;
        public int PaidBy(Sponsor s) => Mathf.RoundToInt(s.Pay * Mathf.Max(0f, PayFactor));
        public SponsorCompany Company(int id) => _companies.Find(c => c.Id == id);
        public IEnumerable<SponsorCompany> SponsorsOf(int clubId) { foreach (var c in _companies) if (c.ClubId == clubId) yield return c; }

        int Taken(int clubId, SponsorCategory cat)
        {
            if (clubId == League.Us) return Count(cat);
            int n = 0; foreach (var c in _companies) if (c.ClubId == clubId && c.Category == cat) n++;
            return n;
        }

        bool HasSlot(int clubId, SponsorCategory cat) => Taken(clubId, cat) < SlotsFor(cat);

        // ---------------------------------------------------------------- Visibility (DR-035, user answer)

        /// <summary>
        /// Separator-board shares per active sponsor: Title 40 %, Premium 20 % each, Partner 5 % each, Supporters split the
        /// rest; normalised to 1 over the sponsors we actually have (Trainoro alone: only some of the boards).
        /// </summary>
        public List<(Sponsor sponsor, float share)> BoardShares()
        {
            var list = new List<(Sponsor, float)>();
            float fixedSum = 0f; int supporters = 0;
            foreach (var s in _active)
            {
                if (s.Category == SponsorCategory.Supporter) { supporters++; continue; }
                float f = Settings.boardShare[(int)s.Category];
                list.Add((s, f)); fixedSum += f;
            }
            float rest = Mathf.Max(0f, 1f - fixedSum);
            foreach (var s in _active) if (s.Category == SponsorCategory.Supporter) list.Add((s, supporters > 0 ? rest / supporters : 0f));
            float total = 0f; foreach (var e in list) total += e.Item2;
            if (total <= 0f) return list;
            if (list.Count == 1 && list[0].Item1.IsTrainoro) { list[0] = (list[0].Item1, Mathf.Clamp01(Settings.trainoroAloneShare)); return list; }
            for (int i = 0; i < list.Count; i++) list[i] = (list[i].Item1, list[i].Item2 / total);
            return list;
        }

        // ---------------------------------------------------------------- Market world

        /// <summary>Creates the company pool once and gives rivals sponsors (called when the league starts or changes division).</summary>
        public void EnsureMarket(League league)
        {
            if (!_companies.Exists(c => !c.IsTrainoro))
            {
                int levels = Settings.titlePayByDivision.Length;
                for (int div = 0; div < levels; div++)
                    for (int i = 0; i < Settings.companiesPerDivision; i++)
                    {
                        var cat = i == 0 || i == 1 ? SponsorCategory.Title : i < 4 ? SponsorCategory.Premium : i < 7 ? SponsorCategory.Partner : SponsorCategory.Supporter;
                        _companies.Add(new SponsorCompany { Id = _nextId(), Name = UniqueName(), Category = cat, MaxDivision = div, ColorIndex = _rng.Range(0, 8) });
                    }
            }
            // Rivals of the current division take free companies they can afford (best rivals first).
            var rivals = new List<RivalClub>(league.Rivals);
            rivals.Sort((a, b) => league.RivalStrength(b).CompareTo(league.RivalStrength(a)));
            foreach (var c in _companies)
            {
                if (c.IsTrainoro) continue;
                if (c.ClubId > 0 && !league.InOurDivision(c.ClubId)) c.ClubId = -1; // its club left the division
                if (c.ClubId != -1 || c.MaxDivision < league.Division) continue;
                foreach (var r in rivals)
                    if (HasSlot(r.Id, c.Category) && _rng.NextFloat() < 0.7f) { c.ClubId = r.Id; break; }
            }
        }

        string UniqueName()
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                string name = $"{_rng.Pick(Settings.nameFirst)} {_rng.Pick(Settings.nameSecond)}";
                if (_companies.Find(x => x.Name == name) == null && _active.Find(x => x.Name == name) == null) return name;
            }
            return $"{Settings.nameFirst[0]} {Settings.nameSecond[0]} {_nextId()}";
        }

        /// <summary>
        /// How attractive a club is to sponsors this week: division, table position, recent form and tournament results
        /// (ours also counts reputation a little).
        /// </summary>
        public static float Exposure(int clubId, League league, float ourReputation)
        {
            if (league == null || !league.Started) return clubId == League.Us ? ourReputation * 0.5f : 0f;
            // Points (not table position: before the first match everyone ties), recent form, tournaments.
            int points = league.Row(clubId)?.Points ?? 0;
            int form = 0;
            if (clubId == League.Us) foreach (int f in league.OurForm) form += f;
            else { var r = league.Rival(clubId); if (r != null) foreach (int f in r.Form) form += f; }
            // Recent form weighs most: a losing streak costs sponsors within weeks (user, 2026-12-02).
            float e = league.Division * 25f + points * 1f + form * 6f;
            if (clubId == League.Us) e += league.SeasonTournamentPoints * 5f + ourReputation * 0.1f;
            return e;
        }

        /// <summary>
        /// Weekly market (with the league): our sponsors compare us with the best rival that has room, offers to us come
        /// from companies whose club does clearly worse (or from free companies), rival sponsors drift to better rivals.
        /// </summary>
        public void MarketStep(int day, League league, float ourReputation)
        {
            if (league == null || !league.Started) return;
            EnsureMarket(league);
            if ((league.Row(League.Us)?.Played ?? 0) == 0) return; // no results yet: nothing to judge (no random offers)
            float ours = Exposure(League.Us, league, ourReputation);
            _offers.RemoveAll(o => o.ExpiresDay < day);

            // 1. Our sponsors: warn when a rival with room clearly outperforms us; lift the warning when we catch up.
            foreach (var s in _active)
            {
                if (s.IsTrainoro) continue; // stays with the club
                int best = BestOtherClub(league, s.Category, Company(s.CompanyId)?.MaxDivision ?? 99, League.Us, out float bestExp, ourReputation, needSlot: false);
                bool endingSoon = s.EndDay - day <= 7;
                if (!s.Warned && best > 0 && endingSoon && bestExp > ours)
                {
                    // Contract ends this week and a rival does better: the sponsor goes there instead of renewing.
                    s.LeaveDay = s.EndDay;
                    s.MovingToClubId = best;
                    s.Reason = $"contract ends; {league.Rival(best)?.Name} is doing better ({Describe(best, league)} vs {Describe(League.Us, league)})";
                    Warned?.Invoke(s);
                }
                else if (!s.Warned && best > 0 && bestExp - ours > Settings.moveThreshold)
                {
                    s.LeaveDay = day + Math.Max(0, Settings.warningDays);
                    s.MovingToClubId = best;
                    s.Reason = $"{league.Rival(best)?.Name} is doing better ({Describe(best, league)} vs {Describe(League.Us, league)})";
                    Warned?.Invoke(s);
                }
                else if (s.Warned && (bestExp - ours) < Settings.moveThreshold * 0.5f)
                {
                    s.LeaveDay = -1; s.MovingToClubId = -1; s.Reason = null;
                    Recovered?.Invoke(s);
                }
            }

            // 2. Offers to us: companies we can afford with a category slot free, whose club does clearly worse.
            // At most a couple a week, best categories first, never more pending than free slots.
            int made = 0;
            var candidates = new List<SponsorCompany>(_companies);
            candidates.Sort((a, b) => b.Category.CompareTo(a.Category));
            foreach (var c in candidates)
            {
                if (made >= Settings.maxOffersPerWeek) break;
                if (c.IsTrainoro || c.ClubId == League.Us || c.MaxDivision < league.Division) continue;
                int pending = 0; foreach (var po in _offers) if (po.Category == c.Category && !po.IsTrainoro) pending++;
                if (Count(c.Category) + pending >= SlotsFor(c.Category) || _offers.Exists(o => o.CompanyId == c.Id)) continue;
                float theirs = c.ClubId > 0 ? Exposure(c.ClubId, league, ourReputation) : float.NegativeInfinity;
                bool better = c.ClubId <= 0 ? ours > 0f && league.Row(League.Us).Played > 0 : ours - theirs > Settings.moveThreshold;
                if (!better || _rng.NextFloat() > 0.5f) continue; // not every company moves in the same week
                var o = NewContract(c, league.Division, day);
                o.ExpiresDay = day + Math.Max(1, Settings.offerDays);
                o.Reason = c.ClubId > 0 ? $"Leaving {league.Rival(c.ClubId)?.Name}: impressed by {Describe(League.Us, league)}"
                                        : $"Impressed by {Describe(League.Us, league)}";
                _offers.Add(o);
                made++;
                Offered?.Invoke(o);
            }

            // 3. Rival-to-rival drift keeps the world moving (a sponsor follows the better team, rarely).
            foreach (var c in _companies)
            {
                if (c.ClubId <= 0 || _rng.NextFloat() > 0.15f) continue;
                int best = BestOtherClub(league, c.Category, c.MaxDivision, c.ClubId, out float bestExp, ourReputation);
                if (best > 0 && bestExp - Exposure(c.ClubId, league, ourReputation) > Settings.moveThreshold) c.ClubId = best;
            }
        }

        /// <summary>
        /// BRAND-003 (DR-137): every day of the league. After the first league match Trainoro offers to support the club (also in clubs
        /// from before); the offer waits until it is signed. Keeps the pay of the offer or the contract at our division's Partner rate.
        /// Uses no luck, so the market goes on as it would without it.
        /// </summary>
        public void KeepTrainoro(int day, League league)
        {
            if (league == null || !league.Started) return;
            var s = _active.Find(x => x.IsTrainoro);
            if (s != null) _offers.RemoveAll(o => o.IsTrainoro);
            else if ((s = _offers.Find(o => o.IsTrainoro)) == null && league.Season <= 1 && league.RoundsPlayed == 0) return;
            var c = _companies.Find(x => x.IsTrainoro);
            if (c == null) _companies.Add(c = new SponsorCompany { Id = _nextId(), Name = Trainoro });
            c.Category = SponsorCategory.Partner;
            c.MaxDivision = Settings.titlePayByDivision.Length - 1;
            bool signed = s != null && _active.Contains(s), isNew = s == null || (!signed && s.ExpiresDay != NoEnd); // an old offer ran out after some days
            if (!signed) c.ClubId = -1; else c.ClubId = League.Us;
            if (s == null) _offers.Insert(0, s = new Sponsor { Id = _nextId(), Name = Trainoro });
            s.CompanyId = c.Id;
            s.Category = SponsorCategory.Partner;
            s.Pay = PayFor(SponsorCategory.Partner, league.Division);
            s.TargetKind = SponsorTargetKind.None; s.TargetDone = true;
            s.LeaveDay = -1; s.MovingToClubId = -1;
            s.ContractDays = Math.Max(1, Settings.contractDays);
            s.ExpiresDay = s.EndDay = NoEnd;
            if (signed) { s.Reason = null; return; }
            if (isNew || s.SigningBonus > 0) s.SigningBonus = s.Pay * Math.Max(0, Settings.signingBonusDays); // 0: it was paid before
            s.Reason = "Wants to support new talents and clubs of the region";
            if (isNew) { s.Quiet = false; Offered?.Invoke(s); }
        }

        /// <summary>Trainoro's offer that the player hasn't answered yet (null: none, signed, or "No thanks").</summary>
        public Sponsor TrainoroAsks => _offers.Find(o => o.IsTrainoro && !o.Quiet);

        // ---------------------------------------------------------------- Leaving (BRAND-003)

        /// <summary>A contract can be ended at any time; the signing bonus goes back to the sponsor.</summary>
        public bool CanLeave(Sponsor s, Ledger ledger, out string reason)
        {
            reason = s == null || !_active.Contains(s) ? "No such contract" : s.SigningBonus > 0 && !ledger.CanAfford(s.SigningBonus) ? $"You need ${s.SigningBonus:N0} to pay back the signing bonus" : null;
            return reason == null;
        }

        public bool TryLeave(int id, Ledger ledger, out string reason)
        {
            var s = _active.Find(x => x.Id == id);
            if (!CanLeave(s, ledger, out reason)) return false;
            if (s.SigningBonus > 0) ledger.TrySpend(s.SigningBonus, $"Left sponsor {s.Name}", FinanceCategory.Sponsors);
            _active.Remove(s);
            var company = Company(s.CompanyId);
            if (company != null) company.ClubId = -1;
            if (s.IsTrainoro) // it can be signed again at any time, without a second bonus and without asking
            {
                s.Id = _nextId(); s.SigningBonus = 0; s.Quiet = true; s.Reason = "You can come back at any time";
                _offers.Insert(0, s);
            }
            return true;
        }

        const int NoEnd = 9999999;

        // ---------------------------------------------------------------- Shirts (BRAND-001)

        /// <summary>Places of a shirt: 0 chest, 1 front below it, 2 back above, 3 back below.</summary>
        public const int ShirtPlaces = 4;

        /// <summary>
        /// Who is printed where on a club's shirts (null = the place stays empty). Ours: the Title sponsor on the chest, until
        /// there is one Trainoro, which is always on the back as well; then the others, best pay first. A club in our
        /// division shows the companies that sponsor it; the market knows none in the other divisions, so those clubs
        /// get invented names that belong to their number, always the same.
        /// </summary>
        public string[] ShirtNames(int clubId, League league)
        {
            var places = new string[ShirtPlaces];
            if (clubId == League.Us)
            {
                var others = _active.FindAll(s => !s.IsTrainoro);
                others.Sort((x, y) => x.Category != y.Category && (x.Category == SponsorCategory.Title || y.Category == SponsorCategory.Title) ? y.Category.CompareTo(x.Category)
                                    : x.Pay != y.Pay ? y.Pay.CompareTo(x.Pay) : x.SignedDay != y.SignedDay ? x.SignedDay.CompareTo(y.SignedDay) : x.Id.CompareTo(y.Id));
                bool own = _active.Exists(s => s.IsTrainoro);
                int next = 0;
                string Next() => next < others.Count ? others[next++].Name : null;
                places[0] = own && (others.Count == 0 || others[0].Category != SponsorCategory.Title) ? Trainoro : Next();
                if (own) places[2] = Trainoro;
                places[1] = Next();
                if (!own) places[2] = Next();
                places[3] = Next();
                return places;
            }
            var names = new List<string>();
            if (league == null || league.InOurDivision(clubId))
            {
                var theirs = new List<SponsorCompany>(SponsorsOf(clubId));
                theirs.Sort((x, y) => x.Category != y.Category ? y.Category.CompareTo(x.Category) : x.Id.CompareTo(y.Id));
                foreach (var c in theirs) names.Add(c.Name);
            }
            else
            {
                var luck = new SimRandom((uint)(clubId * 7919 + 104729));
                for (int want = 1 + Mathf.Clamp(league.DivisionOf(clubId), 0, 3), i = 0; i < 40 && names.Count < want; i++)
                {
                    string name = $"{luck.Pick(Settings.nameFirst)} {luck.Pick(Settings.nameSecond)}";
                    if (!names.Contains(name) && !_companies.Exists(c => c.Name == name)) names.Add(name);
                }
            }
            int[] order = { 0, 2, 1, 3 }; // the two big places first
            for (int i = 0; i < names.Count && i < order.Length; i++) places[order[i]] = names[i];
            return places;
        }

        /// <summary>The rival (not <paramref name="except"/>, not us) with a free slot of the category and the best exposure.</summary>
        int BestOtherClub(League league, SponsorCategory cat, int maxDivision, int except, out float bestExp, float ourReputation, bool needSlot = true)
        {
            int best = -1; bestExp = float.NegativeInfinity;
            if (league.Division > maxDivision) return -1;
            foreach (var r in league.Rivals)
            {
                if (r.Id == except || (needSlot && !HasSlot(r.Id, cat))) continue;
                float e = Exposure(r.Id, league, ourReputation);
                if (e > bestExp) { bestExp = e; best = r.Id; }
            }
            return best;
        }

        static string Describe(int clubId, League league)
        {
            int wins = 0, played = 0;
            var form = clubId == League.Us ? league.OurForm : league.Rival(clubId)?.Form;
            if (form != null) foreach (int f in form) { played++; if (f > 0) wins++; }
            return $"{League.Ordinal(league.Position(clubId))} place, {wins} of the last {played} won";
        }

        Sponsor NewContract(SponsorCompany c, int division, int day)
        {
            int pay = PayFor(c.Category, division);
            var s = new Sponsor
            {
                Id = _nextId(), CompanyId = c.Id, Name = c.Name, Category = c.Category, Pay = pay, ContractDays = Math.Max(1, Settings.contractDays),
                SigningBonus = pay * Math.Max(0, Settings.signingBonusDays), ColorIndex = c.ColorIndex,
            };
            // Results-based target: win most of the season's matches, or a tournament.
            if (_rng.NextFloat() < 0.6f) { s.TargetKind = SponsorTargetKind.LeagueWins; s.TargetValue = 8; }
            else { s.TargetKind = SponsorTargetKind.TournamentWin; s.TargetValue = 1; }
            return s;
        }

        // ---------------------------------------------------------------- Signing

        public bool CanSign(Sponsor offer, int day, float reputation, out string reason)
        {
            if (offer == null || !_offers.Contains(offer)) { reason = "Offer no longer available"; return false; }
            if (day > offer.ExpiresDay) { reason = "Offer expired"; return false; }
            if (!offer.IsTrainoro && !HasSlot(League.Us, offer.Category)) { reason = $"All {SlotsFor(offer.Category)} {CategoryName(offer.Category)} slot{(SlotsFor(offer.Category) == 1 ? "" : "s")} used"; return false; }
            reason = null;
            return true;
        }

        public bool TrySign(int offerId, int day, float reputation, Ledger ledger, out string reason)
        {
            var o = _offers.Find(x => x.Id == offerId);
            if (!CanSign(o, day, reputation, out reason)) return false;
            _offers.Remove(o);
            o.SignedDay = day;
            o.EndDay = o.IsTrainoro ? NoEnd : day + o.ContractDays;
            o.Quiet = false;
            o.LeaveDay = -1; o.MovingToClubId = -1; o.Reason = null;
            o.TargetDone = o.TargetKind == SponsorTargetKind.None;
            _active.Add(o);
            var company = Company(o.CompanyId);
            if (company != null) company.ClubId = League.Us; // taken from its old club (a rival loses it)
            if (o.SigningBonus > 0) ledger.Add(o.SigningBonus, $"Signed sponsor {o.Name}", FinanceCategory.Sponsors);
            Signed?.Invoke(o, o.SigningBonus);
            return true;
        }

        /// <summary>"No thanks". Trainoro's offer stays on the page, but doesn't ask any more.</summary>
        public bool Decline(int offerId)
        {
            var o = _offers.Find(x => x.Id == offerId);
            if (o == null) return false;
            if (o.IsTrainoro) o.Quiet = true; else _offers.Remove(o);
            return true;
        }

        // ---------------------------------------------------------------- Daily

        /// <summary>Daily pay, bonus targets, moving after a warning, contract ends (renewal offer if still attractive).</summary>
        public void AdvanceDay(int day, Ledger ledger, SponsorContext club)
        {
            _offers.RemoveAll(o => o.ExpiresDay < day); // KI-158: also at the season break, when the market stands still
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var s = _active[i];
                ledger.Add(PaidBy(s), $"Sponsor {s.Name}", FinanceCategory.Sponsors);

                if (!s.TargetDone && s.TargetKind != SponsorTargetKind.None && club.Value(s.TargetKind) >= s.TargetValue)
                {
                    s.TargetDone = true;
                    int bonus = s.TargetBonus(Settings);
                    if (bonus > 0) ledger.Add(bonus, $"Sponsor bonus {s.Name}", FinanceCategory.Sponsors);
                    TargetMet?.Invoke(s, bonus);
                }

                var company = Company(s.CompanyId);
                if (s.IsTrainoro) continue; // no end
                if (s.Warned && day >= s.LeaveDay)
                {
                    _active.RemoveAt(i);
                    if (company != null)
                    {
                        // A better rival makes room: its weakest sponsor of that category is released (a real transfer).
                        if (s.MovingToClubId > 0 && !HasSlot(s.MovingToClubId, s.Category))
                            foreach (var other in _companies)
                                if (other.ClubId == s.MovingToClubId && other.Category == s.Category) { other.ClubId = -1; break; }
                        company.ClubId = s.MovingToClubId;
                    }
                    Left?.Invoke(s);
                    continue;
                }
                if (day >= s.EndDay)
                {
                    _active.RemoveAt(i);
                    if (company != null) company.ClubId = -1;
                    bool renew = company != null && !s.Warned;
                    if (renew)
                    {
                        var o = NewContract(company, Math.Max(0, company.MaxDivision >= 0 ? DivisionOf(s) : 0), day);
                        o.Pay = s.Pay; o.SigningBonus = 0; o.Renewal = true;
                        o.ExpiresDay = day + Math.Max(1, Settings.offerDays);
                        o.Reason = "Wants to renew";
                        _offers.Add(o);
                    }
                    Ended?.Invoke(s, renew);
                }
            }
        }

        int DivisionOf(Sponsor s)
        {
            for (int d = Settings.titlePayByDivision.Length - 1; d >= 0; d--) if (s.Pay >= PayFor(s.Category, d)) return d;
            return 0;
        }

        // ---------------------------------------------------------------- Save

        internal void Save(List<SponsorSaveData> active, List<SponsorSaveData> offers, List<CompanySaveData> companies)
        {
            foreach (var s in _active) active.Add(ToData(s));
            foreach (var s in _offers) offers.Add(ToData(s));
            foreach (var c in _companies) companies.Add(new CompanySaveData { id = c.Id, name = c.Name, category = (int)c.Category, maxDivision = c.MaxDivision, clubId = c.ClubId, color = c.ColorIndex });
        }

        internal void Restore(List<SponsorSaveData> active, List<SponsorSaveData> offers, List<CompanySaveData> companies, Action<int> trackId)
        {
            _active.Clear(); _offers.Clear(); _companies.Clear();
            if (companies != null)
                foreach (var c in companies)
                    if (c != null) { _companies.Add(new SponsorCompany { Id = c.id, Name = c.name, Category = (SponsorCategory)Mathf.Clamp(c.category, 0, 3), MaxDivision = c.maxDivision, ClubId = c.clubId, ColorIndex = c.color }); trackId(c.id); }
            if (active != null) foreach (var d in active) if (d != null) { _active.Add(FromData(d)); trackId(d.id); }
            // Offers only from the market (DR-035): pre-v10 random offers have no company and are dropped.
            if (offers != null) foreach (var d in offers) if (d != null && d.companyId > 0 && Company(d.companyId) != null) { _offers.Add(FromData(d)); trackId(d.id); }
            // Pre-v10 contracts (SPON-001 tiers, no company): become companies of the matching category, owned by us.
            foreach (var s in _active)
            {
                if (s.CompanyId > 0 && Company(s.CompanyId) != null) continue;
                var c = new SponsorCompany { Id = _nextId(), Name = s.Name, Category = s.Category, MaxDivision = 3, ClubId = League.Us, ColorIndex = s.ColorIndex };
                _companies.Add(c);
                s.CompanyId = c.Id;
            }
        }

        static SponsorSaveData ToData(Sponsor s) => new SponsorSaveData
        {
            id = s.Id, companyId = s.CompanyId, name = s.Name, category = (int)s.Category, tier = -1, pay = s.Pay, contractDays = s.ContractDays,
            signingBonus = s.SigningBonus, targetKind = (int)s.TargetKind, targetValue = s.TargetValue, targetDone = s.TargetDone,
            renewal = s.Renewal, quiet = s.Quiet, expiresDay = s.ExpiresDay, signedDay = s.SignedDay, endDay = s.EndDay, leaveDay = s.LeaveDay,
            movingTo = s.MovingToClubId, reason = s.Reason, color = s.ColorIndex,
        };

        static Sponsor FromData(SponsorSaveData d)
        {
            // v8–v9 saves stored a tier (0 Local … 3 International) instead of a category: map it by pay level.
            var cat = d.category >= 0 ? (SponsorCategory)Mathf.Clamp(d.category, 0, 3)
                    : d.tier >= 3 ? SponsorCategory.Title : d.tier == 2 ? SponsorCategory.Premium : d.tier == 1 ? SponsorCategory.Partner : SponsorCategory.Supporter;
            return new Sponsor
            {
                Id = d.id, CompanyId = d.companyId, Name = string.IsNullOrEmpty(d.name) ? "Sponsor" : d.name, Category = cat, Pay = Math.Max(0, d.pay),
                ContractDays = Math.Max(1, d.contractDays), SigningBonus = Math.Max(0, d.signingBonus),
                TargetKind = (SponsorTargetKind)Mathf.Clamp(d.targetKind, 0, 5), TargetValue = d.targetValue, TargetDone = d.targetDone,
                Renewal = d.renewal, Quiet = d.quiet, ExpiresDay = d.expiresDay, SignedDay = d.signedDay, EndDay = d.endDay, LeaveDay = d.leaveDay,
                MovingToClubId = d.movingTo, Reason = d.reason, ColorIndex = d.color,
            };
        }
    }
}
