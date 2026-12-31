using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// PLAY-003: you practise alone at a table with a ball machine (PLAY in walk mode). The machine feeds every ball, you swipe
    /// as in a match; the three drills of <see cref="SquadDrill"/> count your hits. No opponent, no serve, no points, nothing for
    /// the club. Members who drill there step aside and go on when you stop. <c>_mpPair</c> stays null in this mode.
    /// </summary>
    public partial class ClubLifeDirector
    {
        enum MachineBall { Waiting, Coming, Hit, Gone }

        bool _bmOn;
        MachineBall _bmBall;
        float _bmT, _bmWait, _bmSeconds;
        int _bmStreak;          // balls in a row that went over
        Pair _bmPair;           // the members whose drill waits (null: the table was free)
        // Your ball after the hit.
        Vector3 _bmTo, _bmWay;  // where it comes down, and its way on from there (m/s)
        float _bmArc;
        const float FeedPause = 0.45f, FirstFeed = 1.2f, MachineResultSeconds = 4f;

        /// <summary>You practise with the ball machine.</summary>
        public bool MpMachine => _bmOn && _mpTable != null;

        bool MachineFree(TableSlot t)
        {
            if (!t.robot || !t.reachable || t.outOfOrder || t.paused || t == _matchSlot || t == _checkTable || t.coaching != null || MatchTableBusy(t.item)) return false;
            // Members still on their way step aside too; a maintenance worker who is coming waits beside the table (TableBusy).
            return t.pair == null || t.pair.robotDrill && !t.pair.leaving && !t.pair.robots;
        }

        /// <summary>The ball machine PLAY would use from here: the nearest table you could play at has one (null: it hasn't).</summary>
        TableSlot MachineNear(Vector3 from, float range)
        {
            TableSlot best = null;
            float bestD = range * range;
            foreach (var t in _tables.Values)
            {
                bool machine = MachineFree(t);
                if (!machine && !Playable(t) && !FreeForYou(t)) continue;
                var d = t.centre - from; d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = machine ? t : null; }
            }
            return best;
        }

        /// <summary>Standing this close to a machine's playing spot means the machine, also with a waiting member next to you (m).</summary>
        const float MachineSpotReach = 1.5f;

        /// <summary>The waiting member PLAY would invite from here; nobody while you stand at a ball machine's playing spot.</summary>
        Person WaitingNear(Vector3 from)
        {
            foreach (var t in _tables.Values)
            {
                if (!MachineFree(t)) continue;
                var d = t.hitSpot - from; d.y = 0f;
                if (d.sqrMagnitude <= MachineSpotReach * MachineSpotReach) return null;
            }
            return NearestWaiting(from, InviteReach);
        }

        /// <summary>PLAY here means the ball machine (nobody next to you wants a game).</summary>
        public bool PlayIsMachine(Vector3 from, float range) =>
            !ManagerPlaying && !MpInvitePending && TechCat != null && PlayInviteeNear(from) == null && MachineNear(from, range) != null;

        void StartMachine(Person manager, TableSlot t)
        {
            _bmOn = true;
            _mpTable = t; _mpPair = null; _mpManager = manager; _mpReplaced = null;
            _mpIsA = (t.hitSpot - t.spotA).sqrMagnitude < 0.01f;
            _bmPair = t.pair;
            var ahead = t.robotEnd - t.hitSpot; ahead.y = 0f; ahead.Normalize();
            if (_bmPair != null)
            {
                var hitter = _bmPair.Hitter;
                var centre = t.centre;
                hitter.StandUp();
                hitter.WalkTo(t.hitSpot + Vector3.Cross(Vector3.up, ahead) * 1.1f - ahead * 0.4f, q => q.StandFacing(centre));
                if (_bmPair.playUntil < 0f) _bmPair.arrivedA = _bmPair.arrivedB = false; // their drill starts after you (StopMachine)
                Say(hitter, "Your turn, boss!", 3f);
            }
            manager.ArriveAt(t.hitSpot);
            manager.SetBatVisible(true);
            manager.transform.rotation = Quaternion.LookRotation(ahead, Vector3.up);
            manager.PlayFacing(t.robotEnd);
            manager.Technique = null;
            manager.ShowFault(FaultLook.None, 0f);
            manager.BeginReady();
            _mpStopAt = -1f; _mpDemo = false; _mpDemoFor = null;
            EndGame(t);
            MpYou = MpThem = MpStars = 0; _mpHits = 0;
            ResetTraining();
            _trChoosing = true;
            MachineIdle();
        }

        void MachineIdle()
        {
            NoBall();
            _bmBall = MachineBall.Waiting; _bmWait = FeedPause;
            if (_mpTable == null) return;
            _mpTable.phase = RallyPhase.None;
            if (_mpTable.ball != null) _mpTable.ball.SetActive(false);
        }

        void ChooseMachineDrill(DrillKind kind)
        {
            _trChoosing = false; _trMissed = false;
            _trDrill = SquadDrill.WithMachine(kind, Play);
            _mpRally = InForm(_trDrill.NewRally(Play, TechRng.NextUInt(), Play.machineSkill));
            _mpHits = 0; MpStars = 0; _bmStreak = 0;
            _mpStopAt = -1f; _mpBanner = null; MpWord = null;
            MachineIdle();
            _bmWait = FirstFeed;
        }

        /// <summary>Each frame, from <see cref="UpdateManagerPlay"/>.</summary>
        void UpdateMachine()
        {
            var t = _mpTable;
            var walk = WalkModeController.Instance;
            if (_mpManager == null || !_mpManager.PlayerDriven || _mpManager.Current == Person.State.Pooled || walk == null || !walk.Active
                || !_tables.TryGetValue(t.itemId, out var now) || now != t || !t.robot || !t.reachable || t.outOfOrder || MatchTableBusy(t.item))
            { StopManagerPlay(); return; }
            var p = _bmPair;
            if (p != null)
            {
                if (t.pair != p || p.leaving) _bmPair = null; // they went home: you play on alone
                else
                {
                    if (p.playUntil > 0f) p.playUntil = Mathf.Max(p.playUntil, Time.time + 10f); // their drill waits for you
                    p.since = Time.time; // not stuck on the way
                    if (p.swapAt > 0f) p.swapAt = Mathf.Max(p.swapAt, Time.time + 5f);
                }
            }
            if (_mpClapAt > 0f && Time.time >= _mpClapAt) { _mpClapAt = -1f; ClubAudio.Ui(Sfx.WatchClap); }
            if (_mpMatchSfxAt > 0f && Time.time >= _mpMatchSfxAt) { _mpMatchSfxAt = -1f; ClubAudio.Ui(_mpMatchSfx); }
            if (_mpStopAt > 0f && Time.time >= _mpStopAt) // the result was shown: another drill?
            {
                _mpStopAt = -1f; _mpBanner = null; MpStars = 0;
                _trDrill = null; _trChoosing = true;
            }
            ShowBallFx(t);
            ShowBonus(t);
        }

        /// <summary>The ball at your machine (instead of the rally of the pair that has the table).</summary>
        void AnimateMachine(TableSlot t, float speed)
        {
            float dt = speed > 0f ? Time.deltaTime : 0f;
            if (_bmBall == MachineBall.Waiting)
            {
                if (_trDrill == null || _trDrill.Over) return;
                _bmWait -= dt;
                if (_bmWait <= 0f) Feed(t);
                return;
            }
            if (dt <= 0f) return;
            if (_bmBall == MachineBall.Coming) { MpFly(t, 1f); return; }
            _bmT += dt;
            var ball = t.ball.transform;
            if (_bmBall == MachineBall.Hit)
            {
                float k = Mathf.Min(1f, _bmT / _bmSeconds);
                ball.position = Vector3.Lerp(t.hitFrom, _bmTo, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * _bmArc);
                if (k < 1f) return;
                _bmBall = MachineBall.Gone; _bmT = 0f;
                ClubAudio.Play(t.shot.outcome == ShotOutcome.In ? PlannedBounce(t) : t.shot.outcome == ShotOutcome.Net ? Sfx.BallTable : Sfx.BallFloor, _bmTo);
                return;
            }
            // Hops on from there (or drops behind you), until the next ball.
            var at = _bmTo + _bmWay * _bmT + Vector3.down * (0.5f * 9.81f * _bmT * _bmT);
            float floor = t.centre.y + 0.02f;
            if (t.shot.outcome == ShotOutcome.Net) floor = Mathf.Max(floor, t.centre.y + RallyModel.TableY + BallPhysics.BallRadius); // stays on the table
            at.y = Mathf.Max(at.y, floor);
            ball.position = at;
            if (_bmT >= 0.55f) MachineIdle();
        }

        void Feed(TableSlot t)
        {
            if (t.ball == null) t.ball = MakeBall();
            t.ball.SetActive(true);
            t.ball.transform.position = t.hitFrom = t.nozzle;
            t.towardsB = !_mpIsA; // towards you
            t.serve = false;
            t.phase = RallyPhase.Rally;
            _mpManager.SideStep(0f, 0.3f);
            // Only the long rally gets faster ball by ball; it starts again after a miss.
            var ball = _mpRally.Feed(_trDrill.Kind != DrillKind.Rally || _bmStreak == 0);
            Launch(t, ball, new Shot { byA = !_mpIsA, kind = StrokeKind.FhDrive, landX = 76f, landY = TechRng.Range(195f, 212f), outcome = ShotOutcome.In });
            _bmBall = MachineBall.Coming;
            if (_mpTrail != null) _mpTrail.Clear();
            ClubAudio.Play(Sfx.BallBat, t.nozzle);
        }

        /// <summary>Your bat met the ball: over the net and past the machine, into the net, or too long.</summary>
        void MachineHit(TableSlot t, in RallyBall ball, Shot shot, Vector3 at)
        {
            bool over = ball.outcome == ShotOutcome.In;
            NoBall();
            var f = FrameFor(t, _mpIsA);
            f.Local(at, out float x0, out float y0, out _);
            const float end = BallPhysics.TableLength;
            float landY = over ? shot.landY / 100f : ball.outcome == ShotOutcome.Net ? end / 2f - 0.04f : end + 0.6f;
            float x = over ? FlightPath.AcrossAt(x0, y0, ball.target, end + 0.3f, landY) : Mathf.Lerp(x0, ball.target, (landY - y0) / (end + 0.3f - y0));
            if (over && ball.hit != BonusTarget.None) f.Local(_mpBonusAt, out x, out landY, out _); // onto the star
            shot.landX = (x + BallPhysics.TableWidth / 2f) * 100f; shot.landY = landY * 100f;
            t.shot = shot;
            t.hitFrom = at;
            float z = over ? BallPhysics.BallRadius : ball.outcome == ShotOutcome.Net ? BallPhysics.NetHeight * 0.6f : 0.02f - RallyModel.TableY;
            _bmTo = t.land = f.World(x, landY, z);
            _bmArc = ball.outcome == ShotOutcome.Net ? 0.04f : ClearArc(t, shot, at, t.land);
            var way = _bmTo - at; way.y = 0f;
            _bmSeconds = Mathf.Max(0.12f, ball.seconds * 0.62f * (ball.outcome == ShotOutcome.Net ? 0.6f : 1f));
            _bmWay = over ? way / _bmSeconds * FlightPath.BounceKeep + Vector3.up * 1.9f
                : ball.outcome == ShotOutcome.Net ? -way.normalized * 0.35f : way / _bmSeconds * 0.5f + Vector3.up * 1.5f;
            _bmBall = MachineBall.Hit; _bmT = 0f;
            if (over) return;
            ClubAudio.Ui(Sfx.PlayMiss);
            _bmStreak = 0;
            TrainRallyEnded();
        }

        /// <summary>You didn't get it: the ball goes past you.</summary>
        void MachineMissed(TableSlot t)
        {
            var way = MpWay(t); way.y = 0f;
            _bmTo = t.ball.transform.position;
            _bmWay = way.normalized * _mpPassSpeed;
            t.shot.outcome = ShotOutcome.In;
            NoBall();
            _bmBall = MachineBall.Gone; _bmT = 0f;
            Word("MISSED", false);
            ClubAudio.Ui(Sfx.PlayMiss);
            _bmStreak = 0;
            _trMissed = true;
            TrainRallyEnded();
        }

        void MachineDone()
        {
            int stars = _trDrill.Stars;
            MpStars = stars;
            _mpStopAt = Time.time + MachineResultSeconds;
            Banner(stars == 3 ? "Great session!" : stars == 2 ? "Good session!" : stars == 1 ? "A start!" : "Not enough for a star", stars > 0, MachineResultSeconds);
            Feedback("Pick a drill again, or press STOP.", true);
            MatchSfx(stars > 0 ? Sfx.MatchWon : Sfx.MatchLost, 0.5f);
            if (stars < 3) return;
            Celebrate.Win();
            WatchersClap();
        }

        /// <summary>STOP: the members whose drill waited take their places again.</summary>
        void StopMachine()
        {
            var t = _mpTable; var manager = _mpManager; var pair = _bmPair;
            _bmBall = MachineBall.Waiting;
            if (t != null)
            {
                t.phase = RallyPhase.None; t.rallyT = 0f; t.towardsB = true;
                t.lineTo = Vector3.zero; t.newFlight = true;
                if (t.ball != null) t.ball.SetActive(false);
            }
            _bmOn = false; _bmPair = null;
            _mpTable = null; _mpManager = null; _mpStopAt = -1f;
            ResetTraining();
            EndGame(t);
            if (manager != null && manager.Current != Person.State.Pooled) manager.ResumeDriven();
            if (pair == null || t == null || t.pair != pair || pair.leaving || Gone(pair.a, pair) || Gone(pair.b, pair)) return;
            // Room for them: a step back, to the side they don't come from (KI-194).
            var ahead = t.robotEnd - t.hitSpot; ahead.y = 0f; ahead.Normalize();
            var back = Reach(t.hitSpot, t.hitSpot - ahead * 1.3f);
            _mpClear = Reach(back, back - Vector3.Cross(Vector3.up, ahead) * 0.6f);
            _mpClearAt = Time.unscaledTime;
            pair.a.StandUp(); pair.b.StandUp();
            WalkToDrill(pair, t);
        }
    }
}
