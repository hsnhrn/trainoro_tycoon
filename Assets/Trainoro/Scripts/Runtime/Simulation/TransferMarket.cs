using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>REGION-001: tunable transfer rules.</summary>
    [Serializable]
    public class TransferSettings
    {
        [Tooltip("The mid-season window opens after this many days of the season.")]
        public int midSeasonDay = 49;
        public int windowDays = 14;
        [Tooltip("Days of the season-break window that fall in the new season.")]
        public int breakDaysAfter = 7;
        [Tooltip("A player who joined less than this many days ago can't be sold.")]
        public int resaleDays = 30;
        [Tooltip("A player moved over from a club you bought can't be sold for this many days.")]
        public int ownClubLockDays = 210;
        [Tooltip("Chance a day that a listed player gets a bid.")]
        public float bidChance = 0.35f;
        [Tooltip("Chance a day that a bigger club asks about one of your best players.")]
        public float poachChance = 0.12f;
        public int offerDays = 5;
        [Tooltip("Morale an ambitious player loses when you refuse a bigger club.")]
        public float refusedMorale = 12f;
        public int maxClubPlayers = 8;
        public int freeAgents = 10;
        [Tooltip("Signing fee of a free agent as a share of the value.")]
        public float freeAgentFee = 0.35f;
    }

    /// <summary>A club's offer for one of our players.</summary>
    public sealed class TransferOffer
    {
        public int Id { get; internal set; }
        public int PlayerId { get; internal set; }
        /// <summary>The buying club's league id.</summary>
        public int ClubId { get; internal set; }
        public int Amount { get; internal set; }
        public int ExpiresDay { get; internal set; }
        /// <summary>They came by themselves: the player wasn't listed.</summary>
        public bool Unasked { get; internal set; }
        /// <summary>You already asked for more once.</summary>
        public bool Countered { get; internal set; }
    }

    /// <summary>
    /// REGION-001: the transfer market. Two windows a season; clubs of the region buy our players, sell us theirs and trade
    /// among themselves, always with real money and real players (nobody is made up for a deal or lost by it).
    /// </summary>
    public sealed class TransferMarket
    {
        readonly Club _club;
        readonly League _league;
        readonly Ledger _ledger;
        readonly List<TransferOffer> _offers = new List<TransferOffer>();
        readonly List<RivalPlayer> _free = new List<RivalPlayer>();
        readonly List<(int day, string text)> _news = new List<(int, string)>();
        readonly HashSet<int> _refusedUs = new HashSet<int>(); // players whose club turned our low offer down this window
        readonly Dictionary<int, int> _bought = new Dictionary<int, int>(); // club id → deals this window
        int _nextOffer = 1, _day;
        bool _wasOpen;

        public SimRandom Rng { get; }
        public TransferSettings Settings => _club.Settings.transfers ?? (_club.Settings.transfers = new TransferSettings());
        public IReadOnlyList<TransferOffer> Offers => _offers;
        public IReadOnlyList<RivalPlayer> FreeAgents => _free;
        /// <summary>Newest first.</summary>
        public IReadOnlyList<(int day, string text)> News => _news;

        public event Action Changed;
        /// <summary>A line for the player: window opened / closing, an offer came in.</summary>
        public event Action<string> Notice;

        internal TransferMarket(Club club, League league, Ledger ledger, uint seed)
        {
            _club = club; _league = league; _ledger = ledger;
            Rng = new SimRandom(seed);
        }

        // ---------------------------------------------------------------- Windows

        int Offset(int day) => day - _league.SeasonStartDay;
        int SeasonDays => _league.SeasonEndDay - _league.SeasonStartDay;
        int BreakStart => Math.Max(0, SeasonDays - Math.Max(0, Settings.windowDays - Settings.breakDaysAfter));

        /// <summary>Around the season break, and in the middle of the season.</summary>
        public bool IsOpen(int day)
        {
            if (!_league.Started) return false;
            int o = Offset(day);
            return o >= 0 && (o < Settings.breakDaysAfter && _league.Season > 1 || o >= Settings.midSeasonDay && o < Settings.midSeasonDay + Settings.windowDays || o >= BreakStart);
        }

        /// <summary>Days until the open window closes, or until the next one opens.</summary>
        public int DaysToChange(int day)
        {
            if (!_league.Started) return 0;
            int o = Offset(day);
            if (o < Settings.breakDaysAfter && _league.Season > 1) return Settings.breakDaysAfter - o;
            if (o < Settings.midSeasonDay) return Settings.midSeasonDay - o;
            if (o < Settings.midSeasonDay + Settings.windowDays) return Settings.midSeasonDay + Settings.windowDays - o;
            if (o < BreakStart) return BreakStart - o;
            return Math.Max(0, SeasonDays - o) + Settings.breakDaysAfter;
        }

        // ---------------------------------------------------------------- Value

        static readonly float[] ValueSkill = { 0f, 10f, 30f, 50f, 70f, 85f, 100f };
        static readonly float[] ValueLog = { 1.7f, 2.3f, 3.2f, 4.0f, 4.7f, 5.3f, 5.8f };

        /// <summary>What clubs pay for a grown player of this skill: 30 ≈ $1.6k, 50 ≈ $10k, 70 ≈ $50k, 85 ≈ $200k (ECO-002: a fifth of before, or trading beats running a club).</summary>
        public static float SkillValue(float skill)
        {
            skill = Mathf.Clamp(skill, 0f, 100f);
            for (int i = 1; i < ValueSkill.Length; i++)
                if (skill <= ValueSkill[i])
                    return Mathf.Pow(10f, Mathf.Lerp(ValueLog[i - 1], ValueLog[i], (skill - ValueSkill[i - 1]) / (ValueSkill[i] - ValueSkill[i - 1])));
            return Mathf.Pow(10f, ValueLog[ValueLog.Length - 1]);
        }

        /// <summary>Market value from skill, the room a young player still has, and age. A contract about to end costs a little.</summary>
        public static int Value(float skill, int potential, int age, int contractDaysLeft = 90)
        {
            float room = Mathf.Max(0f, potential - skill);
            float hope = age <= 17 ? 0.35f : age <= 20 ? 0.3f : age <= 23 ? 0.2f : age <= 26 ? 0.1f : 0f;
            float old = age <= 28 ? 1f : Mathf.Max(0.12f, 1f - 0.14f * (age - 28));
            float v = SkillValue(skill + room * hope) * old * Mathf.Lerp(0.85f, 1f, contractDaysLeft / 45f);
            float step = v >= 100000f ? 5000f : v >= 10000f ? 500f : 50f;
            return Mathf.Max(50, Mathf.RoundToInt(v / step) * (int)step);
        }

        public int ValueOf(ClubPlayer p) => Value(p.Skill, p.Potential, p.Age, Math.Max(0, p.ContractEndDay - _day));
        public static int ValueOf(RivalPlayer p) => Value(p.Skill, p.Potential, p.Age);

        // ---------------------------------------------------------------- Selling

        public bool CanSell(ClubPlayer p, int day, out string reason)
        {
            if (p == null) { reason = "Unknown player"; return false; }
            if (p.RetireDay >= 0) { reason = "Retiring soon"; return false; }
            if (day < p.LockedUntilDay) { reason = $"Came from your own club: can be sold from day {p.LockedUntilDay}"; return false; }
            int wait = p.SignedDay + Settings.resaleDays - day;
            if (p.SignedDay > 0 && wait > 0) { reason = $"Joined lately: can be sold in {wait} day{(wait == 1 ? "" : "s")}"; return false; }
            reason = null;
            return true;
        }

        /// <summary>Puts a player on the list with our price (0 takes them off). Bids come while a window is open.</summary>
        public bool TryList(int playerId, int price, int day, out string reason)
        {
            var p = Ours(playerId);
            if (price > 0 && !CanSell(p, day, out reason)) return false;
            if (p == null) { reason = "Unknown player"; return false; }
            if (price > 0 && p.AskPrice <= 0) p.Morale = Mathf.Clamp(p.Morale - 4f, 0f, 100f);
            p.AskPrice = Math.Max(0, price);
            reason = null;
            Raise();
            return true;
        }

        public bool TryAccept(int offerId, int day, out string reason)
        {
            var o = _offers.Find(x => x.Id == offerId);
            var p = o == null ? null : Ours(o.PlayerId);
            var buyer = o == null ? null : _league.Rival(o.ClubId);
            if (p == null || buyer == null) { reason = "The offer is gone"; return false; }
            if (!IsOpen(day)) { reason = "The transfer window is closed"; return false; }
            if (!CanSell(p, day, out reason)) return false;
            if (buyer.Money < o.Amount) { _offers.Remove(o); reason = $"{buyer.Name} spent its money"; Raise(); return false; }
            buyer.Money -= o.Amount;
            _ledger.Add(o.Amount, $"Sold {p.Name} to {buyer.Name}", FinanceCategory.Transfers);
            _club.RemovePlayer(p);
            Join(buyer, new RivalPlayer { Id = _league.NewId(), Name = p.Name, Skill = p.Skill, Potential = p.Potential, Age = p.Age, BirthDay = p.BirthDay });
            _offers.RemoveAll(x => x.PlayerId == p.Id);
            CountDeal(buyer);
            Tell(day, $"{p.Name} ({p.Skill:0}) moves from {_club.Name} to {buyer.Name} for ${o.Amount:N0}");
            reason = null;
            Raise();
            return true;
        }

        /// <summary>Refusing a bigger club upsets an ambitious player.</summary>
        public void Refuse(int offerId)
        {
            var o = _offers.Find(x => x.Id == offerId);
            if (o == null) return;
            _offers.Remove(o);
            var p = Ours(o.PlayerId);
            var buyer = _league.Rival(o.ClubId);
            if (p != null && buyer != null && o.Unasked && Ambitious(p) && buyer.Division > _league.Division)
                p.Morale = Mathf.Clamp(p.Morale - Settings.refusedMorale, 0f, 100f);
            Raise();
        }

        static bool Ambitious(ClubPlayer p) => p.Age <= 27;
        /// <summary>Would refusing this offer upset the player?</summary>
        public bool UpsetsPlayer(TransferOffer o)
        {
            var p = Ours(o.PlayerId); var c = _league.Rival(o.ClubId);
            return p != null && c != null && o.Unasked && Ambitious(p) && c.Division > _league.Division;
        }

        /// <summary>Asks for 15 % more, once: they pay, stay with their offer, or walk away.</summary>
        public bool TryAskMore(int offerId, out string answer)
        {
            var o = _offers.Find(x => x.Id == offerId);
            var p = o == null ? null : Ours(o.PlayerId);
            var c = o == null ? null : _league.Rival(o.ClubId);
            if (p == null || c == null || o.Countered) { answer = "They won't talk about the price again"; return false; }
            o.Countered = true;
            int more = Round(o.Amount * 1.15f);
            float r = Rng.NextFloat(), yes = Mathf.Clamp01(0.75f - 1.1f * (more / (float)Math.Max(1, ValueOf(p)) - 1f));
            bool ok = more <= c.Money && r < yes;
            if (ok) { o.Amount = more; answer = $"{c.Name} agrees: ${more:N0}"; }
            else if (r > 0.75f) { _offers.Remove(o); answer = $"{c.Name} walks away"; }
            else answer = $"{c.Name} stays with ${o.Amount:N0}";
            Raise();
            return ok;
        }

        // ---------------------------------------------------------------- Buying

        /// <summary>What a club asks for a player: its value, more for its stars.</summary>
        public int AskingPrice(RivalClub c, RivalPlayer p)
        {
            if (c.OwnedByUs) return 0;
            int rank = Rank(c, p);
            return Round(ValueOf(p) * (rank < 3 ? 1.35f - 0.05f * rank : 1.05f));
        }

        /// <summary>The wage the player wants, and whether they'd come at all (division, reputation, chance to play).</summary>
        public bool Interested(RivalPlayer p, RivalClub from, out int wage, out string reason)
        {
            wage = _club.MarketWage(p.Skill);
            if (from != null && from.OwnedByUs) { reason = null; return true; }
            int better = 0;
            foreach (var q in _club.Players) if (q.Skill > p.Skill) better++;
            float score = ((from != null ? from.Division : 0) - _league.Division) * -28f + (_club.Reputation - 50f) * 0.3f + (better < 3 ? 15f : -12f) + (from == null ? 25f : 0f);
            // Free agents look at the level too: a star doesn't end in the Local league.
            if (from == null) score -= Mathf.Max(0f, p.Skill - _league.Settings.divisions[_league.Division].rivalSkillMax) * 2f;
            if (score < -45f) { reason = from != null && from.Division > _league.Division ? $"Won't leave the {_league.Settings.divisions[from.Division].title} league for yours" : "Not interested in your club yet"; return false; }
            wage = Mathf.CeilToInt(wage * (1f + Mathf.Clamp(-score, 0f, 45f) / 75f)); // unsure: only for a better wage
            reason = null;
            return true;
        }

        public bool CanBuy(RivalClub c, RivalPlayer p, int day, out string reason)
        {
            if (p == null) { reason = "No longer available"; return false; }
            if (!IsOpen(day)) { reason = "Transfer window closed"; return false; }
            if (_club.Players.Count >= _club.Settings.maxPlayers) { reason = $"Squad full ({_club.Settings.maxPlayers})"; return false; }
            if (c != null && !c.OwnedByUs && c.Players.Count <= _league.Settings.teamSize + 1) { reason = "Needs all its players"; return false; }
            if (c != null && c.OwnedByUs && c.Players.Count <= _league.Settings.teamSize) { reason = "Needs its last players"; return false; }
            if (!Interested(p, c, out _, out reason)) return false;
            int price = c != null ? AskingPrice(c, p) : FreeAgentFee(p);
            if (!_ledger.CanAfford(price)) { reason = $"Need ${price - _ledger.Money:N0} more"; return false; }
            reason = null;
            return true;
        }

        public int FreeAgentFee(RivalPlayer p) => Round(ValueOf(p) * Settings.freeAgentFee);

        /// <summary>
        /// Buys a player: at the asking price the club agrees; with 15 % less it may say no, and then not talk again this window.
        /// From our own clubs it's a free move.
        /// </summary>
        public bool TryBuy(int playerId, bool haggle, int day, out string reason)
        {
            RivalClub from = null; RivalPlayer p = null;
            foreach (var c in _league.Clubs) { p = c.Players.Find(x => x.Id == playerId); if (p != null) { from = c; break; } }
            bool free = from == null;
            if (free) p = _free.Find(x => x.Id == playerId);
            if (!CanBuy(from, p, day, out reason)) return false;
            int price = free ? FreeAgentFee(p) : AskingPrice(from, p);
            if (haggle && !free && price > 0)
            {
                if (_refusedUs.Contains(p.Id)) { reason = $"{from.Name} wants the full price now"; return false; }
                if (Rng.NextFloat() > 0.45f) { _refusedUs.Add(p.Id); reason = $"{from.Name} refuses: ${price:N0} or nothing"; Raise(); return false; }
                price = Round(price * 0.85f);
            }
            if (price > 0 && !_ledger.TrySpend(price, $"Bought {p.Name}{(free ? "" : $" from {from.Name}")}", FinanceCategory.Transfers)) { reason = "Not enough money"; return false; }
            Interested(p, from, out int wage, out _);
            if (free) _free.Remove(p);
            else { from.Players.Remove(p); if (!from.OwnedByUs) from.Money += price; Refill(from); }
            _club.AddPlayer(p.Name, p.Age, p.Skill, p.Potential, wage, p.BirthDayOrDefault, day, from != null && from.OwnedByUs ? day + Settings.ownClubLockDays : 0);
            Tell(day, free ? $"{_club.Name} signs {p.Name} ({p.Skill:0})" : $"{p.Name} ({p.Skill:0}) moves from {from.Name} to {_club.Name}{(price > 0 ? $" for ${price:N0}" : "")}");
            reason = null;
            Raise();
            return true;
        }

        /// <summary>Sends a squad player to a club we own (window only): they strengthen its league team.</summary>
        public bool TrySendTo(int playerId, RivalClub to, int day, out string reason)
        {
            var p = Ours(playerId);
            if (p == null || to == null || !to.OwnedByUs) { reason = "Not possible"; return false; }
            if (!IsOpen(day)) { reason = "Transfer window closed"; return false; }
            if (to.Players.Count >= Settings.maxClubPlayers) { reason = $"{to.Name} is full"; return false; }
            _club.RemovePlayer(p);
            _offers.RemoveAll(x => x.PlayerId == p.Id);
            to.Players.Add(new RivalPlayer { Id = _league.NewId(), Name = p.Name, Skill = p.Skill, Potential = p.Potential, Age = p.Age, BirthDay = p.BirthDay });
            Tell(day, $"{p.Name} ({p.Skill:0}) moves from {_club.Name} to {to.Name}");
            reason = null;
            Raise();
            return true;
        }

        /// <summary>A released player looks for a club.</summary>
        internal void Released(ClubPlayer p)
        {
            if (!_league.Started || p.Age >= _league.Settings.rivalRetireAge) return;
            AddFree(new RivalPlayer { Id = _league.NewId(), Name = p.Name, Skill = p.Skill, Potential = p.Potential, Age = p.Age, BirthDay = p.BirthDay });
        }

        // ---------------------------------------------------------------- Daily

        internal void AdvanceDay(int day)
        {
            _day = day;
            if (!_league.Started) return;
            bool open = IsOpen(day);
            if (open != _wasOpen)
            {
                _wasOpen = open;
                _offers.Clear(); _refusedUs.Clear(); _bought.Clear();
                if (open) { NewFreeAgents(); Notice?.Invoke($"The transfer window is open for {DaysToChange(day)} days (CLUB > Transfers)"); }
                else Notice?.Invoke("The transfer window has closed");
                Raise();
            }
            if (!open) return;
            if (DaysToChange(day) == 3) Notice?.Invoke("The transfer window closes in 3 days");
            int before = _offers.Count;
            _offers.RemoveAll(o => day >= o.ExpiresDay || Ours(o.PlayerId) == null || _league.Rival(o.ClubId) == null);
            Bids(day);
            if (day % 2 == 0) ClubsTrade(day);
            if (_offers.Count != before) Raise();
        }

        void Bids(int day)
        {
            foreach (var p in new List<ClubPlayer>(_club.Players))
            {
                if (!CanSell(p, day, out _)) continue;
                bool listed = p.AskPrice > 0;
                int have = _offers.FindAll(o => o.PlayerId == p.Id).Count;
                if (have >= 3 || Rng.NextFloat() >= (listed ? Settings.bidChance : Settings.poachChance)) continue;
                int value = ValueOf(p);
                var buyers = new List<RivalClub>();
                foreach (var c in _league.Clubs)
                {
                    if (c.OwnedByUs || Deals(c) >= 2 || _offers.Exists(o => o.ClubId == c.Id) || !Wants(c, p.Skill, p.Potential, p.Age)) continue;
                    // Nobody asks about a player who isn't for sale unless they're the bigger club.
                    if (!listed && (c.Division < _league.Division || _league.RivalStrength(c) < _league.OurStrength(_club))) continue;
                    if (c.Money >= value * 0.8f) buyers.Add(c);
                }
                if (buyers.Count == 0) continue;
                var buyer = buyers[Rng.Range(0, buyers.Count)];
                int bid = Round(value * (listed ? Rng.Range(0.82f, 1.1f) : Rng.Range(1.02f, 1.35f)));
                if (listed && p.AskPrice <= bid * 1.05f) bid = p.AskPrice; // our price is fine
                bid = Math.Min(bid, buyer.Money);
                _offers.Add(new TransferOffer { Id = _nextOffer++, PlayerId = p.Id, ClubId = buyer.Id, Amount = bid, ExpiresDay = day + Settings.offerDays, Unasked = !listed });
                Notice?.Invoke($"{buyer.Name} offers ${bid:N0} for {p.Name}");
            }
        }

        /// <summary>Good players move to richer clubs; the seller has the money to rebuild.</summary>
        void ClubsTrade(int day)
        {
            for (int i = 0; i < 3; i++)
            {
                var buyer = _league.Clubs[Rng.Range(0, _league.Clubs.Count)];
                if (buyer.OwnedByUs || Deals(buyer) >= 2) continue;
                RivalClub seller = null; RivalPlayer best = null; float bestScore = 0f; int bestPrice = 0;
                foreach (var c in _league.Clubs)
                {
                    if (c == buyer || c.OwnedByUs || c.Division > buyer.Division || c.Players.Count <= _league.Settings.teamSize + 1 || Deals(c) >= 3) continue;
                    foreach (var p in c.Players)
                    {
                        int price = AskingPrice(c, p);
                        if (price > buyer.Money * 0.7f || !Wants(buyer, p.Skill, p.Potential, p.Age)) continue;
                        float score = p.Skill + 0.3f * (p.Potential - p.Skill) + Rng.Range(0f, 6f);
                        if (score > bestScore) { bestScore = score; best = p; seller = c; bestPrice = price; }
                    }
                }
                foreach (var p in _free)
                {
                    int price = Round(ValueOf(p) * 0.8f); // clubs outbid each other for them
                    if (price > buyer.Money * 0.7f || !Wants(buyer, p.Skill, p.Potential, p.Age)) continue;
                    if (p.Skill > bestScore) { bestScore = p.Skill; best = p; seller = null; bestPrice = price; }
                }
                if (best == null) continue;
                buyer.Money -= bestPrice;
                if (seller != null) { seller.Money += bestPrice; seller.Players.Remove(best); CountDeal(seller); Refill(seller); } else _free.Remove(best);
                Join(buyer, best);
                CountDeal(buyer);
                Tell(day, seller != null ? $"{best.Name} ({best.Skill:0}) moves from {seller.Name} to {buyer.Name} for ${bestPrice:N0}" : $"{buyer.Name} signs {best.Name} ({best.Skill:0})");
            }
        }

        /// <summary>Better than the club's third player, or a talent it hasn't got.</summary>
        bool Wants(RivalClub c, float skill, int potential, int age)
        {
            var best = League.Best(c, _league.Settings.teamSize);
            if (best.Count < _league.Settings.teamSize) return true;
            if (age <= 30 && skill > best[best.Count - 1].Skill + 0.5f) return true;
            float top = 0f;
            foreach (var p in c.Players) top = Mathf.Max(top, p.Potential);
            return age <= 21 && potential > top && skill > best[best.Count - 1].Skill * 0.6f;
        }

        void Join(RivalClub c, RivalPlayer p)
        {
            c.Players.Add(p);
            while (c.Players.Count > Settings.maxClubPlayers)
            {
                RivalPlayer weakest = null;
                foreach (var q in c.Players) if (q != p && (weakest == null || q.Skill + 0.3f * (q.Potential - q.Skill) < weakest.Skill + 0.3f * (weakest.Potential - weakest.Skill))) weakest = q;
                c.Players.Remove(weakest);
                AddFree(weakest);
            }
        }

        /// <summary>A club that sold brings a youngster up from its juniors.</summary>
        void Refill(RivalClub c) { while (c.Players.Count < _league.Settings.teamSize + 1) c.Players.Add(_league.Youngster(c.Division)); }

        void AddFree(RivalPlayer p)
        {
            _free.Add(p);
            while (_free.Count > Math.Max(1, Settings.freeAgents)) _free.RemoveAt(0);
        }

        void NewFreeAgents()
        {
            _free.RemoveAll(p => p.Age >= _league.Settings.rivalRetireAge || Rng.NextFloat() < 0.4f);
            for (int i = 0; i < 4; i++) AddFree(_league.NewFreeAgent());
        }

        /// <summary>The players of a club we got rid of, or bought, keep their places; its offers are void.</summary>
        internal void Forget(RivalClub c) { if (c != null && _offers.RemoveAll(o => o.ClubId == c.Id) > 0) Raise(); }

        int Rank(RivalClub c, RivalPlayer p) { int n = 0; foreach (var q in c.Players) if (q.Skill > p.Skill) n++; return n; }
        int Deals(RivalClub c) => _bought.TryGetValue(c.Id, out int n) ? n : 0;
        void CountDeal(RivalClub c) => _bought[c.Id] = Deals(c) + 1;
        ClubPlayer Ours(int id) { foreach (var p in _club.Players) if (p.Id == id) return p; return null; }
        static int Round(float v) { int step = v >= 100000f ? 1000 : v >= 10000f ? 100 : 10; return Math.Max(10, Mathf.RoundToInt(v / step) * step); }
        void Tell(int day, string text) { _news.Insert(0, (day, text)); if (_news.Count > 14) _news.RemoveAt(_news.Count - 1); }
        void Raise() => Changed?.Invoke();

        // ---------------------------------------------------------------- Save / load

        internal TransferSaveData ToSaveData()
        {
            var d = new TransferSaveData { rngState = Rng.State, nextOffer = _nextOffer, wasOpen = _wasOpen };
            foreach (var o in _offers) d.offers.Add(new TransferOfferSaveData { id = o.Id, playerId = o.PlayerId, clubId = o.ClubId, amount = o.Amount, expiresDay = o.ExpiresDay, unasked = o.Unasked, countered = o.Countered });
            foreach (var p in _free) d.freeAgents.Add(League.Save(p));
            foreach (var (day, text) in _news) { d.newsDays.Add(day); d.news.Add(text); }
            d.refused.AddRange(_refusedUs);
            foreach (var kv in _bought) { d.dealClubs.Add(kv.Key); d.deals.Add(kv.Value); }
            return d;
        }

        internal void Restore(TransferSaveData d, int day)
        {
            _day = day;
            _offers.Clear(); _free.Clear(); _news.Clear(); _refusedUs.Clear(); _bought.Clear();
            _nextOffer = 1; _wasOpen = false;
            if (d == null) return;
            if (d.rngState != 0) Rng.Restore(d.rngState);
            _nextOffer = Math.Max(1, d.nextOffer); _wasOpen = d.wasOpen;
            foreach (var o in d.offers) _offers.Add(new TransferOffer { Id = o.id, PlayerId = o.playerId, ClubId = o.clubId, Amount = o.amount, ExpiresDay = o.expiresDay, Unasked = o.unasked, Countered = o.countered });
            foreach (var p in d.freeAgents) _free.Add(League.Load(p));
            for (int i = 0; i < Math.Min(d.news.Count, d.newsDays.Count); i++) _news.Add((d.newsDays[i], d.news[i]));
            foreach (int id in d.refused) _refusedUs.Add(id);
            for (int i = 0; i < Math.Min(d.dealClubs.Count, d.deals.Count); i++) _bought[d.dealClubs[i]] = d.deals[i];
            foreach (var p in _free) _league.SeenId(p.Id);
        }
    }
}
