using System;
using System.Collections.Generic;
using Trainoro.Simulation;

namespace Trainoro
{
    /// <summary>One ball: who hits it, how, with what spin, where it lands, and whether it stays in.</summary>
    public struct Shot
    {
        public bool byA;
        public StrokeKind kind;
        public BallSpin spin;
        /// <summary>Lands short (would bounce twice) / high (a lob or a popped-up ball, there to be smashed).</summary>
        public bool shortBall, high;
        /// <summary>Landing in table cm from the hitter's view: x 0–152.5 from their left, y 0–274 from their end line.</summary>
        public float landX, landY;
        public ShotOutcome outcome;
        /// <summary>The fault that caused the error, if one did.</summary>
        public FaultId? cause;
        /// <summary>Serve or receive id from the app's catalog (null for rally strokes).</summary>
        public string serveId, receiveId;
        /// <summary>MATCH-006: in, and out of the other player's reach: the point is won with this ball.</summary>
        public bool winner;
        public bool IsServe => kind == StrokeKind.Serve;
    }

    /// <summary>
    /// TECH-002: shot-by-shot rally planning for one table. Drill blocks follow the drill's pattern from the Trainoro app
    /// (stroke kinds and landings); serve &amp; receive and games use the player's serve repertoire, the app's receive
    /// answers to each serve, and a reply table for the ball that came. Errors come from the stroke, the level and the
    /// player's faults. Plain C#, seeded; no allocations per shot.
    /// </summary>
    public sealed class RallyPlanner
    {
        readonly TechniqueCatalog _cat;
        readonly TechniqueSettings _s;
        readonly SimRandom _rng;
        readonly List<ReceiveData> _answers = new List<ReceiveData>();
        public TechniqueParticipant A, B;
        public SessionBlock Block;
        Shot _last;
        int _pattern, _hits;
        /// <summary>Hits after which the rally must end (match points are short, KI-102); 0 = no limit.</summary>
        public int MaxHits;
        /// <summary>A demonstration by a coach or the manager: the demonstrator's balls never miss.</summary>
        public TechniqueParticipant Flawless;
        /// <summary>MATCH-006: the score already says who wins this rally (true: A). That player never misses, and from
        /// <see cref="MaxHits"/> hits on the point ends: with their winner or the other's mistake. Null: chance decides.</summary>
        public bool? PointTo;
        bool Safe(TechniqueParticipant p) => p == Flawless || PointTo.HasValue && p == Of(PointTo.Value);

        public RallyPlanner(TechniqueCatalog cat, TechniqueSettings s, uint seed)
        {
            _cat = cat; _s = s; _rng = new SimRandom(seed);
        }

        public Shot Last => _last;
        /// <summary>TECH-006: a ball the manager played: the next reply answers it.</summary>
        public void SetLast(in Shot s) { _last = s; _hits++; }
        public int Hits => _hits;
        TechniqueParticipant Of(bool a) => a ? A : B;

        /// <summary>Who serves this rally in a drill (the pattern's feeder); null: the caller's alternation decides.</summary>
        public bool? DrillServer()
        {
            var seq = Block?.drill?.strokes;
            if (Block == null || Block.kind != BlockKind.Drill || seq == null || seq.Length == 0) return null;
            var first = seq[0];
            bool byPlayer = first.ByPlayer;
            bool feeder = first.Kind == StrokeKind.Serve || first.Kind == StrokeKind.Feed ? byPlayer : !byPlayer;
            return feeder == Block.activeIsA;
        }

        // ---------------------------------------------------------------- Serve

        public Shot Serve(bool aServes)
        {
            _hits = 0;
            var server = Of(aServes);
            var shot = new Shot { byA = aServes, kind = StrokeKind.Serve };
            var seq = Block?.kind == BlockKind.Drill ? Block.drill?.strokes : null;
            _pattern = 0;
            if (seq != null && seq.Length > 0)
            {
                var first = seq[0];
                if (first.Kind == StrokeKind.Serve || first.Kind == StrokeKind.Feed) { _pattern = 1; Land(ref shot, first); }
                else { shot.landX = 120f; shot.landY = 230f; } // a simple start ball to where the pattern begins
                shot.serveId = server.serves.Count > 0 ? server.serves[0] : "srv_fh_pendulum_backspin";
                if (first.Kind == StrokeKind.Feed || first.Kind != StrokeKind.Serve) shot.serveId = "srv_fh_pendulum_no_spin";
            }
            else if (Block?.kind == BlockKind.Warmup) shot.serveId = "srv_fh_pendulum_no_spin"; // a simple start ball
            else shot.serveId = PickServe(server);
            var def = _cat.Serve(shot.serveId);
            shot.shortBall = def == null || !def.Long;
            shot.spin = def == null ? BallSpin.Backspin : def.Has("backspin") ? BallSpin.Backspin : def.Has("topspin") ? BallSpin.Topspin
                      : def.Has("speed") ? BallSpin.Speed : def.Has("sidespin") ? BallSpin.Sidespin : BallSpin.None;
            if (Block?.kind == BlockKind.Warmup)
            {
                shot.shortBall = false; shot.spin = BallSpin.None;
                shot.landX = _rng.Range(22f, 40f); shot.landY = _rng.Range(225f, 250f); // long, to the receiver's forehand
            }
            else if (seq == null || seq.Length == 0)
            {
                shot.landX = _rng.Range(25f, 128f);
                shot.landY = shot.shortBall ? _rng.Range(175f, 215f) : _rng.Range(235f, 262f);
                Aim(ref shot, server);
            }
            // Fault serve (toss, hidden ball), else the odd serve into the net.
            float law = Math.Max(server.faults.Strength(FaultId.LowToss), server.faults.Strength(FaultId.HiddenBall));
            if (!Safe(server) && law > 0f && _rng.NextFloat() < law * _s.serveFaultChance)
            {
                shot.outcome = ShotOutcome.ServeFault;
                shot.cause = server.faults.Strength(FaultId.LowToss) >= law ? FaultId.LowToss : FaultId.HiddenBall;
            }
            else if (!Safe(server) && _rng.NextFloat() < _s.errorServe * LevelFactor(server.level)) shot.outcome = ShotOutcome.Net;
            server.report.Record(StrokeKind.Serve, shot.outcome, server.faults, shot.cause);
            _last = shot;
            return shot;
        }

        string PickServe(TechniqueParticipant p)
        {
            if (p.serves.Count == 0) return "srv_fh_pendulum_backspin";
            string pick = null;
            bool wantLong = _rng.NextFloat() < _s.longServeShare;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                var id = p.serves[_rng.Range(0, p.serves.Count)];
                var def = _cat.Serve(id);
                bool isLong = def != null && def.Long;
                if (p.serves.Count > 1 && id == p.lastServe && id == p.lastServe2) continue; // never three in a row
                pick = id;
                if (isLong == wantLong) break;
            }
            if (pick == null) pick = p.serves.Find(x => x != p.lastServe) ?? p.serves[0];
            p.lastServe2 = p.lastServe; p.lastServe = pick;
            return pick;
        }

        // ---------------------------------------------------------------- Returns

        /// <summary>The next ball, by the other player, after <see cref="Last"/> (which must have stayed in).</summary>
        public Shot Next()
        {
            var prev = _last;
            bool byA = !prev.byA;
            var hitter = Of(byA);
            var shot = new Shot { byA = byA };
            var seq = Block?.kind == BlockKind.Drill ? Block.drill?.strokes : null;
            bool receive = prev.IsServe;
            if (Block?.kind == BlockKind.Warmup) WarmUp(ref shot, prev);
            else if (receive && (seq == null || seq.Length == 0) && HasAnswers(prev.serveId))
                ChooseReceive(ref shot, prev, hitter);
            else if (seq != null && seq.Length > 0)
            {
                var st = seq[_pattern % seq.Length];
                if (st.Kind == StrokeKind.Serve || st.Kind == StrokeKind.Feed) { _pattern++; st = seq[_pattern % seq.Length]; }
                _pattern++;
                shot.kind = st.Kind == StrokeKind.Feed || st.Kind == StrokeKind.Serve ? StrokeKind.FhDrive : st.Kind;
                Land(ref shot, st);
                shot.spin = TechniqueCatalog.SpinOf(shot.kind);
                shot.shortBall = shot.landY < 205f;
            }
            else Reply(ref shot, prev, hitter);
            if (Block == null || Block.kind != BlockKind.Warmup && Block.kind != BlockKind.Drill) Aim(ref shot, hitter);

            if (shot.outcome == ShotOutcome.In) Miss(ref shot, hitter);
            _hits++;
            if (MaxHits > 0 && _hits >= MaxHits && shot.outcome == ShotOutcome.In)
            {
                if (!Safe(hitter)) shot.outcome = _rng.NextFloat() < 0.5f ? ShotOutcome.Net : ShotOutcome.Long; // the point ends here
                else if (PointTo.HasValue) shot.winner = _rng.NextFloat() < WinnerChance(shot.kind);
            }
            if (shot.outcome != ShotOutcome.In) MissLanding(ref shot);
            hitter.report.Record(shot.kind, shot.outcome, hitter.faults, shot.cause);
            _last = shot;
            return shot;
        }

        bool HasAnswers(string serveId)
        {
            _cat.ReceivesFor(serveId, _answers);
            return _answers.Count > 0;
        }

        /// <summary>The receiver reads the serve: a good answer from the app's receive catalog, or (by level and the
        /// wrong-receive fault) a wrong one that ends in the net or long, as the app's skill check says.</summary>
        void ChooseReceive(ref Shot shot, Shot serve, TechniqueParticipant r)
        {
            bool forehand = serve.landX < 76f; // lands on the server's left: the receiver's right, their forehand
            _cat.ReceivesFor(serve.serveId, _answers);
            float good = r.level == SkillLevel.Advanced ? _s.goodReceiveAdvanced : r.level == SkillLevel.Intermediate ? _s.goodReceiveIntermediate : _s.goodReceiveBeginner;
            float wrongFault = r.faults.Strength(FaultId.WrongReceive);
            good *= 1f - 0.5f * wrongFault;
            if (Safe(r)) good = 1f;
            if (_answers.Count > 0 && _rng.NextFloat() < good)
            {
                // Prefer answers on the side the ball comes to, and at or below the receiver's level.
                ReceiveData pick = null; int seen = 0;
                foreach (var a in _answers)
                {
                    bool side = (a.family == "forehand") == forehand;
                    if (!side || (int)a.Level > (int)r.level + 1) continue;
                    if (_rng.Range(0, ++seen) == 0) pick = a;
                }
                if (pick == null) pick = _answers[_rng.Range(0, _answers.Count)];
                shot.receiveId = pick.id;
                shot.kind = pick.Stroke;
                shot.spin = pick.outgoing.Length > 0 && pick.outgoing[0] == "topspin" ? BallSpin.Topspin
                          : pick.outgoing.Length > 0 && pick.outgoing[0] == "speed" ? BallSpin.Speed : BallSpin.Backspin;
                shot.shortBall = pick.id.Contains("short") || pick.id.Contains("touch");
                shot.landX = _rng.Range(20f, 132f);
                shot.landY = shot.shortBall ? _rng.Range(165f, 205f) : _rng.Range(225f, 262f);
                return;
            }
            // A wrong read: flat or attacking against backspin dies in the net; pushing a long or fast serve pops it up long.
            bool backspin = serve.spin == BallSpin.Backspin;
            shot.kind = backspin ? (forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive) : (forehand ? StrokeKind.FhPush : StrokeKind.BhPush);
            shot.spin = TechniqueCatalog.SpinOf(shot.kind);
            shot.outcome = backspin ? ShotOutcome.Net : ShotOutcome.Long;
            shot.cause = wrongFault > 0f ? FaultId.WrongReceive : (FaultId?)null;
        }

        /// <summary>Warm-up: forehand to forehand (or backhand to backhand) drives crosscourt, steady and deep.</summary>
        void WarmUp(ref Shot shot, Shot prev)
        {
            bool forehand = prev.landX < 76f;
            shot.kind = forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive;
            shot.spin = BallSpin.Topspin;
            shot.landX = forehand ? _rng.Range(20f, 42f) : _rng.Range(110f, 132f); // crosscourt: to the same wing
            shot.landY = _rng.Range(222f, 258f);
        }

        /// <summary>Free play: the stroke the ball asks for (the reply table), by level.</summary>
        void Reply(ref Shot shot, Shot prev, TechniqueParticipant h)
        {
            bool forehand = prev.landX < 76f;
            float r = _rng.NextFloat();
            bool beginner = h.level == SkillLevel.Beginner, adv = h.level == SkillLevel.Advanced;
            StrokeKind fh, bh;
            if (prev.high) { fh = StrokeKind.FhSmash; bh = StrokeKind.FhSmash; }
            else if (prev.spin == BallSpin.Backspin && prev.shortBall)
            {
                bool flick = !beginner && r < (adv ? 0.35f : 0.2f);
                fh = flick ? StrokeKind.FhFlick : StrokeKind.FhPush; bh = flick ? StrokeKind.BhFlick : StrokeKind.BhPush;
            }
            else if (prev.spin == BallSpin.Backspin)
            {
                bool loop = r < (beginner ? 0.25f : adv ? 0.75f : 0.55f);
                fh = loop ? StrokeKind.FhTopspin : StrokeKind.FhPush; bh = loop ? StrokeKind.BhTopspin : StrokeKind.BhPush;
            }
            else if (prev.spin == BallSpin.Speed)
            {
                bool lob = r < 0.35f && !beginner;
                fh = lob ? StrokeKind.FhLob : StrokeKind.FhBlock; bh = lob ? StrokeKind.FhLob : StrokeKind.BhBlock;
            }
            else if (prev.spin == BallSpin.Topspin)
            {
                if (beginner) { fh = r < 0.6f ? StrokeKind.FhDrive : StrokeKind.FhBlock; bh = r < 0.6f ? StrokeKind.BhDrive : StrokeKind.BhBlock; }
                else if (r < 0.35f) { fh = StrokeKind.FhBlock; bh = StrokeKind.BhBlock; }
                else if (r < 0.6f) { fh = StrokeKind.FhCounter; bh = StrokeKind.BhCounter; }
                else if (r < 0.85f) { fh = StrokeKind.FhTopspin; bh = StrokeKind.BhTopspin; }
                else { fh = StrokeKind.FhDrive; bh = StrokeKind.BhDrive; }
            }
            else
            {
                if (r < 0.45f) { fh = StrokeKind.FhDrive; bh = StrokeKind.BhDrive; }
                else if (r < 0.9f || beginner) { fh = StrokeKind.FhTopspin; bh = StrokeKind.BhTopspin; }
                else { fh = StrokeKind.FhSmash; bh = StrokeKind.BhDrive; }
            }
            shot.kind = forehand ? fh : bh;
            if (h.way == MatchTactic.Attack || h.way == MatchTactic.Defend) shot.kind = InStyle(h.way, prev, forehand, shot.kind);
            shot.spin = TechniqueCatalog.SpinOf(shot.kind);
            shot.high = shot.kind == StrokeKind.FhLob;
            shot.shortBall = (shot.kind == StrokeKind.FhPush || shot.kind == StrokeKind.BhPush) && prev.shortBall && _rng.NextFloat() < 0.6f;
            shot.landX = _rng.Range(20f, 132f);
            shot.landY = shot.shortBall ? _rng.Range(165f, 205f) : shot.high ? _rng.Range(240f, 268f) : _rng.Range(215f, 262f);
        }

        /// <summary>MATCH-006: the stroke an attacker or a defender plays where others play <paramref name="usual"/>.</summary>
        StrokeKind InStyle(MatchTactic way, Shot prev, bool forehand, StrokeKind usual)
        {
            if (prev.high) return usual; // everybody smashes a lob
            float r = _rng.NextFloat();
            StrokeKind K(StrokeKind fh, StrokeKind bh) => forehand ? fh : bh;
            if (way == MatchTactic.Attack)
            {
                if (prev.spin == BallSpin.Backspin && prev.shortBall)
                    return r < 0.75f ? K(StrokeKind.FhFlick, StrokeKind.BhFlick) : K(StrokeKind.FhPush, StrokeKind.BhPush);
                if (prev.spin == BallSpin.Backspin) return K(StrokeKind.FhTopspin, StrokeKind.BhTopspin);
                if (prev.spin == BallSpin.Speed) return K(StrokeKind.FhCounter, StrokeKind.BhCounter);
                if (r < 0.3f) return K(StrokeKind.FhSmash, StrokeKind.BhCounter);
                return r < 0.8f ? K(StrokeKind.FhTopspin, StrokeKind.BhTopspin) : K(StrokeKind.FhCounter, StrokeKind.BhCounter);
            }
            if (prev.spin == BallSpin.Backspin) return r < 0.8f || prev.shortBall ? K(StrokeKind.FhPush, StrokeKind.BhPush) : K(StrokeKind.FhChop, StrokeKind.BhChop);
            if (prev.spin == BallSpin.Speed) return r < 0.45f ? StrokeKind.FhLob : K(StrokeKind.FhBlock, StrokeKind.BhBlock);
            return r < 0.65f ? K(StrokeKind.FhChop, StrokeKind.BhChop) : r < 0.9f ? K(StrokeKind.FhBlock, StrokeKind.BhBlock) : StrokeKind.FhLob;
        }

        /// <summary>MATCH-006: "Target the backhand": nine balls in ten go to the other player's backhand corner.</summary>
        void Aim(ref Shot shot, TechniqueParticipant h)
        {
            if (h.way == MatchTactic.Backhand && _rng.NextFloat() < 0.9f) shot.landX = _rng.Range(104f, 134f);
        }

        /// <summary>How often the last ball of a point, hit by its winner, is out of reach (else the other one gets there and misses).</summary>
        static float WinnerChance(StrokeKind k)
        {
            switch (k)
            {
                case StrokeKind.FhSmash: return 0.9f;
                case StrokeKind.FhTopspin: case StrokeKind.BhTopspin: case StrokeKind.FhCounter: case StrokeKind.BhCounter: return 0.55f;
                case StrokeKind.FhFlick: case StrokeKind.BhFlick: return 0.45f;
                case StrokeKind.FhDrive: case StrokeKind.BhDrive: return 0.35f;
                default: return 0f;
            }
        }

        void Miss(ref Shot shot, TechniqueParticipant h)
        {
            if (Safe(h)) return;
            var worst = h.faults.Worst(shot.kind);
            float p = BaseError(shot.kind) * LevelFactor(h.level) * (1f + _s.faultErrorFactor * worst.strength);
            if (Block?.kind == BlockKind.Warmup) p *= 0.5f; // an easy, steady rhythm
            // No recovery: the ball after a wide one is late.
            if (h.faults.Strength(FaultId.NoRecovery) > 0f && (_last.landX < 30f || _last.landX > 122f))
                p += 0.05f * h.faults.Strength(FaultId.NoRecovery);
            if (_rng.NextFloat() >= p) return;
            if (worst.strength > 0f && _rng.NextFloat() < worst.strength / (worst.strength + 0.5f))
            {
                shot.cause = worst.id;
                shot.outcome = TechniqueFaults.Get(worst.id).error;
            }
            else shot.outcome = _rng.NextFloat() < 0.5f ? ShotOutcome.Net : _rng.NextFloat() < 0.7f ? ShotOutcome.Long : ShotOutcome.Wide;
        }

        /// <summary>Where a ball that went wrong is aimed (the net's line, beyond the end, off the side).</summary>
        public static void MissLanding(ref Shot shot)
        {
            switch (shot.outcome)
            {
                case ShotOutcome.Net: shot.landY = 137f; break;
                case ShotOutcome.Long: shot.landY = 300f; shot.high = false; break;
                case ShotOutcome.Wide: shot.landX = shot.landX < 76f ? -25f : 177f; break;
            }
        }

        /// <summary>A drill stroke's landing, turned into the hitter's own view (the app writes them from the player's).</summary>
        void Land(ref Shot shot, DrillStrokeData st)
        {
            float x = st.toX, y = st.toY;
            if (st.altX != null && st.altX.Length > 0 && _rng.NextFloat() < 0.5f) x = st.altX[_rng.Range(0, st.altX.Length)];
            if (!st.ByPlayer) { x = 152.5f - x; y = 274f - y; }
            shot.landX = x; shot.landY = y;
        }

        float BaseError(StrokeKind k)
        {
            switch (k)
            {
                case StrokeKind.FhPush: case StrokeKind.BhPush: case StrokeKind.FhChop: case StrokeKind.BhChop: return _s.errorPush;
                case StrokeKind.FhBlock: case StrokeKind.BhBlock: case StrokeKind.FhLob: return _s.errorBlock;
                case StrokeKind.FhTopspin: case StrokeKind.BhTopspin: case StrokeKind.FhCounter: case StrokeKind.BhCounter: return _s.errorLoop;
                case StrokeKind.FhFlick: case StrokeKind.BhFlick: return _s.errorFlick;
                case StrokeKind.FhSmash: return _s.errorSmash;
                default: return _s.errorDrive;
            }
        }

        float LevelFactor(SkillLevel l) => l == SkillLevel.Advanced ? _s.errorAdvanced : l == SkillLevel.Intermediate ? _s.errorIntermediate : _s.errorBeginner;
    }
}
