using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>STORY-001: a letter on the manager's desk: who and what it is about. Everything else comes from <see cref="Stories.Kinds"/>.</summary>
    public sealed class StoryCase
    {
        public string Id { get; internal set; }
        /// <summary>The squad players it is about (0: none), a club, a sum of money, a made-up person's name.</summary>
        public int PlayerId, OtherId, ClubId, Amount;
        public string Name = "";
        public int ExpiresDay { get; internal set; }
    }

    public sealed class StoryOption
    {
        public string Label, Hint;
        /// <summary>Money needed for this answer (0: free).</summary>
        public int Cost;
        /// <summary>Does it, and says what came of it.</summary>
        public Func<string> Do;
    }

    public sealed class StoryKind
    {
        public string Id, Title;
        /// <summary>Fills in who it is about; false when it doesn't fit now.</summary>
        public Func<Stories, StoryCase, bool> Fits;
        public Func<Stories, StoryCase, string> Text;
        /// <summary>The last one also happens when nobody answers.</summary>
        public Func<Stories, StoryCase, StoryOption[]> Options;
    }

    /// <summary>
    /// STORY-001 (DR-098): small events with a choice, and the arch-rival with a memory of past matches. One letter at a time,
    /// every 10 to 18 days; unanswered it settles itself after six days with the last answer. Sums follow the club's income, so
    /// they matter a little at every size. Has its own random numbers: the rest of the simulation is untouched.
    /// </summary>
    public sealed class Stories
    {
        public const int FirstDay = 12, MinGap = 10, MaxGap = 19, OpenDays = 6;
        const int NoRepeat = 8;

        readonly ClubSimulation _sim;
        readonly SimRandom _rng;
        readonly List<string> _recent = new List<string>();
        readonly Dictionary<int, (int won, int lost)> _record = new Dictionary<int, (int, int)>();
        int _nextDay = FirstDay, _apart;
        bool _promise;

        public bool Enabled { get; set; }
        public StoryCase Open { get; private set; }
        public StoryKind OpenKind => Open == null ? null : Kind(Open.Id);
        public ClubSimulation Sim => _sim;

        /// <summary>A letter came / settled itself (text) / news about the arch-rival or a promise.</summary>
        public event Action<StoryCase> Arrived;
        public event Action<string> News;
        public event Action Changed;

        internal Stories(ClubSimulation sim, uint seed)
        {
            _sim = sim; _rng = new SimRandom(seed);
            sim.League.MatchPlayed += OnMatch;
            sim.League.SeasonEnded += OnSeason;
        }

        // ---------------------------------------------------------------- The arch-rival

        public int ArchRivalId => _sim.League.ArchRivalId;
        public (int won, int lost) RecordAgainst(int clubId) => _record.TryGetValue(clubId, out var r) ? r : (0, 0);

        /// <summary>"3 won, 2 lost so far" (empty: never met).</summary>
        public string RecordText(int clubId)
        {
            var (won, lost) = RecordAgainst(clubId);
            return won + lost == 0 ? "" : $"{won} won, {lost} lost so far";
        }

        void OnMatch(MatchResult m, int money)
        {
            if (!Enabled) return;
            int opp = m.HomeId == League.Us ? m.AwayId : m.HomeId;
            bool won = m.Won(League.Us);
            var r = RecordAgainst(opp);
            _record[opp] = won ? (r.won + 1, r.lost) : (r.won, r.lost + 1);
            if (opp != ArchRivalId) return;
            foreach (var p in _sim.Club.Players) _sim.Club.NudgeMorale(p.Id, won ? 5f : -3f);
            _sim.Club.NudgeReputation(won ? 0.7f : -0.3f);
            string name = _sim.League.Rival(opp)?.Name;
            var (w, l) = RecordAgainst(opp);
            string sum = w == l ? $"All square at {w}–{l}" : w > l ? $"You lead {w}–{l}" : $"They lead {l}–{w}";
            News?.Invoke(won ? $"Derby won! {sum} against {name}." : $"Derby lost. {sum}, and {name} won't let you forget it.");
        }

        void OnSeason(int position, int change)
        {
            if (!Enabled) return;
            if (_promise)
            {
                _promise = false;
                _sim.Club.NudgeReputation(position <= 3 ? 2f : -3f);
                News?.Invoke(position <= 3 ? "You kept your promise of a top-3 place: the newspaper is full of praise." : "The newspaper remembers the top-3 place you promised…");
            }
        }

        /// <summary>The first season's rival is the club nearest to us; later it only changes after two seasons apart.</summary>
        void PickRival()
        {
            var lg = _sim.League;
            if (!lg.Started || lg.RoundsPlayed != 0 || _pickedSeason == lg.Season) return;
            _pickedSeason = lg.Season;
            var now = lg.Rival(ArchRivalId);
            if (now != null && !now.OwnedByUs)
            {
                _apart = now.Division == lg.Division ? 0 : _apart + 1;
                if (_apart < 2) return;
            }
            RivalClub best = null; float bestFit = float.MaxValue;
            float ours = lg.OurStrength(_sim.Club);
            foreach (var r in lg.Rivals)
            {
                if (r.Division != lg.Division || r.OwnedByUs) continue;
                var (w, l) = RecordAgainst(r.Id);
                float fit = Math.Abs(lg.RivalStrength(r) - ours) - 3f * (w + l); // an old acquaintance is a better enemy
                if (fit < bestFit) { bestFit = fit; best = r; }
            }
            if (best == null) return;
            _apart = 0;
            lg.ArchRivalId = best.Id;
            News?.Invoke($"{best.Name} are your arch-rivals now: matches against them count double for the mood.");
            Changed?.Invoke();
        }
        int _pickedSeason = -1;

        // ---------------------------------------------------------------- Letters

        internal void AdvanceDay()
        {
            if (!Enabled || _sim.MainFacility == null) return;
            if (_sim.LeagueEnabled) PickRival();
            int day = _sim.Day;
            if (Open != null)
            {
                if (StillFits(Open)) { if (day >= Open.ExpiresDay) { string end = Answer(OptionsNow.Length - 1); News?.Invoke(end); } }
                else Close(); // the player left meanwhile
                return;
            }
            if (day < _nextDay) return;
            var fits = new List<StoryCase>();
            foreach (var k in Kinds)
            {
                if (_recent.Contains(k.Id)) continue;
                var c = new StoryCase { Id = k.Id, ExpiresDay = day + OpenDays };
                if (k.Fits(this, c)) fits.Add(c);
            }
            if (fits.Count == 0) { _nextDay = day + 3; return; }
            Open = fits[_rng.Range(0, fits.Count)];
            Arrived?.Invoke(Open);
            Changed?.Invoke();
        }

        bool StillFits(StoryCase c) => (c.PlayerId == 0 || Player(c.PlayerId) != null) && (c.OtherId == 0 || Player(c.OtherId) != null);

        public string TextNow => Open == null ? "" : OpenKind.Text(this, Open);
        public StoryOption[] OptionsNow => Open == null ? Array.Empty<StoryOption>() : OpenKind.Options(this, Open);

        /// <summary>Takes answer <paramref name="i"/>; returns what came of it (null: not possible).</summary>
        public string Answer(int i)
        {
            var options = OptionsNow;
            if (i < 0 || i >= options.Length || !StillFits(Open)) return null;
            var o = options[i];
            if (o.Cost > 0 && !_sim.Ledger.CanAfford(o.Cost)) return null;
            string title = OpenKind.Title;
            if (o.Cost > 0) _sim.Ledger.TrySpend(o.Cost, title, FinanceCategory.Other);
            string text = o.Do();
            Close();
            return text;
        }

        void Close()
        {
            if (Open != null) { _recent.Add(Open.Id); while (_recent.Count > NoRepeat) _recent.RemoveAt(0); }
            Open = null;
            _nextDay = _sim.Day + _rng.Range(MinGap, MaxGap);
            Changed?.Invoke();
        }

        public static StoryKind Kind(string id) { foreach (var k in Kinds) if (k.Id == id) return k; return null; }

        // ---------------------------------------------------------------- What the letters use

        ClubPlayer Player(int id) { foreach (var p in _sim.Club.Players) if (p.Id == id) return p; return null; }
        ClubPlayer Best { get { ClubPlayer b = null; foreach (var p in _sim.Club.Players) if (b == null || p.Skill > b.Skill) b = p; return b; } }
        string N(StoryCase c) => Player(c.PlayerId)?.Name ?? "?";
        /// <summary>This many days of income, at least <paramref name="min"/>.</summary>
        int Sum(float days, int min) => Math.Max(min, Honours.Round(Honours.AverageIncome(_sim) * days));
        void Mood(int id, float d) => _sim.Club.NudgeMorale(id, d);
        void Squad(float d) { foreach (var p in _sim.Club.Players) _sim.Club.NudgeMorale(p.Id, d); }
        void Rep(float d) => _sim.Club.NudgeReputation(d);
        void Members(float d) => _sim.MainFacility?.NudgeHappiness(d);
        void Money(int d, string why) => _sim.Ledger.Add(d, why, FinanceCategory.Other);
        bool Luck(float chance) => _rng.NextFloat() < chance;

        static StoryOption O(string label, string hint, Func<string> what, int cost = 0) => new StoryOption { Label = label, Hint = hint, Do = what, Cost = cost };
        bool TwoPlayers(StoryCase c)
        {
            var l = _sim.Club.Players;
            if (l.Count < 2) return false;
            int a = _rng.Range(0, l.Count), b = (a + _rng.Range(1, l.Count)) % l.Count;
            c.PlayerId = l[a].Id; c.OtherId = l[b].Id;
            return true;
        }
        bool YouthPlace => _sim.Youth.Enabled && _sim.Youth.IsOpen && _sim.Youth.Children.Count < Youth.Places;
        /// <summary>YOUTH-001: into the youth group if there is one with a place, else straight into the squad.</summary>
        string Adopt(string name)
        {
            if (_sim.Youth.Enabled && _sim.Youth.TakeIn(name, 12) != null) return "the youth group";
            if (_sim.Club.Players.Count < _sim.Club.Settings.maxPlayers) _sim.Club.TakeIn(name, 12, _rng, _sim.Day);
            return "the squad";
        }

        bool Someone(StoryCase c)
        {
            var l = _sim.Club.Players;
            if (l.Count == 0) return false;
            c.PlayerId = l[_rng.Range(0, l.Count)].Id;
            return true;
        }

        public static readonly StoryKind[] Kinds =
        {
            new StoryKind { Id = "fee", Title = "A talent without money",
                Fits = (s, c) => { if (s._sim.Club.Players.Count >= s._sim.Club.Settings.maxPlayers && !s.YouthPlace) return false; c.Name = NameGenerator.Next(s._rng); c.Amount = s.Sum(0.3f, 60); return true; },
                Text = (s, c) => $"{c.Name} is 12 and at the table every single day. Now the family can't pay the fee any more, and {FirstName(c.Name)} would have to stop. The coaches say: this child is special.",
                Options = (s, c) => new[]
                {
                    O("Play for free", "The club pays. The child stays in the club", () => { return $"{c.Name} beams all over the face and joins {s.Adopt(c.Name)}. There is a lot still to come."; }, c.Amount),
                    O("Ask the members to help", "Costs nothing, but may not be enough", () => { if (s.Luck(0.5f)) { s.Members(2f); return $"The hat goes round and comes back full! {c.Name} joins {s.Adopt(c.Name)}."; } return $"It was not enough. {c.Name} says goodbye with tears."; }),
                    O("Sorry, no", "Word gets around", () => { s.Rep(-1f); return $"{c.Name} doesn't come back. Some members are disappointed in the club."; }),
                } },
            new StoryKind { Id = "advert", Title = "A star for the camera",
                Fits = (s, c) => { var a = new List<Sponsor>(s._sim.Club.Sponsors.Active); a.RemoveAll(x => x.IsTrainoro); if (a.Count == 0 || s.Best == null) return false; c.PlayerId = s.Best.Id; c.Name = a[s._rng.Range(0, a.Count)].Name; c.Amount = s.Sum(1.2f, 200); return true; },
                Text = (s, c) => $"{c.Name} wants {s.N(c)} in their new advert. That means two long days in front of the camera instead of at the table.",
                Options = (s, c) => new[]
                {
                    O("Yes, gladly", $"+${c.Amount:N0}, but {s.N(c)} gets tired", () => { s.Money(c.Amount, $"Advert with {c.Name}"); s.Mood(c.PlayerId, 5f); s._sim.Club.NudgeFreshness(c.PlayerId, -25f); return $"{s.N(c)} smiles from every bus stop now, and needs a rest."; }),
                    O("Only with the whole team", $"+${c.Amount / 2:N0}, everybody is happy", () => { s.Money(c.Amount / 2, $"Advert with {c.Name}"); s.Squad(4f); return "The whole squad in front of the camera: a wild afternoon, and a good picture for the wall."; }),
                    O("No, training comes first", "Nothing changes", () => "The sponsor understands. The practice goes on."),
                } },
            new StoryKind { Id = "tempt", Title = "A big club is calling",
                Fits = (s, c) =>
                {
                    var b = s.Best; var lg = s._sim.League;
                    if (b == null || !s._sim.LeagueEnabled) return false;
                    var l = new List<RivalClub>(); foreach (var r in lg.Clubs) if (!r.OwnedByUs && r.Division >= Math.Min(lg.Division + 1, 3)) l.Add(r);
                    if (l.Count == 0) return false;
                    c.PlayerId = b.Id; c.ClubId = l[s._rng.Range(0, l.Count)].Id; c.Amount = Math.Max(2, (int)Math.Ceiling(b.Wage * 0.25f)); return true;
                },
                Text = (s, c) => $"{s._sim.League.Rival(c.ClubId)?.Name} have invited {s.N(c)} to look at their hall. Your star asks you what you think about it.",
                Options = (s, c) => new[]
                {
                    O("Offer more money", $"Wage +${c.Amount} a day, morale up", () => { s._sim.Club.RaiseWage(c.PlayerId, c.Amount); s.Mood(c.PlayerId, 15f); return $"{s.N(c)} stays, and tells everybody that the club keeps its word."; }),
                    O("Talk about your plans", "Works if they believe in you", () => { if (s.Luck(0.45f + s._sim.Club.Reputation / 250f)) { s.Mood(c.PlayerId, 9f); return $"An honest talk over a cup of tea. {s.N(c)} wants to win something with you."; } s.Mood(c.PlayerId, -12f); return $"{s.N(c)} nods politely, but the thoughts are far away."; }),
                    O("Let them look", $"{s.N(c)} may feel unwanted", () => { s.Mood(c.PlayerId, -14f); return $"{s.N(c)} comes back quiet. The other hall was very big."; }),
                } },
            new StoryKind { Id = "school", Title = "Forty children at the door",
                Fits = (s, c) => { c.Amount = s.Sum(0.5f, 80); return true; },
                Text = (s, c) => "The primary school asks for a morning in your hall: forty children, eleven bats and one very brave teacher.",
                Options = (s, c) => new[]
                {
                    O("A free morning for all", "Costs a little, good for the name", () => { s.Rep(1.5f); return "Chaos, laughter, 212 lost balls. Half the town talks about your club."; }, c.Amount),
                    O("Yes, for a small fee", $"+${c.Amount / 2:N0}", () => { s.Money(c.Amount / 2, "School morning"); s.Rep(0.4f); return "The school pays, the children play. Everybody is content."; }),
                    O("No time", "Nothing changes", () => "The teacher looks a little relieved."),
                } },
            new StoryKind { Id = "press", Title = "The newspaper is on the phone",
                Fits = (s, c) => s._sim.LeagueEnabled && s._sim.League.Started && s._sim.League.RoundsPlayed < s._sim.League.Rounds - 4 && !s._promise && s._sim.Club.Players.Count > 0,
                Text = (s, c) => "A reporter wants to know: \"How will your club do this season?\"",
                Options = (s, c) => new[]
                {
                    O("\"We finish in the top 3!\"", "Reputation now; you'll be held to it", () => { s._promise = true; s.Rep(1.5f); return "TOP 3, SAYS THE BOSS! The headline hangs in the changing room."; }),
                    O("\"I have a great team\"", "The squad likes to read that", () => { s.Squad(4f); return "The squad cuts the article out and pins it to the wall."; }),
                    O("\"No comment\"", "Nothing changes", () => "The article is about the badminton club instead."),
                } },
            new StoryKind { Id = "birthday", Title = "Ninety candles",
                Fits = (s, c) => { if (s._sim.MainFacility.Members < 8) return false; c.Name = NameGenerator.Next(s._rng); c.Amount = s.Sum(0.15f, 40); return true; },
                Text = (s, c) => $"{c.Name}, your oldest member, turns 90 and still has a nasty backhand serve. The members would like to have a little party in the hall.",
                Options = (s, c) => new[]
                {
                    O("The club pays for the cake", "Members are happy", () => { s.Members(5f); return $"{c.Name} blows out ninety candles and then beats three guests."; }, c.Amount),
                    O("They may use the hall", "Members are a little happier", () => { s.Members(2f); return "Everybody brings something. There is far too much potato salad."; }),
                    O("Not in the hall", "Members are disappointed", () => { s.Members(-3f); return "They celebrate in the car park. In the rain."; }),
                } },
            new StoryKind { Id = "wrist", Title = "A sore wrist",
                Fits = (s, c) => s.Someone(c),
                Text = (s, c) => $"{s.N(c)} has a sore wrist, but wants to train on: \"It's nothing, really!\"",
                Options = (s, c) => new[]
                {
                    O("Three days off", "Fresh again, a little bored", () => { s._sim.Club.NudgeFreshness(c.PlayerId, 25f); s.Mood(c.PlayerId, -3f); return $"{s.N(c)} rests, sulks, and comes back as good as new."; }),
                    O("Light training only", "Safe", () => "Footwork without a bat. It looks silly, but it helps."),
                    O("It's your wrist", "May go wrong", () => { if (s.Luck(0.5f)) { s.Mood(c.PlayerId, 4f); return $"{s.N(c)} was right: the next day it's gone."; } s._sim.Club.NudgeFreshness(c.PlayerId, -35f); s.Mood(c.PlayerId, -5f); return $"It gets worse. {s.N(c)} is worn out for a while."; }),
                } },
            new StoryKind { Id = "roof", Title = "Drip, drip, drip",
                Fits = (s, c) => { c.Amount = s.Sum(0.7f, 120); return true; },
                Text = (s, c) => "It rains through the roof, right next to a table. The caretaker has a bucket. The roofer has a bill.",
                Options = (s, c) => new[]
                {
                    O("Call the roofer", "Done properly", () => { s.Members(1f); return "An hour of hammering, and the hall is dry."; }, c.Amount),
                    O("The bucket will do", "Free, if the weather holds", () => { if (s.Luck(0.55f)) return "The sun comes out. The bucket gets a place of honour."; s.Members(-5f); return "Two days of rain. Members bring rubber boots, and no smiles."; }),
                } },
            new StoryKind { Id = "mock", Title = "The rival is laughing",
                Fits = (s, c) => { var r = s._sim.League.Rival(s.ArchRivalId); if (r == null || !s._sim.LeagueEnabled || s._sim.Club.Players.Count == 0) return false; c.ClubId = r.Id; return true; },
                Text = (s, c) => { var (w, l) = s.RecordAgainst(c.ClubId); return $"{s._sim.League.Rival(c.ClubId)?.Name} have put a picture of your hall on their notice board, with the words \"Museum of table tennis\".{(w + l > 0 ? $" (Matches so far: {w} won, {l} lost.)" : "")}"; },
                Options = (s, c) => new[]
                {
                    O("Hang it in the changing room", "The squad burns to play", () => { s.Squad(6f); return "Nobody says a word. The next training is the loudest of the year."; }),
                    O("Send them a museum ticket", "Good for the name", () => { s.Rep(1f); return "The whole league laughs, and this time not about you."; }),
                    O("Ignore it", "Nothing changes", () => "After a week they take it down."),
                } },
            new StoryKind { Id = "quarrel", Title = "Not at the same table",
                Fits = (s, c) => s.TwoPlayers(c),
                Text = (s, c) => $"{s.N(c)} and {s.Player(c.OtherId)?.Name} are not talking any more. It started with a net ball and nobody said sorry.",
                Options = (s, c) => new[]
                {
                    O("Make them play doubles", "Works, or it doesn't", () => { if (s.Luck(0.6f)) { s.Mood(c.PlayerId, 7f); s.Mood(c.OtherId, 7f); return "After an hour they are laughing. After two they have a handshake of their own."; } s.Mood(c.PlayerId, -6f); s.Mood(c.OtherId, -6f); return "They play the ball past each other on purpose. It gets worse."; }),
                    O($"{s.N(c)} is right", "One is happy, one is not", () => { s.Mood(c.PlayerId, 6f); s.Mood(c.OtherId, -9f); return $"{s.Player(c.OtherId)?.Name} slams the door."; }),
                    O("They are grown-ups", "It will pass, slowly", () => { s.Mood(c.PlayerId, -3f); s.Mood(c.OtherId, -3f); return "For some days it is very quiet in training."; }),
                } },
            new StoryKind { Id = "charity", Title = "A night for a good cause",
                Fits = (s, c) => { if (s._sim.Club.Reputation < 8f) return false; c.Amount = s.Sum(0.9f, 150); return true; },
                Text = (s, c) => "The children's hospital asks whether your club would hold a charity tournament.",
                Options = (s, c) => new[]
                {
                    O("Yes, a big one", "Costs money, very good for the name", () => { s.Rep(2.2f); s.Members(2f); return "The hall is packed until midnight. The hospital gets a new playroom."; }, c.Amount),
                    O("Give a signed bat", "A small gesture", () => { s.Rep(0.5f); return "The bat brings a surprising sum at the auction."; }),
                    O("Not this year", "Nothing changes", () => "They thank you for the answer."),
                } },
            new StoryKind { Id = "film", Title = "Action!",
                Fits = (s, c) => { if (s._sim.Club.Reputation < 15f) return false; c.Amount = s.Sum(1f, 200); return true; },
                Text = (s, c) => "A film crew needs a table tennis hall for one day. The members would have to stay at home.",
                Options = (s, c) => new[]
                {
                    O("Roll the camera", $"+${c.Amount:N0}, members grumble", () => { s.Money(c.Amount, "Film crew"); s.Members(-4f); return "The hero misses the ball 34 times. The members would have hit it."; }),
                    O("Only if members may join in", $"+${c.Amount / 2:N0}, members love it", () => { s.Money(c.Amount / 2, "Film crew"); s.Members(4f); return "Twelve members are in the film. You can almost see them."; }),
                    O("The hall belongs to the members", "Nothing changes", () => "They film in the badminton hall. The ball flies badly there."),
                } },
            new StoryKind { Id = "wallet", Title = "Found under the bench",
                Fits = (s, c) => { c.Amount = s.Sum(0.4f, 90); return true; },
                Text = (s, c) => $"The cleaner has found a wallet: ${c.Amount:N0} and no name in it.",
                Options = (s, c) => new[]
                {
                    O("Put up a notice", "Honest", () => { if (s.Luck(0.3f)) { s.Money(c.Amount, "Finder's reward"); s.Rep(0.5f); return $"It belongs to a shop owner, who gives the whole ${c.Amount:N0} to the club!"; } s.Rep(0.8f); return "A visitor gets it back and tells everybody about it."; }),
                    O("Into the coffee fund", "Nobody will know. Or will they?", () => { s.Money(c.Amount, "Coffee fund"); if (s.Luck(0.5f)) return "The coffee is excellent this month."; s.Rep(-2f); return "The owner comes back and asks. It gets around."; }),
                    O("Leave it at the desk", "Nothing changes", () => "On the next day it is gone. Hopefully with its owner."),
                } },
            new StoryKind { Id = "early", Title = "The key question",
                Fits = (s, c) => s.Someone(c),
                Text = (s, c) => $"{s.N(c)} asks for a key to the hall, to practise serves before breakfast.",
                Options = (s, c) => new[]
                {
                    O("Here is the key", "More practice, less sleep", () => { s._sim.Club.NudgeSkill(c.PlayerId, 0.8f); s._sim.Club.NudgeFreshness(c.PlayerId, -15f); s.Mood(c.PlayerId, 6f); return "The neighbours know now what a serve sounds like at six in the morning."; }),
                    O("Only at weekends", "A little practice", () => { s._sim.Club.NudgeSkill(c.PlayerId, 0.3f); s.Mood(c.PlayerId, 2f); return $"{s.N(c)} is there on Saturday, before the birds."; }),
                    O("Sleep is training too", "Fresh, but not amused", () => { s._sim.Club.NudgeFreshness(c.PlayerId, 8f); s.Mood(c.PlayerId, -2f); return $"{s.N(c)} sleeps in, and dreams of serves."; }),
                } },
        };

        static string FirstName(string full) { int i = full.IndexOf(' '); return i > 0 ? full.Substring(0, i) : full; }

        // ---------------------------------------------------------------- Save

        internal StoriesSaveData ToSaveData()
        {
            var d = new StoriesSaveData { rngState = _rng.State, nextDay = _nextDay, apart = _apart, pickedSeason = _pickedSeason, promise = _promise, archRival = ArchRivalId, recent = new List<string>(_recent) };
            foreach (var r in _record) d.record.Add(new RecordSaveData { club = r.Key, won = r.Value.won, lost = r.Value.lost });
            if (Open != null) d.open = new StoryCaseSaveData { id = Open.Id, player = Open.PlayerId, other = Open.OtherId, club = Open.ClubId, amount = Open.Amount, name = Open.Name, expires = Open.ExpiresDay };
            return d;
        }

        internal void Restore(StoriesSaveData d)
        {
            _recent.Clear(); _record.Clear(); Open = null;
            bool had = d != null && d.rngState != 0;
            d = d ?? new StoriesSaveData();
            if (had) _rng.Restore(d.rngState);
            _nextDay = had ? d.nextDay : Math.Max(FirstDay, _sim.Day + 3);
            _apart = Math.Max(0, d.apart); _pickedSeason = had ? d.pickedSeason : -1; _promise = d.promise;
            _sim.League.ArchRivalId = _sim.League.Rival(d.archRival) != null ? d.archRival : 0;
            if (d.recent != null) foreach (var id in d.recent) if (Kind(id) != null) _recent.Add(id);
            if (d.record != null) foreach (var r in d.record) if (r != null) _record[r.club] = (Math.Max(0, r.won), Math.Max(0, r.lost));
            var o = d.open;
            if (o != null && Kind(o.id) != null)
            {
                var c = new StoryCase { Id = o.id, PlayerId = o.player, OtherId = o.other, ClubId = o.club, Amount = Math.Max(0, o.amount), Name = o.name ?? "", ExpiresDay = Math.Min(o.expires, _sim.Day + OpenDays) };
                if (StillFits(c)) Open = c;
            }
            Changed?.Invoke();
        }
    }
}
