namespace Trainoro
{
    /// <summary>The manager's stroke buttons (forehand or backhand is picked from the side the ball comes to).</summary>
    public enum PlayChoice { Push, Flick, Loop, Block, Drive, Smash }

    /// <summary>How well a press was timed against the closing ring.</summary>
    public enum HitTiming { Perfect, Good, Early, Late }

    /// <summary>
    /// TECH-006: the rules of the manager's own rally (read, choose, time). Which stroke answers which ball (the same
    /// table tennis the planner's reply table and the app's skill checks use), how a press is timed, and what the player
    /// reads off the coming ball. Plain C#, no scene access.
    /// </summary>
    public static class ManagerRally
    {
        /// <summary>Seconds (game time) around the ring's close: perfect, good; beyond good it's early or late.</summary>
        public const float PerfectWindow = 0.06f, GoodWindow = 0.12f;
        /// <summary>The ring closes this long before the bat meets the ball, so every press is judged before contact.</summary>
        public const float RingLead = GoodWindow;
        /// <summary>The game runs this slow while a ball comes to the manager (time to read and choose).</summary>
        public const float SlowMotion = 0.5f;
        /// <summary>A demonstration: this many good shots out of <see cref="DemoShots"/> count as "showed them".</summary>
        public const int DemoShots = 5, DemoGood = 3;

        public static readonly PlayChoice[] Buttons =
            { PlayChoice.Push, PlayChoice.Flick, PlayChoice.Loop, PlayChoice.Block, PlayChoice.Drive, PlayChoice.Smash };

        /// <summary>The serves the manager can play (a short backspin, a sidespin, a float, a fast long one).</summary>
        public static readonly string[] Serves =
            { "srv_fh_pendulum_backspin", "srv_fh_tomahawk", "srv_fh_pendulum_no_spin", "srv_fh_fast_long" };

        public static string Label(PlayChoice c)
        {
            switch (c)
            {
                case PlayChoice.Push: return "PUSH";
                case PlayChoice.Flick: return "FLICK";
                case PlayChoice.Loop: return "LOOP";
                case PlayChoice.Block: return "BLOCK";
                case PlayChoice.Drive: return "DRIVE";
                default: return "SMASH";
            }
        }

        public static StrokeKind Kind(PlayChoice c, bool forehand)
        {
            switch (c)
            {
                case PlayChoice.Push: return forehand ? StrokeKind.FhPush : StrokeKind.BhPush;
                case PlayChoice.Flick: return forehand ? StrokeKind.FhFlick : StrokeKind.BhFlick;
                case PlayChoice.Loop: return forehand ? StrokeKind.FhTopspin : StrokeKind.BhTopspin;
                case PlayChoice.Block: return forehand ? StrokeKind.FhBlock : StrokeKind.BhBlock;
                case PlayChoice.Drive: return forehand ? StrokeKind.FhDrive : StrokeKind.BhDrive;
                default: return StrokeKind.FhSmash;
            }
        }

        /// <summary>The ball lands on the hitter's left half (their x &lt; 76 cm): the receiver's right, their forehand.</summary>
        public static bool Forehand(in Shot incoming) => incoming.landX < 76f;

        /// <summary>A press <paramref name="error"/> seconds after the ring closed (negative: before); null = no press.</summary>
        public static HitTiming Timing(float? error)
        {
            if (!error.HasValue) return HitTiming.Late;
            float e = error.Value;
            if (e < -GoodWindow) return HitTiming.Early;
            if (e > GoodWindow) return HitTiming.Late;
            return e >= -PerfectWindow && e <= PerfectWindow ? HitTiming.Perfect : HitTiming.Good;
        }

        /// <summary>Is <paramref name="c"/> an answer to this ball? Else where it goes and why (the coach's words).</summary>
        public static ShotOutcome Answer(PlayChoice c, in Shot incoming, out string why)
        {
            why = null;
            bool shortBall = incoming.shortBall && !incoming.high;
            if (incoming.high)
            {
                if (c == PlayChoice.Smash || c == PlayChoice.Loop || c == PlayChoice.Drive) return ShotOutcome.In;
                why = "A high ball: hit it down with a smash. Pushing, blocking or flicking it pops it up long.";
                return ShotOutcome.Long;
            }
            switch (incoming.spin)
            {
                case BallSpin.Backspin:
                    if (shortBall)
                    {
                        if (c == PlayChoice.Push || c == PlayChoice.Flick) return ShotOutcome.In;
                        why = c == PlayChoice.Loop
                            ? "Short backspin leaves no room to loop over the table: it catches the net. Push or flick it."
                            : "Backspin pulls a flat stroke down into the net. Push it (open blade) or flick it.";
                        return ShotOutcome.Net;
                    }
                    if (c == PlayChoice.Loop || c == PlayChoice.Push) return ShotOutcome.In;
                    why = "Long backspin pulls a flat stroke into the net: lift it with a loop, or push it back.";
                    return ShotOutcome.Net;
                case BallSpin.Topspin:
                case BallSpin.Speed:
                    if (c == PlayChoice.Block || c == PlayChoice.Loop || c == PlayChoice.Drive) return ShotOutcome.In;
                    why = incoming.spin == BallSpin.Speed
                        ? "A fast ball: block it or counter it. Pushing it, flicking it or smashing it sends it long."
                        : "Topspin kicks off an open blade: a push or flick goes long. Block it (closed blade) or counter.";
                    return ShotOutcome.Long;
                case BallSpin.Sidespin:
                    if (c == PlayChoice.Push || c == PlayChoice.Flick || c == PlayChoice.Loop || c == PlayChoice.Drive) return ShotOutcome.In;
                    why = c == PlayChoice.Block
                        ? "Sidespin kicks a passive block off the side: play through the ball (push, flick or loop) against the spin."
                        : "Not high enough to smash: the sidespin ball flies long. Push, flick or loop it.";
                    return c == PlayChoice.Block ? ShotOutcome.Wide : ShotOutcome.Long;
                default: // no spin (a float)
                    if (c == PlayChoice.Drive || c == PlayChoice.Loop || (c == PlayChoice.Flick && shortBall)) return ShotOutcome.In;
                    if (c == PlayChoice.Block) { why = "A slow float has no pace to block: it drops into the net. Attack it."; return ShotOutcome.Net; }
                    why = c == PlayChoice.Push
                        ? "No spin: a push floats up high and long. Attack the float with a drive or a flick."
                        : c == PlayChoice.Flick ? "A long float is too deep to flick: drive or loop it."
                        : "Not high enough to smash: drive or loop the float instead.";
                    return ShotOutcome.Long;
            }
        }

        /// <summary>
        /// The manager's shot: the stroke must answer the ball, then the press must be on time (early: off the side;
        /// late: met behind the body, long). No press at all is late.
        /// </summary>
        public static ShotOutcome Judge(PlayChoice? c, float? error, in Shot incoming, out HitTiming timing, out string why)
        {
            timing = Timing(error);
            if (!c.HasValue) { why = "Too late: no stroke chosen before the ball arrived."; return ShotOutcome.Long; }
            var outcome = Answer(c.Value, incoming, out why);
            if (outcome != ShotOutcome.In) return outcome;
            if (timing == HitTiming.Early) { why = "Right stroke, but too early: met on the rise, it flew off the side."; return ShotOutcome.Wide; }
            if (timing == HitTiming.Late) { why = "Right stroke, but late: met behind the body, it went long."; return ShotOutcome.Long; }
            return ShotOutcome.In;
        }

        /// <summary>Serve timing: the toss must be met on time (early or late: a fault serve).</summary>
        public static ShotOutcome JudgeServe(float? error, out HitTiming timing, out string why)
        {
            timing = Timing(error);
            why = null;
            if (timing == HitTiming.Early) { why = "Too early: the ball must be falling when you hit it."; return ShotOutcome.ServeFault; }
            if (timing == HitTiming.Late) { why = "Too late: the ball dropped past the bat."; return ShotOutcome.ServeFault; }
            return ShotOutcome.In;
        }

        /// <summary>What the manager reads off the coming ball: length and spin, and for a serve its name.</summary>
        public static string Read(in Shot s, TechniqueCatalog cat)
        {
            string length = s.high ? "high" : s.shortBall ? "short" : "long";
            string spin;
            switch (s.spin)
            {
                case BallSpin.Backspin: spin = "backspin"; break;
                case BallSpin.Topspin: spin = "topspin"; break;
                case BallSpin.Sidespin: spin = "sidespin"; break;
                case BallSpin.Speed: spin = "fast"; break;
                default: spin = "no spin"; break;
            }
            string side = Forehand(s) ? "forehand" : "backhand";
            var serve = s.IsServe && cat != null && s.serveId != null ? cat.Serve(s.serveId) : null;
            return (serve != null ? serve.name + " · " : "") + $"{length} · {spin} · to your {side}";
        }
    }
}
