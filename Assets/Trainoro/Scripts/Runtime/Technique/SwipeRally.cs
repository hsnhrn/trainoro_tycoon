using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>How well a hit was timed.</summary>
    public enum HitTiming { Perfect, Good, Early, Late }

    /// <summary>The star on their half: hit it for flames, or for a point that counts double.</summary>
    public enum BonusTarget { None, Flames, Double }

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
        /// <summary>Where the hitter's ball goes: in, or an error.</summary>
        public ShotOutcome outcome;
        /// <summary>Your power shot: a ball on fire.</summary>
        public bool power;
        /// <summary>You hit this target with it.</summary>
        public BonusTarget hit;
        /// <summary>Theirs: it starts as if it goes to <see cref="shown"/>, then the sidespin curves it to the other side.</summary>
        public bool feint;
        public float shown;
    }

    /// <summary>
    /// PLAY-001: the rules of your own game at a table. Your ball goes over when you swipe in time (badly timed ones
    /// can fail against the harder opponents); aim, speed and timing decide how hard it is for them. Their misses come from the way they have to the ball. Plain C#, seeded.
    /// </summary>
    public sealed class SwipeRally
    {
        /// <summary>"Show by playing": this many good hits of <see cref="DemoShots"/> show a member their fix.</summary>
        public const int DemoShots = 5, DemoGood = 3;
        /// <summary>A ball further than this to the receiver's right is taken with the forehand.</summary>
        public const float ForehandFrom = 0.2f;

        readonly PlaySettings _s;
        readonly SimRandom _rng;
        readonly OpponentStyle _them;
        readonly bool _extras;
        bool _doubleUsed;
        int _bonusLeft, _yours;
        float _themAt; // their place: metres to THEIR right of the middle line
        bool _lastSoft, _lastChop, _theirHard;
        int _chops; // yours in a row
        ShotOutcome _theirNext = ShotOutcome.In;

        /// <param name="extras">Flames, power shot and targets (off while you show a member their fix).</param>
        public SwipeRally(PlaySettings s, uint seed, OpponentKind them = OpponentKind.Friendly, bool extras = false)
        {
            _s = s; _rng = new SimRandom(seed); _them = s.Style(them); _extras = extras;
        }

        /// <summary>PLAY-002: the balls of a drill with a squad player.</summary>
        public SwipeRally(PlaySettings s, uint seed, OpponentStyle them, DrillKind drill)
        {
            _s = s; _rng = new SimRandom(seed); _them = them; _drill = drill;
            NextServeStar();
        }
        readonly DrillKind _drill;
        int _turn = 1;   // footwork: the side of the next ball
        int _serves;

        /// <summary>Where the star of a serve is: −1 … 1 of a full sideways swipe (TRAIN-001).</summary>
        public float ServeStar { get; private set; }
        public bool ServeDrill => _drill == DrillKind.ServeAccuracy;

        /// <summary>TRAIN-001, serve accuracy: a star for the next serve, never where the last one was.</summary>
        public void NextServeStar()
        {
            if (!ServeDrill) return;
            float last = ServeStar;
            do ServeStar = _rng.Range(-0.9f, 0.9f); while (Mathf.Abs(ServeStar - last) < 0.35f);
            Bonus = BonusTarget.Flames;
        }

        /// <summary>CAM-006: what you used in the club today: stronger shots, more time, a flame to start with.</summary>
        public void SetForm(bool stronger, bool moreTime, bool headStart)
        {
            _power = stronger ? 1f + _s.formPower : 1f;
            _time = moreTime ? 1f + _s.formTime : 1f;
            if (headStart) AddFlames(_s.formFlames);
        }
        float _power = 1f, _time = 1f;

        /// <summary>Flames collected; when full, the next good swipe is a power shot.</summary>
        public int Flames { get; private set; }
        public bool PowerReady => _extras && Flames >= _s.flamesFull;
        /// <summary>The target on their half now, and its side (your view: −1 left, 1 right).</summary>
        public BonusTarget Bonus { get; private set; }
        public int BonusSide { get; private set; } = 1;
        /// <summary>You hit the golden target: this point counts double if you win it.</summary>
        public bool DoublePoint { get; private set; }
        /// <summary>All hits of this rally (<see cref="Hits"/> is its pace: a chop takes some off).</summary>
        public int Length { get; private set; }

        void AddFlames(int n) { if (_extras) Flames = Mathf.Min(_s.flamesFull, Flames + n); }

        /// <summary>Hits of this rally, the serve included.</summary>
        public int Hits { get; private set; }
        public int LostInRow { get; private set; }
        float Help => LostInRow >= _s.helpAfterLost ? _s.helpFactor : 1f;
        public int WonInRow { get; private set; }
        /// <summary>0 … 1: how much they raise their game after your points in a row (not while you show a member their fix).</summary>
        public float Push => _extras ? Mathf.Clamp01((WonInRow - 1) / (float)Mathf.Max(1, _s.pushAfterWon - 1)) : 0f;
        float Window => Help * _them.window * Mathf.Lerp(1f, _s.pushWindow, Push);
        /// <summary>Seconds after the ball reached the bat in which a swipe still gets it.</summary>
        public float LateLimit => _s.lateLimit * Help;

        public static bool Forehand(float receiverRight) => receiverRight > ForehandFrom;

        /// <summary>A swipe <paramref name="error"/> seconds after the ball reached the bat (negative: before).</summary>
        public HitTiming Judge(float error)
        {
            float e = error - _s.bestMoment;
            if (Mathf.Abs(e) <= _s.perfectWindow * Window) return HitTiming.Perfect;
            if (Mathf.Abs(e) <= _s.goodWindow * Window) return HitTiming.Good;
            return e < 0f ? HitTiming.Early : HitTiming.Late;
        }

        /// <summary>The rally's flight time now.</summary>
        public float Flight => Mathf.Max(_s.minFlight, _s.startFlight - _s.fasterPerHit * Hits);

        public RallyBall ServeByYou(Swipe s)
        {
            Begin();
            float target = s.aim * _s.aimWidth;
            var b = new RallyBall { target = target, seconds = _s.serveFlight, reached = true };
            if (ServeDrill) // only the place counts: they let it go by
            {
                float zone = Mathf.Lerp(_s.serveZone, _s.serveZoneLast, _serves++ / (float)Mathf.Max(1, _s.drillServe.balls - 1));
                if (Mathf.Abs(s.aim - ServeStar) <= zone) b.hit = BonusTarget.Flames;
                b.reached = false;
                return b;
            }
            Answer(ref b, 0f, 0.5f);
            return b;
        }

        public RallyBall ServeByThem()
        {
            Begin();
            return new RallyBall { target = _rng.Range(-0.6f, 0.6f) * _s.aimWidth, seconds = _s.serveFlight * Pace() * _time, reached = true };
        }

        float Pace() => _them.pace * Mathf.Lerp(1f, _s.pushPace, Push) * (1f + _rng.Range(-_them.paceRange, _them.paceRange));

        void Begin()
        {
            Hits = Length = 1; Bonus = BonusTarget.None; DoublePoint = false; _themAt = 0f; _lastSoft = _lastChop = _theirHard = false; _chops = 0; _theirNext = ShotOutcome.In;
        }

        /// <summary>PLAY-003: the ball machine's next ball. <paramref name="fresh"/>: from the start (else a bit faster than the last).</summary>
        public RallyBall Feed(bool fresh)
        {
            if (fresh) { Begin(); Hits = Length = 0; }
            return ByThem();
        }

        public RallyBall ByYou(Swipe s, HitTiming timing)
        {
            Hits++; Length++;
            bool soft = timing == HitTiming.Early || timing == HitTiming.Late;
            bool chop = s.chop && !soft;
            float power = soft || chop ? 0f : s.power;
            var b = new RallyBall
            {
                target = s.aim * _s.aimWidth * (soft ? 0.6f : 1f), soft = soft, hard = power > 0.6f, reached = true,
                seconds = Flight * (soft ? _s.softShare : Mathf.Lerp(1f, _s.hardShare, power) / _power),
            };
            if (PowerReady && !soft && !chop)
            {
                b.power = b.hard = true;
                b.seconds = _s.smashFlight;
                Flames = 0;
            }
            else if (!soft) AddFlames(timing == HitTiming.Perfect ? _s.flamesPerfect : _s.flamesGood);
            if (Bonus != BonusTarget.None)
            {
                if (!soft && s.aim * BonusSide >= _s.targetAim)
                {
                    b.hit = Bonus;
                    if (Bonus == BonusTarget.Double) DoublePoint = true; else AddFlames(_s.flamesTarget);
                    Bonus = BonusTarget.None;
                }
                else if (--_bonusLeft <= 0) Bonus = BonusTarget.None;
            }
            if (soft && _rng.NextFloat() < (_theirHard ? _them.punishHard : _them.punish) + _s.pushPunish * Push)
            {
                b.outcome = timing == HitTiming.Early ? ShotOutcome.Net : ShotOutcome.Long; // the harder ones make you time it well
                return b;
            }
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
            float miss = (_s.missBase + _s.missWay * way * way + extra + _s.missPerHit * Hits) * share * _them.miss * Mathf.Lerp(1f, _s.pushMiss, Push) * (b.soft || b.chop ? 1f : _power);
            if (b.power) miss = Mathf.Max(miss, _s.missPower * _them.power * Mathf.Lerp(1f, _s.pushPower, Push));
            _theirNext = ShotOutcome.In;
            if (_rng.NextFloat() < miss)
            {
                if ((way > 0.4f || b.power) && _rng.NextFloat() < 0.75f) b.reached = false; // too far: it goes past them
                else _theirNext = b.chop ? ShotOutcome.Net : _rng.NextFloat() < 0.5f ? ShotOutcome.Net : ShotOutcome.Long;
            }
            _themAt = right * 0.5f; // halfway back to the middle until your next ball
        }

        public RallyBall ByThem()
        {
            Hits++; Length++;
            bool hard = _theirNext == ShotOutcome.In && _rng.NextFloat() < (_lastChop ? _s.attackChop : _lastSoft ? _s.attackSoft : _s.attack) * _them.attack;
            if (_drill == DrillKind.HardBalls) hard = true;
            _theirHard = hard;
            var b = new RallyBall
            {
                target = _rng.Range(-1f, 1f) * _s.aimWidth, hard = hard, reached = true, outcome = _theirNext,
                seconds = Mathf.Max(_s.smashFlight, Flight * (hard ? _s.hardShare : 1f) * Pace()) * _time,
            };
            if (b.outcome != ShotOutcome.In) return b;
            if (_drill >= DrillKind.ForehandRally) PlaceForDrill(ref b);
            if (_them.feint > 0f && _rng.NextFloat() < _them.feint)
            {
                b.feint = true;
                b.shown = b.target - Mathf.Sign(b.target) * _s.aimWidth; // it looks like the middle or the other side
            }
            if (_drill == DrillKind.Targets) // always a star, on either side
            {
                Bonus = BonusTarget.Flames; _bonusLeft = 1;
                BonusSide = _rng.NextFloat() < 0.5f ? -1 : 1;
            }
            if (_extras && Bonus == BonusTarget.None && _rng.NextFloat() < _s.targetChance)
            {
                bool gold = !_doubleUsed && _yours <= _s.pointsToWin - 2 && _rng.NextFloat() < _s.doubleShare;
                Bonus = gold ? BonusTarget.Double : BonusTarget.Flames;
                if (gold) _doubleUsed = true;
                BonusSide = _rng.NextFloat() < 0.5f ? -1 : 1;
                _bonusLeft = _s.targetHits;
            }
            return b;
        }

        /// <summary>TRAIN-001: where the ball of an attribute's drill comes, and the side on which yours counts.</summary>
        void PlaceForDrill(ref RallyBall b)
        {
            int side; // the star, from your view
            switch (_drill)
            {
                // Diagonal: always to your forehand (their left, your right), and back to theirs; the backhand the other way round.
                case DrillKind.ForehandRally: b.target = -_rng.Range(0.5f, 1f) * _s.aimWidth; side = -1; break;
                case DrillKind.BackhandRally: b.target = _rng.Range(0.1f, 0.8f) * _s.aimWidth; side = 1; break;
                case DrillKind.Footwork: b.target = -_turn * _rng.Range(0.75f, 1f) * _s.aimWidth; side = _turn; _turn = -_turn; break;
                default: return;
            }
            Bonus = BonusTarget.Flames; BonusSide = side; _bonusLeft = 1;
        }

        /// <summary>The rally is over. Returns how many points it is worth, and whether it was a long one you won (more flames).</summary>
        public int Point(bool yours, out bool longRally)
        {
            LostInRow = yours ? 0 : LostInRow + 1;
            WonInRow = yours ? WonInRow + 1 : 0;
            longRally = _extras && yours && Length >= _s.rallyLong;
            if (longRally) AddFlames(_s.flamesLongRally);
            int worth = yours && DoublePoint ? 2 : 1;
            if (yours) _yours += worth;
            Bonus = BonusTarget.None; DoublePoint = false;
            return worth;
        }

        public void Point(bool yours) => Point(yours, out _);
    }
}
