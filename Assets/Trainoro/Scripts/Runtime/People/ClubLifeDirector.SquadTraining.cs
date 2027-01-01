using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// PLAY-002: you train with one of your squad players. They come to a free table (the invite of TECH-011b), or you take
    /// their partner's place where they already train; there you pick a drill (<see cref="SquadDrill"/>). What it brings is
    /// the club's business (<see cref="Club.CanTrainWith"/>, <see cref="ClubSimulation.TryTrainWithPlayer"/>).
    /// </summary>
    public partial class ClubLifeDirector
    {
        Trainee _trPlayer;     // you agreed to train with them (on the way, at the table, and while the result shows)
        Person _trFigure;
        Pair _trJoin;             // they train here already: you are on the way to their partner's place
        bool _trOut;              // they left the squad's own session for you (or came in for you)
        SquadDrill _trDrill;
        bool _trChoosing, _trMissed;
        PlayerAttribute? _trFocus; // TRAIN-001: the attribute you train with them
        const float TrainResultSeconds = 7f;

        /// <summary>The squad player you train with at the table (null: a match, a demonstration, or no game).</summary>
        public Trainee MpTrainee => ManagerPlaying ? _trPlayer : null;
        /// <summary>You agreed to train and are on your way.</summary>
        public bool MpTrainingPending => _trPlayer != null && MpInvitePending;
        /// <summary>At the table: the drill is to be picked.</summary>
        public bool MpChoosingDrill => (MpTrainee != null || MpMachine) && _trChoosing;
        /// <summary>The drill being played (null: none yet).</summary>
        public SquadDrill MpDrill => MpTrainee != null || MpMachine ? _trDrill : null;
        /// <summary>The drill is over and its result shows.</summary>
        public bool MpTrainOver => MpDrill != null && _mpStopAt > 0f;
        /// <summary>Skill points one star would bring now.</summary>
        public float MpGainPerStar => _trPlayer == null ? 0f : _trFocus.HasValue ? _sim.FocusGain(_trPlayer.Squad, _trFocus.Value, 1) : _sim.SessionGain(_trPlayer, 1);
        /// <summary>TRAIN-001: the attribute this session is for (null: all of them, and you pick a drill).</summary>
        public PlayerAttribute? MpFocus => MpTrainee != null ? _trFocus : null;

        /// <summary>Why you can't train with <paramref name="p"/> right now (null: you can).</summary>
        public string TrainingBlocked(Trainee p)
        {
            if (_sim == null || _guests != null || TechCat == null) return "You can't train here.";
            if (!_sim.CanTrainWith(p, out string why)) return why;
            if (ManagerPlaying) return "Finish your game first.";
            if (MpInvitePending) return "You already invited someone.";
            if (_hall == null || (p.Squad != null ? _hall.State != _sim.MainFacility : p.Club != TeamHere)) return $"{p.Name} trains in another hall.";
            var f = FigureOf(p); // changing, or in the gym on the way home: they finish that, then come
            if (f != null && !(f.Owner is Pair)) return $"{p.Name} is busy just now: try again in a moment.";
            return null;
        }

        Person FigureOf(Trainee p) => FigureOf(p.Squad, p.Player);

        Person FigureOf(ClubPlayer squad, RivalPlayer team)
        {
            foreach (var q in _pool)
                if (q.Current != Person.State.Pooled && q.Trainee != null && q.Trainee.Squad == squad && q.Trainee.Player == team) return q;
            return null;
        }

        /// <summary>TRAIN: they and you go to a table. Null when agreed, else why not.</summary>
        public string StartTraining(Trainee p, Person manager, PlayerAttribute? focus = null)
        {
            var why = TrainingBlocked(p);
            if (why != null) return why;
            if (p.Squad == null || !_sim.Club.AttributesEnabled) focus = null;
            if (manager == null || !manager.PlayerDriven || !manager.HasStrokes) return "You can't play here.";
            var none = NoTableReason(); // KI-208
            if (none != null) return none;
            var m = FigureOf(p);
            var old = m != null ? (Pair)m.Owner : null;
            // Only a game that runs: waiting for a partner who is still changing can take minutes.
            if (m != null && old.table != null && !old.leaving && !old.robotDrill && m.HasStrokes && old.arrivedA && old.arrivedB)
            {
                _trPlayer = p; _trFigure = m; _trJoin = old; _trFocus = focus; _trOut = false; _trGoal = null; _trGoalCheck = 0f;
                _mpInviter = manager; _mpInviteSince = Time.time;
                Say(m, "Training with you? Come over!", 3f);
                return null;
            }
            if (m == null)
            {
                m = FreePerson(female: NameGenerator.IsFemale(p.Name));
                if (m == null) return "Nobody is free for a game right now.";
                m.Spawn(_insideDoor, false, _squadShirt);
                m.Role = MoodRole.Squad;
                m.Be(p);
            }
            var inv = new Pair { a = m, b = manager, since = Time.time };
            m.Owner = inv; // out of their session (on the robot, or on the way home): the others of it go home
            if (old != null && !old.leaving) SendHome(old);
            _trPlayer = p; _trFigure = m; _trJoin = null; _trFocus = focus; _trOut = true;
            _mpInvite = inv; _mpInvitee = m; _mpInviter = manager; _mpInviteSince = Time.time;
            m.StandUp();
            ComeTo(m, manager.transform.position);
            Say(m, "Training with you? Let's go!", 3f);
            UpdateInvite();
            return null;
        }

        /// <summary>Squad players who can't be in a session of the squad's own because they are with you.</summary>
        int TraineesOut => _trPlayer != null && _trOut ? 1 : 0;

        /// <summary>Where you stand while their game goes on: as near as you can walk to the partner whose place you take.</summary>
        bool JoinGoal(out Vector3 at, out Vector3 look)
        {
            var t = _trJoin.table;
            look = t.centre;
            if (Time.time >= _trGoalCheck) // lanes between the tables open and close: is there still a way?
            {
                _trGoalCheck = Time.time + 1f;
                if (!_trGoal.HasValue || !CanWalkTo(_trGoal.Value)) _trGoal = FindJoinGoal(t);
            }
            at = _trGoal ?? t.centre;
            return _trGoal.HasValue;
        }

        Vector3? _trGoal;
        float _trGoalCheck;
        UnityEngine.AI.NavMeshPath _trPath;

        bool CanWalkTo(Vector3 to)
        {
            if (_mpInviter == null || !UnityEngine.AI.NavMesh.SamplePosition(_mpInviter.transform.position, out var from, 2f, UnityEngine.AI.NavMesh.AllAreas)) return false;
            _trPath ??= new UnityEngine.AI.NavMeshPath();
            return UnityEngine.AI.NavMesh.CalculatePath(from.position, to, UnityEngine.AI.NavMesh.AllAreas, _trPath) && _trPath.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
        }

        Vector3? FindJoinGoal(TableSlot t)
        {
            var spot = _trJoin.b == _trFigure ? t.spotA : t.spotB;
            var along = t.centre - spot; along.y = 0f; along.Normalize();
            var side = Vector3.Cross(Vector3.up, along);
            Vector3? best = null; float bestD = float.MaxValue;
            for (int back = -1; back <= 4; back++) // from behind the partner to the other end, on both sides
                for (int s = -1; s <= 1; s++)
                {
                    if (s == 0 && back >= 0) continue; // the table itself
                    if (!UnityEngine.AI.NavMesh.SamplePosition(spot + along * back + side * (1.4f * s), out var hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    float d = (hit.position - spot).sqrMagnitude;
                    if (d < bestD && CanWalkTo(hit.position)) { bestD = d; best = hit.position; }
                }
            return best;
        }

        /// <summary>Each frame while you walk over to the table where they train.</summary>
        void UpdateJoin()
        {
            var pair = _trJoin;
            if (pair == null) return;
            var man = _mpInviter;
            var walk = WalkModeController.Instance;
            var t = pair.table;
            if (pair.leaving || t == null || Gone(_trFigure, pair) || man == null || !man.PlayerDriven || walk == null || !walk.Active
                || ManagerPlaying || Time.time - _mpInviteSince > InviteGiveUp)
            { CancelInvite(); return; }
            if (pair.playUntil > 0f && pair.playUntil < Time.time + 10f) pair.playUntil = Time.time + 10f; // they play until you are there
            if (t.coaching != null && walk.AtGoal && !WindowOverHall) MakeWay(t);
            if (!Playable(t)) return;
            var d = t.centre - man.transform.position; d.y = 0f;
            var p = (pair.b == _trFigure ? t.spotA : t.spotB) - man.transform.position; p.y = 0f; // the partner's place
            if (p.sqrMagnitude > 1.6f * 1.6f && (walk.WalkingAlong ? !walk.AtGoal : d.sqrMagnitude > InviteMeet * InviteMeet)) return;
            if (WindowOverHall) return;
            var partner = pair.a == _trFigure ? pair.b : pair.a;
            _trJoin = null; _mpInviter = null;
            if (StartManagerPlay(man, man.transform.position, 99f, partner) != null) { ResetTraining(); return; }
            BeginTraining();
            walk.PlayStarted();
        }

        /// <summary>You stand there to train: a coach who explains something lets you go first, and both are back in their places.</summary>
        void MakeWay(TableSlot t)
        {
            var c = t.coaching;
            AbortCoaching(t);
            Say(c.coach, "Go ahead, boss!", 2.5f);
            if (c.target.Current != Person.State.Playing) { c.target.ArriveAt(c.targetSpot); c.target.PlayFacing(t.centre); }
        }

        /// <summary>You are both at the table: the drill is picked first.</summary>
        void BeginTraining()
        {
            _mpMatch = null; // no points here
            _trDrill = null; _trChoosing = true; _trMissed = false;
            _mpBanner = null;
        }

        /// <summary>A drill on the card is chosen: you serve, and it counts.</summary>
        public void MpChooseDrill(DrillKind kind)
        {
            if (!MpChoosingDrill || kind == DrillKind.None) return;
            if (MpMachine) { ChooseMachineDrill(kind); return; } // PLAY-003
            _trChoosing = false;
            _trDrill = new SquadDrill(kind, Play);
            _mpRally = InForm(_trDrill.NewRally(Play, TechRng.NextUInt(), _trPlayer.Skill));
            _mpHits = 0; MpStars = 0;
            _mpCalmUntil = Time.time + 0.5f; // the tap on the card is no serve
            _mpTable.aServed = _mpIsA;
            Say(_trFigure, "Ready when you are!", 2.5f);
        }

        /// <summary>You hit the ball.</summary>
        void TrainStruck(in RallyBall ball)
        {
            if (_trDrill == null || _trDrill.Over) return;
            _trDrill.Struck(ball.outcome == ShotOutcome.In, ball.hit != BonusTarget.None, MpMachine ? _bmStreak : _mpRally.Length, !ball.soft);
            if (_trDrill.Over) TrainingDone();
        }

        /// <summary>TRAIN-001, serve accuracy: your serve counts at once, and they let it go by.</summary>
        void TrainServed(in RallyBall ball)
        {
            if (!_mpRally.ServeDrill) return;
            bool on = ball.hit != BonusTarget.None;
            Word(on ? "ON TARGET!" : "BESIDE IT", on);
            ClubAudio.Ui(on ? Sfx.UiGoal : Sfx.PlayMiss);
            _mpHits++;
            TrainStruck(ball);
        }

        /// <summary>The rally ended (no points are counted here).</summary>
        void TrainRallyEnded()
        {
            bool missed = _trMissed; _trMissed = false;
            if (_trDrill == null || _trDrill.Over) return;
            _trDrill.RallyEnded(missed);
            if (_trDrill.Over) TrainingDone(); else _mpRally.NextServeStar();
        }

        void TrainingDone()
        {
            if (MpMachine) { MachineDone(); return; }
            int stars = _trDrill.Stars;
            var focus = _trFocus;
            float before = focus.HasValue ? Athlete.Of(_trPlayer.Squad)[focus.Value] : _trPlayer.Skill;
            _mpStopAt = Time.time + TrainResultSeconds; // the result shows, then you hand the bat back
            if (!_sim.TryTrainWith(_trPlayer, stars, out float gained, out string reason, focus)) { Banner(reason, false, TrainResultSeconds); return; }
            MpStars = stars;
            Banner(stars == 3 ? "Great session!" : stars == 2 ? "Good session!" : stars == 1 ? "A start!" : "Not enough for a star", stars > 0, TrainResultSeconds);
            Feedback(stars > 0 && gained < 0.005f ? (_trPlayer.Squad != null ? $"{_trPlayer.Name} is at full potential: the session lifted the mood  ·  again tomorrow" : $"{_trPlayer.Name} is at full potential and can't get better")
                : stars > 0 && focus.HasValue ? $"{_trPlayer.Name}: {Loc.T(Attributes.Name(focus.Value))} {before:0.0} → {before + gained:0.0}  ·  again tomorrow"
                : stars > 0 ? $"{_trPlayer.Name}: skill {before:0.00} → {_trPlayer.Skill:0.00}  ·  like {stars * _sim.Club.Settings.managerTraining.daysPerStar:0.0} days of training  ·  again tomorrow"
                : $"{_trPlayer.Name} learned nothing new today  ·  again tomorrow", stars > 0);
            MatchSfx(stars > 0 ? Sfx.MatchWon : Sfx.MatchLost, 0.5f);
            _mpCheer = stars == 3;
            if (stars == 3) Celebrate.Win();
            if (stars > 0) _trFigure.ShowMood(SpriteFor(Mood.Happy), 5f);
            Say(_trFigure, stars > 1 ? "That helped a lot. Thanks, boss!" : stars == 1 ? "Thanks, boss. More tomorrow?" : "Tomorrow we do better!", 4f);
        }

        void ResetTraining()
        {
            _trPlayer = null; _trFigure = null; _trJoin = null; _trDrill = null; _trFocus = null;
            _trOut = _trChoosing = _trMissed = false;
        }
    }
}
