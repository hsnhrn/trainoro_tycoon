using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-002: varied training at the tables. Each pair's visit gets a session plan (warm-up, a drill from the
    /// Trainoro app, serve &amp; receive, a practice game); every ball is a planned shot (stroke, spin, landing, in or
    /// out). Balls that go wrong fly with the app's physics into the net, long or wide.
    /// </summary>
    public partial class ClubLifeDirector
    {
        TechniqueCatalog _techCat;
        SimRandom _techRng;
        /// <summary>Drills members did lately in this hall (not saved): the next sessions vary.</summary>
        readonly List<string> _hallRecentDrills = new List<string>();

        TechniqueSettings Tech => _sim != null ? _sim.Club.Settings.technique : _defaultTech;
        static readonly TechniqueSettings _defaultTech = new TechniqueSettings();

        TechniqueCatalog TechCat
        {
            get
            {
                if (_techCat == null)
                {
                    try { _techCat = TechniqueCatalog.Load(); }
                    catch (System.Exception e) { Debug.LogWarning("TECH-001: no technique catalog, rallies stay simple. " + e.Message); }
                }
                return _techCat;
            }
        }

        SimRandom TechRng => _techRng ?? (_techRng = new SimRandom(SimRandom.SeedFromTime()));

        // ---------------------------------------------------------------- Session and participants

        /// <summary>The person's training self for this visit: a squad player's own (saved) faults, or a member's rolled
        /// level, the odd fault, and 1–3 serves.</summary>
        TechniqueParticipant Participant(Person p, Pair pair)
        {
            if (p.Technique != null) return p.Technique;
            var cat = TechCat;
            var t = new TechniqueParticipant { name = p.DisplayName ?? "Player" };
            var rng = TechRng;
            if (p.Player != null)
            {
                t.player = p.Player;
                t.level = SessionPlanner.LevelFromSkill(p.Player.Skill);
                t.faults = p.Player.Faults; // the same list: corrections are saved
                SessionPlanner.Repertoire(cat, t.level, true, new SimRandom((uint)(p.Player.Id * 4099 + 3)), t.serves);
            }
            else
            {
                bool staff = p.Role == MoodRole.ClubCoach || p.Role == MoodRole.PerformanceCoach;
                t.level = staff ? SkillLevel.Advanced : SessionPlanner.RollMemberLevel(rng, _sim != null ? _sim.Club.Reputation : 0f);
                if (!staff && rng.NextFloat() < Tech.memberFaultChance)
                {
                    var f = (FaultId)rng.Range(0, TechniqueFaults.All.Length);
                    t.faults.Add(f, rng.Range(0.4f, 0.8f));
                }
                SessionPlanner.Repertoire(cat, t.level, staff, rng, t.serves);
            }
            p.Technique = t;
            RefreshFaultLook(p); // TECH-003: the figure shows its worst habit
            return t;
        }

        /// <summary>Plans the session when a new pair starts at the table (or the match players change).</summary>
        bool EnsureSession(TableSlot t)
        {
            var cat = TechCat;
            if (cat == null || t.pair == null) return false;
            if (t.planner != null && t.plannedFor == t.pair && t.plannedA == t.pair.a && t.plannedB == t.pair.b) return true;
            t.planner = t.planner ?? new RallyPlanner(cat, Tech, TechRng.NextUInt());
            t.plannedFor = t.pair; t.plannedA = t.pair.a; t.plannedB = t.pair.b;
            var pa = Participant(t.pair.a, t.pair);
            var pb = Participant(t.pair.b, t.pair);
            t.planner.A = pa; t.planner.B = pb; t.planner.Flawless = null; t.planner.MaxHits = 0;
            if (t == _matchSlot)
                t.plan = new List<SessionBlock> { new SessionBlock { kind = BlockKind.Game, share = 1f } };
            else
            {
                var recent = pa.player != null ? pa.player.RecentDrills : _hallRecentDrills;
                t.plan = SessionPlanner.Plan(cat, Tech, TechRng, pa, pb, t.pair.robotDrill, recent);
                foreach (var b in t.plan)
                {
                    if (b.drill == null) continue;
                    SessionPlanner.Remember(recent, b.drill.id, Tech.recentDrills);
                    if (pb.player != null && pb.player != pa.player) SessionPlanner.Remember(pb.player.RecentDrills, b.drill.id, Tech.recentDrills);
                }
            }
            t.sessionStart = Time.time;
            t.block = -1;
            t.robotStroke = 0;
            pa.report.Clear(); pb.report.Clear();
            UpdateBlock(t);
            return true;
        }

        /// <summary>Moves on to the session block for the time played so far (called between points).</summary>
        void UpdateBlock(TableSlot t)
        {
            if (t.plan == null || t.plan.Count == 0 || t.coaching != null) return; // TECH-003: the coach's drill holds
            float length = t.pair.playUntil > t.sessionStart && t.pair.playUntil < float.MaxValue ? t.pair.playUntil - t.sessionStart : 60f;
            int i = SessionPlanner.BlockAt(t.plan, Mathf.Clamp01((Time.time - t.sessionStart) / Mathf.Max(1f, length)));
            if (i == t.block) return;
            t.block = i;
            t.planner.Block = t.plan[i];
            t.pair.a.Technique.report.drill = t.plan[i].Title;
            t.pair.b.Technique.report.drill = t.plan[i].Title;
        }

        /// <summary>The session's current block title ("Falkenberg", "Serve &amp; receive"…), for the person card.</summary>
        public string TrainingOf(Person p)
        {
            foreach (var t in _tables.Values)
                if (t.pair != null && (t.pair.a == p || t.pair.b == p) && t.plan != null && t.block >= 0)
                    return t.coaching != null && t.planner.Block != null ? t.planner.Block.Title : t.plan[t.block].Title; // TECH-003: the coach's drill
            return null;
        }

        // ---------------------------------------------------------------- Planned balls

        /// <summary>Plans the serve (a drill's feeder serves) and the receiver's answer. Who serves.</summary>
        bool PlanServe(TableSlot t, bool aServes)
        {
            UpdateBlock(t);
            var pl = t.planner;
            var drillServer = pl.DrillServer();
            if (drillServer.HasValue) aServes = drillServer.Value;
            pl.MaxHits = t == _matchSlot ? Mathf.Max(1, t.hitsLeft) : 0; // KI-102: match points stay short
            t.shot = pl.Serve(aServes);
            t.land = LandWorld(t, t.shot);
            if (t.shot.outcome == ShotOutcome.In)
            {
                t.next = pl.Next();
                var receiver = aServes ? t.pair.b : t.pair.a;
                if (t != _mpTable || receiver != _mpManager) receiver.QueueStroke(t.next.kind); // TECH-006: you choose your own
            }
            return aServes;
        }

        /// <summary>
        /// The striker has just hit the planned ball: it flies to its landing, or (a miss) into the net, long or wide.
        /// The other player's answer is planned now, so they are already in that stroke when it comes. True: the rally
        /// went into the error phase.
        /// </summary>
        bool PlayPlanned(TableSlot t, Person striker)
        {
            if (t == _mpTable && striker == _mpManager) t.next = MpHit(t); // TECH-006: your stroke, judged
            t.shot = t.next;
            if (t.shot.outcome != ShotOutcome.In)
            {
                if (IsHeard(t.itemId)) ClubAudio.Play(StrokeSounds.Contact(t.shot.kind), t.hitFrom); // AUD-006: the miss is hit too
                StartError(t, t.shot, t.hitFrom);
                return true;
            }
            t.land = LandWorld(t, t.shot);
            t.next = t.planner.Next();
            var receiver = striker == t.pair.a ? t.pair.b : t.pair.a;
            if (t == _mpTable && receiver == _mpManager) MpIncoming(t); // TECH-006: the ball comes to you
            else receiver.QueueStroke(t.next.kind);
            return false;
        }

        /// <summary>Robot drills: the hitter plays the strokes of the drill's pattern (the player's balls), in turn.</summary>
        void QueueRobotStroke(TableSlot t)
        {
            if (!EnsureSession(t)) return;
            var drill = t.plan != null && t.plan.Count > 0 ? t.plan[0].drill : null;
            if (drill == null || drill.strokes.Length == 0) return;
            for (int i = 0; i < drill.strokes.Length; i++)
            {
                var st = drill.strokes[(t.robotStroke + i) % drill.strokes.Length];
                if (!st.ByPlayer || st.Kind == StrokeKind.Serve || st.Kind == StrokeKind.Feed) continue;
                t.robotStroke = (t.robotStroke + i + 1) % drill.strokes.Length;
                t.pair.Hitter.QueueStroke(st.Kind);
                var rep = t.pair.Hitter.Technique;
                rep?.report.Record(st.Kind, ShotOutcome.In, rep.faults, null);
                return;
            }
        }

        // ---------------------------------------------------------------- Table frame

        /// <summary>The table seen from a hitter: origin at their end line's middle on the playing surface, along = to the
        /// opponent, right = their right. BallPhysics' frame: y along, x right, z up.</summary>
        struct TableFrame
        {
            public Vector3 origin, along, right;
            public Vector3 World(float x, float y, float z) => origin + right * x + along * y + Vector3.up * z;
            public Vector3 World(in BallPhysics b) => World(b.x, b.y, b.z);
            public void Local(Vector3 p, out float x, out float y, out float z)
            {
                var d = p - origin;
                x = Vector3.Dot(d, right); y = Vector3.Dot(d, along); z = d.y;
            }
        }

        static TableFrame FrameFor(TableSlot t, bool hitterIsA)
        {
            var along = hitterIsA ? t.spotB - t.spotA : t.spotA - t.spotB;
            along.y = 0f;
            along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, along);
            var top = t.centre; top.y = t.centre.y + RallyModel.TableY;
            return new TableFrame { origin = top - along * (BallPhysics.TableLength / 2f), along = along, right = right };
        }

        /// <summary>A shot's landing on the table in world space.</summary>
        static Vector3 LandWorld(TableSlot t, in Shot s)
        {
            var f = FrameFor(t, s.byA);
            return f.World(s.landX / 100f - BallPhysics.TableWidth / 2f, s.landY / 100f, 0f);
        }

        /// <summary>Height of the arc over the straight line, by stroke: a push skims the net, a loop arcs, a lob climbs.</summary>
        static float ArcFor(in Shot s)
        {
            if (s.high) return 0.9f;
            switch (s.kind)
            {
                case StrokeKind.FhPush: case StrokeKind.BhPush: return 0.08f;
                case StrokeKind.FhChop: case StrokeKind.BhChop: return 0.16f;
                case StrokeKind.FhBlock: case StrokeKind.BhBlock: return 0.12f;
                case StrokeKind.FhFlick: case StrokeKind.BhFlick: return 0.2f;
                case StrokeKind.FhTopspin: case StrokeKind.BhTopspin: return 0.34f;
                case StrokeKind.FhSmash: return 0.03f;
                case StrokeKind.Serve: return 0.1f;
                default: return 0.2f;
            }
        }

        /// <summary>
        /// The ball of a planned shot at <paramref name="u"/> (0 = hit, 1 = at the receiver's bat). TECH-010: seen from above
        /// it flies straight from the bat to the receiver's bat (<see cref="TableSlot.lineTo"/>, fixed at the hit), landing
        /// on that line at the shot's length, at the moment that keeps its speed smooth (<see cref="FlightPath"/>). It
        /// always clears the net. A serve bounces on its own half first.
        /// </summary>
        static Vector3 PlannedFlight(TableSlot t, in Shot s, Vector3 from, Vector3 to, float u)
        {
            var f = FrameFor(t, s.byA);
            f.Local(from, out float x0, out float y0, out _);
            f.Local(t.lineTo, out float x1, out float y1, out _);
            float landY = s.landY / 100f;
            var land = f.World(FlightPath.AcrossAt(x0, y0, x1, y1, landY), landY, 0f);
            t.land = land;
            float start = 0f;
            if (s.IsServe)
            {
                const float ownY = 0.5f; // the serve's first bounce, on the server's half
                var own = f.World(FlightPath.AcrossAt(x0, y0, x1, y1, ownY), ownY, 0f);
                if (u < RallyModel.ServeBounceAt)
                {
                    float k = u / RallyModel.ServeBounceAt;
                    return Vector3.Lerp(from, own, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.04f);
                }
                from = own; start = RallyModel.ServeBounceAt;
            }
            var before = land - from; before.y = 0f;
            var after = to - land; after.y = 0f;
            float bu = FlightPath.BounceU(start, before.magnitude, after.magnitude);
            t.bounceU = bu;
            if (u >= bu)
            {
                float k = (u - bu) / (1f - bu);
                float rise = s.high ? 0.5f : s.spin == BallSpin.Topspin ? 0.1f : s.spin == BallSpin.Backspin ? 0.07f : 0.12f;
                return Vector3.Lerp(land, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * rise);
            }
            float g = (u - start) / (bu - start);
            return Vector3.Lerp(from, land, g) + Vector3.up * (Mathf.Sin(g * Mathf.PI) * ClearArc(t, s, from, land));
        }

        /// <summary>AUD-006: the planned ball's bounce sound: the table, or its edge.</summary>
        static Sfx PlannedBounce(TableSlot t)
        {
            FrameFor(t, t.shot.byA).Local(t.land, out float x, out float y, out _);
            return StrokeSounds.Bounce(x, y);
        }

        /// <summary>The stroke's arc, raised where needed so the ball passes 2.5 cm over the net.</summary>
        static float ClearArc(TableSlot t, in Shot s, Vector3 from, Vector3 land)
        {
            float arc = ArcFor(s);
            var f = FrameFor(t, s.byA);
            f.Local(from, out _, out float y0, out float z0);
            f.Local(land, out _, out float y1, out _);
            const float net = BallPhysics.TableLength / 2f;
            if ((y0 - net) * (y1 - net) >= 0f || Mathf.Abs(y1 - y0) < 1e-3f) return arc;
            float k = (net - y0) / (y1 - y0);
            float line = Mathf.Lerp(z0, 0f, k), need = BallPhysics.NetHeight + 0.025f + BallPhysics.BallRadius;
            float sin = Mathf.Max(0.2f, Mathf.Sin(k * Mathf.PI));
            return Mathf.Max(arc, (need - line) / sin);
        }

        // ---------------------------------------------------------------- Balls that go wrong (physics)

        /// <summary>The hitter's ball goes into the net, long or wide: launched with the Trainoro app's physics.</summary>
        void StartError(TableSlot t, in Shot s, Vector3 contact)
        {
            if (t == _mpTable) MpPoint(s); // TECH-006: the score
            var f = FrameFor(t, s.byA);
            f.Local(contact, out float x, out float y, out float z);
            z = Mathf.Max(0.05f, z);
            float spin = s.spin == BallSpin.Topspin ? 25f : s.spin == BallSpin.Backspin ? -25f : 0f;
            BallPhysics b;
            const float net = BallPhysics.TableLength / 2f;
            switch (s.outcome)
            {
                case ShotOutcome.Net:
                case ShotOutcome.ServeFault:
                {
                    // Reaches the net plane 3–6 cm over the surface: below the cord, so it drops back.
                    const float T = 0.32f;
                    float aim = 0.03f + TechRng.NextFloat() * 0.03f;
                    b = new BallPhysics
                    {
                        x = x, y = y, z = z, vx = (Mathf.Clamp(s.landX / 100f - 0.7625f, -0.6f, 0.6f) - x) / (T * 2f),
                        vy = (net - y) / T, vz = (aim - z + 0.5f * BallPhysics.Gravity * T * T) / T, wx = -spin,
                    };
                    break;
                }
                case ShotOutcome.Wide:
                {
                    b = BallPhysics.Aimed(x, y, z, 2.1f, Mathf.Max(z, 0.35f), topspin: spin * 0.04f);
                    float side = s.landX < 76f ? -1f : 1f;
                    b.vx = (side * 1.15f - x) / 0.55f;
                    break;
                }
                default: // Long
                    b = BallPhysics.Aimed(x, y, z, 3.15f + TechRng.NextFloat() * 0.3f, Mathf.Max(z + 0.1f, 0.42f), topspin: spin * 0.04f);
                    break;
            }
            t.phys = b;
            t.physFrame = f;
            t.phase = RallyPhase.Error; t.phaseT = 0f;
            t.ball.transform.position = contact;
        }

        /// <summary>Flies the wrong ball on (slowed a little, like the app's replays), drops it to the floor, then the next serve.</summary>
        void AnimateError(TableSlot t, float speed)
        {
            float before = t.phaseT;
            float dt = Time.deltaTime * Mathf.Clamp(speed, 1f, 2f);
            t.phaseT += dt;
            const float slow = 0.7f, floorZ = -RallyModel.TableY + BallPhysics.BallRadius;
            t.phys.Advance(dt * slow);
            if (t.phys.z < floorZ && t.phys.vz < 0f) // the floor: a dead bounce, then it rolls
            {
                t.phys.z = floorZ;
                t.phys.vz = -t.phys.vz * 0.45f;
                t.phys.vx *= 0.7f; t.phys.vy *= 0.7f;
                if (t.phys.vz < 0.3f) t.phys.vz = 0f;
            }
            if (t.phys.z <= floorZ + 1e-3f && t.phys.vz == 0f) { t.phys.vx *= 1f - 2f * dt; t.phys.vy *= 1f - 2f * dt; }
            var pos = t.physFrame.World(t.phys);
            t.ball.transform.position = pos;
            if (IsHeard(t.itemId) && t.phys.hitNetThisStep) ClubAudio.Play(Sfx.BallNet, pos); // AUD-006
            if (IsHeard(t.itemId) && t.phys.bouncedThisStep) ClubAudio.Play(StrokeSounds.Bounce(t.phys.x, t.phys.y), pos);
            if (before < 0.45f && t.phaseT >= 0.45f)
            {
                t.pair.a.BeginReady(); t.pair.b.BeginReady();
                if (t == _matchSlot) OnMatchPoint(); // MATCH-001: the crowd claps
            }
            if (before < 0.7f && t.phaseT >= 0.7f && IsHeard(t.itemId)) ClubAudio.Play(Sfx.BallFloor, pos);
            if (t.phaseT < RallyModel.MissSeconds + 0.2f) return;
            t.aServed = !t.aServed;
            if (t.pair.a.OutOfPlace || t.pair.b.OutOfPlace) t.phase = RallyPhase.None; // serve once they are back
            else StartServe(t, t.aServed);
        }
    }
}
