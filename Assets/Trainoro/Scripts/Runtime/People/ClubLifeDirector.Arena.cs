using System.Collections.Generic;
using Trainoro.Simulation;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// MATCH-006 (DR-131): the people and the rallies of a coached league match in its arena. <see cref="LiveMatch"/> has already
    /// decided who wins a point; here it is played to that end, each in their own way (<see cref="RallyPlanner"/>): the players
    /// run to the ball and the ball lands where the stroke sent it. The club stands still meanwhile. Everything here belongs to
    /// the arena scene and goes with it.
    /// </summary>
    public partial class ClubLifeDirector
    {
        /// <summary>The arena table's id for listening (DR-029).</summary>
        public const int ArenaTableId = 900001;

        sealed class ArenaShow
        {
            public ArenaInfo info;
            public Transform root;
            public Person[] ours, theirs;
            public Person coach, otherCoach, umpire;
            public Person you; // MATCH-007: a spectator, with the squad players who came along
            public readonly List<Person> friends = new List<Person>();
            public readonly List<Person> crowd = new List<Person>();
            public CrowdFigures figures; // the back rows of a big arena
            public AudioSource murmur;
            public int us = -1, them = -1;
            public bool usWin, playing;
            public float flight = 0.7f;
            public int next = 7000; // body picks
        }

        ArenaShow _arena;
        TableSlot _arenaSlot;

        public bool InArena => _arena != null;
        /// <summary>You, at the barrier.</summary>
        public Person ArenaCoach => _arena?.coach;
        /// <summary>The point being shown is still on.</summary>
        public bool ArenaPlaying => _arena != null && _arena.playing;
        public bool ArenaBusy => _arena != null && (Away(PlayerOf(true)) || Away(PlayerOf(false)));
        static bool Away(Person p) => p != null && p.IsAway;
        int OpponentId(LiveMatch m) { foreach (var r in _sim.League.Clubs) if (r.Name == m.Opponent) return r.Id; return -1; }

        // ---------------------------------------------------------------- In and out

        /// <summary>Spectators with a body and movements of their own; the rest are light figures.</summary>
        const int RealPeople = 24;

        /// <summary>Fills the arena with people, a few each frame (the screen is black meanwhile).</summary>
        /// <param name="team">MATCH-009: the bought club's team we coach (null: the main squad).</param>
        /// <param name="visit">MATCH-007: two other clubs play, and you sit on <paramref name="seats"/>.</param>
        public IEnumerator<object> EnterArena(ArenaInfo info, LiveMatch m, int crowd, ArenaVisit visit = null, WatchSeats seats = null, RivalClub team = null)
        {
            _arenaKit = true; _arenaTeam = team; ApplyKits(); // MATCH-009: our side's shirts
            foreach (var p in _pool) if (p.Current != Person.State.Pooled) p.SetSpeedFactor(0f);
            var show = new ArenaShow { info = info, root = new GameObject("People").transform };
            show.root.SetParent(info.transform, false);
            var nav = info.gameObject.GetComponent<NavMeshSurface>();
            if (nav == null) nav = info.gameObject.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.BuildNavMesh();
            yield return null;

            _arena = show;
            show.ours = new Person[m.Ours.Count]; show.theirs = new Person[m.Theirs.Count];
            for (int i = 0; i < show.ours.Length; i++) show.ours[i] = ArenaPlayer(m.Ours[i], visit != null ? _hostShirt : _squadShirt);
            if (visit != null) DressBoth(visit.homeLogo, visit.awayLogo, visit.homeId, visit.awayId);
            else DressRivals(_sim.EmblemOf(m, _sim.League), OpponentId(m)); // CLUB-LOGO: their own colours and badge
            for (int i = 0; i < show.theirs.Length; i++) show.theirs[i] = ArenaPlayer(m.Theirs[i], _rivalShirt);
            yield return null;

            if (visit != null)
            {
                show.coach = ArenaPerson(null, _hostShirt);
                show.coach.Dress(Outfit.Sport, 2, 0, _hostShirt);
                StandAt(show.coach, info.coach);
                EnterVisitors(show, visit, seats);
            }
            else if ((show.coach = CreateManager(show.root)) != null)
            {
                show.coach.BeginDriven(Snap(info.coach.position), info.coach.eulerAngles.y);
                DressManager(show.coach);
            }
            show.otherCoach = ArenaPerson(null, _rivalShirt);
            show.otherCoach.Dress(Outfit.Sport, 2, 0, _rivalShirt);
            StandAt(show.otherCoach, info.otherCoach);
            show.umpire = ArenaPerson(null, memberShirt);
            show.umpire.Wear(Outfit.Street);
            SeatAt(show.umpire, info.umpire);
            yield return null;

            // The taken seats are spread over the stands; in a big arena only the front ones get real people.
            var back = new List<int>();
            int real = info.crowdSit.Length > 0 ? RealPeople : int.MaxValue;
            int places = info.seats.Length, wanted = Mathf.Min(crowd, places);
            for (int i = 0, taken = 0; i < places && taken < wanted; i++)
            {
                if ((places - i) * Random.value > wanted - taken) continue;
                if (taken >= real) { back.Add(i); taken++; continue; }
                var p = ArenaPerson(null, visitorShirt);
                p.Wear(Outfit.Street);
                SeatAt(p, info.seats[i]);
                show.crowd.Add(p);
                if (++taken % 4 == 0) yield return null;
            }
            show.figures = CrowdFigures.Create(info, back, show.root, visit != null ? 3 : 1);
            _arenaSlot = new TableSlot
            {
                itemId = ArenaTableId, spotA = info.spotA.position, spotB = info.spotB.position, centre = info.Centre, reachable = true, paused = true,
            };
        }

        /// <summary>Everybody forgets the arena; its scene (with the people in it) is unloaded by the caller.</summary>
        public void LeaveArena()
        {
            if (_arenaKit) { _arenaKit = false; _arenaTeam = null; ApplyKits(); } // MATCH-009
            if (_arena == null) return;
            ClubAudio.Loop(ref _arena.murmur, Sfx.CrowdMurmur, Vector3.zero, false);
            if (_arenaSlot != null && _arenaSlot.ball != null) Destroy(_arenaSlot.ball);
            _arenaSlot = null;
            _arena = null; _answer = null;
            _visit = null; _fanFlag = null; _waving.Clear(); ArenaMood = 0f;
        }

        Person ArenaPerson(string name, Material shirt, int? id = null)
        {
            bool? female = name != null ? NameGenerator.IsFemale(name) : (bool?)null;
            int index = _arena.next;
            var own = PlayerBody(id, name); // KI-230: as on their portrait
            if (_kit != null && own == null)
                for (int i = 0; i < 60; i++)
                {
                    var body = _kit.BodyFor(index + i);
                    if (body != null && !body.coach && (female == null || body.female == female)) { index += i; break; }
                }
            _arena.next = index + 1;
            var p = Person.Create(_arena.root, skinMaterial, memberShirt, batMaterial, index, _kit, batModel, own);
            p.Spawn(Snap(_arena.info.coach.position), false, shirt);
            p.SetBatVisible(false);
            p.SetSpeedFactor(1f);
            p.DisplayName = name;
            return p;
        }

        Person ArenaPlayer(LiveMatch.Fighter f, Material shirt)
        {
            var p = ArenaPerson(f.Name, shirt, f.Id);
            var t = new TechniqueParticipant { name = f.Name, level = f.Skill < 30f ? SkillLevel.Intermediate : SkillLevel.Advanced };
            SessionPlanner.Repertoire(TechCat, t.level, true, new SimRandom((uint)(f.Name.GetHashCode() | 1)), t.serves);
            p.Technique = t;
            return p;
        }

        static void SeatAt(Person p, Transform at)
        {
            var pos = at.position;
            float floor = at.root.position.y;
            p.Sit(new Vector3(pos.x, floor, pos.z), at.forward, pos.y - floor);
        }

        static void StandAt(Person p, Transform at)
        {
            p.ArriveAt(Snap(at.position));
            p.StandFacing(at.position + at.forward);
        }

        // ---------------------------------------------------------------- Who plays

        Person PlayerOf(bool ours)
        {
            var side = ours ? _arena.ours : _arena.theirs; int i = ours ? _arena.us : _arena.them;
            return side != null && i >= 0 && i < side.Length ? side[i] : null;
        }

        /// <summary>These two are at the table, the others on their benches (−1: nobody). Behind a cut: nobody walks.</summary>
        public void ArenaPair(int us, int them)
        {
            if (_arena == null) return;
            var a = _arena;
            a.us = us; a.them = them; a.playing = false;
            _arenaSlot.pair = null; _arenaSlot.phase = RallyPhase.None; _arenaSlot.paused = true;
            if (_arenaSlot.ball != null) _arenaSlot.ball.SetActive(false);
            for (int side = 0; side < 2; side++)
            {
                var people = side == 0 ? a.ours : a.theirs; var bench = side == 0 ? a.info.benchUs : a.info.benchThem;
                int seat = 0;
                for (int i = 0; i < people.Length; i++)
                {
                    var p = people[i];
                    p.CancelAway(); p.Gesture(0, 0f);
                    if (i == (side == 0 ? us : them))
                    {
                        p.ArriveAt(side == 0 ? _arenaSlot.spotA : _arenaSlot.spotB);
                        p.SetBatVisible(true);
                        p.PlayFacing(_arenaSlot.centre);
                        p.BeginReady();
                    }
                    else { p.SetBatVisible(false); if (seat < bench.Length) SeatAt(p, bench[seat++]); }
                }
            }
            var x = PlayerOf(true); var y = PlayerOf(false);
            if (x == null || y == null) return;
            _arenaSlot.pair = new Pair { a = x, b = y, table = _arenaSlot, playUntil = float.MaxValue, arrivedA = true, arrivedB = true, since = Time.time, squad = true };
            x.Owner = y.Owner = _arenaSlot.pair;
        }

        // ---------------------------------------------------------------- A point

        /// <summary>How each style of opponent plays.</summary>
        public static MatchTactic WayOf(PlayStyle s) => s == PlayStyle.Attacker ? MatchTactic.Attack : s == PlayStyle.Defender ? MatchTactic.Defend : MatchTactic.Balanced;

        /// <summary>Shows one point: who serves, who wins it, and how both play.</summary>
        public void ArenaPoint(bool usServe, bool usWin, MatchTactic ourWay, MatchTactic theirWay)
        {
            var t = _arenaSlot;
            if (_arena == null || t.pair == null) return;
            t.pair.a.Technique.way = ourWay; t.pair.b.Technique.way = theirWay;
            t.pair.a.Gesture(0, 0f); t.pair.b.Gesture(0, 0f);
            _arena.usWin = usWin;
            _arena.playing = true;
            t.aServed = usServe;
            t.hitsLeft = RallyLength(ourWay, theirWay, Random.value);
            t.phase = RallyPhase.None;
            t.paused = false;
        }

        /// <summary>Hits after the serve: attackers finish early, defenders keep the ball coming.</summary>
        public static int RallyLength(MatchTactic a, MatchTactic b, float roll)
        {
            int D(MatchTactic w) => w == MatchTactic.Defend ? 2 : w == MatchTactic.Attack ? -1 : 0;
            return Mathf.Max(2, 3 + D(a) + D(b) + Mathf.FloorToInt(Mathf.Clamp01(roll) * 3.999f));
        }

        void ArenaPlanServe(TableSlot t, bool aServes)
        {
            var pl = t.planner;
            pl.MaxHits = t.hitsLeft;
            pl.PointTo = _arena.usWin;
            t.shot = pl.Serve(aServes);
            t.land = LandWorld(t, t.shot);
            t.pair.a.SideStep(0f, 0.3f); t.pair.b.SideStep(0f, 0.3f);
        }

        /// <summary>The server's bat has met the ball (from t.hitFrom).</summary>
        void ArenaServed(TableSlot t)
        {
            if (t.shot.outcome != ShotOutcome.In) { StartError(t, t.shot, t.hitFrom); return; }
            ArenaLaunch(t);
        }

        /// <summary>A defender plays this far (m) behind their usual place; a lob is hit from further away.</summary>
        static float StepBack(MatchTactic way, StrokeKind k) =>
            k == StrokeKind.FhLob ? 1.3f : way != MatchTactic.Defend ? 0f : k == StrokeKind.FhPush || k == StrokeKind.BhPush ? 0.1f : 0.8f;

        /// <summary>Seconds from bat to bat.</summary>
        static float FlightSeconds(in Shot s)
        {
            if (s.high) return 1.25f;
            switch (s.kind)
            {
                case StrokeKind.Serve: return s.shortBall ? 0.85f : 0.7f;
                case StrokeKind.FhSmash: return 0.42f;
                case StrokeKind.FhTopspin: case StrokeKind.BhTopspin: case StrokeKind.FhCounter: case StrokeKind.BhCounter: return 0.58f;
                case StrokeKind.FhFlick: case StrokeKind.BhFlick: case StrokeKind.FhDrive: case StrokeKind.BhDrive: return 0.62f;
                case StrokeKind.FhPush: case StrokeKind.BhPush: return 0.85f;
                case StrokeKind.FhChop: case StrokeKind.BhChop: return 0.95f;
                default: return 0.68f;
            }
        }

        const float MaxStep = 1.35f;

        /// <summary>The ball leaves the bat: over its landing place on to where the other player meets it; they are on their way.</summary>
        void ArenaLaunch(TableSlot t, float late = 0f)
        {
            var hitter = t.shot.byA ? t.pair.a : t.pair.b; var receiver = t.shot.byA ? t.pair.b : t.pair.a;
            bool past = t.shot.winner, forehand = t.shot.landX < 76f;
            StrokeKind kind;
            if (past) kind = forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive;
            else { t.next = t.planner.Next(); kind = t.next.kind; }

            float back = StepBack(receiver.Technique.way, kind);
            var f = FrameFor(t, t.shot.byA);
            f.Local(t.hitFrom, out float x0, out float y0, out _);
            f.Local(receiver.ContactFrom(kind, 0f), out float batX, out float batY, out float batZ); // in the middle
            float y1 = batY + back, landX = t.shot.landX / 100f - BallPhysics.TableWidth / 2f, landY = t.shot.landY / 100f;
            float x1 = landX + (landX - x0) / Mathf.Max(0.4f, landY - y0) * (y1 - landY);
            float step = Mathf.Clamp(batX - x1, -MaxStep, MaxStep); // they face the hitter: their right is the frame's left
            t.lineTo = f.World(batX - step, y1, batZ);
            t.newFlight = false;
            t.rallyT = 0f;
            t.bounceU = 1f; // until the first frame of the flight works it out
            _arena.flight = FlightSeconds(t.shot);
            if (past) step -= Mathf.Sign(step - receiver.Side) * 0.6f; // too late
            receiver.SideStep(step, _arena.flight * 0.8f, back);
            receiver.StrokeIn(kind, _arena.flight - late + (past ? 0.05f : 0f));
            hitter.SideStep(hitter.Side * 0.3f, 0.5f, StepBack(hitter.Technique.way, StrokeKind.FhBlock) * 0.5f);
        }

        void ArenaFly(TableSlot t, float speed)
        {
            float before = t.rallyT;
            t.rallyT += Time.deltaTime * speed / _arena.flight;
            if (t.rallyT >= 1f)
            {
                if (t.shot.winner)
                {
                    t.ball.transform.position = t.lineTo;
                    t.missFrom = t.lineTo;
                    t.phase = RallyPhase.Missed; t.phaseT = 0f;
                    return;
                }
                float late = (t.rallyT - 1f) * _arena.flight;
                t.towardsB = !t.towardsB;
                t.serve = false;
                t.hitFrom = t.lineTo;
                t.shot = t.next;
                (t.shot.byA ? t.pair.a : t.pair.b).Swing();
                ClubAudio.Play(StrokeSounds.Contact(t.shot.kind), t.hitFrom);
                if (t.shot.outcome != ShotOutcome.In) { StartError(t, t.shot, t.hitFrom); return; }
                ArenaLaunch(t, late);
                t.rallyT = late / _arena.flight;
                before = 0f;
            }
            var pos = PlannedFlight(t, t.shot, t.hitFrom, t.lineTo, t.rallyT);
            t.ball.transform.position = pos;
            if (before < t.bounceU && t.rallyT >= t.bounceU) ClubAudio.Play(PlannedBounce(t), pos);
            else if (t.shot.IsServe && before < RallyModel.ServeBounceAt && t.rallyT >= RallyModel.ServeBounceAt) ClubAudio.Play(Sfx.BallTable, pos);
        }

        /// <summary>The ball is dead: the winner is pleased, the other one isn't, and the crowd claps.</summary>
        void ArenaPointOver(TableSlot t)
        {
            var winner = _arena.usWin ? t.pair.a : t.pair.b; var loser = _arena.usWin ? t.pair.b : t.pair.a;
            winner.SideStep(0f, 0.6f); loser.SideStep(0f, 0.6f);
            if (Random.value < 0.7f) winner.Gesture(CharacterKit.FistPump, CharacterKit.FistPumpSeconds);
            if (Random.value < 0.45f) loser.Gesture(CharacterKit.Frustrated, CharacterKit.FrustratedSeconds);
            foreach (var p in _arena.friends) if (_visit != null && _arena.usWin == _visit.ticket.ForHome) p.React(CharacterKit.Clap, Random.Range(1.2f, 2f));
            if (ArenaReact(CharacterKit.Clap, 2f, (_arena.usWin ? 0.5f : 0.25f) + 0.3f * ArenaMood) > 0) ClubAudio.Play(Sfx.CrowdApplause, CrowdPlace);
        }

        /// <summary>The ball has rolled out: the scoreboard may go on.</summary>
        void ArenaRest(TableSlot t) { t.paused = true; _arena.playing = false; }

        Vector3 CrowdPlace => _arena.crowd.Count > 0 ? _arena.crowd[_arena.crowd.Count / 2].transform.position + Vector3.up : _arena.info.Centre;

        int ArenaReact(int state, float seconds, float share)
        {
            int n = 0;
            if (_arena.figures != null) _arena.figures.React(state == CharacterKit.Cheer, seconds, share);
            foreach (var p in _arena.crowd)
            {
                if (p.Reacting || Random.value >= share) continue;
                p.React(state, seconds * Random.Range(0.85f, 1.15f));
                n++;
            }
            return n;
        }

        // ---------------------------------------------------------------- Between the points

        /// <summary>A game (or the match) is over: the winner's side cheers.</summary>
        public void ArenaGameOver(bool usWon, bool match)
        {
            if (_arena == null) return;
            var w = PlayerOf(usWon); var l = PlayerOf(!usWon);
            w?.Gesture(CharacterKit.WinCelebrate, CharacterKit.MatchEndSeconds);
            l?.Gesture(CharacterKit.LossStand, CharacterKit.MatchEndSeconds);
            foreach (var p in usWon ? _arena.ours : _arena.theirs) if (p != w) p.React(CharacterKit.Cheer, match ? 5f : 2.5f);
            if (ArenaReact(CharacterKit.Cheer, match ? 5f : 3f, usWon ? 0.8f : 0.3f) > 0) ClubAudio.Play(Sfx.CrowdCheer, CrowdPlace);
        }

        /// <summary>Your bench calls something to the court.</summary>
        public void ArenaBenchCall()
        {
            if (_arena == null) return;
            for (int i = 0; i < _arena.ours.Length; i++) if (i != _arena.us) _arena.ours[i].React(CharacterKit.Cheer, 1.6f);
            ClubAudio.Ui(Sfx.UiConfirm);
        }

        /// <summary>Both players of the last game shake hands beside the net.</summary>
        public void ArenaHandshake()
        {
            if (_arena != null && _arenaSlot.pair != null) ShakeHands(_arenaSlot.pair.a, _arenaSlot.pair.b, _arenaSlot, _arena.info.coach.position); // your side: the umpire sits on the other
        }

        /// <summary>MATCH-010: what you say in the time-out, and after <paramref name="pause"/> seconds the player's answer; then both go back.</summary>
        public void ArenaTalk(string sentence, string answer, float pause, float seconds)
        {
            if (_arena == null || _arenaSlot.pair == null) return;
            var p = _arenaSlot.pair.a;
            if (_arena.coach != null) { Say(_arena.coach, sentence, pause); _arena.coach.Gesture(CharacterKit.Talk, pause); }
            _answer = answer; _answerAt = Time.time + pause; _answerFor = seconds - pause;
            p.ReturnIn(seconds); _arenaSlot.pair.b.ReturnIn(seconds);
        }
        string _answer; float _answerAt, _answerFor;

        /// <summary>Time-out: our player comes to you at the barrier, the other one to their coach.</summary>
        public void ArenaTimeout(float seconds)
        {
            if (_arena == null || _arenaSlot.pair == null) return;
            var i = _arena.info;
            Come(_arenaSlot.pair.a, _arena.coach != null ? _arena.coach.transform.position : i.coach.position, seconds);
            Come(_arenaSlot.pair.b, i.otherCoach.position, seconds);
            _arena.coach?.TalkTowards(_arenaSlot.pair.a.transform.position, seconds + 2f);
        }

        /// <summary>Round the table's corner to the place inside the barrier nearest to <paramref name="coach"/>, listen.</summary>
        void Come(Person p, Vector3 coach, float seconds)
        {
            var i = _arena.info; var c = i.Centre;
            var to = i.transform.InverseTransformVector(coach - c); var from = i.transform.InverseTransformVector(p.transform.position - c);
            const float room = 0.75f, clear = 1.75f; // from the barrier; from the table's middle, beside it
            to.x -= Mathf.Sign(to.x) * 0.8f; // a step towards the middle: not hidden behind your own figure
            to.x = Mathf.Clamp(to.x, -i.courtHalfX + room, i.courtHalfX - room);
            to.z = Mathf.Clamp(to.z, -i.courtHalfZ + room, i.courtHalfZ - room);
            _mpPath.Clear();
            if (Mathf.Abs(to.x) < Mathf.Abs(from.x)) _mpPath.Add(c + i.transform.TransformVector(new Vector3(from.x, 0f, Mathf.Sign(to.z) * clear)));
            _mpPath.Add(c + i.transform.TransformVector(new Vector3(to.x, 0f, to.z)));
            p.SideStep(0f, 0.2f);
            p.GoAway(_mpPath, coach, CharacterKit.Listen, seconds, c);
        }

        // ---------------------------------------------------------------- Frame

        /// <summary>The club stands still; the arena runs at real pace.</summary>
        void UpdateArena()
        {
            if (_arenaSlot == null || _arena.info == null) return;
            AnimateTable(_arenaSlot, 1f);
            UpdateSpeech();
            if (_answer != null && Time.time >= _answerAt) { var who = PlayerOf(true); if (who != null) Say(who, _answer, _answerFor + 1.5f); _answer = null; }
            ClubAudio.Loop(ref _arena.murmur, Sfx.CrowdMurmur, CrowdPlace, _arena.crowd.Count > 0);
            // MATCH-007: louder in a good mood, hushed when the umpire has asked for quiet.
            float loud = _arena.info.loudness * (_visit == null ? 1f : Time.time < _quietUntil ? 0.3f : 0.7f + 0.6f * ArenaMood);
            if (_arena.murmur != null) _arena.murmur.volume = Mathf.Clamp01(_arena.murmur.volume * loud);
            UpdateVisitors();
        }
    }
}
