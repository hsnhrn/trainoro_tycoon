using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>How well a hit was timed.</summary>
    public enum HitTiming { Perfect, Good, Early, Late }

    /// <summary>PLAY-001: one ball of your game, from bat to bat.</summary>
    public struct RallyBall
    {
        /// <summary>Where it goes at the receiver: metres right (from the hitter's view) of the table's middle line.</summary>
        public float target;
        /// <summary>Seconds from bat to bat.</summary>
        public float seconds;
        public bool hard, soft, chop;
        /// <summary>The receiver gets to it (yours: whether they reach it; theirs: always, you move alone).</summary>
        public bool reached;
        /// <summary>Where the hitter's ball goes: in, or an error of theirs.</summary>
        public ShotOutcome outcome;
    }

    /// <summary>
    /// PLAY-001: the rules of your own game at a table. Your ball always goes over when you swipe in time; aim, speed and
    /// timing decide how hard it is for them. Their misses come from the way they have to the ball. Plain C#, seeded.
    /// </summary>
    public sealed class SwipeRally
    {
        /// <summary>"Show by playing": this many good hits of <see cref="DemoShots"/> show a member their fix.</summary>
        public const int DemoShots = 5, DemoGood = 3;
        /// <summary>A ball further than this to the receiver's right is taken with the forehand.</summary>
        public const float ForehandFrom = 0.2f;

        readonly PlaySettings _s;
        readonly SimRandom _rng;
        float _themAt; // their place: metres to THEIR right of the middle line
        bool _lastSoft, _lastChop, _theirHard;
        int _chops; // yours in a row
        ShotOutcome _theirNext = ShotOutcome.In;

        public SwipeRally(PlaySettings s, uint seed) { _s = s; _rng = new SimRandom(seed); }

        /// <summary>Hits of this rally, the serve included.</summary>
        public int Hits { get; private set; }
        public int LostInRow { get; private set; }
        float Help => LostInRow >= _s.helpAfterLost ? _s.helpFactor : 1f;
        /// <summary>Seconds after the ball reached the bat in which a swipe still gets it.</summary>
        public float LateLimit => _s.lateLimit * Help;

        public static bool Forehand(float receiverRight) => receiverRight > ForehandFrom;

        /// <summary>A swipe <paramref name="error"/> seconds after the ball reached the bat (negative: before).</summary>
        public HitTiming Judge(float error)
        {
            float e = error - _s.bestMoment;
            if (Mathf.Abs(e) <= _s.perfectWindow * Help) return HitTiming.Perfect;
            if (Mathf.Abs(e) <= _s.goodWindow * Help) return HitTiming.Good;
            return e < 0f ? HitTiming.Early : HitTiming.Late;
        }

        /// <summary>The rally's flight time now.</summary>
        public float Flight => Mathf.Max(_s.minFlight, _s.startFlight - _s.fasterPerHit * Hits);

        public RallyBall ServeByYou(Swipe s)
        {
            Begin();
            float target = s.aim * _s.aimWidth;
            var b = new RallyBall { target = target, seconds = _s.serveFlight, reached = true };
            Answer(ref b, 0f, 0.5f);
            return b;
        }

        public RallyBall ServeByThem()
        {
            Begin();
            return new RallyBall { target = _rng.Range(-0.6f, 0.6f) * _s.aimWidth, seconds = _s.serveFlight, reached = true };
        }

        void Begin() { Hits = 1; _themAt = 0f; _lastSoft = _lastChop = _theirHard = false; _chops = 0; _theirNext = ShotOutcome.In; }

        public RallyBall ByYou(Swipe s, HitTiming timing)
        {
            Hits++;
            bool soft = timing == HitTiming.Early || timing == HitTiming.Late;
            bool chop = s.chop && !soft;
            float power = soft || chop ? 0f : s.power;
            var b = new RallyBall
            {
                target = s.aim * _s.aimWidth * (soft ? 0.6f : 1f), soft = soft, hard = power > 0.6f, reached = true,
                seconds = Flight * (soft ? _s.softShare : Mathf.Lerp(1f, _s.hardShare, power)),
            };
            float spin = 0f;
            _chops = chop ? _chops + 1 : 0;
            if (chop)
            {
                // Slow and full of backspin: it takes the pace out of the rally, and a hard ball chopped back is hard to lift.
                b.chop = true;
                b.seconds = Flight * _s.chopShare;
                spin = (_theirHard ? _s.missChopHard : _s.missChop) * Mathf.Pow(_s.chopAgainShare, _chops - 1);
                Hits = Mathf.Max(1, Hits - _s.chopCalms);
            }
            Answer(ref b, spin + _s.missHard * power + (timing == HitTiming.Perfect ? _s.missPerfect : 0f), soft ? _s.softMissShare : 1f);
            return b;
        }

        /// <summary>Do they get this ball back? The further from their place, the less likely.</summary>
        void Answer(ref RallyBall b, float extra, float share)
        {
            _lastSoft = b.soft; _lastChop = b.chop;
            float right = -b.target, way = Mathf.Abs(right - _themAt) / (_s.aimWidth * 1.5f); // 1: from one side to the other
            float miss = (_s.missBase + _s.missWay * way * way + extra + _s.missPerHit * Hits) * share;
            _theirNext = ShotOutcome.In;
            if (_rng.NextFloat() < miss)
            {
                if (way > 0.4f && _rng.NextFloat() < 0.75f) b.reached = false; // too far: it goes past them
                else _theirNext = b.chop ? ShotOutcome.Net : _rng.NextFloat() < 0.5f ? ShotOutcome.Net : ShotOutcome.Long;
            }
            _themAt = right * 0.5f; // halfway back to the middle until your next ball
        }

        public RallyBall ByThem()
        {
            Hits++;
            bool hard = _theirNext == ShotOutcome.In && _rng.NextFloat() < (_lastChop ? _s.attackChop : _lastSoft ? _s.attackSoft : _s.attack);
            _theirHard = hard;
            return new RallyBall
            {
                target = _rng.Range(-1f, 1f) * _s.aimWidth, hard = hard, reached = true, outcome = _theirNext,
                seconds = Flight * (hard ? _s.hardShare : 1f),
            };
        }

        public void Point(bool yours) => LostInRow = yours ? 0 : LostInRow + 1;
    }
}
