using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// MATCH-001 (DR-061): home league matches in the tournament hall of the shown hall. Spectators walk in the day
    /// before and sit on the stands; a home and an away player rally at the competition table while the others sit on
    /// the team bench; the crowd claps after points and cheers after games (<see cref="MatchDayModel"/> paces it).
    /// Purely visual: tickets, results and reputation come from the simulation (League).
    /// </summary>
    public partial class ClubLifeDirector
    {
        [Header("Match days (MATCH-001)")]
        [Tooltip("At most this many spectators are drawn (mobile budget; the simulation still counts every ticket).")]
        public int maxSpectatorsShown = 30;
        [Tooltip("MATCH-004: match players move this many times walking speed (× game speed) between bench and table.")]
        [SerializeField, Min(0.5f)] float matchPlayerHurry = 2f;
        [Tooltip("Share of the seated crowd that claps after a point / cheers after a home game.")]
        [Range(0f, 1f)] public float clapShare = 0.35f, cheerShare = 0.6f;

        /// <summary>The match table's id for listening (DR-029): above any placed item's id.</summary>
        public const int MatchTableId = 900000;

        /// <summary>Owner of the match-day figures (spectators, bench players).</summary>
        sealed class MatchCrowd { }
        readonly MatchCrowd _crowdTag = new MatchCrowd();

        class MatchSeat
        {
            public Vector3 seat, approach, facing;
            public float lift;
            public Person taken;
        }

        readonly List<MatchSeat> _standSeats = new List<MatchSeat>(), _teamSeats = new List<MatchSeat>();
        TableSlot _matchSlot;
        readonly List<Person> _crowdPool = new List<Person>();
        readonly List<Person> _spectators = new List<Person>(), _benchPlayers = new List<Person>();
        Pair _matchPair;
        int _showDay = int.MinValue, _showGames, _showTarget;
        MatchResult _showResult;
        string _showOrder = "";
        float _nextArrive;
        MatchResult _starting;
        AudioSource _murmur;
        Vector3 _standCentre;
        // MATCH-003: the show is a hosted tournament (bracket known from its day).
        bool _showTour;
        TournamentResult _tourResult;
        int _debugTourDay = int.MinValue;
        TournamentResult _debugTour;
        // Debug (context menu): a made-up home match starting tomorrow.
        int _debugDay = int.MinValue;
        MatchResult _debugResult;

        static bool IsMatchMarker(string name) => name.StartsWith("Stand_") || name.StartsWith("Match_") || name.StartsWith("Team_");

        /// <summary>The match-day figures in the hall (for tapping).</summary>
        IEnumerable<Person> MatchPeople()
        {
            foreach (var p in _crowdPool) if (p.Current != Person.State.Pooled) yield return p;
        }

        /// <summary>Is the tournament audience heard (a spectator, a match player or the match table is in focus)?</summary>
        bool CrowdHeard => FocusTable == MatchTableId;

        /// <summary>Reads the stand seats, team bench seats and the match table's two play spots of a working tournament hall.</summary>
        void BuildMatchSpots()
        {
            foreach (var p in _crowdPool) if (p.Current != Person.State.Pooled) { p.Owner = null; p.Despawn(); }
            _spectators.Clear(); _benchPlayers.Clear();
            _standSeats.Clear(); _teamSeats.Clear();
            _matchPair = null;
            if (_matchSlot != null && _matchSlot.ball != null) Destroy(_matchSlot.ball);
            _matchSlot = null;
            _showDay = int.MinValue;
            var root = _hall.transform.Find(VisitSpotsPath);
            if (root == null) return;
            Vector3? a = null, b = null;
            var sum = Vector3.zero;
            foreach (Transform t in root)
            {
                if (t.name.StartsWith("Match_A")) { a = Snap(t.position); continue; }
                if (t.name.StartsWith("Match_B")) { b = Snap(t.position); continue; }
                bool stand = t.name.StartsWith("Stand_Seat"), team = t.name.StartsWith("Team_Seat");
                if (!stand && !team) continue;
                if (!FirstReachableApproach(t, out var approach)) continue;
                var lp = t.localPosition;
                var facing = t.forward; facing.y = 0f;
                var s = new MatchSeat { seat = root.TransformPoint(new Vector3(lp.x, 0f, lp.z)), approach = approach, facing = facing.normalized, lift = Mathf.Max(0f, lp.y) };
                if (stand) { _standSeats.Add(s); sum += s.seat; } else _teamSeats.Add(s);
            }
            if (_standSeats.Count > 0) _standCentre = sum / _standSeats.Count + Vector3.up;
            if (a.HasValue && b.HasValue)
                _matchSlot = new TableSlot { itemId = MatchTableId, spotA = a.Value, spotB = b.Value, centre = (a.Value + b.Value) * 0.5f, reachable = true };
        }

        /// <summary>Everyone of the match day goes (another hall is shown, or the rooms are rebuilt).</summary>
        void ResetMatchDay()
        {
            foreach (var p in _crowdPool) if (p.Current != Person.State.Pooled) { p.Owner = null; p.Despawn(); }
            _spectators.Clear(); _benchPlayers.Clear();
            foreach (var s in _standSeats) s.taken = null;
            foreach (var s in _teamSeats) s.taken = null;
            System.Array.Clear(_waitSlots, 0, _waitSlots.Length);
            _homePeople = _awayPeople = null;
            if (_matchSlot != null) { _matchSlot.pair = null; if (_matchSlot.ball != null) Destroy(_matchSlot.ball); _matchSlot.ball = null; }
            _matchPair = null;
            _showDay = int.MinValue;
            ShowBoard(false);
            ClubAudio.Loop(ref _murmur, Sfx.CrowdMurmur, Vector3.zero, false);
        }

        [ContextMenu("MATCH-001: show a home match from tomorrow (debug)")]
        void DebugMatchTomorrow()
        {
            if (_sim == null) return;
            int home = Random.Range(2, 6), away = home == 5 ? Random.Range(0, 5) : 5;
            _debugDay = _sim.Day + 1;
            _debugResult = new MatchResult { Day = _debugDay, HomeId = League.Us, AwayId = -1, HomeGames = home, AwayGames = away, Spectators = 30 };
            Debug.Log($"[Trainoro] MATCH-001 debug: home match on day {_debugDay}, {home}–{away}.");
        }

        [ContextMenu("MATCH-003: show a hosted tournament from tomorrow (debug)")]
        void DebugTournamentTomorrow()
        {
            if (_sim == null) return;
            _debugTourDay = _sim.Day + 1;
            _debugTour = DebugBracket(_debugTourDay);
            Debug.Log($"[Trainoro] MATCH-003 debug: hosted tournament on day {_debugTourDay}, won by {_debugTour.WinnerName}.");
        }

        /// <summary>A made-up 16-player bracket: our lineup and the rivals' best, random winners.</summary>
        TournamentResult DebugBracket(int day)
        {
            var entries = new List<(string name, int club)>();
            foreach (var p in _sim.League.OurLineup(_sim.Club)) if (entries.Count < 2) entries.Add((p.Name, League.Us));
            foreach (var r in _sim.League.Rivals) foreach (var p in League.Best(r, 2)) entries.Add((p.Name, r.Id));
            while (entries.Count < 16) entries.Add((NameGenerator.FirstName(_nameSeed++), -1));
            if (entries.Count > 16) entries.RemoveRange(16, entries.Count - 16);
            var t = new TournamentResult { Day = day, Hosted = true, Spectators = 60 };
            (string name, int club) runner = default;
            while (entries.Count > 1)
            {
                var games = new List<TournamentMatch>(); var next = new List<(string, int)>();
                for (int i = 0; i + 1 < entries.Count; i += 2)
                {
                    bool aWon = Random.value < 0.5f;
                    games.Add(new TournamentMatch { NameA = entries[i].name, NameB = entries[i + 1].name, ClubA = entries[i].club, ClubB = entries[i + 1].club, AWon = aWon });
                    if (entries.Count == 2) runner = aWon ? entries[i + 1] : entries[i];
                    next.Add(aWon ? entries[i] : entries[i + 1]);
                }
                t.Rounds.Add(games); entries = next;
            }
            t.WinnerName = entries[0].name; t.WinnerClubId = entries[0].club;
            t.RunnerUpName = runner.name; t.RunnerUpClubId = runner.club;
            return t;
        }

        void UpdateMatchDay(float speed)
        {
            foreach (var p in _crowdPool) if (p.Current != Person.State.Pooled) p.SetSpeedFactor(speed);
            // MATCH-004: players jog between the bench and the table and keep up with the game speed (games last seconds).
            float hurry = speed <= 0f ? 0f : matchPlayerHurry * Mathf.Max(1f, _clock != null ? _clock.Speed : 1f);
            if (_matchPair != null) { if (Alive(_matchPair.a)) _matchPair.a.SetSpeedFactor(hurry); if (Alive(_matchPair.b)) _matchPair.b.SetSpeedFactor(hurry); }
            foreach (var p in _benchPlayers) if (Alive(p)) p.SetSpeedFactor(hurry);
            FaceBoard(); // also while paused (the camera still moves)
            bool running = _showDay != int.MinValue;
            if (speed <= 0f) { ClubAudio.Loop(ref _murmur, Sfx.CrowdMurmur, _standCentre, false); return; }

            int today = _sim.Day;
            float now = today + (_clock != null ? _clock.DayProgress : 0f);
            bool here = _sim.Venue == _hall.State && _matchSlot != null && _standSeats.Count > 0;
            int day = 0; MatchResult res = null;
            bool found;
            if (_debugDay != int.MinValue && MatchDayModel.Phase(now, _debugDay) != MatchShowPhase.None)
            {
                found = true; day = _debugDay; res = now >= _debugDay ? _debugResult : null;
            }
            else
            {
                if (_debugDay != int.MinValue && now > _debugDay) _debugDay = int.MinValue;
                found = here && MatchDayModel.Find(_sim.League, _sim.Club, today, out day, out res);
            }
            // MATCH-003: a hosted tournament, when no home league match is on.
            bool tour = false; TournamentResult tres = null;
            if (!found && _debugTourDay != int.MinValue && MatchDayModel.Phase(now, _debugTourDay) != MatchShowPhase.None)
            {
                found = tour = true; day = _debugTourDay; tres = now >= _debugTourDay ? _debugTour : null;
            }
            else if (!found)
            {
                if (_debugTourDay != int.MinValue && now > _debugTourDay) _debugTourDay = int.MinValue;
                if (here && MatchDayModel.FindTournament(_sim.League, _sim.Club, today, out day, out tres)) found = tour = true;
            }
            if (found && _matchSlot == null) found = false; // the debug show needs a tournament hall too
            var phase = found ? MatchDayModel.Phase(now, day) : MatchShowPhase.None;

            if (phase == MatchShowPhase.None || phase == MatchShowPhase.Leaving)
            {
                if (phase == MatchShowPhase.None) ShowBoard(false); // the final stays up while people leave
                if (running) EndShow();
                ClubAudio.Loop(ref _murmur, Sfx.CrowdMurmur, _standCentre, false);
                return;
            }
            if (!running || _showDay != day || _showTour != tour) StartShow(day, res, tour);
            if (tour && tres != null && _tourResult == null)
            {
                _tourResult = tres;
                int days = Mathf.Max(1, _sim.League.Settings.hostedTournamentDays);
                if (tres.Spectators > 0) _showTarget = MatchDayModel.Shown(tres.Spectators / days, _standSeats.Count, maxSpectatorsShown);
            }
            if (!tour && res != null && _showResult == null)
            {
                _showResult = res;
                _showOrder = MatchDayModel.Order(res);
                if (res.Spectators > 0) _showTarget = MatchDayModel.Shown(res.Spectators, _standSeats.Count, maxSpectatorsShown);
            }

            // Spectators: walk in over the arrival day; anyone still to come once play starts is simply there.
            if (_spectators.Count < _showTarget)
            {
                if (phase == MatchShowPhase.Playing) while (_spectators.Count < _showTarget && AddSpectator(seated: true)) { }
                else if (Time.time >= _nextArrive)
                {
                    float arriveSeconds = MatchDayModel.ArriveDays * (_clock != null ? _clock.SecondsPerDay / Mathf.Max(0.25f, _clock.Speed) : 5f);
                    _nextArrive = Time.time + Mathf.Clamp(arriveSeconds * 0.7f / Mathf.Max(1, _showTarget), 0.15f, 1.5f);
                    AddSpectator(seated: false);
                }
            }

            if (phase == MatchShowPhase.Playing && _showResult != null)
            {
                int games = MatchDayModel.GamesShown(now, day, _showOrder.Length);
                while (_showGames < games) OnGameDone(_showGames++, _showOrder.Length);
                if (_showGames != _namedGame && _showGames < _showOrder.Length) NameTablePlayers(_showGames);
            }
            if (phase == MatchShowPhase.Playing && _tourResult != null)
            {
                int rounds = _tourResult.Rounds.Count;
                int done = MatchDayModel.GamesShown(now, day, rounds);
                while (_showGames < done) OnRoundDone(_showGames++, rounds);
                if (_showGames != _namedGame && _showGames < rounds) NameRound(_showGames);
            }
            UpdateBoard(phase);

            int seated = 0;
            foreach (var p in _spectators) if (p.Current == Person.State.Sitting) seated++;
            ClubAudio.Loop(ref _murmur, Sfx.CrowdMurmur, _standCentre, seated > 0 && CrowdHeard);
        }

        void StartShow(int day, MatchResult res, bool tour)
        {
            if (_showDay != int.MinValue) EndShow();
            _showDay = day;
            _showTour = tour;
            _tourResult = null;
            _showGames = 0;
            _showResult = null; // set right after (also the target from its ticket count)
            _showOrder = "";
            _starting = res;
            _nextArrive = 0f;
            _namedGame = -1;
            _boardKey = -2;
            _showTarget = MatchDayModel.Shown(_sim.League.Spectators(_sim.Club, 1f), _standSeats.Count, maxSpectatorsShown);
            if (_debugDay == day && !tour) _showTarget = MatchDayModel.Shown(_debugResult.Spectators, _standSeats.Count, maxSpectatorsShown);
            if (tour) _showTarget = MatchDayModel.Shown(_sim.League.Spectators(_sim.Club, _sim.League.Settings.hostedTournamentCrowd), _standSeats.Count, maxSpectatorsShown);
            SpawnMatchPlayers();
        }

        /// <summary>The home lineup and the visitors' best: the first of each play at the table, the others sit on the team bench.</summary>
        void SpawnMatchPlayers()
        {
            var home = new List<string>();
            foreach (var p in _sim.League.OurLineup(_sim.Club)) home.Add(p.Name);
            var away = new List<string>();
            var next = _sim.League.NextOpponentPairing();
            var rival = _showTour ? (_sim.League.Rivals.Count > 0 ? _sim.League.Rivals[Random.Range(0, _sim.League.Rivals.Count)] : null) // tournament: renamed per round
                : _sim.League.Rival(_starting != null ? _starting.AwayId : next.HasValue ? next.Value.away : -1);
            if (rival != null) foreach (var p in League.Best(rival, _sim.League.Settings.teamSize)) away.Add(p.Name);
            while (home.Count < 3) home.Add(NameGenerator.FirstName(_nameSeed++));
            while (away.Count < 3) away.Add(NameGenerator.FirstName(_nameSeed++));
            _homeNames = home.ToArray(); _awayNames = away.ToArray();
            _rivalName = rival != null ? rival.Name : "Visitors";

            var a = CrowdPerson(); if (a == null) return;
            a.Spawn(WayIn(_matchSlot.spotA), false, _squadShirt);
            var b = CrowdPerson();
            if (b == null) { a.Despawn(); return; }
            b.Spawn(WayIn(_matchSlot.spotB), true, visitorShirt);
            a.DisplayName = home[0]; b.DisplayName = away[0];
            _homePeople = new Person[3]; _awayPeople = new Person[3];
            _homePeople[0] = a; _awayPeople[0] = b;
            var pair = new Pair { a = a, b = b, table = _matchSlot, playUntil = float.MaxValue, since = Time.time, squad = true };
            a.Owner = b.Owner = pair;
            _matchPair = pair;
            _matchSlot.pair = pair;
            _matchSlot.rallyT = 0f; _matchSlot.towardsB = true;
            a.WalkTo(_matchSlot.spotA, _ => { pair.arrivedA = true; StartRallyWhenBoth(pair, _matchSlot); });
            b.WalkTo(_matchSlot.spotB, _ => { pair.arrivedB = true; StartRallyWhenBoth(pair, _matchSlot); });

            for (int i = 1; i < 3; i++)
            {
                _homePeople[i] = BenchPlayer(home[i], _squadShirt, false);
                _awayPeople[i] = BenchPlayer(away[i], visitorShirt, true);
            }
        }

        /// <summary>A match player who isn't at the table: comes in and sits on the team bench (or waits beside it).</summary>
        Person BenchPlayer(string name, Material shirt, bool visitor, float wayIn = WayInMetres)
        {
            var p = CrowdPerson(); if (p == null) return null;
            p.Spawn(WayIn(OffTableSpot(p, peek: true), wayIn), visitor, shirt);
            p.DisplayName = name;
            SendOff(p);
            return p;
        }

        // ---------------------------------------------------------------- Players swapping between games (MATCH-004)

        readonly Person[] _waitSlots = new Person[8];
        Person[] _homePeople, _awayPeople;

        /// <summary>Where an off-table player goes: a free team-bench seat, else a place standing beside the bench (or the court).</summary>
        Vector3 OffTableSpot(Person p, bool peek)
        {
            foreach (var s in _teamSeats) if (s.taken == null || s.taken == p) { if (!peek) s.taken = p; return s.approach; }
            int slot = System.Array.IndexOf(_waitSlots, p);
            if (slot < 0) { slot = System.Array.IndexOf(_waitSlots, null); if (slot < 0) slot = 0; }
            if (!peek) _waitSlots[slot] = p;
            return WaitSpot(slot);
        }

        /// <summary>Standing places in a row in front of the team bench; without a bench, beside the court at the table's side.</summary>
        Vector3 WaitSpot(int k)
        {
            Vector3 basePos, facing;
            if (_teamSeats.Count > 0)
            {
                basePos = Vector3.zero; facing = Vector3.zero;
                foreach (var s in _teamSeats) { basePos += s.approach; facing += s.facing; }
                basePos /= _teamSeats.Count; facing = facing.sqrMagnitude > 0.001f ? facing.normalized : Vector3.forward;
                basePos += facing * 0.7f;
            }
            else
            {
                var along = (_matchSlot.spotB - _matchSlot.spotA); along.y = 0f;
                facing = Vector3.Cross(Vector3.up, along.normalized);
                basePos = _matchSlot.centre + facing * 2.2f;
            }
            var right = Vector3.Cross(Vector3.up, facing);
            return Snap(basePos + right * (0.65f * (k - 3.5f)));
        }

        /// <summary>Sends <paramref name="p"/> to the bench (or a waiting place) and sits / stands them there.</summary>
        void SendOff(Person p)
        {
            Rise(p);
            p.Owner = _crowdTag;
            if (!_benchPlayers.Contains(p)) _benchPlayers.Add(p);
            var target = OffTableSpot(p, peek: false);
            p.WalkTo(target, x =>
            {
                foreach (var s in _teamSeats) if (s.taken == x) { x.Sit(s.seat, s.facing, s.lift); return; }
                if (_matchSlot != null) x.StandFacing(_matchSlot.centre);
            });
        }

        /// <summary>Gets <paramref name="p"/> up from a team-bench seat or waiting place, freeing it.</summary>
        void Rise(Person p)
        {
            foreach (var s in _teamSeats)
                if (s.taken == p) { if (p.Current == Person.State.Sitting) p.Sit(s.approach, s.facing); s.taken = null; }
            for (int i = 0; i < _waitSlots.Length; i++) if (_waitSlots[i] == p) _waitSlots[i] = null;
            p.StandUp();
        }

        /// <summary>
        /// <paramref name="incoming"/> takes side A (or B) of the match table; whoever stood there goes to the bench, or home
        /// when <paramref name="outgoingLeaves"/> says so (knocked out of a tournament). Play stops until both are in place.
        /// </summary>
        void PutAtTable(bool sideA, Person incoming, System.Func<Person, bool> outgoingLeaves = null)
        {
            var pair = _matchPair;
            if (pair == null || incoming == null || _matchSlot == null) return;
            var current = sideA ? pair.a : pair.b;
            if (current == incoming) return;
            if (current != null)
            {
                if (outgoingLeaves != null && outgoingLeaves(current)) { _benchPlayers.Remove(current); WalkOut(current, null); }
                else SendOff(current);
            }
            if (sideA && pair.b == incoming) { pair.b = null; pair.arrivedB = false; } // changes ends (tournament)
            if (!sideA && pair.a == incoming) { pair.a = null; pair.arrivedA = false; }
            Rise(incoming);
            _benchPlayers.Remove(incoming);
            incoming.Owner = pair;
            var slot = _matchSlot;
            if (sideA) { pair.a = incoming; pair.arrivedA = false; } else { pair.b = incoming; pair.arrivedB = false; }
            StartRallyWhenBoth(pair, slot); // the one staying waits, facing the table
            incoming.WalkTo(sideA ? slot.spotA : slot.spotB, x =>
            {
                if (pair.leaving || _matchPair != pair) return;
                if (sideA && pair.a == x) pair.arrivedA = true;
                else if (!sideA && pair.b == x) pair.arrivedB = true;
                else return;
                StartRallyWhenBoth(pair, slot);
            });
        }

        bool AddSpectator(bool seated)
        {
            MatchSeat seat = null; int free = 0;
            foreach (var s in _standSeats) if (s.taken == null && Random.Range(0, ++free) == 0) seat = s; // a random free seat
            if (seat == null) return false;
            var p = CrowdPerson(); if (p == null) return false;
            p.Spawn(seated ? seat.approach : WayIn(seat.approach), true, visitorShirt);
            p.Wear(Outfit.Street); // they came to watch
            p.SetBatVisible(false);
            p.Owner = _crowdTag;
            p.DisplayName = NameGenerator.FirstName(_nameSeed++);
            seat.taken = p;
            _spectators.Add(p);
            if (seated) p.Sit(seat.seat, seat.facing, seat.lift);
            else p.WalkTo(seat.approach, x => { if (seat.taken == x) x.Sit(seat.seat, seat.facing, seat.lift); });
            return true;
        }

        /// <summary>Everyone stands up and walks out; the seats are free again.</summary>
        void EndShow()
        {
            _showDay = int.MinValue;
            if (_matchPair != null)
            {
                _matchPair.leaving = true;
                if (_matchSlot != null && _matchSlot.pair == _matchPair) _matchSlot.pair = null;
                foreach (var p in new[] { _matchPair.a, _matchPair.b }) WalkOut(p, null);
                _matchPair = null;
            }
            foreach (var p in _benchPlayers) WalkOut(p, _teamSeats);
            foreach (var p in _spectators) WalkOut(p, _standSeats);
            _benchPlayers.Clear(); _spectators.Clear();
            foreach (var s in _standSeats) s.taken = null;
            foreach (var s in _teamSeats) s.taken = null;
            System.Array.Clear(_waitSlots, 0, _waitSlots.Length);
            _homePeople = _awayPeople = null;
        }

        void WalkOut(Person p, List<MatchSeat> seats)
        {
            if (p == null || p.Current == Person.State.Pooled) return;
            if (seats == null || seats == _teamSeats) Rise(p); // frees a team-bench seat or waiting place (MATCH-004)
            else if (p.Current == Person.State.Sitting)
                foreach (var s in seats)
                    if (s.taken == p) { p.Sit(s.approach, s.facing); break; } // step down to the floor in front of the seat
            p.StandUp();
            p.Owner = _crowdTag;
            p.WalkTo(WayIn(p.transform.position), x => x.Despawn(), leaving: true);
        }

        /// <summary>
        /// Where match-day people appear and go: <see cref="WayInMetres"/> back along the walk from the club's entrance to
        /// <paramref name="target"/>. A game day is only seconds long, too short to cross the whole building (DR-061).
        /// </summary>
        Vector3 WayIn(Vector3 target, float metres = WayInMetres)
        {
            if (!UnityEngine.AI.NavMesh.CalculatePath(_entrance, target, UnityEngine.AI.NavMesh.AllAreas, _path) || _path.corners.Length < 2) return _entrance;
            var c = _path.corners;
            float left = metres;
            for (int i = c.Length - 1; i > 0; i--)
            {
                float leg = Vector3.Distance(c[i], c[i - 1]);
                if (leg >= left) return Vector3.Lerp(c[i], c[i - 1], left / Mathf.Max(0.001f, leg));
                left -= leg;
            }
            return c[0];
        }

        const float WayInMetres = 7f;
        /// <summary>MATCH-004: a tournament player not yet in the hall appears this close to the table (games are seconds long).</summary>
        const float SwapInMetres = 3f;

        /// <summary>A free match-day figure (a member body, never a coach's), made on demand.</summary>
        Person CrowdPerson()
        {
            foreach (var p in _crowdPool) if (p.Current == Person.State.Pooled) return p;
            if (_crowdPool.Count >= maxSpectatorsShown + 8) return null;
            int n = _crowdPool.Count, index = 2000 + n * 7;
            if (_kit != null)
                for (int i = 0; i < 60; i++)
                {
                    var body = _kit.BodyFor(2000 + n * 7 + i);
                    if (body != null && !body.coach) { index = 2000 + n * 7 + i; break; }
                }
            var created = Person.Create(_peopleRoot, skinMaterial, memberShirt, batMaterial, index, _kit, batModel);
            created.name = $"MatchDay_{n}";
            _crowdPool.Add(created);
            return created;
        }

        // ---------------------------------------------------------------- Live scoreboard (MATCH-001)

        string[] _homeNames, _awayNames;
        string _rivalName;
        int _namedGame = -1, _boardKey = -2;
        GameObject _board;
        TextMeshPro _boardTop, _boardBottom;
        Material _boardMaterial;

        /// <summary>The two at the table stand for whoever plays the current game (game k = home k / 3 v away k % 3).</summary>
        void NameTablePlayers(int k)
        {
            _namedGame = k;
            if (_matchPair == null || _homeNames == null) return;
            var (i, j) = MatchDayModel.Pairing(k);
            // MATCH-004: the players of game k walk to the table; the others go to the bench.
            if (_homePeople != null && i < _homePeople.Length && Alive(_homePeople[i])) PutAtTable(true, _homePeople[i]);
            else if (i < _homeNames.Length) _matchPair.a.DisplayName = _homeNames[i];
            if (_awayPeople != null && j < _awayPeople.Length && Alive(_awayPeople[j])) PutAtTable(false, _awayPeople[j]);
            else if (j < _awayNames.Length) _matchPair.b.DisplayName = _awayNames[j];
            // The next game's players get ready beside the table (games are seconds long).
            if (_showResult != null && k + 1 < _showOrder.Length && _homePeople != null && _awayPeople != null)
            {
                var (ni, nj) = MatchDayModel.Pairing(k + 1);
                if (ni < _homePeople.Length) StageNext(true, _homePeople[ni]);
                if (nj < _awayPeople.Length) StageNext(false, _awayPeople[nj]);
            }
        }

        string ClubName(int id) => id == League.Us ? _sim.Club.Name : _sim.League.Rival(id)?.Name ?? "Guest";

        /// <summary>MATCH-003: the two at the table play round <paramref name="k"/>'s featured game (names and shirts).</summary>
        void NameRound(int k)
        {
            _namedGame = k;
            var m = MatchDayModel.Featured(_tourResult, k);
            if (_matchPair == null || m == null) return;
            // MATCH-004: the featured game's players come to the table; whoever is out of the tournament goes home.
            var still = new HashSet<string>();
            foreach (var g in _tourResult.Rounds[k]) { still.Add(g.NameA); still.Add(g.NameB); }
            System.Func<Person, bool> knockedOut = x => !still.Contains(x.DisplayName);
            var pa = TourPlayer(m.NameA, m.ClubA, _matchSlot.spotA);
            var pb = TourPlayer(m.NameB, m.ClubB, _matchSlot.spotB);
            KeepEnds(ref pa, ref pb);
            if (pa != null) PutAtTable(true, pa, knockedOut); else if (_matchPair.a != null) { _matchPair.a.DisplayName = m.NameA; _matchPair.a.SetShirt(Shirt(m.ClubA)); }
            if (pb != null) PutAtTable(false, pb, knockedOut); else if (_matchPair.b != null) { _matchPair.b.DisplayName = m.NameB; _matchPair.b.SetShirt(Shirt(m.ClubB)); }
            foreach (var x in _benchPlayers.ToArray()) if (knockedOut(x)) { _benchPlayers.Remove(x); WalkOut(x, _teamSeats); }
            // The next round's featured players get ready beside the table.
            var next = MatchDayModel.Featured(_tourResult, k + 1);
            if (next != null)
            {
                var na = TourPlayer(next.NameA, next.ClubA, NextUpSpot(true), stage: true);
                var nb = TourPlayer(next.NameB, next.ClubB, NextUpSpot(false), stage: true);
                KeepEnds(ref na, ref nb);
                StageNext(true, na);
                StageNext(false, nb);
            }
        }

        Material Shirt(int clubId) => clubId == League.Us ? _squadShirt : visitorShirt;
        static bool Alive(Person p) => p != null && p.Current != Person.State.Pooled;

        /// <summary>MATCH-004: the person playing as <paramref name="name"/> in a tournament: already here, else one who comes in close to the table.</summary>
        Person TourPlayer(string name, int clubId, Vector3 spot, bool stage = false)
        {
            if (_matchPair != null && _matchPair.a != null && _matchPair.a.DisplayName == name) return _matchPair.a;
            if (_matchPair != null && _matchPair.b != null && _matchPair.b.DisplayName == name) return _matchPair.b;
            foreach (var x in _benchPlayers) if (x.DisplayName == name && Alive(x)) { x.SetShirt(Shirt(clubId)); return x; }
            var p = CrowdPerson(); if (p == null) return null;
            p.Spawn(WayIn(spot, SwapInMetres), clubId != League.Us, Shirt(clubId));
            p.DisplayName = name;
            if (stage) { p.Owner = _crowdTag; _benchPlayers.Add(p); }
            return p;
        }

        /// <summary>MATCH-004: a player who stays on keeps their end of the table (no walking round it between games).</summary>
        void KeepEnds(ref Person a, ref Person b)
        {
            if (_matchPair == null) return;
            if ((a != null && a == _matchPair.b) || (b != null && b == _matchPair.a)) { var t = a; a = b; b = t; }
        }

        /// <summary>MATCH-004: the place beside the table's end <paramref name="sideA"/> where the next game's player waits.</summary>
        Vector3 NextUpSpot(bool sideA)
        {
            var spot = sideA ? _matchSlot.spotA : _matchSlot.spotB;
            var along = _matchSlot.spotB - _matchSlot.spotA; along.y = 0f; along.Normalize();
            var side = Vector3.Cross(Vector3.up, along);
            if (_teamSeats.Count > 0 && Vector3.Dot(_teamSeats[0].approach - _matchSlot.centre, side) < 0f) side = -side; // the bench side
            return Snap(spot + side * 1.4f + (sideA ? along : -along) * 0.3f);
        }

        /// <summary>MATCH-004: <paramref name="p"/> plays next at end A (or B): leaves the bench and stands ready beside it.</summary>
        void StageNext(bool sideA, Person p)
        {
            if (!Alive(p) || _matchPair == null || p == _matchPair.a || p == _matchPair.b) return;
            Rise(p);
            p.Owner = _crowdTag;
            if (!_benchPlayers.Contains(p)) _benchPlayers.Add(p);
            p.WalkTo(NextUpSpot(sideA), x => x.StandFacing(_matchSlot.centre));
        }

        /// <summary>MATCH-003: round <paramref name="k"/> is over: a cheer when our player won its featured game, applause otherwise.</summary>
        void OnRoundDone(int k, int total)
        {
            var m = MatchDayModel.Featured(_tourResult, k);
            bool ours = m != null && m.WinnerClub == League.Us;
            bool last = k == total - 1;
            if (ours)
            {
                if (React(CharacterKit.Cheer, 3.0f, last ? 0.9f : cheerShare) > 0 && CrowdHeard) ClubAudio.Play(Sfx.CrowdCheer, _standCentre);
                if (last) foreach (var p in _benchPlayers) p.React(CharacterKit.Cheer, 3.0f);
            }
            else if (React(CharacterKit.Clap, 2.0f, last ? 0.7f : clapShare) > 0 && CrowdHeard) ClubAudio.Play(Sfx.CrowdApplause, _standCentre, last ? 0.8f : 0.6f);
        }

        /// <summary>Refreshes the board's text when the score or phase changes (no allocations otherwise).</summary>
        void UpdateBoard(MatchShowPhase phase)
        {
            if (_matchSlot == null) { ShowBoard(false); return; }
            bool known = _showTour ? _tourResult != null : _showResult != null;
            int key = (int)phase * 100 + (known ? _showGames : 99);
            ShowBoard(true);
            if (key == _boardKey) return;
            _boardKey = key;
            var (top, bottom) = _showTour
                ? MatchDayModel.TournamentBoard(phase, _sim.Club.Name, _tourResult, _showGames, ClubName)
                : MatchDayModel.Board(phase, _sim.Club.Name, _rivalName, _showOrder, _showGames, _homeNames, _awayNames);
            _boardTop.text = top;
            _boardBottom.text = bottom;
            _board.transform.position = _matchSlot.centre + Vector3.up * BoardHeight;
        }

        /// <summary>Hung this high over the match table (the tournament hall's walls are 5 m).</summary>
        const float BoardHeight = 4.2f;

        void ShowBoard(bool on)
        {
            if (on && _board == null) BuildBoard();
            if (_board != null && _board.activeSelf != on) _board.SetActive(on);
        }

        /// <summary>A dark panel with two lines of text; it turns to the camera (tycoon view and walk mode alike).</summary>
        void BuildBoard()
        {
            _board = new GameObject("MatchScoreboard");
            _board.transform.SetParent(_peopleRoot, false);
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Panel";
            Destroy(panel.GetComponent<Collider>());
            panel.transform.SetParent(_board.transform, false);
            panel.transform.localScale = new Vector3(2.8f, 1.05f, 0.06f);
            _boardMaterial = new Material(ballMaterial) { name = "ScoreboardPanel" };
            var dark = new Color(0.06f, 0.07f, 0.09f);
            _boardMaterial.color = dark;
            if (_boardMaterial.HasProperty("_BaseColor")) _boardMaterial.SetColor("_BaseColor", dark);
            // Matte: seen from above, a glossy panel mirrors the bright sky and reads light grey.
            if (_boardMaterial.HasProperty("_Smoothness")) _boardMaterial.SetFloat("_Smoothness", 0f);
            if (_boardMaterial.HasProperty("_Metallic")) _boardMaterial.SetFloat("_Metallic", 0f);
            if (_boardMaterial.HasProperty("_EnvironmentReflections")) { _boardMaterial.SetFloat("_EnvironmentReflections", 0f); _boardMaterial.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            if (_boardMaterial.HasProperty("_SpecularHighlights")) { _boardMaterial.SetFloat("_SpecularHighlights", 0f); _boardMaterial.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            var r = panel.GetComponent<Renderer>();
            r.sharedMaterial = _boardMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _boardTop = BoardText("Score", new Vector3(0f, 0.17f, -0.04f), new Vector2(2.6f, 0.55f), 4.2f, Color.white);
            _boardBottom = BoardText("Now", new Vector3(0f, -0.3f, -0.04f), new Vector2(2.6f, 0.3f), 2.2f, new Color(1f, 0.78f, 0.25f));
        }

        TextMeshPro BoardText(string name, Vector3 at, Vector2 size, float maxSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_board.transform, false);
            go.transform.localPosition = at;
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = size;
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.5f; // TMP world text: size 1 is about 0.1 m
            t.fontSizeMax = maxSize;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        void FaceBoard()
        {
            if (_board == null || !_board.activeSelf) return;
            var cam = Camera.main;
            if (cam == null) return;
            var fwd = cam.transform.forward;
            _board.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up); // TMP reads from −forward: towards the camera
        }

        /// <summary>A rally at the match table ended: part of the crowd claps.</summary>
        void OnMatchPoint()
        {
            if (React(CharacterKit.Clap, 2.0f, clapShare) > 0 && CrowdHeard) ClubAudio.Play(Sfx.CrowdApplause, _standCentre, 0.7f);
        }

        /// <summary>Game <paramref name="k"/> of <paramref name="total"/> is over: a cheer for a home win, polite applause otherwise.</summary>
        void OnGameDone(int k, int total)
        {
            bool homeWon = k < _showOrder.Length && _showOrder[k] == 'H';
            bool last = k == total - 1;
            if (homeWon)
            {
                if (React(CharacterKit.Cheer, 3.0f, last ? 0.9f : cheerShare) > 0 && CrowdHeard) ClubAudio.Play(Sfx.CrowdCheer, _standCentre);
            }
            else if (React(CharacterKit.Clap, 2.0f, last ? 0.5f : clapShare * 0.6f) > 0 && CrowdHeard) ClubAudio.Play(Sfx.CrowdApplause, _standCentre, 0.6f);
            if (last && homeWon) foreach (var p in _benchPlayers) p.React(CharacterKit.Cheer, 3.0f);
        }

        /// <summary>A random <paramref name="share"/> of the seated, not already reacting spectators react; how many did.</summary>
        int React(int state, float seconds, float share)
        {
            int n = 0;
            foreach (var p in _spectators)
            {
                if (p.Current != Person.State.Sitting || p.Reacting || Random.value >= share) continue;
                p.React(state, seconds * Random.Range(0.85f, 1.15f));
                n++;
            }
            return n;
        }
    }
}
