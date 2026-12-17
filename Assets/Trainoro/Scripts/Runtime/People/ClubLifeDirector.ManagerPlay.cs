using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-006: the manager plays (walk mode, PLAY). You take the nearer player's place at a table; they step aside and
    /// watch. Each ball coming to you is read ("short · backspin · to your backhand"), you choose a stroke, and the press
    /// is also the timing tap against a closing ring; <see cref="ManagerRally"/> judges it. You serve by picking one of
    /// four serves and hitting the toss on time. "Show by playing" (from a CHECK's fix question) is the same game: 3 good
    /// shots of 5 lower the player's fault as a coach's demonstration does.
    /// </summary>
    public partial class ClubLifeDirector
    {
        TableSlot _mpTable;
        Pair _mpPair;
        Person _mpManager, _mpReplaced;
        bool _mpIsA;
        TechniqueParticipant _mpPart, _mpReplacedPart;
        List<SessionBlock> _mpOldPlan;
        object _mpManagerOwner;
        // The ball coming to you.
        bool _mpIncoming;
        Shot _mpIncomingShot;
        float _mpRingFrom, _mpRingAt;
        PlayChoice? _mpChoice;
        float? _mpPressAt;
        // Your serve.
        bool _mpServeReady, _mpServing;
        // "Show by playing".
        TechniqueParticipant _mpDemoFor;
        Person _mpDemoPerson;
        FaultId _mpDemoFault;
        bool _mpDemo;
        int _mpDemoShots, _mpDemoGood;
        float _mpStopAt = -1f;

        static readonly List<SessionBlock> GameOnly = new List<SessionBlock> { new SessionBlock { kind = BlockKind.Game, share = 1f } };

        /// <summary>The manager is playing at a table.</summary>
        public bool ManagerPlaying => _mpTable != null;
        public int MpYou { get; private set; }
        public int MpThem { get; private set; }
        /// <summary>The last stroke's verdict (with the coach's why when it went wrong).</summary>
        public string MpFeedback { get; private set; }
        public bool MpFeedbackGood { get; private set; }
        /// <summary>Choose a stroke now (a ball is coming to you and you haven't pressed yet).</summary>
        public bool MpChoosing => _mpIncoming && !_mpPressAt.HasValue;
        /// <summary>What you read off the coming ball.</summary>
        public string MpRead => _mpIncoming ? ManagerRally.Read(_mpIncomingShot, TechCat) : null;
        /// <summary>Your serve: pick one (the game waits).</summary>
        public bool MpChooseServe => _mpTable != null && _mpStopAt < 0f && !_mpServeReady && !_mpServing && _mpTable.phase == RallyPhase.None && _mpTable.aServed == _mpIsA;
        /// <summary>The toss is up: hit it on time.</summary>
        public bool MpServing => _mpServing && !_mpPressAt.HasValue;
        /// <summary>KI-104: your serve is on, from picking it until the bat meets the ball (the HIT button stays up).</summary>
        public bool MpServeTurn => _mpServeReady || _mpServing;
        /// <summary>KI-104: players at your table show no mood icon while you play (seen close, it covered the game).</summary>
        public bool MpAtTable(Person p) => _mpPair != null && p != null && (p == _mpPair.a || p == _mpPair.b || p == _mpManager);
        /// <summary>The timing ring: 1 when the ball was hit, 0 when the press is perfect (below 0: late).</summary>
        public float MpRing01 => (_mpIncoming || _mpServing) && _mpRingAt > _mpRingFrom ? (_mpRingAt - Time.time) / (_mpRingAt - _mpRingFrom) : -1f;
        /// <summary>Where your bat meets the ball (world), for the ring.</summary>
        public Vector3 MpContact => _mpManager == null ? Vector3.zero : _mpServing ? _mpManager.ServeContact : _mpManager.NextContact;
        public string MpOpponent => _mpTable == null ? null : (_mpIsA ? _mpPair.b : _mpPair.a).DisplayName;
        /// <summary>"Showing Ravi: 2 of 3 good (4 shots left)"; null when not a demonstration.</summary>
        public string MpDemoText => !_mpDemo ? null
            : $"Showing {_mpDemoPerson.DisplayName}: {_mpDemoGood} of {ManagerRally.DemoGood} good shots ({ManagerRally.DemoShots - _mpDemoShots} left)";

        bool Playable(TableSlot t) =>
            t.pair != null && !t.pair.leaving && !t.pair.robotDrill && t.pair.playUntil > 0f && t.pair.arrivedA && t.pair.arrivedB
            && t.coaching == null && t != _matchSlot && !t.outOfOrder && t != _checkTable && !t.paused
            && t.pair.a.HasStrokes && t.pair.b.HasStrokes && !t.pair.a.PlayerDriven && !t.pair.b.PlayerDriven;

        /// <summary>The nearest table within <paramref name="range"/> where the manager could play (null: none).</summary>
        TableSlot NearestPlayableTable(Vector3 from, float range)
        {
            TableSlot best = null;
            float bestD = range * range;
            foreach (var t in _tables.Values)
            {
                if (!Playable(t)) continue;
                var d = t.centre - from; d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = t; }
            }
            return best;
        }

        /// <summary>A table the manager could play at nearby (for the PLAY button).</summary>
        public bool CanPlayNear(Vector3 from, float range) => !ManagerPlaying && TechCat != null && NearestPlayableTable(from, range) != null;

        /// <summary>
        /// PLAY: takes the nearer player's place at the nearest table (or <paramref name="replace"/>'s). Null when it
        /// started, else why not.
        /// </summary>
        public string StartManagerPlay(Person manager, Vector3 from, float range, Person replace = null)
        {
            if (ManagerPlaying) return "You're already playing.";
            if (manager == null || !manager.PlayerDriven || !manager.HasStrokes) return "You can't play here.";
            TableSlot t = null;
            if (replace != null) { foreach (var s in _tables.Values) if (s.pair != null && (s.pair.a == replace || s.pair.b == replace)) t = s; }
            else t = NearestPlayableTable(from, range);
            if (t == null || !Playable(t)) return "No game near you to join.";
            if (!EnsureSession(t)) return "No game near you to join.";
            var pair = t.pair;
            _mpIsA = replace != null ? pair.a == replace
                : (pair.a.transform.position - from).sqrMagnitude <= (pair.b.transform.position - from).sqrMagnitude;
            _mpTable = t; _mpPair = pair; _mpManager = manager;
            _mpReplaced = _mpIsA ? pair.a : pair.b;
            _mpReplacedPart = Participant(_mpReplaced, pair);
            var spot = _mpIsA ? t.spotA : t.spotB;
            // They step aside and watch (where a coach's player waits during a demonstration).
            var along = _mpIsA ? t.spotB - t.spotA : t.spotA - t.spotB; along.y = 0f; along.Normalize();
            var aside = spot + Vector3.Cross(Vector3.up, along) * 1.1f - along * 0.4f;
            var centre = t.centre;
            _mpReplaced.BeginReady();
            _mpReplaced.WalkTo(aside, q => q.StandFacing(centre));
            // You take the bat and their place.
            manager.ArriveAt(spot);
            manager.SetBatVisible(true);
            manager.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
            manager.PlayFacing(centre);
            _mpPart = new TechniqueParticipant { name = "You", level = SkillLevel.Advanced };
            _mpPart.serves.AddRange(ManagerRally.Serves);
            manager.Technique = _mpPart;
            manager.ShowFault(FaultLook.None, 0f);
            _mpManagerOwner = manager.Owner;
            manager.Owner = pair; // one of the pair now (a pair whose member isn't theirs is sent home, KI-052)
            if (_mpIsA) pair.a = manager; else pair.b = manager;
            if (pair.playUntil > 0f && pair.playUntil < Time.time + 10f) pair.playUntil = Time.time + 10f;
            if (_mpIsA) t.planner.A = _mpPart; else t.planner.B = _mpPart;
            t.planner.Flawless = _mpPart; // no random misses of yours: your choice and timing decide (MpHit)
            t.plannedA = pair.a; t.plannedB = pair.b;
            _mpOldPlan = t.plan;
            t.plan = GameOnly; t.block = -1;
            t.phase = RallyPhase.None; t.paused = false;
            t.aServed = !_mpIsA; // they serve first: read it
            manager.BeginReady();
            (_mpIsA ? pair.b : pair.a).BeginReady();
            MpYou = MpThem = 0;
            _mpIncoming = _mpServeReady = _mpServing = false;
            _mpChoice = null; _mpPressAt = null; _mpStopAt = -1f;
            _mpDemo = false;
            Feedback($"You took {_mpReplaced.DisplayName}'s place. {MpOpponent} serves first: read the ball, pick a stroke on time.", true);
            return null;
        }

        /// <summary>"Show by playing": you take <paramref name="p"/>'s place; 3 good shots of 5 lower their fault.</summary>
        public string StartDemoPlay(Person manager, Person p, FaultId fault)
        {
            var why = StartManagerPlay(manager, manager != null ? manager.transform.position : Vector3.zero, 99f, p);
            if (why != null) return why;
            _mpDemo = true;
            _mpDemoFor = p.Technique;
            _mpDemoPerson = p;
            _mpDemoFault = fault;
            _mpDemoShots = _mpDemoGood = 0;
            Say(p, "Show me, then.", 3f);
            Feedback($"Show {p.DisplayName}: play {ManagerRally.DemoGood} good shots of {ManagerRally.DemoShots}.", true);
            return null;
        }

        /// <summary>STOP: you hand the bat back; the player returns to their place.</summary>
        public void StopManagerPlay()
        {
            var t = _mpTable;
            var pair = _mpPair;
            var manager = _mpManager;
            var replaced = _mpReplaced;
            _mpTable = null; _mpPair = null; _mpManager = null; _mpReplaced = null;
            _mpIncoming = _mpServeReady = _mpServing = false; _mpDemo = false; _mpStopAt = -1f;
            Time.timeScale = 1f;
            if (t == null) return;
            if (pair != null)
            {
                bool wasA = pair.a == manager;
                if (pair.a == manager) pair.a = replaced;
                if (pair.b == manager) pair.b = replaced;
                if (t.planner != null)
                {
                    if (t.planner.A == _mpPart) t.planner.A = _mpReplacedPart;
                    if (t.planner.B == _mpPart) t.planner.B = _mpReplacedPart;
                    t.planner.Flawless = null;
                }
                t.plannedA = pair.a; t.plannedB = pair.b;
                if (t.plan == GameOnly) { t.plan = _mpOldPlan; t.block = -1; }
                t.phase = RallyPhase.None;
                if (t.pair == pair && !pair.leaving && replaced != null && !Gone(replaced, pair))
                {
                    // Back to their place; play starts again once they are there.
                    if (wasA) pair.arrivedA = false; else pair.arrivedB = false;
                    var spot = wasA ? t.spotA : t.spotB;
                    var centre = t.centre;
                    replaced.WalkTo(spot, q =>
                    {
                        q.PlayFacing(centre);
                        if (wasA) pair.arrivedA = true; else pair.arrivedB = true;
                        if (q.HasStrokes) q.BeginReady();
                    });
                }
                else if (t.pair == pair && !pair.leaving) SendHome(pair); // they went (cannot happen often): the game ends
            }
            if (manager != null && manager.Owner == pair) manager.Owner = _mpManagerOwner;
            if (manager != null && manager.Current != Person.State.Pooled)
            {
                manager.ResumeDriven();
                manager.Technique = null;
            }
        }

        /// <summary>The pair leaves or moves: you step out first, so nobody is left holding your place.</summary>
        void EndManagerPlay(Pair pair)
        {
            if (pair != null && pair == _mpPair) StopManagerPlay();
        }

        void Feedback(string text, bool good)
        {
            MpFeedback = text;
            MpFeedbackGood = good;
        }

        // ---------------------------------------------------------------- Frame

        void UpdateManagerPlay()
        {
            if (_mpTable == null) return;
            var walk = WalkModeController.Instance;
            var t = _mpTable;
            if (_mpPair == null || t.pair != _mpPair || _mpPair.leaving || _mpManager == null || !_mpManager.PlayerDriven
                || _mpManager.Current == Person.State.Pooled || walk == null || !walk.Active)
            { StopManagerPlay(); return; }
            if (_mpPair.playUntil > 0f && _mpPair.playUntil < Time.time + 10f) _mpPair.playUntil = Time.time + 10f; // they play on with you
            if (_mpStopAt > 0f && Time.time >= _mpStopAt) { StopManagerPlay(); return; }
            // Your serve: the toss is up once the serve has started.
            if (_mpServeReady && t.phase == RallyPhase.Serve && (t.towardsB == _mpIsA))
            {
                _mpServeReady = false;
                _mpServing = true;
                _mpPressAt = null;
                _mpRingFrom = Time.time;
                _mpRingAt = Time.time + Mathf.Max(0.1f, RallyModel.ServeHitAt - t.phaseT) - ManagerRally.RingLead;
            }
            float want = _mpIncoming || _mpServing ? ManagerRally.SlowMotion : 1f;
            if (!Mathf.Approximately(Time.timeScale, want)) Time.timeScale = want;
        }

        /// <summary>The game waits at "None" until you have picked your serve (their serve goes ahead).</summary>
        bool MpReadyToServe(bool aServes) => _mpStopAt < 0f && (aServes != _mpIsA || _mpServeReady);

        /// <summary>Serve button: that serve is played next.</summary>
        public void MpPickServe(int i)
        {
            if (!MpChooseServe || i < 0 || i >= ManagerRally.Serves.Length) return;
            _mpPart.serves.Clear();
            _mpPart.serves.Add(ManagerRally.Serves[i]);
            _mpServeReady = true;
            var def = TechCat?.Serve(ManagerRally.Serves[i]);
            Feedback($"{(def != null ? def.name : "Serve")}: hit the ball as the ring closes.", true);
        }

        /// <summary>A stroke button (or, while serving, HIT): the choice and the timing tap at once.</summary>
        public void MpPress(PlayChoice? choice)
        {
            if (_mpServing && !_mpPressAt.HasValue) { _mpPressAt = Time.time; return; }
            if (!MpChoosing || !choice.HasValue) return;
            _mpChoice = choice;
            _mpPressAt = Time.time;
            _mpManager.QueueStroke(ManagerRally.Kind(choice.Value, ManagerRally.Forehand(_mpIncomingShot)));
        }

        /// <summary>The ball is on its way to you: the read, the buttons and the ring open.</summary>
        void MpIncoming(TableSlot t)
        {
            _mpIncoming = true;
            _mpIncomingShot = t.shot;
            _mpChoice = null; _mpPressAt = null;
            _mpRingFrom = Time.time;
            _mpRingAt = Time.time + Mathf.Max(0.1f, 1f - t.rallyT) * rallyHalfSeconds - ManagerRally.RingLead;
        }

        /// <summary>At the serve's contact: your serve's timing is judged; their good serve comes to you.</summary>
        void MpServeHit(TableSlot t, Person server)
        {
            if (server == _mpManager)
            {
                float? error = _mpPressAt.HasValue ? _mpPressAt.Value - _mpRingAt : (float?)null;
                var o = ManagerRally.JudgeServe(error, out var timing, out var why);
                _mpServing = false; _mpPressAt = null;
                if (o != ShotOutcome.In) { t.shot.outcome = o; Feedback("Fault serve. " + why, false); }
                else Feedback(timing == HitTiming.Perfect ? "Perfect serve!" : "Good serve.", true);
                return;
            }
            if (t.shot.outcome == ShotOutcome.In) MpIncoming(t);
        }

        /// <summary>Your stroke at the contact: judged by <see cref="ManagerRally"/>; where it lands.</summary>
        Shot MpHit(TableSlot t)
        {
            var inc = _mpIncomingShot;
            float? error = _mpPressAt.HasValue ? _mpPressAt.Value - _mpRingAt : (float?)null;
            var outcome = ManagerRally.Judge(_mpChoice, error, inc, out var timing, out var why);
            var c = _mpChoice ?? PlayChoice.Drive;
            var rng = TechRng;
            var s = new Shot { byA = _mpIsA, kind = ManagerRally.Kind(c, ManagerRally.Forehand(inc)), outcome = outcome };
            s.spin = TechniqueCatalog.SpinOf(s.kind);
            s.shortBall = c == PlayChoice.Push && inc.shortBall && rng.NextFloat() < 0.6f;
            s.landX = rng.Range(22f, 130f);
            s.landY = s.shortBall ? rng.Range(170f, 205f) : rng.Range(222f, 262f);
            if (outcome != ShotOutcome.In) RallyPlanner.MissLanding(ref s);
            t.planner.SetLast(s);
            _mpPart.report.Record(s.kind, outcome, _mpPart.faults, null);
            string stroke = (TechniqueCatalog.IsBackhand(s.kind) ? "Backhand " : "Forehand ") + ManagerRally.Label(c).ToLowerInvariant();
            if (outcome == ShotOutcome.In) Feedback((timing == HitTiming.Perfect ? "Perfect! " : "Good. ") + stroke + ".", true);
            else Feedback(why, false);
            _mpIncoming = false; _mpChoice = null; _mpPressAt = null;
            if (_mpDemo) MpDemoShot(outcome == ShotOutcome.In);
            return s;
        }

        void MpDemoShot(bool good)
        {
            _mpDemoShots++;
            if (good) _mpDemoGood++;
            bool done = _mpDemoGood >= ManagerRally.DemoGood || _mpDemoShots - _mpDemoGood > ManagerRally.DemoShots - ManagerRally.DemoGood;
            if (!done) return;
            var p = _mpDemoPerson;
            var part = _mpDemoFor;
            var def = TechniqueFaults.Get(_mpDemoFault);
            var hall = _hall != null ? _hall.State : null;
            bool here = p != null && part != null && p.Technique == part && p.Current != Person.State.Pooled;
            if (_mpDemoGood >= ManagerRally.DemoGood && here)
            {
                float before = part.faults.Strength(_mpDemoFault);
                float now = WorkOnFault(part, _mpDemoFault, Tech.fixedReduce);
                hall?.AddManagerBoost(Tech.rightAnswerHappiness);
                p.ShowMood(SpriteFor(Mood.Happy), 4f);
                Say(p, "Ah, now I see it!", 4f);
                if (_coached.Count > 200) _coached.Clear();
                _coached[part] = $"{def.title}: {Mathf.RoundToInt(before * 100f)} % → {Mathf.RoundToInt(now * 100f)} % (shown by you)";
                Feedback($"You showed {p.DisplayName} how: {def.title.ToLowerInvariant()} {Mathf.RoundToInt(before * 100f)} % → {Mathf.RoundToInt(now * 100f)} %.", true);
            }
            else if (here)
            {
                Say(p, "Hm, I didn't quite see it.", 4f);
                Feedback($"Only {_mpDemoGood} good of {_mpDemoShots}: {p.DisplayName} didn't see the fix this time.", false);
            }
            _mpDemo = false;
            _mpStopAt = Time.time + 1.5f; // let the ball land, then hand the bat back
        }

        /// <summary>A ball went wrong: the point goes to the other side.</summary>
        void MpPoint(in Shot s)
        {
            _mpIncoming = false; _mpServing = false; _mpPressAt = null;
            if (s.byA == _mpIsA) MpThem++;
            else
            {
                MpYou++;
                Feedback($"{MpOpponent} missed: your point.", true);
            }
        }
    }
}
