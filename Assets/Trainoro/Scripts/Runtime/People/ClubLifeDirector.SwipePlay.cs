using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// PLAY-001: your own game at a table, the ball by ball part. You swipe: the direction aims, a fast swipe hits harder; your
    /// figure goes to the ball and picks forehand or backhand alone. <see cref="SwipeRally"/> holds the rules, this shows them.
    /// The game always runs at normal speed; a ball is hard because it is fast, not because you must read it.
    /// </summary>
    public partial class ClubLifeDirector
    {
        const string MpServeClip = "srv_fh_pendulum_no_spin";
        /// <summary>The serve starts this far into its clip: the two steps to the corner are skipped.</summary>
        const float MpServeFrom = 0.95f;
        /// <summary>Theirs shows more of it, so you see it coming.</summary>
        const float MpTheirServeFrom = 0.6f;

        /// <summary>How fast (m/s) the ball's end point moves to where the chosen stroke meets it.</summary>
        const float ToBatSpeed = 4f;

        SwipeRally _mpRally;
        // The ball in the air.
        bool _mpIncoming, _mpReached;
        float _mpFlight = 0.95f, _mpPassSpeed = 1.6f, _mpRight;
        Vector3 _mpTo, _mpToWant;
        // Your swipe at it (seconds after the ball reached the bat; negative: before).
        Swipe _mpSwipe;
        float? _mpSwipeError;
        bool _mpServeReady, _mpServing;
        // The match (null: showing a member their fix, no match) and its moments.
        TableMatch _mpMatch;
        float _mpBannerUntil = -1f, _mpMatchSfxAt = -1f, _mpReactAt = -1f, _mpCalmUntil = -1f;
        Sfx _mpMatchSfx;
        bool _mpCheer, _mpReactYou;
        string _mpBanner;
        int _mpHits;
        OpponentKind _mpKind;
        bool _mpRematchWanted;
        bool _mpFire;    // your power shot is in the air
        float? _mpTurn;  // a trick ball: where it really goes (as _mpRight), until the receiver sees it
        /// <summary>The ball's way seen from above, fixed at the hit (PLAY-002: a bounce never turns it).</summary>
        BallLine _mpLine;

        /// <summary>How your opponent plays, and your stars: the best against them, and from this match (0 until you win).</summary>
        public OpponentKind MpKind => _mpKind;
        public int MpBestStars => _sim != null ? _sim.Club.ManagerStars((int)_mpKind) : 0;
        public int MpStars { get; private set; }
        public int MpFlames => _mpRally != null ? _mpRally.Flames : 0;
        public bool MpPowerReady => _mpRally != null && _mpRally.PowerReady;
        public BonusTarget MpBonus => (_mpMatch != null || MpDrill != null && !MpTrainOver) && _mpRally != null ? _mpRally.Bonus : BonusTarget.None;
        public bool MpDoublePoint => _mpMatch != null && _mpRally != null && _mpRally.DoublePoint;
        /// <summary>Hits of the rally being played (0 between the points).</summary>
        public int MpRallyLength => (_mpMatch != null || MpDrill?.Kind == DrillKind.Rally && !MpTrainOver) && _mpTable != null && _mpTable.phase == RallyPhase.Rally ? MpMachine ? _bmStreak : _mpRally.Length : 0;

        PlaySettings Play => Tech.play;
        public PlaySettings PlayRules => Play;

        public int MpYou { get; private set; }
        public int MpThem { get; private set; }
        public TableMatch MpMatch => _mpMatch;
        public bool MpMatchOver => _mpMatch != null && _mpMatch.Over;
        public string MpOpponent => MpOther == null ? null : MpOther.DisplayName;
        /// <summary>"MATCH POINT", "You won 5-3!" (null when nothing to announce), and whether it is good news for you.</summary>
        public string MpBanner => _mpBanner != null && (Time.time < _mpBannerUntil || MpMatchOver || MpTrainOver) ? _mpBanner : null;
        public bool MpBannerGood { get; private set; }
        /// <summary>A line about the game (who serves first, your record).</summary>
        public string MpFeedback { get; private set; }
        public bool MpFeedbackGood { get; private set; }
        /// <summary><see cref="MpFeedback"/> is to be shown: the result, the end of a demonstration, or a let.</summary>
        public bool MpShowFeedback => MpMatchOver || _mpStopAt > 0f || Time.time < _mpLetUntil;
        float _mpLetUntil = -1f;
        /// <summary>The word for your last hit ("PERFECT!"), when it was said, and whether it is a good one.</summary>
        public string MpWord { get; private set; }
        public float MpWordAt { get; private set; } = -9f;
        public bool MpWordGood { get; private set; }
        /// <summary>Your serve: the game waits for a swipe.</summary>
        public bool MpCanServe => _mpTable != null && !MpMachine && _mpStopAt < 0f && !_mpServeReady && !_mpServing && _mpTable.phase == RallyPhase.None
            && _mpTable.aServed == _mpIsA && _mpPair.arrivedA && _mpPair.arrivedB && !MpMatchOver && !MpChoosingDrill && !MpReacting && !MomentsBusy;
        /// <summary>A ball is coming to you and you haven't swiped yet.</summary>
        public bool MpBallComing => _mpIncoming && !_mpSwipeError.HasValue && !MpTrainOver;
        /// <summary>The ball has bounced on your half: swipe now.</summary>
        public bool MpSwipeNow => MpBallComing && _mpTable != null && _mpTable.rallyT >= _mpTable.bounceU;
        /// <summary>Hits of yours that went over in this game (the help text goes after a few).</summary>
        public int MpHits => _mpHits;
        /// <summary>You haven't beaten anybody yet: the display explains the game.</summary>
        public bool MpNewcomer => _sim != null && _sim.Club.ManagerStarsTotal == 0;
        /// <summary>KI-104: players at your table show no mood icon while you play (seen close, it covered the game).</summary>
        public bool MpAtTable(Person p) => MpMachine ? p == _mpManager : _mpPair != null && p != null && (p == _mpPair.a || p == _mpPair.b || p == _mpManager);
        /// <summary>You are playing on this table (its repair sign would cover your opponent).</summary>
        public bool MpPlaysOn(PlacedItem i) => _mpTable != null && i != null && _mpTable.item == i;
        /// <summary>"Showing Ravi: 2 of 3 good (4 shots left)"; null when not a demonstration.</summary>
        public string MpDemoText => !_mpDemo ? null
            : $"Showing {_mpDemoPerson.DisplayName}: {_mpDemoGood} of {SwipeRally.DemoGood} good shots ({SwipeRally.DemoShots - _mpDemoShots} left)";

        void Feedback(string text, bool good) { MpFeedback = text; MpFeedbackGood = good; }
        void Word(string text, bool good) { MpWord = text; MpWordGood = good; MpWordAt = Time.time; }

        // ---------------------------------------------------------------- Start and end

        void BeginGame(bool youServe, bool sameOpponent = false)
        {
            if (!sameOpponent) _mpKind = _sim == null ? OpponentKind.Friendly : Opponents.Pick(TechRng, _sim.Club.ManagerStars);
            MpStars = 0; _mpRematchWanted = false;
            _mpMatch = new TableMatch(youServe, 1, Play.pointsToWin, true);
            _mpRally = InForm(new SwipeRally(Play, TechRng.NextUInt(), _mpKind, true));
            MpYou = MpThem = 0; _mpHits = 0;
            _mpBannerUntil = _mpMatchSfxAt = _mpReactAt = _mpCalmUntil = -1f;
            _mpBanner = null; _mpCheer = false; MpWord = null;
            NoBall();
            _mpServeReady = false;
        }

        void EndGame(TableSlot t)
        {
            NoBall();
            _mpServeReady = false;
            _mpMatch = null; _mpBannerUntil = _mpMatchSfxAt = -1f; _mpBanner = null; MpWord = null;
            ShowBallFx(null);
            ShowBonus(null);
        }

        void NoBall() { _mpIncoming = _mpServing = _mpFire = false; _mpSwipeError = null; _mpTurn = null; }

        /// <summary>After the match, play another one at the same table (the other player serves first).</summary>
        public void MpRematch()
        {
            if (!MpMatchOver || _mpTable == null) return;
            if (MomentsBusy) { _mpRematchWanted = true; Feedback("Shake hands first.", true); return; } // TECH-013b: starts right after
            _mpRematchWanted = false;
            bool youServe = !_mpMatch.FirstServerYou;
            ResetMoments(); // out of the celebration, back to ready
            BeginGame(youServe, true);
            _mpManager?.BeginReady(); MpOther?.BeginReady();
            _mpTable.aServed = youServe == _mpIsA;
            Feedback(youServe ? "Your serve first." : $"{MpOpponent} serves first.", true);
            if (MpOther != null) Say(MpOther, "You're on!", 3f);
        }

        // ---------------------------------------------------------------- Frame

        void UpdateManagerPlay()
        {
            UpdateInvite(); // TECH-011b
            UpdateJoin(); // PLAY-002
            if (_mpTable == null) return;
            if (_bmOn) { UpdateMachine(); return; } // PLAY-003
            var walk = WalkModeController.Instance;
            var t = _mpTable;
            if (_mpPair == null || t.pair != _mpPair || _mpPair.leaving || _mpManager == null || !_mpManager.PlayerDriven
                || _mpManager.Current == Person.State.Pooled || walk == null || !walk.Active)
            { StopManagerPlay(); return; }
            if (_mpPair.playUntil > 0f && _mpPair.playUntil < Time.time + 10f) _mpPair.playUntil = Time.time + 10f; // they play on with you
            if (_mpStopAt > 0f && Time.time >= _mpStopAt) { StopManagerPlay(); return; }
            if (_mpClapAt > 0f && Time.time >= _mpClapAt) { _mpClapAt = -1f; ClubAudio.Ui(Sfx.WatchClap); }
            if (_mpThemSfxAt > 0f && Time.time >= _mpThemSfxAt) { _mpThemSfxAt = -1f; ClubAudio.Ui(Sfx.PlayPointThem); }
            if (_mpMatchSfxAt > 0f && Time.time >= _mpMatchSfxAt) // after the point's own jingle
            {
                _mpMatchSfxAt = -1f;
                ClubAudio.Ui(_mpMatchSfx);
                if (_mpCheer) { _mpCheer = false; WatchersClap(); _mpClapAt = -1f; ClubAudio.Ui(Sfx.MatchCheer); }
            }
            if (_mpReactAt > 0f && Time.time >= _mpReactAt) React(); // TECH-013
            UpdateMoments(t); // TECH-013b
            ShowBallFx(t);
            ShowBonus(t);
            if (_mpRematchWanted && !MomentsBusy) MpRematch();
        }

        /// <summary>The game waits at "None" until you swipe your serve (theirs goes ahead).</summary>
        bool MpReadyToServe(bool aServes) => _mpStopAt < 0f && !MpMatchOver && !MpChoosingDrill && !MpReacting && !MomentsBusy && (aServes != _mpIsA || _mpServeReady);

        /// <summary>TECH-013: the players are still reacting to the last point.</summary>
        bool MpReacting => _mpReactAt > 0f || Time.time < _mpCalmUntil;

        // ---------------------------------------------------------------- Your swipe

        /// <summary>
        /// A swipe (or tap), meant <paramref name="age"/> seconds ago. <paramref name="refined"/>: the same swipe, its direction
        /// and speed read more exactly.
        /// </summary>
        public void MpSwipe(Swipe s, float age, bool refined)
        {
            var t = _mpTable;
            if (t == null) return;
            if (refined)
            {
                if (_mpServeReady || _mpServing || _mpSwipeError.HasValue) _mpSwipe = s;
                return;
            }
            if (MpCanServe) { _mpSwipe = s; _mpServeReady = true; return; }
            if (!MpBallComing) return;
            _mpSwipe = s;
            if (_mpTurn.HasValue) { _mpRight = _mpTurn.Value; _mpTurn = null; }
            float left = (1f - t.rallyT) * _mpFlight;
            _mpSwipeError = -left - age;
            if (left <= 0f) { left = 0f; _mpTo = t.ball.transform.position; } // late: they reach for the ball behind them
            bool forehand = SwipeRally.Forehand(_mpRight), hard = s.power > 0.6f;
            var kind = s.chop ? (forehand ? StrokeKind.FhChop : StrokeKind.BhChop) : hard ? (forehand ? StrokeKind.FhTopspin : StrokeKind.BhTopspin) : forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive;
            _mpToWant = MeetOnLine(t, _mpManager, kind, out float step);
            // Each stroke meets the ball at its own place (a chop further back): the ball flies on to it.
            left = Mathf.Max(left, Vector3.Distance(_mpTo, _mpToWant) / ToBatSpeed);
            _mpManager.StrokeIn(kind, left);
            _mpManager.SideStep(step, Mathf.Max(0.1f, left * 0.8f));
        }

        // ---------------------------------------------------------------- The ball

        /// <summary>Who plays at end A / B (null: the ball machine, PLAY-003).</summary>
        Person PlayerAt(bool a) => a == _mpIsA ? _mpManager : MpOther;
        bool PlaysA(Person p) => (p == _mpManager) == _mpIsA;

        /// <summary>Where <paramref name="p"/>'s bat meets a ball that comes <paramref name="right"/> m to the right of their
        /// middle line, and the side step that takes them there.</summary>
        Vector3 Meet(TableSlot t, Person p, StrokeKind kind, float right, out float step)
        {
            FrameFor(t, PlaysA(p)).Local(p.ContactFrom(kind, 0f), out float x, out _, out _);
            step = Mathf.Clamp(right - x, -0.65f, 0.65f);
            return p.ContactFrom(kind, step);
        }

        /// <summary>The same for the ball in the air, whatever the stroke: the place is on the ball's line (PLAY-002).</summary>
        Vector3 MeetOnLine(TableSlot t, Person p, StrokeKind kind, out float step)
        {
            var f = FrameFor(t, !PlaysA(p)); // the hitter's
            f.Local(p.ContactFrom(kind, 0f), out float x, out float y, out float z);
            float at = _mpLine.After(y);
            step = Mathf.Clamp(x - at, -0.65f, 0.65f); // they stand opposite
            return f.World(at, y, z);
        }

        void MpPlanServe(TableSlot t, bool aServes)
        {
            NoBall();
            _mpServeReady = false;
            _mpServing = aServes == _mpIsA;
            t.shot = new Shot { byA = aServes, kind = StrokeKind.Serve, serveId = MpServeClip, landX = 76f, landY = 205f, outcome = ShotOutcome.In };
            _mpManager.SideStep(0f, 0.3f); MpOther.SideStep(0f, 0.3f);
        }

        /// <summary>The bat has met the tossed ball.</summary>
        void MpServeHit(TableSlot t)
        {
            bool yours = t.towardsB == _mpIsA;
            var ball = yours ? _mpRally.ServeByYou(_mpSwipe) : _mpRally.ServeByThem();
            Launch(t, ball, t.shot);
            _mpServing = false;
            if (yours) TrainServed(ball); // TRAIN-001
            if (_mpTrail != null) _mpTrail.Clear();
        }

        /// <summary>The ball leaves the bat (from t.hitFrom): where it goes, how fast, and the receiver on the way to it.</summary>
        void Launch(TableSlot t, in RallyBall ball, Shot shot)
        {
            t.shot = shot;
            t.rallyT = 0f;
            _mpFlight = ball.seconds;
            _mpReached = ball.reached;
            var receiver = PlayerAt(!shot.byA);
            _mpFire = ball.power;
            _mpRight = -(ball.feint ? ball.shown : ball.target); // they stand opposite: your left is their right
            _mpTurn = ball.feint ? -ball.target : (float?)null;
            bool forehand = SwipeRally.Forehand(_mpRight);
            var kind = forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive;
            // The line of the ball: to its bounce, and from there straight on to the bat.
            var f = FrameFor(t, shot.byA);
            f.Local(t.hitFrom, out float x0, out float y0, out _);
            f.Local(Meet(t, receiver, kind, _mpTurn ?? _mpRight, out _), out float x1, out float y1, out _);
            float landY = shot.landY / 100f, landX = FlightPath.AcrossAt(x0, y0, x1, y1, landY);
            if (ball.feint) landX = FlightPath.TrickLand(x0, y0, x1, ball.shown, y1, landY); // sidespin
            if (ball.hit != BonusTarget.None) // it lands on the star and goes straight on: they have to go there
            {
                f.Local(_mpBonusAt, out landX, out landY, out _);
                t.shot.landY = landY * 100f;
                x1 = landX + (landX - x0) / Mathf.Max(0.5f, landY - y0) * (y1 - landY);
            }
            _mpLine = new BallLine(new Vector2(x0, y0), new Vector2(landX, landY), new Vector2(x1, y1));
            t.land = f.World(landX, landY, 0f);
            _mpTo = _mpToWant = MeetOnLine(t, receiver, kind, out float step);
            if (_mpTurn.HasValue) Meet(t, receiver, kind, _mpRight, out step); // they go the wrong way first
            t.newFlight = false;
            t.bounceU = 1f; // until the first frame of the flight works it out
            _mpIncoming = receiver == _mpManager;
            _mpSwipeError = null;
            if (!_mpReached) // stretches for it, but the ball is too far away
            {
                float gap = Mathf.Max(0.35f, Mathf.Abs(step - receiver.Side) * 0.5f);
                step -= Mathf.Sign(step - receiver.Side) * gap;
            }
            receiver.SideStep(step, ball.seconds * 0.75f);
            if (!_mpIncoming) receiver.StrokeIn(kind, ball.seconds);
        }

        /// <summary>One frame of the ball between the bats.</summary>
        void MpFly(TableSlot t, float speed)
        {
            float before = t.rallyT;
            t.rallyT += Time.deltaTime * speed / Mathf.Max(0.1f, _mpFlight);
            var receiver = PlayerAt(!t.towardsB);
            bool past = false; // the ball is on its way past the bat
            if (t.rallyT >= 1f)
            {
                past = _mpIncoming ? !_mpSwipeError.HasValue : !_mpReached;
                float late = (t.rallyT - 1f) * _mpFlight;
                if (!past)
                {
                    _mpTo = Vector3.MoveTowards(_mpTo, _mpToWant, ToBatSpeed * Time.deltaTime * speed);
                    t.ball.transform.position = _mpTo;
                    if ((_mpTo - _mpToWant).sqrMagnitude < 0.0016f) MpStrike(t, receiver, _mpToWant);
                    return;
                }
                if (late > (_mpIncoming ? _mpRally.LateLimit : 0.12f)) { MpPassed(t); return; }
            }
            _mpTo = Vector3.MoveTowards(_mpTo, _mpToWant, ToBatSpeed * Time.deltaTime * speed);
            float u = Mathf.Min(1f, t.rallyT);
            var pos = SwipeFlight(t, u);
            var along = _mpTo - t.land; along.y = 0f;
            _mpPassSpeed = Mathf.Clamp(0.6f * along.magnitude / Mathf.Max(0.05f, (1f - t.bounceU) * _mpFlight), 1f, 4f);
            if (past)
            {
                float s = (t.rallyT - 1f) * _mpFlight;
                pos += along.normalized * (_mpPassSpeed * s) + Vector3.down * (0.5f * 9.81f * s * s);
            }
            if (_mpTurn.HasValue && t.rallyT >= 0.55f * t.bounceU) // a trick: the ball curves to the other side, and they after it
            {
                _mpRight = _mpTurn.Value; _mpTurn = null;
                _mpToWant = MeetOnLine(t, receiver, SwipeRally.Forehand(_mpRight) ? StrokeKind.FhDrive : StrokeKind.BhDrive, out float to);
                receiver.SideStep(to, Mathf.Max(0.15f, (1f - t.rallyT) * _mpFlight));
            }
            if (before < t.bounceU && t.rallyT >= t.bounceU)
            {
                ClubAudio.Play(PlannedBounce(t), t.land);
            }
            else if (t.shot.IsServe && before < RallyModel.ServeBounceAt && t.rallyT >= RallyModel.ServeBounceAt) ClubAudio.Play(Sfx.BallTable, pos);
            var was = t.ball.transform.position;
            t.ball.transform.position = pos;
            if (MpMachine) return; // nobody stands between you and the machine for long
            float floor = t.centre.y;
            var blocker = Blocker(t);
            if (InTheWay(t, pos, floor) != null
                || blocker != null && new Vector2(blocker.transform.position.x - pos.x, blocker.transform.position.z - pos.z).sqrMagnitude < 0.36f)
                Block(t, pos, pos - was);
        }

        /// <summary>The way the ball goes after its bounce, in the hall.</summary>
        Vector3 MpWay(TableSlot t)
        {
            var f = FrameFor(t, t.shot.byA);
            return f.right * _mpLine.dir.x + f.along * _mpLine.dir.y;
        }

        /// <summary>The ball of your game at <paramref name="u"/> (0: hit, 1: at the receiver's bat), on <see cref="_mpLine"/>.</summary>
        Vector3 SwipeFlight(TableSlot t, float u)
        {
            var f = FrameFor(t, t.shot.byA);
            var s = t.shot;
            var from = t.hitFrom;
            float start = 0f;
            var line = _mpLine;
            if (s.IsServe) // it bounces on the server's half first
            {
                const float ownY = 0.5f;
                var own = f.World(FlightPath.AcrossAt(line.from.x, line.from.y, line.land.x, line.land.y, ownY), ownY, 0f);
                if (u < RallyModel.ServeBounceAt)
                {
                    float k = u / RallyModel.ServeBounceAt;
                    return Vector3.Lerp(from, own, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.04f);
                }
                from = own; start = RallyModel.ServeBounceAt;
                f.Local(own, out line.from.x, out line.from.y, out _);
            }
            var before = t.land - from; before.y = 0f;
            var after = _mpTo - t.land; after.y = 0f;
            float bu = t.bounceU = FlightPath.BounceU(start, before.magnitude, after.magnitude);
            if (u >= bu)
            {
                float k = (u - bu) / (1f - bu);
                return Vector3.Lerp(t.land, _mpTo, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * (s.spin == BallSpin.Backspin ? 0.07f : 0.12f));
            }
            float g = (u - start) / (bu - start);
            var p = line.Before(g);
            return f.World(p.x, p.y, Mathf.Lerp(from.y, t.land.y, g) - f.origin.y) + Vector3.up * (Mathf.Sin(g * Mathf.PI) * ClearArc(t, s, from, t.land));
        }

        /// <summary>The receiver's bat meets the ball at <paramref name="at"/>.</summary>
        void MpStrike(TableSlot t, Person striker, Vector3 at)
        {
            bool you = striker == _mpManager;
            t.towardsB = !t.towardsB;
            t.serve = false;
            t.hitFrom = at;
            striker.Swing();
            striker.SideStep(striker.Side * 0.5f, 0.45f); // half the way back to the middle
            RallyBall ball;
            if (you)
            {
                var timing = _mpRally.Judge(_mpSwipeError ?? 0f);
                ball = _mpRally.ByYou(_mpSwipe, timing);
                bool good = timing == HitTiming.Perfect || timing == HitTiming.Good;
                Word(timing == HitTiming.Perfect ? "PERFECT!" : timing == HitTiming.Good ? "GOOD!" : timing == HitTiming.Early ? "TOO EARLY" : "TOO LATE", good);
                if (good) { ClubAudio.Ui(timing == HitTiming.Perfect ? Sfx.PlayPerfect : Sfx.PlayGood); Haptics.Buzz(timing == HitTiming.Perfect ? 25 : 12); }
                _mpHits++;
                if (ball.chop) Word(timing == HitTiming.Perfect ? "PERFECT CHOP!" : "CHOP!", true);
                if (ball.power) { Word("POWER SHOT!", true); ClubAudio.Play(Sfx.HitSmash, at); Haptics.Buzz(60); }
                else if (ball.hit == BonusTarget.Double) Word("DOUBLE POINT!", true);
                else if (ball.hit == BonusTarget.Flames) Word("ON TARGET!", true);
                if (ball.hit != BonusTarget.None) ClubAudio.Ui(Sfx.UiGoal);
                if (_mpDemo) MpDemoShot(good);
                if (ball.outcome == ShotOutcome.In) _bmStreak++; // PLAY-003
                TrainStruck(ball); // PLAY-002
            }
            else ball = _mpRally.ByThem();
            if ((_mpMatch != null || MpDrill?.Kind == DrillKind.Rally) && ball.outcome == ShotOutcome.In) CheerRally(MpMachine ? _bmStreak : _mpRally.Length);
            bool forehand = SwipeRally.Forehand(_mpRight);
            var shot = new Shot
            {
                byA = PlaysA(striker), landX = 76f, landY = TechRng.Range(198f, 218f), outcome = ball.outcome,
                spin = ball.chop ? BallSpin.Backspin : BallSpin.None,
                kind = ball.chop ? (forehand ? StrokeKind.FhChop : StrokeKind.BhChop) : ball.hard ? StrokeKind.FhSmash : ball.soft ? (forehand ? StrokeKind.FhPush : StrokeKind.BhPush)
                    : forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive, // for its sound and its arc
            };
            ClubAudio.Play(StrokeSounds.Contact(shot.kind), at);
            if (MpMachine) { MachineHit(t, ball, shot, at); return; } // PLAY-003
            if (shot.outcome != ShotOutcome.In)
            {
                NoBall();
                RallyPlanner.MissLanding(ref shot);
                t.shot = shot;
                if (you) ClubAudio.Ui(Sfx.PlayMiss);
                StartError(t, shot, at); // the point goes to the other side
                return;
            }
            Launch(t, ball, shot);
        }

        /// <summary>Nobody got the ball: it flies past the receiver.</summary>
        void MpPassed(TableSlot t)
        {
            if (MpMachine) { MachineMissed(t); return; } // PLAY-003
            bool yours = !_mpIncoming;
            t.phase = RallyPhase.Missed; t.phaseT = 0f;
            t.missFrom = t.ball.transform.position;
            if (yours) { if (!_mpRally.ServeDrill) Word("WINNER!", true); }
            else if (!MpTrainOver) // after a drill the last ball just flies by
            {
                _trMissed = MpDrill != null;
                Word("MISSED", false);
                ClubAudio.Ui(Sfx.PlayMiss);
            }
            bool demo = _mpDemo && !yours;
            MpPoint(yours);
            if (demo) MpDemoShot(false);
        }

        /// <summary>Someone walked into your game: no point to anyone, the same server serves again.</summary>
        void MpLet()
        {
            NoBall();
            _mpServeReady = false;
            _mpManager.SideStep(0f, 0.5f); MpOther.SideStep(0f, 0.5f);
            _mpLetUntil = Time.time + 2.5f;
            Feedback("Let: someone walked through. The point is played again.", false);
        }

        // ---------------------------------------------------------------- Ball glow and trail

        SpriteRenderer _mpGlow;
        TrailRenderer _mpTrail;
        static Sprite _glowSprite;

        /// <summary>The ball glows from the bounce on your half until you swipe; a short trail shows where it flies.</summary>
        void ShowBallFx(TableSlot t)
        {
            bool on = t != null && t.ball != null;
            if (!on)
            {
                if (_mpGlow != null) Destroy(_mpGlow.gameObject);
                if (_mpTrail != null) Destroy(_mpTrail.gameObject);
                _mpGlow = null; _mpTrail = null;
                return;
            }
            var ball = t.ball.transform;
            if (_mpGlow == null) MakeBallFx();
            _mpTrail.transform.position = _mpGlow.transform.position = ball.position;
            bool fly = t.phase == RallyPhase.Rally;
            if (_mpTrail.emitting != fly) { if (fly) _mpTrail.Clear(); _mpTrail.emitting = fly; }
            if (_mpTrailFire != _mpFire)
            {
                _mpTrailFire = _mpFire;
                _mpTrail.time = _mpFire ? 0.32f : 0.16f;
                _mpTrail.startWidth = _mpFire ? 0.24f : 0.06f;
                _mpTrail.startColor = _mpFire ? new Color(1f, 0.62f, 0.1f, 0.95f) : new Color(1f, 1f, 1f, 0.55f);
                _mpTrail.endColor = _mpFire ? new Color(1f, 0.1f, 0f, 0f) : new Color(1f, 1f, 1f, 0f);
            }
            bool now = MpSwipeNow || _mpFire;
            if (now) _mpGlow.color = _mpFire || MpPowerReady ? new Color(1f, 0.4f, 0.05f, 1f) : new Color(1f, 0.85f, 0.2f, 0.95f);
            if (_mpGlow.enabled != now) _mpGlow.enabled = now;
            if (!now) return;
            var cam = Camera.main;
            if (cam != null) _mpGlow.transform.rotation = cam.transform.rotation;
            _mpGlow.transform.localScale = Vector3.one * (0.42f + 0.06f * Mathf.Sin(Time.time * 30f));
        }

        void MakeBallFx()
        {
            if (_glowSprite == null) _glowSprite = SoftCircle();
            var go = new GameObject("BallGlow");
            go.transform.SetParent(_peopleRoot, false);
            _mpGlow = go.AddComponent<SpriteRenderer>();
            _mpGlow.sprite = _glowSprite;
            _mpGlow.color = new Color(1f, 0.85f, 0.2f, 0.95f);
            _mpGlow.enabled = false;
            var trail = new GameObject("BallTrail");
            trail.transform.SetParent(_peopleRoot, false);
            _mpTrail = trail.AddComponent<TrailRenderer>();
            _mpTrail.sharedMaterial = _mpGlow.sharedMaterial;
            _mpTrail.time = 0.16f;
            _mpTrail.startWidth = 0.06f; _mpTrail.endWidth = 0f;
            _mpTrail.startColor = new Color(1f, 1f, 1f, 0.55f); _mpTrail.endColor = new Color(1f, 1f, 1f, 0f);
            _mpTrailFire = false;
            _mpTrail.minVertexDistance = 0.03f;
            _mpTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _mpTrail.emitting = false;
        }

        bool _mpTrailFire;

        // The star on their half.
        const float BonusX = 0.42f, BonusY = 2.08f; // m from the middle line / from your end of the table
        SpriteRenderer _mpBonus;
        TMPro.TextMeshPro _mpBonusText;
        Vector3 _mpBonusAt;

        /// <summary>Shows the target of the rally flat on their half (null: takes it away).</summary>
        void ShowBonus(TableSlot t)
        {
            var kind = t != null ? MpBonus : BonusTarget.None;
            if (t == null)
            {
                if (_mpBonus != null) Destroy(_mpBonus.gameObject);
                _mpBonus = null; _mpBonusText = null;
                return;
            }
            if (kind == BonusTarget.None)
            {
                if (_mpBonus != null && _mpBonus.gameObject.activeSelf) _mpBonus.gameObject.SetActive(false);
                return;
            }
            if (_mpBonus == null) MakeBonus();
            var f = FrameFor(t, _mpIsA);
            _mpBonusAt = f.World(_mpRally.ServeDrill ? 0.55f * _mpRally.ServeStar : BonusX * _mpRally.BonusSide, BonusY, 0f);
            var tr = _mpBonus.transform;
            if (!_mpBonus.gameObject.activeSelf)
            {
                _mpBonus.gameObject.SetActive(true);
                bool gold = kind == BonusTarget.Double;
                _mpBonus.color = gold ? new Color(1f, 0.82f, 0.15f) : new Color(1f, 0.45f, 0.12f);
                _mpBonusText.gameObject.SetActive(gold);
            }
            tr.SetPositionAndRotation(_mpBonusAt + Vector3.up * 0.012f, Quaternion.LookRotation(Vector3.down, f.along));
            tr.localScale = Vector3.one * (0.36f + 0.03f * Mathf.Sin(Time.time * 7f)); // the icon is 1.28 m wide at scale 1
            var cam = Camera.main;
            if (cam != null && _mpBonusText.gameObject.activeSelf)
                _mpBonusText.transform.SetPositionAndRotation(_mpBonusAt + Vector3.up * 0.2f, cam.transform.rotation);
        }

        void MakeBonus()
        {
            var go = new GameObject("BonusTarget");
            go.transform.SetParent(_peopleRoot, false);
            _mpBonus = go.AddComponent<SpriteRenderer>();
            _mpBonus.sprite = UIKit.Icon("star");
            var text = new GameObject("Text");
            text.transform.SetParent(go.transform, false);
            _mpBonusText = text.AddComponent<TMPro.TextMeshPro>();
            _mpBonusText.rectTransform.sizeDelta = new Vector2(3f, 1f);
            _mpBonusText.alignment = TMPro.TextAlignmentOptions.Center;
            _mpBonusText.fontSize = 6f; _mpBonusText.fontStyle = TMPro.FontStyles.Bold;
            _mpBonusText.outlineWidth = 0.25f; _mpBonusText.outlineColor = new Color32(20, 24, 60, 255);
            _mpBonusText.color = Color.white;
            _mpBonusText.text = "x2";
            go.SetActive(false); // last: a text made on a hidden object has no material yet
        }

        /// <summary>A round glow, 1 unit wide, made once.</summary>
        static Sprite SoftCircle()
        {
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f), a = Mathf.Clamp01(1f - d);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }

        // ---------------------------------------------------------------- Points

        void MpPoint(bool you)
        {
            NoBall();
            int worth = _mpRally.Point(you, out bool longRally);
            if (MpTrainee != null) { TrainRallyEnded(); return; } // PLAY-002: no points
            if (longRally) Word("LONG RALLY!", true);
            _mpReactYou = you; _mpReactAt = Time.time + 0.5f; // TECH-013: once the ball has gone
            if (you) { MpYou++; ClubAudio.Ui(Sfx.PlayPointYou); }
            else { MpThem++; _mpThemSfxAt = Time.time + 0.35f; } // after your miss sound, not on top of it
            if (_mpMatch == null) { if (you) MaybeClap(); return; }
            MatchPoint(you, worth);
            if (_mpMatch.Over) _mpShakePending = true;
        }

        void MaybeClap() { if (MpYou % 3 == 0 || TechRng.NextFloat() < 0.2f) WatchersClap(); }

        /// <summary>The point counts in the match.</summary>
        void MatchPoint(bool you, int worth)
        {
            var m = _mpMatch;
            var r = m.Point(you, worth);
            MpYou = m.You; MpThem = m.Them;
            float after = you ? 0.6f : 0.95f; // after the point's own jingle
            if (r == TableMatch.Result.Point)
            {
                if (m.Deuce) { Banner("NEXT POINT WINS!", true, 1.7f); MatchSfx(Sfx.MatchGamePoint, after); }
                else if (m.GamePoint != 0)
                {
                    bool mine = m.GamePoint > 0;
                    Banner(mine ? "MATCH POINT" : $"MATCH POINT {MpOpponent}", mine, 1.7f);
                    MatchSfx(Sfx.MatchGamePoint, after);
                }
                else if (you) MaybeClap();
                return;
            }
            bool won = m.YouWon;
            var them = MpOther;
            Banner(won ? $"You won {m.You}-{m.Them}!" : $"{MpOpponent} won {m.Them}-{m.You}", won, 0f);
            string record = MatchRecorded(won, them); // TECH-014
            Feedback(MatchStars(m) ?? record, won);
            MatchSfx(won ? Sfx.MatchWon : Sfx.MatchLost, after);
            _mpCheer = won;
            if (won) Celebrate.Win(); // FX-001
            _hall?.State?.AddManagerBoost(Tech.matchHappiness); // a full match with the boss: the hall talks about it
            if (them == null) return;
            them.ShowMood(SpriteFor(won ? Mood.Neutral : Mood.Happy), 5f);
            Say(them, won ? "Well played! Rematch sometime?" : "I beat the boss!", 4f);
        }

        /// <summary>The stars of a match you won, and who is unlocked by it (null: nobody).</summary>
        string MatchStars(TableMatch m)
        {
            MpStars = Opponents.StarsFor(m.You, m.Them);
            var club = _sim != null ? _sim.Club : null;
            if (club == null || MpStars == 0) return null;
            int before = Opponents.Unlocked(club.ManagerStars);
            club.RecordManagerStars((int)_mpKind, MpStars);
            int now = Opponents.Unlocked(club.ManagerStars);
            return now > before ? $"New opponent: {Opponents.Name((OpponentKind)(now - 1))} wants to play you!" : null;
        }

        /// <summary>People nearby clap at a rally of 6 and cheer at 10.</summary>
        void CheerRally(int hits)
        {
            if (hits == Play.rallyClap) WatchersClap();
            else if (hits == Play.rallyCheer && WatchersClap()) ClubAudio.Ui(Sfx.MatchCheer);
        }

        void Banner(string text, bool good, float seconds)
        {
            _mpBanner = text;
            MpBannerGood = good;
            _mpBannerUntil = Time.time + seconds;
        }

        void MatchSfx(Sfx id, float delay)
        {
            _mpMatchSfx = id;
            _mpMatchSfxAt = Time.time + delay;
        }

        /// <summary>TECH-013: after a point the winner pumps a fist and the loser drops their head; when the match ends,
        /// the winner celebrates and the loser stands, hands on hips.</summary>
        void React()
        {
            _mpReactAt = -1f;
            if (_mpPair == null || _mpManager == null) return;
            var them = _mpIsA ? _mpPair.b : _mpPair.a;
            _mpManager.SideStep(0f, 0.5f); them?.SideStep(0f, 0.5f);
            var winner = _mpReactYou ? _mpManager : them;
            var loser = _mpReactYou ? them : _mpManager;
            bool end = _mpMatch != null && _mpMatch.Over;
            if (end)
            {
                winner?.Gesture(CharacterKit.WinCelebrate, CharacterKit.MatchEndSeconds, CharacterKit.Listen, 60f);
                loser?.Gesture(CharacterKit.LossStand, CharacterKit.MatchEndSeconds, CharacterKit.Listen, 60f);
                _mpCalmUntil = Time.time + CharacterKit.MatchEndSeconds + 0.2f; // then the handshake
                return;
            }
            winner?.Gesture(CharacterKit.FistPump, CharacterKit.FistPumpSeconds);
            loser?.Gesture(CharacterKit.Frustrated, CharacterKit.FrustratedSeconds);
            _mpCalmUntil = Time.time + 1.1f; // the next serve may come while they still shake their head
        }

        /// <summary>TECH-013: stops the match moments (a new match, or you stop playing).</summary>
        void ResetMoments()
        {
            _mpReactAt = _mpCalmUntil = -1f;
            ResetAwayMoments(); // TECH-013b
            _mpManager?.Gesture(0, 0f);
            if (_mpPair == null) return;
            MpOther?.Gesture(0, 0f);
            MpOther?.SideStep(0f, 0.3f);
        }

        void MpDemoShot(bool good)
        {
            _mpDemoShots++;
            if (good) _mpDemoGood++;
            bool done = _mpDemoGood >= SwipeRally.DemoGood || _mpDemoShots - _mpDemoGood > SwipeRally.DemoShots - SwipeRally.DemoGood;
            if (!done) return;
            var p = _mpDemoPerson;
            var part = _mpDemoFor;
            var def = TechniqueFaults.Get(_mpDemoFault);
            var hall = _hall != null ? _hall.State : null;
            bool here = p != null && part != null && p.Technique == part && p.Current != Person.State.Pooled;
            if (_mpDemoGood >= SwipeRally.DemoGood && here)
            {
                float before = part.faults.Strength(_mpDemoFault);
                float now = WorkOnFault(part, _mpDemoFault, Tech.fixedReduce);
                hall?.AddManagerBoost(Tech.rightAnswerHappiness);
                p.ShowMood(SpriteFor(Mood.Happy), 4f);
                Say(p, "Ah, now I see it!", 4f);
                Coached(part, _mpDemoFault, $"{def.title}: {Mathf.RoundToInt(before * 100f)} % → {Mathf.RoundToInt(now * 100f)} % (shown by you)");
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

        /// <summary>The next point's server: the match decides at your table, otherwise they take turns.</summary>
        void NextServe(TableSlot t)
        {
            if (t == _mpTable && _mpMatch != null) t.aServed = _mpMatch.YouServe == _mpIsA;
            else if (t == _mpTable && MpTrainee != null) t.aServed = _mpIsA; // PLAY-002: you feed
            else t.aServed = !t.aServed;
        }

        const float WatchRange = 7f;
        float _mpClapAt = -1f, _mpThemSfxAt = -1f;

        /// <summary>AUD-007: members standing near your table clap your point (seen and heard, after the jingle).</summary>
        bool WatchersClap()
        {
            if (_mpTable == null) return false;
            var centre = _mpTable.centre;
            int n = 0;
            foreach (var p in _pool)
            {
                if (p.Current != Person.State.Waiting || p.PlayerDriven || _mpPair != null && (p == _mpPair.a || p == _mpPair.b)) continue;
                var d = p.transform.position - centre; d.y = 0f;
                if (d.sqrMagnitude > WatchRange * WatchRange) continue;
                p.Gesture(CharacterKit.Clap, 1.6f);
                n++;
            }
            if (n > 0) _mpClapAt = Time.time + 0.45f;
            return n > 0;
        }
    }
}
