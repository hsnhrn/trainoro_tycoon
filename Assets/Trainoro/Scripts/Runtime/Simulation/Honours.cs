using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    public enum AmbitionSize { Small, Medium, Large }

    /// <summary>GOAL-002: one of the three running goals (from the third hall level on, or once the first goals are done).</summary>
    public sealed class Ambition
    {
        public string Id { get; internal set; }
        public AmbitionSize Size { get; internal set; }
        public int Start { get; internal set; }
        public int Target { get; internal set; }
        public int Reward { get; internal set; }
        /// <summary>Last value seen (for the UI).</summary>
        public int Value { get; internal set; }
        public string Title => Honours.Kind(Id).Title(Target - Start, Target);
        public string Hint => Honours.Kind(Id).Hint;
        public float Progress => Target <= Start ? 1f : Math.Max(0f, Math.Min(1f, (Value - Start) / (float)(Target - Start)));
        public string Status => Honours.Kind(Id).Money ? $"${Math.Min(Value, Target):N0} / ${Target:N0}"
            : Honours.Kind(Id).FromZero ? $"{Math.Min(Value, Target):N0} / {Target:N0}" : $"{Math.Max(0, Math.Min(Value, Target) - Start)} / {Target - Start}";
    }

    public sealed class AmbitionKind
    {
        public string Id, Hint;
        /// <summary>(how many more, the total to reach) → title.</summary>
        public Func<int, int, string> Title;
        public Func<ClubSimulation, int> Value;
        /// <summary>How much more to ask for (0: this goal makes no sense now).</summary>
        public Func<ClubSimulation, AmbitionSize, int> Step;
        /// <summary>The status counts the whole value ("52 / 60"), not only what is new.</summary>
        public bool FromZero, Money;
    }

    /// <summary>GOAL-002: something the club did for the first time. Kept for good.</summary>
    public sealed class Achievement
    {
        public string Id, Title, Text;
        public Func<ClubSimulation, int> Value;
        public int Target;
    }

    public enum TrophyKind { League1 = 0, League2 = 1, League3 = 2, Tournament = 3, GrandMasters = 4 }
    public sealed class Trophy { public TrophyKind Kind; public int Division, Season, Day; public string Text; }

    /// <summary>
    /// GOAL-002 (DR-097): what keeps a club going after the first goals: three goals at a time (small, medium, large) that
    /// are replaced when reached, achievements, and the trophies won. Rewards are a share of what the club earns, so they
    /// stay small next to its income. Counts what the simulation reports; it never changes a match or a member.
    /// </summary>
    public sealed class Honours
    {
        /// <summary>Reward in days of the club's average income, and the least it pays.</summary>
        public static readonly float[] RewardDays = { 0.4f, 1.2f, 4f };
        public static readonly int[] RewardMin = { 100, 250, 800 };
        public const int MaxTrophies = 120;

        readonly ClubSimulation _sim;
        readonly Ambition[] _ambitions = new Ambition[3];
        readonly Dictionary<string, int> _done = new Dictionary<string, int>(); // achievement → day
        readonly List<Trophy> _trophies = new List<Trophy>();
        SimRandom _rng;
        bool _known;
        int _swapDay = -1, _checkedDay = -1;

        public IReadOnlyList<Ambition> Ambitions => _ambitions;
        public IReadOnlyList<Trophy> Trophies => _trophies;
        public int AmbitionsDone { get; private set; }
        public int TournamentsWon { get; private set; }
        public int Titles { get; private set; }
        public int TopThree { get; private set; }
        public int Promotions { get; private set; }
        public int LivePlayed { get; private set; }
        public int LiveWon { get; private set; }
        public int WinStreak { get; private set; }
        public int BestStreak { get; private set; }

        /// <summary>Goal reached (reward paid) / achievement earned / a trophy for the cabinet.</summary>
        public event Action<Ambition> AmbitionDone;
        public event Action<Achievement> Achieved;
        public event Action<Trophy> TrophyWon;
        public event Action Changed;

        internal Honours(ClubSimulation sim, uint seed)
        {
            _sim = sim; _rng = new SimRandom(seed);
            sim.League.MatchPlayed += OnMatch;
            sim.League.TeamCoached += (team, m) => { LivePlayed++; if (m.Won(team.Id)) LiveWon++; }; // MATCH-009
            sim.League.SeasonEnded += OnSeason;
            sim.League.TournamentPlayed += OnTournament;
        }

        // ---------------------------------------------------------------- What happened

        void OnMatch(MatchResult m, int money)
        {
            bool won = m.Won(League.Us);
            WinStreak = won ? WinStreak + 1 : 0;
            BestStreak = Math.Max(BestStreak, WinStreak);
            if (!m.Live) return;
            LivePlayed++;
            if (won) LiveWon++;
        }

        void OnSeason(int position, int change)
        {
            if (change > 0) Promotions++;
            if (position > 3) return;
            TopThree++;
            if (position == 1) Titles++;
            Add(TrophyKind.League1 + (position - 1), _sim.League.Division, $"{League.Ordinal(position)} place, {_sim.League.Current.title} league, season {_sim.League.Season}");
        }

        void OnTournament(TournamentResult t, int prize)
        {
            if (t.WinnerClubId != League.Us) return;
            TournamentsWon++;
            Add(t.Grand ? TrophyKind.GrandMasters : TrophyKind.Tournament, _sim.League.Division, $"{(t.Grand ? "Grand Masters" : $"{_sim.League.Current.title} tournament")} won by {t.WinnerName}");
        }

        void Add(TrophyKind kind, int division, string text)
        {
            var t = new Trophy { Kind = kind, Division = division, Season = _sim.League.Season, Day = _sim.Day, Text = text };
            _trophies.Add(t);
            if (_trophies.Count > MaxTrophies) _trophies.RemoveAt(0);
            TrophyWon?.Invoke(t);
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Checks (once a day and after a goal)

        internal void Check()
        {
            bool changed = false;
            if (_checkedDay != _sim.Day) // once a day: this runs on every money change
            foreach (var a in Achievements)
            {
                if (_done.ContainsKey(a.Id) || a.Value(_sim) < a.Target) continue;
                _done[a.Id] = _sim.Day; changed = true;
                if (_known) Achieved?.Invoke(a); // an older club gets what it already did without twenty messages
            }
            _known = true; _checkedDay = _sim.Day;
            if (_sim.RunningGoalsStarted || Array.Exists(_ambitions, a => a != null)) // PACE-002: beside what is left of the first goals
                for (int i = 0; i < 3; i++)
                {
                    var a = _ambitions[i];
                    if (a != null)
                    {
                        int v = Kind(a.Id).Value(_sim);
                        if (v != a.Value) { a.Value = v; changed = true; }
                        if (v < a.Target) continue;
                        AmbitionsDone++;
                        _sim.Ledger.Add(a.Reward, $"Goal: {a.Title}", FinanceCategory.Rewards);
                        AmbitionDone?.Invoke(a);
                        _ambitions[i] = null;
                    }
                    _ambitions[i] = New((AmbitionSize)i, a?.Id);
                    changed |= a != null || _ambitions[i] != null;
                }
            if (changed) Changed?.Invoke();
        }

        public bool CanSwap => _swapDay != _sim.Day;

        /// <summary>Another goal in place of this one, once a day.</summary>
        public bool Swap(AmbitionSize size)
        {
            var old = _ambitions[(int)size];
            if (!CanSwap || old == null) return false;
            var next = New(size, old.Id);
            if (next == null) return false;
            _swapDay = _sim.Day;
            _ambitions[(int)size] = next;
            Changed?.Invoke();
            return true;
        }

        Ambition New(AmbitionSize size, string notId)
        {
            var fits = new List<(AmbitionKind kind, int step)>();
            _sim.OpenGoals(_open);
            if (_sim.CurrentGoal is Goal current) _open.Add(current);
            foreach (var k in Kinds)
            {
                if (k.Id == notId || Array.Exists(_ambitions, a => a != null && a.Id == k.Id)) continue;
                if (_open.Exists(g => SameAs(g.Id) == k.Id)) continue; // not "reputation 23" beside "reputation 25"
                int step = k.Step(_sim, size);
                if (step > 0) fits.Add((k, step));
            }
            if (fits.Count == 0) return null;
            var (kind, by) = fits[_rng.Range(0, fits.Count)];
            int now = kind.Value(_sim);
            return new Ambition { Id = kind.Id, Size = size, Start = now, Value = now, Target = now + by, Reward = RewardFor(size) };
        }

        readonly List<Goal> _open = new List<Goal>();

        /// <summary>The running goal that asks for the same thing as this first goal.</summary>
        static string SameAs(string goalId) =>
            goalId.StartsWith("members") ? "members" : goalId.StartsWith("rep") ? "reputation" : goalId.StartsWith("table") ? "tables" : goalId.StartsWith("hall") ? "level"
            : goalId == "skill40" ? "skill" : goalId == "sponsor" ? "sponsor" : goalId == "win1" ? "wins" : null;

        int RewardFor(AmbitionSize size)
        {
            float income = Math.Max(0f, AverageIncome(_sim));
            return Math.Max(RewardMin[(int)size], Round(income * RewardDays[(int)size]));
        }

        internal static float AverageIncome(ClubSimulation s) => s.Ledger.Finance.Total(7).RunningIncome / (float)Math.Max(1, Math.Min(7, s.Day - 1));

        /// <summary>Two leading digits: 1,234 → 1,200.</summary>
        public static int Round(float v)
        {
            if (v < 100f) return (int)Math.Round(v / 10f) * 10;
            double unit = Math.Pow(10, Math.Floor(Math.Log10(v)) - 1);
            return (int)Math.Min(int.MaxValue / 2, Math.Round(v / unit) * unit);
        }

        public bool Has(string achievementId) => _done.ContainsKey(achievementId);
        public int DayOf(string achievementId) => _done.TryGetValue(achievementId, out int d) ? d : -1;
        public int AchievementsDone => _done.Count;

        // ---------------------------------------------------------------- The lists

        static int By(AmbitionSize s, int small, int medium, int large) => s == AmbitionSize.Small ? small : s == AmbitionSize.Medium ? medium : large;
        static string S(int n) => n == 1 ? "" : "s";

        public static AmbitionKind Kind(string id) { foreach (var k in Kinds) if (k.Id == id) return k; return null; }

        public static readonly AmbitionKind[] Kinds =
        {
            K("wins", (n, t) => $"Win {n} league matches", "A good tactic and coaching live help: CLUB → MATCHES.", s => s.League.TotalWins, (s, z) => s.LeagueEnabled ? By(z, 2, 5, 12) : 0),
            K("members", (n, t) => $"Grow to {t:N0} members", "Happy members, more tables and a good reputation bring more.", Members,
                (s, z) => { int m = Members(s), n = Math.Max(By(z, 3, 6, 15), m * By(z, 4, 10, 25) / 100); return m + n <= Room(s) || z == AmbitionSize.Large && m + n <= Room(s) * 3 / 2 ? n : 0; }, true),
            K("skill", (n, t) => $"Train a player to skill {t}", "Coaches, a high hall level and good tables speed up training.", BestSkill,
                (s, z) => { int n = By(z, 1, 3, 8); return BestSkill(s) + n <= BestPotential(s) ? n : 0; }, true),
            K("reputation", (n, t) => $"Reach reputation {t}", "Results, happy members and good coaches raise it.", s => (int)s.Club.Reputation,
                (s, z) => { int n = By(z, 2, 6, 15); return s.Club.Reputation + n <= 100f ? n : 0; }, true),
            K("tables", (n, t) => n == 1 ? "Add a table" : $"Add {n} tables", "SHOP → Tables. Any of your halls counts.", Tables, (s, z) => s.Club.Reputation < 90f ? By(z, 1, 3, 0) : 0),
            K("money", (n, t) => $"Have ${t:N0} in the bank", "Save up: every day with a profit counts.", s => s.Ledger.Money,
                (s, z) => { float day = AverageProfit(s); int n = day <= 0f ? 0 : Round(day * By(z, 4, 14, 45)); return s.Ledger.Money >= 0 && s.Ledger.Money < 1000000000 ? n : 0; }, true, true),
            K("happiness", (n, t) => $"Raise member happiness to {t}", "The hall panel shows what bothers them.", Happiness,
                (s, z) => { int h = Happiness(s), n = By(z, 3, 6, 0); return h > 0 && n > 0 && h + n <= 88 ? n : 0; }, true),
            K("level", (n, t) => "Upgrade one of your halls", "Open a hall's panel and press Upgrade.", s => { int n = 0; foreach (var f in s.Facilities) n += f.Level; return n; },
                (s, z) => { if (z == AmbitionSize.Large) return 0; foreach (var f in s.Facilities) if (!f.IsMaxLevel && f.UpgradeLeftToPay <= Math.Max(1f, AverageProfit(s)) * By(z, 6, 25, 0) + s.Ledger.Money) return 1; return 0; }),
            K("clubs", (n, t) => t == 2 ? "Buy a second club" : $"Own {t} clubs", "REGION shows the clubs and their prices.", s => s.Facilities.Count,
                (s, z) => { if (z != AmbitionSize.Large) return 0; foreach (var c in s.MapClubs) if (!c.Ours && c.StageCount == 0) return 1; return 0; }, true),
            K("stage", (n, t) => "Pay the next part of Crown Bay", "REGION → Crown Bay: each part also brings a benefit.", s => { int n = 0; foreach (var c in s.MapClubs) if (c.StageCount > 0) n += c.StagesPaid; return n; },
                (s, z) => { if (z != AmbitionSize.Large) return 0; foreach (var c in s.MapClubs) if (c.StageCount > 0 && !c.Ours && s.Facilities.Count > 2) return 1; return 0; }),
            K("sponsor", (n, t) => "Sign another sponsor", "Win matches, then look in CLUB → MONEY → Sponsors.", s => s.Club.Sponsors.OthersCount, (s, z) => z == AmbitionSize.Small && s.Club.Sponsors.OthersCount < 3 && s.Club.Sponsors.AnyOtherOffer ? 1 : 0),
            K("tournament", (n, t) => n == 1 ? "Win a tournament" : $"Win {n} tournaments", "Your best two players enter every four weeks.", s => s.Honours.TournamentsWon, (s, z) => s.LeagueEnabled && s.League.TotalWins > 5 ? By(z, 0, 1, 3) : 0),
            K("top3", (n, t) => "Finish a season in the top 3", "Train the squad, choose a tactic, or buy a stronger player.", s => s.Honours.TopThree, (s, z) => s.LeagueEnabled && z == AmbitionSize.Large ? 1 : 0),
            K("promotion", (n, t) => "Get promoted", "The best two of the table go up, with enough reputation.", s => s.Honours.Promotions, (s, z) => s.LeagueEnabled && z == AmbitionSize.Large && s.League.Division + 1 < s.League.Settings.divisions.Length ? 1 : 0),
            K("live", (n, t) => n == 1 ? "Win a match as the coach at the table" : $"Win {n} matches as the coach at the table", "Tap the orange match bar on the two days before a match.", s => s.Honours.LiveWon, (s, z) => s.LeagueEnabled ? By(z, 1, 3, 0) : 0),
            K("manager", (n, t) => n == 1 ? "Win a match yourself" : $"Win {n} matches yourself", "Walk into the hall and challenge a member.", s => s.Club.ManagerWins, (s, z) => By(z, 1, 4, 0)),
        };

        static AmbitionKind K(string id, Func<int, int, string> title, string hint, Func<ClubSimulation, int> value, Func<ClubSimulation, AmbitionSize, int> step, bool fromZero = false, bool money = false) =>
            new AmbitionKind { Id = id, Title = title, Hint = hint, Value = value, Step = step, FromZero = fromZero, Money = money };

        static int Members(ClubSimulation s) { int n = 0; foreach (var f in s.Facilities) n += f.Members; return n; }
        static int Room(ClubSimulation s) { int n = 0; foreach (var f in s.Facilities) n += f.AdmissionLimit; return n; }
        static int Tables(ClubSimulation s) { int n = 0; foreach (var f in s.Facilities) n += f.Tables; return n; }
        static int Happiness(ClubSimulation s) => s.MainFacility == null ? 0 : (int)s.MainFacility.MemberHappiness;
        static int BestSkill(ClubSimulation s) { float b = 0f; foreach (var p in s.Club.Players) b = Math.Max(b, p.Skill); return (int)b; }
        static int BestPotential(ClubSimulation s) { int b = 0; foreach (var p in s.Club.Players) b = Math.Max(b, p.Potential); return b; }
        internal static float AverageProfit(ClubSimulation s) { var t = s.Ledger.Finance.Total(7); return (t.RunningIncome - Math.Max(0, t.Expenses)) / (float)Math.Max(1, Math.Min(7, s.Day - 1)); }
        static int Clubs(ClubSimulation s) => s.Facilities.Count;
        static bool Crown(ClubSimulation s) { foreach (var f in s.Facilities) if (f.IsCrown) return true; return false; }

        public static readonly Achievement[] Achievements =
        {
            A("win1", "First win", "Win a league match", s => s.League.TotalWins, 1),
            A("win25", "Regular winners", "Win 25 league matches", s => s.League.TotalWins, 25),
            A("win100", "A hundred wins", "Win 100 league matches", s => s.League.TotalWins, 100),
            A("streak5", "On a roll", "Win 5 league matches in a row", s => s.Honours.BestStreak, 5),
            A("streak14", "Unbeatable", "Win 14 league matches in a row", s => s.Honours.BestStreak, 14),
            A("cup1", "Cup winners", "Win a tournament", s => s.Honours.TournamentsWon, 1),
            A("cup10", "Cup collectors", "Win 10 tournaments", s => s.Honours.TournamentsWon, 10),
            A("title1", "Champions", "Win a league season", s => s.Honours.Titles, 1),
            A("title5", "Dynasty", "Win 5 league seasons", s => s.Honours.Titles, 5),
            A("div1", "Known in the region", "Play in the Regional league", s => s.League.BestDivision, 1),
            A("div2", "National club", "Play in the National league", s => s.League.BestDivision, 2),
            A("div3", "World stage", "Play in the International league", s => s.League.BestDivision, 3),
            A("live1", "Coach at the table", "Win a match you coach live", s => s.Honours.LiveWon, 1),
            A("live25", "Master coach", "Win 25 matches you coach live", s => s.Honours.LiveWon, 25),
            A("me1", "Still got it", "Win a match yourself in the hall", s => s.Club.ManagerWins, 1),
            A("me25", "Boss at the table", "Win 25 matches yourself", s => s.Club.ManagerWins, 25),
            A("mem50", "A real club", "50 members in all your halls", Members, 50),
            A("mem250", "Full house", "250 members", Members, 250),
            A("mem1000", "A town of players", "1,000 members", Members, 1000),
            A("rep50", "Good name", "Reach reputation 50", s => (int)Math.Round(s.Club.Reputation), 50),
            A("rep100", "The best name", "Reach reputation 100", s => (int)Math.Round(s.Club.Reputation), 100),
            A("skill50", "Strong player", "A squad player with skill 50", BestSkill, 50),
            A("skill70", "National talent", "A squad player with skill 70", BestSkill, 70),
            A("skill90", "World class", "A squad player with skill 90", BestSkill, 90),
            A("money100k", "Six figures", "$100,000 in the bank", s => s.Ledger.Money, 100000),
            A("money1m", "Millionaire", "$1,000,000 in the bank", s => s.Ledger.Money, 1000000),
            A("money10m", "Tycoon", "$10,000,000 in the bank", s => s.Ledger.Money, 10000000),
            A("clubs2", "Second home", "Own 2 clubs", Clubs, 2),
            A("clubs5", "Chain of clubs", "Own 5 clubs", Clubs, 5),
            A("clubs10", "Ruler of the region", "Own 10 clubs", Clubs, 10),
            A("crown", "Crown Bay", "Own the greatest club of all", s => Crown(s) ? 1 : 0, 1),
            A("happy90", "Everybody smiles", "Member happiness 90 in the main hall", s => (int)Math.Round(s.MainFacility?.MemberHappiness ?? 0f), 90),
            A("year1", "One year", "Run the club for 365 days", s => s.Day, 365),
            A("year10", "Ten years", "Run the club for 3,650 days", s => s.Day, 3650),
            A("goals10", "Goal getter", "Reach 10 goals of your own", s => s.Honours.AmbitionsDone, 10),
            A("goals50", "Never satisfied", "Reach 50 goals of your own", s => s.Honours.AmbitionsDone, 50),
        };

        static Achievement A(string id, string title, string text, Func<ClubSimulation, int> value, int target) => new Achievement { Id = id, Title = title, Text = text, Value = value, Target = target };

        // ---------------------------------------------------------------- Save

        internal HonoursSaveData ToSaveData()
        {
            var d = new HonoursSaveData
            {
                rngState = _rng.State, known = _known, swapDay = _swapDay, ambitionsDone = AmbitionsDone, tournamentsWon = TournamentsWon, titles = Titles, topThree = TopThree,
                promotions = Promotions, livePlayed = LivePlayed, liveWon = LiveWon, winStreak = WinStreak, bestStreak = BestStreak,
            };
            foreach (var a in _ambitions) if (a != null) d.ambitions.Add(new AmbitionSaveData { id = a.Id, size = (int)a.Size, start = a.Start, target = a.Target, reward = a.Reward });
            foreach (var a in _done) d.achievements.Add(new AchievementSaveData { id = a.Key, day = a.Value });
            foreach (var t in _trophies) d.trophies.Add(new TrophySaveData { kind = (int)t.Kind, division = t.Division, season = t.Season, day = t.Day, text = t.Text });
            return d;
        }

        internal void Restore(HonoursSaveData d)
        {
            Array.Clear(_ambitions, 0, 3); _done.Clear(); _trophies.Clear();
            d = d ?? new HonoursSaveData();
            _checkedDay = -1;
            _known = d.known; _swapDay = d.swapDay;
            if (d.rngState != 0) _rng.Restore(d.rngState);
            AmbitionsDone = Math.Max(0, d.ambitionsDone); TournamentsWon = Math.Max(0, d.tournamentsWon); Titles = Math.Max(0, d.titles); TopThree = Math.Max(0, d.topThree);
            Promotions = Math.Max(0, d.promotions); LivePlayed = Math.Max(0, d.livePlayed); LiveWon = Math.Max(0, d.liveWon); WinStreak = Math.Max(0, d.winStreak); BestStreak = Math.Max(WinStreak, d.bestStreak);
            if (d.ambitions != null)
                foreach (var a in d.ambitions)
                    if (a != null && a.size >= 0 && a.size < 3 && Kind(a.id) != null && a.target > a.start)
                        _ambitions[a.size] = new Ambition { Id = a.id, Size = (AmbitionSize)a.size, Start = a.start, Target = a.target, Reward = Math.Max(0, a.reward), Value = Kind(a.id).Value(_sim) };
            if (d.achievements != null) foreach (var a in d.achievements) if (a != null && Array.Exists(Achievements, x => x.Id == a.id)) _done[a.id] = a.day;
            if (d.trophies != null)
                foreach (var t in d.trophies)
                    if (t != null && Enum.IsDefined(typeof(TrophyKind), t.kind)) _trophies.Add(new Trophy { Kind = (TrophyKind)t.kind, Division = t.division, Season = t.season, Day = t.day, Text = t.text ?? "" });
            Changed?.Invoke();
        }
    }
}
