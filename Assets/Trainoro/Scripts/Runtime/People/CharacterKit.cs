using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>CHAR-005: what a member body has on. Street on the way in, sportswear after the changing room (DR-027).</summary>
    public enum Outfit { Street, Sport }

    /// <summary>One character body (prefab) and its role-coloured materials.</summary>
    public sealed class CharacterBody
    {
        public GameObject prefab;
        /// <summary>Coach look (track jacket): preferred for coach figures, never picked for members unless nothing else is free.</summary>
        public bool coach;
        /// <summary>Which coach this body dresses (CHAR-003: Coach_A performance coach in a tracksuit, Coach_B club coach in a polo).</summary>
        public Trainoro.Simulation.CoachRole coachRole;
        /// <summary>CHAR-007: a woman's body (names that fit).</summary>
        public bool female;
        /// <summary>Capsule shirt material → this body's material of the same role (member, visitor, squad, coach).</summary>
        public readonly Dictionary<Material, Material> materialFor = new Dictionary<Material, Material>();

        public Material For(Material shirt) =>
            shirt != null && materialFor.TryGetValue(shirt, out var m) ? m : null;

        /// <summary>DR-026: sportswear colours for members and visitors (same body atlas, different tint).</summary>
        public readonly List<Material> kits = new List<Material>();
        /// <summary>Capsule shirts (member, visitor) that mean "wear your own kit" instead of a role colour.</summary>
        public readonly HashSet<Material> kitShirts = new HashSet<Material>();

        /// <summary>
        /// The body material for a role shirt: members and visitors wear their own kit colour (<paramref name="kitIndex"/>,
        /// any int, picked once per person); squad and coaches keep their role material.
        /// </summary>
        public Material Resolve(Material shirt, int kitIndex)
        {
            if (shirt != null && kitShirts.Contains(shirt) && kits.Count > 0)
                return kits[((kitIndex % kits.Count) + kits.Count) % kits.Count];
            return For(shirt);
        }

        /// <summary>Sport designs in the body's FBX (CHAR-005: Sport1–3).</summary>
        public const int Designs = 3;

        /// <summary>
        /// Sport design (1–<see cref="Designs"/>) for a visit: members and visitors pick one with <paramref name="roll"/>
        /// in [0, 1); squad and coaches all wear design 1 (squad uniform: its own artwork later).
        /// </summary>
        public int DesignFor(Material shirt, float roll)
        {
            if (shirt == null || !kitShirts.Contains(shirt)) return 1;
            return 1 + Mathf.Min(Designs - 1, Mathf.FloorToInt(Mathf.Clamp01(roll) * Designs));
        }
    }

    /// <summary>
    /// M6: the skinned characters that replace the capsule figures (several bodies, role-coloured materials, one
    /// shared AnimatorController). Built once by <see cref="ClubLifeDirector"/>; <see cref="Person"/> falls back to the
    /// capsule when no kit is given (tests, missing art). Every pooled figure keeps one body for its lifetime
    /// (bodies differ in proportions, so they can't be swapped on one skeleton).
    /// </summary>
    public sealed class CharacterKit
    {
        public RuntimeAnimatorController controller;
        /// <summary>CHAR-010: the squad's role shirt and the club's squad cut (sport design 1–3).</summary>
        public Material squadShirt;
        public int squadDesign = 1;
        public readonly List<CharacterBody> members = new List<CharacterBody>();
        public readonly List<CharacterBody> coaches = new List<CharacterBody>();
        /// <summary>CHAR-007: maintenance staff bodies (work clothes): only the crew uses them, never the pool.</summary>
        public readonly List<CharacterBody> staff = new List<CharacterBody>();

        /// <summary>CHAR-008 / SYS-002: the hall-staff bodies, per job (in their job colours).</summary>
        readonly Dictionary<Trainoro.Simulation.StaffJob, List<CharacterBody>> _hallStaff = new Dictionary<Trainoro.Simulation.StaffJob, List<CharacterBody>>();

        public List<CharacterBody> HallStaffBodies(Trainoro.Simulation.StaffJob job)
        {
            if (!_hallStaff.TryGetValue(job, out var list)) _hallStaff[job] = list = new List<CharacterBody>();
            return list;
        }

        public bool Valid => controller != null && (members.Count > 0 || coaches.Count > 0);

        /// <summary>Every 5th pool slot gets a coach body (6 of 32): enough for the coaches shown at once (≤ 8 staff incl. squad).</summary>
        public const int CoachSlotEvery = 5;

        public static bool IsCoachSlot(int poolIndex) => poolIndex % CoachSlotEvery == CoachSlotEvery - 1;

        /// <summary>
        /// Body for a pool slot: coach slots cycle the coach bodies, the other slots cycle the member bodies in order
        /// (neighbouring figures, which tend to arrive as a pair, look different). Null when the kit has no bodies.
        /// </summary>
        public CharacterBody BodyFor(int poolIndex)
        {
            if (poolIndex < 0) poolIndex = 0;
            bool coachSlot = IsCoachSlot(poolIndex) && coaches.Count > 0;
            if (coachSlot || members.Count == 0)
            {
                if (coaches.Count == 0) return null;
                return coaches[(poolIndex / CoachSlotEvery) % coaches.Count];
            }
            int memberSlot = poolIndex - (poolIndex + 1) / CoachSlotEvery; // index among the non-coach slots
            if (coaches.Count == 0) memberSlot = poolIndex;
            return members[memberSlot % members.Count];
        }

        /// <summary>KI-228, CHAR-012: the one body of a coach, in the hall and in every picture: the one of their saved <paramref name="face"/>;
        /// without one a man or woman as the name says, then the clothes of their coach type. -1 without coach bodies.</summary>
        public int CoachBodyOf(string name, Trainoro.Simulation.CoachRole role, int face = 0)
        {
            if (Trainoro.Simulation.CoachFaces.Checked(face) != 0)
            {
                var want = Trainoro.Simulation.CoachFaces.All[face - 1].Body;
                int own = coaches.FindIndex(b => b.prefab != null && b.prefab.name == want);
                if (own >= 0) return own;
            }
            var woman = Trainoro.Simulation.NameGenerator.IsFemale(name);
            int best = -1, bestScore = -1;
            for (int i = 0; i < coaches.Count; i++)
            {
                int score = (woman == null || coaches[i].female == woman ? 2 : 0) + (coaches[i].coachRole == role ? 1 : 0);
                if (score > bestScore) { best = i; bestScore = score; }
            }
            return best;
        }

        /// <summary>KI-230, CHAR-011: the one body of a player (squad, own team, opponents), in the hall, the arena and every portrait: the one
        /// of their saved <paramref name="face"/>, or one from their number for people who aren't players. -1 without bodies.</summary>
        public int PlayerBodyOf(int id, string name, int face = -1)
        {
            int own = BodyOfFace(face);
            return own >= 0 ? own : Trainoro.Simulation.PictureCast.BodyOf(id, name, members.ConvertAll(b => b.female));
        }

        /// <summary>CHAR-011: where the body of a place in <see cref="Trainoro.Simulation.PlayerFaces.All"/> is (-1: not in this kit).</summary>
        public int BodyOfFace(int face)
        {
            if (face < 0 || face >= Trainoro.Simulation.PlayerFaces.All.Length) return -1;
            var want = Trainoro.Simulation.PlayerFaces.All[face].Body;
            return members.FindIndex(b => b.prefab != null && b.prefab.name == want);
        }

        // Animator state names (People.controller, CharacterBuilder).
        public static readonly int Idle = Animator.StringToHash("Idle");
        public static readonly int Walk = Animator.StringToHash("Walk");
        public static readonly int Sit = Animator.StringToHash("Sit");
        public static readonly int Play = Animator.StringToHash("Play");
        public static readonly int Talk = Animator.StringToHash("Talk");
        /// <summary>ANIM-002 (optional states): all start and end in the forehand's ready pose; strokes share its contact time.</summary>
        public static readonly int Backhand = Animator.StringToHash("Backhand");
        public static readonly int Smash = Animator.StringToHash("Smash");
        public static readonly int Serve = Animator.StringToHash("Serve");
        public static readonly int Ready = Animator.StringToHash("Ready");
        /// <summary>ANIM-001 changing-room loops (optional states: an older controller without them falls back).</summary>
        public static readonly int Locker = Animator.StringToHash("Locker");
        /// <summary>MAINT-004: kneeling repair loop (UAL1 Fixing_Kneeling).</summary>
        public static readonly int Fix = Animator.StringToHash("Fix");
        public static readonly int ChangeShoes = Animator.StringToHash("ChangeShoes");
        public static readonly int WalkSpeed = Animator.StringToHash("WalkSpeed");
        /// <summary>ANIM-003 room activities (optional states).</summary>
        public static readonly int GymBike = Animator.StringToHash("GymBike"), GymTreadmill = Animator.StringToHash("GymTreadmill"),
            GymRow = Animator.StringToHash("GymRow"), GymBench = Animator.StringToHash("GymBench"), GymDumbbell = Animator.StringToHash("GymDumbbell"),
            StaffMop = Animator.StringToHash("Staff_Mop"), StaffDesk = Animator.StringToHash("Staff_DeskWork"), // CHAR-008
            StaffCafe = Animator.StringToHash("Staff_CafeServe"), StaffPhysio = Animator.StringToHash("Staff_PhysioTreat"),
            StaffTidyBed = Animator.StringToHash("Staff_TidyBed"), StaffTidyDesk = Animator.StringToHash("Staff_TidyDesk"), // ANIM-009
            StaffSitRead = Animator.StringToHash("Staff_SitRead"),
            StaffTidyKitchen = Animator.StringToHash("Staff_TidyKitchen"), StaffTidyCounter = Animator.StringToHash("Staff_TidyCounter"), // STAFF-005
            CafeDrink = Animator.StringToHash("CafeDrink"), DeskType = Animator.StringToHash("DeskType"), PhysioLie = Animator.StringToHash("PhysioLie");
        /// <summary>MATCH-001: seated spectator reactions (clap loops; cheer once, back to sitting).</summary>
        public static readonly int Clap = Animator.StringToHash("Clap"), Cheer = Animator.StringToHash("Cheer");

        /// <summary>ANIM-006 / TECH-007: coaching gestures (coach, manager) and the taught player listening.</summary>
        public static readonly int PointHigh = Animator.StringToHash("Coach_PointHigh"), PointMid = Animator.StringToHash("Coach_PointMid"),
            PointLow = Animator.StringToHash("Coach_PointLow"), ShowKnees = Animator.StringToHash("Coach_ShowKnees"),
            ShowWaist = Animator.StringToHash("Coach_ShowWaist"), ShowBlade = Animator.StringToHash("Coach_ShowBlade"),
            ShowReady = Animator.StringToHash("Coach_ShowReady"), ShowToss = Animator.StringToHash("Coach_ShowToss"),
            AdjustRacket = Animator.StringToHash("Coach_AdjustRacket"), Approve = Animator.StringToHash("Coach_Approve"),
            Listen = Animator.StringToHash("Player_Listen"), OfferRacket = Animator.StringToHash("Player_OfferRacket");
        /// <summary>KI-213: clips made with the bat in the right hand: without one its fingers would close on nothing.</summary>
        public static bool GripsBat(int state) =>
            state == PointHigh || state == PointMid || state == PointLow || state == ShowKnees || state == ShowWaist || state == ShowBlade
            || state == ShowReady || state == ShowToss || state == AdjustRacket || state == Approve || state == Listen
            || state == FistPump || state == Frustrated || state == WinCelebrate || state == LossStand;
        /// <summary>ANIM-010 / MATCH-006: the coach at the barrier calls with the hands at the mouth, or shows the time-out sign.</summary>
        public static readonly int Call = Animator.StringToHash("Coach_Call"), TimeOutSign = Animator.StringToHash("Coach_TimeOut");
        public const float CallSeconds = 1.8f, TimeOutSeconds = 2.2f;
        /// <summary>ANIM-008 / TECH-013: match moments (between points, before a serve, at the end of a match).</summary>
        public static readonly int FistPump = Animator.StringToHash("Match_FistPump"), Frustrated = Animator.StringToHash("Match_Frustrated"),
            PickUpBall = Animator.StringToHash("Match_PickUpBall"), BounceBall = Animator.StringToHash("Match_BounceBall"),
            Handshake = Animator.StringToHash("Match_Handshake"),
            WinCelebrate = Animator.StringToHash("Match_WinCelebrate"), LossStand = Animator.StringToHash("Match_LossStand");
        /// <summary>ANIM-008 clip lengths (s) and the pre-serve bounce: the ball leaves the left hand at 0.25 / 0.85 s, meets
        /// the table at 0.40 / 1.00 s, is caught at 0.55 / 1.15 s, at <see cref="BouncePoint"/> (player space, on the table top).</summary>
        public const float FistPumpSeconds = 1.2f, FrustratedSeconds = 1.4f, BounceSeconds = 1.6f, MatchEndSeconds = 2.0f;
        public static readonly Vector3 BouncePoint = new Vector3(-0.15f, 0f, 0.55f);

        /// <summary>Clip lengths (s), from ANIM-006.</summary>
        public const float PointSeconds = 2.4f, ShowSeconds = 3.2f, ApproveSeconds = 1.6f, ListenSeconds = 4f;

        /// <summary>TECH-008: Coach_AdjustRacket: 2.6 s; the left hand holds the player's blade from grab to release and
        /// turns it there; the blade it meets is at <see cref="AdjustTarget"/> in coach space (x right, y up, z forward).</summary>
        public const float AdjustSeconds = 2.6f, AdjustGrab = 0.92f, AdjustRelease = 1.72f;
        public static readonly Vector3 AdjustTarget = new Vector3(0.30f, 0.95f, 0.55f);
        /// <summary>ANIM-007: Player_OfferRacket (2.6 s, started with the coach's clip) holds the blade centre still here in
        /// player space (x right, y up, z forward) from 0.6 to 2.2 s, the wrist turning with the coach's hand.</summary>
        public static readonly Vector3 OfferBlade = new Vector3(0.25f, 0.95f, 0.42f);

        /// <summary>Where the coach stands (on the floor at <paramref name="floorY"/>), facing <paramref name="facing"/>, so
        /// the clip's hand meets a blade at <paramref name="blade"/>.</summary>
        public static Vector3 AdjustSpot(Vector3 blade, Vector3 facing, float floorY)
        {
            facing.y = 0f;
            facing = facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, facing);
            var spot = blade - right * AdjustTarget.x - facing * AdjustTarget.z;
            spot.y = floorY;
            return spot;
        }

        /// <summary>KI-182: half the real table (2.74 × 1.525 m) and the least room between its edge and a coach's middle.</summary>
        public const float TableHalfLength = 1.37f, TableHalfWidth = 0.7625f, TableClear = 0.3f;

        /// <summary>KI-182: metres from a point to the edge of a table (0 = over it); <paramref name="along"/> is its long direction.</summary>
        public static float FromTable(Vector3 p, Vector3 centre, Vector3 along)
        {
            along.y = 0f; along.Normalize();
            var d = p - centre; d.y = 0f;
            float x = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(d, along)) - TableHalfLength);
            float y = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, along))) - TableHalfWidth);
            return Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>Where the coach stands for a player at <paramref name="player"/> who offers the racket towards <paramref name="forward"/>.</summary>
        public static Vector3 OfferSpot(Vector3 player, Vector3 forward)
        {
            forward.y = 0f; forward.Normalize();
            return AdjustSpot(player + Vector3.Cross(Vector3.up, forward) * OfferBlade.x + forward * OfferBlade.z, -forward, player.y);
        }

        /// <summary>
        /// KI-182: which way the player turns to offer the racket: towards the coach, turned away only as far as it takes for
        /// the coach's place and the straight way there to be clear of the table (the coach stood in the table top).
        /// <paramref name="blocked"/>: something else stands at a point. False: no room anywhere (no hands-on correction).
        /// </summary>
        public static bool OfferDirection(Vector3 player, Vector3 coach, Vector3 centre, Vector3 along, System.Func<Vector3, bool> blocked, out Vector3 forward)
        {
            var to = coach - player; to.y = 0f;
            for (int k = 0; k <= 24; k++)
            {
                forward = Quaternion.AngleAxis((k + 1) / 2 * 15f * (k % 2 == 0 ? 1f : -1f), Vector3.up) * to.normalized;
                var spot = OfferSpot(player, forward);
                bool ok = true;
                for (int i = 1; i <= 10 && ok; i++)
                {
                    var p = Vector3.Lerp(coach, spot, i / 10f);
                    var off = p - player; off.y = 0f;
                    ok = FromTable(p, centre, along) >= TableClear && off.magnitude > 0.5f && (blocked == null || !blocked(p));
                }
                if (ok) return true;
            }
            forward = to.normalized;
            return false;
        }

        /// <summary>ANIM-007: how far the coach's left hand is pulled (IK) onto the real blade at clip time <paramref name="t"/>
        /// (s): in over the 0.3 s before the grab, held to the release, out over 0.3 s. Retargeted to the club's bodies,
        /// the clip's hand stops 11–17 cm off the blade (measured in Play Mode).</summary>
        public static float AdjustReach(float t) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AdjustGrab - ReachRamp, AdjustGrab, t))
            * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AdjustRelease, AdjustRelease + ReachRamp, t)));
        public const float ReachRamp = 0.3f;
        /// <summary>The wrist stops this far short of the blade centre (toward the coach), so the fingers lie on it.</summary>
        public const float ReachWristBack = 0.06f;

        /// <summary>The blade's angle at clip time <paramref name="t"/> (s): 1 = the player's own (faulty) angle, 0 = put right.</summary>
        public static float AdjustFault(float t) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(AdjustGrab, AdjustRelease, t));

        /// <summary>Where to point for a fault's body area: chest and arms high, racket / hand / hips middle, legs low.</summary>
        public static int PointFor(FaultArea area) =>
            area == FaultArea.LegsFeet ? PointLow : area == FaultArea.UpperBody || area == FaultArea.Arms ? PointHigh : PointMid;

        /// <summary>The coach's own demonstration of the fix (0: none, pointing and talking only).</summary>
        public static int ShowFor(FaultLook look)
        {
            switch (look)
            {
                case FaultLook.Knees: case FaultLook.Spine: return ShowKnees; // athletic stance, knees bent
                case FaultLook.Hips: case FaultLook.Timing: case FaultLook.Elbow: return ShowWaist; // shadow stroke from the waist, in front
                case FaultLook.FaceClosed: case FaultLook.FaceOpen: return ShowBlade;
                case FaultLook.Recovery: return ShowReady;
                case FaultLook.Toss: case FaultLook.HiddenBall: return ShowToss;
                default: return 0;
            }
        }

        /// <summary>
        /// TECH-002: the animator state of each stroke kind. ANIM-005 states are named like the kind ("FhTopspin",
        /// "BhPush"…); the first three use the existing clips. A missing state falls back (see Person.StateFor).
        /// </summary>
        public static int StrokeState(StrokeKind k) =>
            k == StrokeKind.FhDrive ? Play : k == StrokeKind.BhDrive ? Backhand : k == StrokeKind.FhSmash ? Smash
            : k == StrokeKind.Serve ? Serve : StrokeStates[(int)k];
        static readonly int[] StrokeStates = MakeStrokeStates();
        static int[] MakeStrokeStates()
        {
            var names = System.Enum.GetNames(typeof(StrokeKind));
            var hashes = new int[names.Length];
            for (int i = 0; i < names.Length; i++) hashes[i] = Animator.StringToHash(names[i]);
            return hashes;
        }
        /// <summary>ANIM-005: the serves with their own clip (state "Serve_X" plays TT_Serve_X).</summary>
        public static readonly string[] ServeClips =
            { "Serve_ReversePendulum", "Serve_Tomahawk", "Serve_BhBackspin", "Serve_FastLong", "Serve_HighToss", "Serve_SideTopspin" };
        static readonly int[] ServeHashes = System.Array.ConvertAll(ServeClips, Animator.StringToHash);
        public static readonly int HighTossServe = Animator.StringToHash("Serve_HighToss");

        /// <summary>The serve clip for an app serve id: its own clip, or the nearest one (backhand serves → the backhand
        /// backspin serve, reverse tomahawk → tomahawk); everything else uses the pendulum serve.</summary>
        public static int ServeState(string serveId)
        {
            switch (serveId)
            {
                case "srv_fh_reverse_pendulum": return ServeHashes[0];
                case "srv_fh_tomahawk": case "srv_fh_reverse_tomahawk": return ServeHashes[1];
                case "srv_bh_backspin": case "srv_bh_sidespin": case "srv_bh_reverse": case "srv_bh_fast_long": return ServeHashes[2];
                case "srv_fh_fast_long": return ServeHashes[3];
                case "srv_fh_high_toss": return ServeHashes[4];
                case "srv_fh_pendulum_side_topspin": return ServeHashes[5];
                default: return Serve;
            }
        }

        public static bool IsServeState(int state)
        {
            if (state == Serve) return true;
            foreach (var h in ServeHashes) if (h == state) return true;
            return false;
        }

        /// <summary>Every rally stroke state (not the serve or ready).</summary>
        public static bool IsStrokeState(int state)
        {
            if (state == Play || state == Backhand || state == Smash) return true;
            foreach (var h in StrokeStates) if (h == state && h != StrokeStates[(int)StrokeKind.Serve]) return true;
            return false;
        }

        /// <summary>Walk_Loop covers about this many metres per second at speed 1 (tuned by eye against foot sliding).</summary>
        public float walkClipSpeed = 1.3f;
        /// <summary>Normalized time of ball contact in TT_Rally_Forehand (frame ~21 of 40).</summary>
        public float contactTime = 0.525f; // ANIM-004: frame 22 of 41
    }
}
