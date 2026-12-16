using System;
using System.Collections.Generic;
using Trainoro.Simulation;

namespace Trainoro
{
    /// <summary>TECH-003: technique faults a player can have. Saved by name: append only.</summary>
    public enum FaultId
    {
        StraightLegs, Upright, LateContact, StiffArm, ArmOnly, ClosedFace, OpenFace, NoRecovery, FreeArmHanging,
        LowToss, HiddenBall, WrongReceive,
    }

    /// <summary>How a fault shows on the figure (Person.FaultPose).</summary>
    public enum FaultLook { None, Knees, Spine, Timing, Elbow, Hips, FaceClosed, FaceOpen, Recovery, FreeArm, Toss, HiddenBall }

    /// <summary>TECH-005b: the body area where a fault shows, for the manager's hint ring (racket, arms, legs and
    /// feet, upper body, toss hand).</summary>
    public enum FaultArea { None, Racket, Arms, LegsFeet, UpperBody, TossHand }

    /// <summary>Where a shot ends.</summary>
    public enum ShotOutcome { In, Net, Long, Wide, ServeFault }

    /// <summary>One fault: the app's problem and fix, what it looks like, which strokes it spoils and how.</summary>
    public sealed class FaultDef
    {
        public FaultId id;
        public string title, problem, fix;
        /// <summary>The Trainoro app's cue key (frame_metrics_engine cueTextEn) or the drill mistake it comes from.</summary>
        public string source;
        public FaultLook look;
        public ShotOutcome error;
        /// <summary>The app's drill focus areas that train it away.</summary>
        public string[] focus;
        public Func<StrokeKind, bool> affects;
    }

    /// <summary>
    /// TECH-003: the faults, taken from the user's Trainoro app: its frame analysis (metric ranges and problem-and-fix
    /// cues) and the drills' common mistakes. Problems and fixes are the app's words where it has them.
    /// </summary>
    public static class TechniqueFaults
    {
        static bool Rally(StrokeKind k) => k != StrokeKind.Serve && k != StrokeKind.Feed;
        static bool Attack(StrokeKind k) => k == StrokeKind.FhDrive || k == StrokeKind.BhDrive || k == StrokeKind.FhTopspin
            || k == StrokeKind.BhTopspin || k == StrokeKind.FhCounter || k == StrokeKind.BhCounter || k == StrokeKind.FhSmash;
        static bool Forehand(StrokeKind k) => Rally(k) && !TechniqueCatalog.IsBackhand(k);

        public static readonly FaultDef[] All =
        {
            new FaultDef { id = FaultId.StraightLegs, title = "Straight legs", source = "kneeFlexRightLow", look = FaultLook.Knees, error = ShotOutcome.Net,
                problem = "Legs too straight: the knees hardly bend.", fix = "Bend the knees, power starts from the legs.",
                focus = new[] { "footwork", "loop" }, affects = Rally },
            new FaultDef { id = FaultId.Upright, title = "Too upright", source = "forwardLeanLow", look = FaultLook.Spine, error = ShotOutcome.Net,
                problem = "Standing too upright.", fix = "Hinge slightly forward into an athletic posture.",
                focus = new[] { "footwork", "consistency" }, affects = Rally },
            new FaultDef { id = FaultId.LateContact, title = "Late contact", source = "contactVsHipLow", look = FaultLook.Timing, error = ShotOutcome.Long,
                problem = "Contact behind the body: the ball is met late.", fix = "Start the stroke earlier and meet the ball in front of you.",
                focus = new[] { "footwork", "consistency" }, affects = Attack },
            new FaultDef { id = FaultId.StiffArm, title = "Stiff arm", source = "elbowAngleHigh", look = FaultLook.Elbow, error = ShotOutcome.Long,
                problem = "Arm nearly straight: a stiff arm kills acceleration.", fix = "Keep a relaxed bend in the elbow.",
                focus = new[] { "forehand", "backhand" }, affects = k => Attack(k) || k == StrokeKind.FhBlock || k == StrokeKind.BhBlock },
            new FaultDef { id = FaultId.ArmOnly, title = "Arm only", source = "tt_b01: Using only arm strength instead of rotating the waist.", look = FaultLook.Hips, error = ShotOutcome.Net,
                problem = "Using only arm strength: the waist doesn't turn.", fix = "Turn the waist toward the ball, then swing through with the body.",
                focus = new[] { "forehand", "loop" }, affects = k => k == StrokeKind.FhDrive || k == StrokeKind.FhTopspin || k == StrokeKind.FhSmash || k == StrokeKind.FhCounter },
            new FaultDef { id = FaultId.ClosedFace, title = "Closed blade on the push", source = "racketFaceLow + tt_b03: Closing the bat face — sends the ball straight into the net.", look = FaultLook.FaceClosed, error = ShotOutcome.Net,
                problem = "Blade too closed on the push: the ball goes into the net.", fix = "Open the blade to about 45° and brush under the ball.",
                focus = new[] { "push", "ballControl" }, affects = k => k == StrokeKind.FhPush || k == StrokeKind.BhPush || k == StrokeKind.FhChop || k == StrokeKind.BhChop },
            new FaultDef { id = FaultId.OpenFace, title = "Open blade on the drive", source = "racketFaceHigh + tt_b02: Opening the bat face too much, sending the ball long.", look = FaultLook.FaceOpen, error = ShotOutcome.Long,
                problem = "Blade too open on the drive: the ball pops up and goes long.", fix = "Close the blade a little and hit forward over the ball.",
                focus = new[] { "consistency", "ballControl" }, affects = k => k == StrokeKind.FhDrive || k == StrokeKind.BhDrive || k == StrokeKind.FhCounter || k == StrokeKind.BhCounter || k == StrokeKind.FhBlock || k == StrokeKind.BhBlock },
            new FaultDef { id = FaultId.NoRecovery, title = "No recovery", source = "tt_b01: Not returning to ready position between shots.", look = FaultLook.Recovery, error = ShotOutcome.Wide,
                problem = "Not returning to the ready position between shots.", fix = "Return to the ready position right after every stroke.",
                focus = new[] { "footwork" }, affects = Rally },
            new FaultDef { id = FaultId.FreeArmHanging, title = "Free arm hanging", source = "freeArmLow", look = FaultLook.FreeArm, error = ShotOutcome.Net,
                problem = "Free arm hanging down.", fix = "Use the free arm for balance and rotation, roughly at waist height.",
                focus = new[] { "forehand" }, affects = Forehand },
            new FaultDef { id = FaultId.LowToss, title = "Low toss", source = "serve cue: Straight up at least 16 cm", look = FaultLook.Toss, error = ShotOutcome.ServeFault,
                problem = "The toss is lower than 16 cm: a fault serve.", fix = "Toss the ball straight up at least 16 cm from a flat, open palm.",
                focus = new[] { "serve" }, affects = k => k == StrokeKind.Serve },
            new FaultDef { id = FaultId.HiddenBall, title = "Ball hidden on the serve", source = "ballVsBodyClearanceLow + ballVsFreeArmLow", look = FaultLook.HiddenBall, error = ShotOutcome.ServeFault,
                problem = "The ball is hidden behind the body or free arm on the serve.", fix = "Take the free arm out of the way: the receiver must see the ball all the time.",
                focus = new[] { "serve" }, affects = k => k == StrokeKind.Serve },
            new FaultDef { id = FaultId.WrongReceive, title = "Wrong receive choice", source = "skill check (receiving technique)", look = FaultLook.None, error = ShotOutcome.Net,
                problem = "Reads the serve wrong and picks the wrong receive.", fix = "Watch the server's blade: open and under the ball means backspin, so push or loop it, don't hit it flat.",
                focus = new[] { "returnOfServe" }, affects = _ => false },
        };

        public static FaultDef Get(FaultId id) => All[(int)id];

        /// <summary>ART-017: the fault's icon in Resources (UI/FaultIcons/icon_fault_…).</summary>
        public static string IconPath(FaultId id)
        {
            switch (id)
            {
                case FaultId.StraightLegs: return "UI/FaultIcons/icon_fault_straight_legs";
                case FaultId.Upright: return "UI/FaultIcons/icon_fault_upright";
                case FaultId.LateContact: return "UI/FaultIcons/icon_fault_late_contact";
                case FaultId.StiffArm: return "UI/FaultIcons/icon_fault_stiff_arm";
                case FaultId.ArmOnly: return "UI/FaultIcons/icon_fault_arm_only";
                case FaultId.ClosedFace: return "UI/FaultIcons/icon_fault_closed_face";
                case FaultId.OpenFace: return "UI/FaultIcons/icon_fault_open_face";
                case FaultId.NoRecovery: return "UI/FaultIcons/icon_fault_no_recovery";
                case FaultId.FreeArmHanging: return "UI/FaultIcons/icon_fault_free_arm";
                case FaultId.LowToss: return "UI/FaultIcons/icon_fault_low_toss";
                case FaultId.HiddenBall: return "UI/FaultIcons/icon_fault_hidden_ball";
                case FaultId.WrongReceive: return "UI/FaultIcons/icon_fault_wrong_receive";
            }
            return null;
        }

        /// <summary>TECH-005b: the body area a look shows on (blade angle and late contact at the racket, the knees and
        /// the ready position at the legs and feet…).</summary>
        public static FaultArea AreaOf(FaultLook look)
        {
            switch (look)
            {
                case FaultLook.FaceClosed: case FaultLook.FaceOpen: case FaultLook.Timing: return FaultArea.Racket;
                case FaultLook.Elbow: case FaultLook.FreeArm: return FaultArea.Arms;
                case FaultLook.Knees: case FaultLook.Recovery: return FaultArea.LegsFeet;
                case FaultLook.Spine: case FaultLook.Hips: return FaultArea.UpperBody;
                case FaultLook.Toss: case FaultLook.HiddenBall: return FaultArea.TossHand;
                default: return FaultArea.None;
            }
        }

        public static FaultArea AreaOf(FaultId id) => AreaOf(Get(id).look);

        /// <summary>The hint ring's label: names the area, not the fault (the check still asks what is wrong there).</summary>
        public static string AreaLabel(FaultArea area)
        {
            switch (area)
            {
                case FaultArea.Racket: return "look at the racket";
                case FaultArea.Arms: return "look at the arms";
                case FaultArea.LegsFeet: return "look at the legs and feet";
                case FaultArea.UpperBody: return "look at the upper body";
                case FaultArea.TossHand: return "look at the toss hand";
                default: return "";
            }
        }

        /// <summary>Faults whose look changes this stroke (for "what is wrong?" options).</summary>
        public static void VisibleFor(StrokeKind k, List<FaultDef> into)
        {
            into.Clear();
            foreach (var f in All) if (f.look != FaultLook.None && f.affects(k)) into.Add(f);
        }

        /// <summary>
        /// Rolls the habits of a newly signed (or migrated) squad player: 1–3 faults, more at low skill; strength 0.4–0.9.
        /// Seeded from the player id so a load or a test always rolls the same.
        /// </summary>
        public static void Roll(PlayerFaults faults, int playerId, float skill)
        {
            var rng = new SimRandom((uint)(playerId * 7919 + 17));
            int count = skill < 25f ? 3 : skill < 50f ? 2 : 1;
            if (skill >= 75f && rng.NextFloat() < 0.5f) count = 0;
            for (int i = 0; i < count; i++)
            {
                var id = (FaultId)rng.Range(0, All.Length);
                faults.Add(id, rng.Range(0.4f, 0.9f));
            }
        }
    }

    [Serializable]
    public struct FaultState
    {
        public FaultId id;
        public float strength;
    }

    /// <summary>A player's faults and how strong each is (0 = gone, 1 = every stroke).</summary>
    [Serializable]
    public sealed class PlayerFaults
    {
        public const float Gone = 0.05f;
        public List<FaultState> list = new List<FaultState>();

        public int Count => list.Count;

        public float Strength(FaultId id)
        {
            foreach (var f in list) if (f.id == id) return f.strength;
            return 0f;
        }

        public void Add(FaultId id, float strength)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i].id == id) { list[i] = new FaultState { id = id, strength = Math.Min(1f, Math.Max(list[i].strength, strength)) }; return; }
            if (strength > Gone) list.Add(new FaultState { id = id, strength = Math.Min(1f, strength) });
        }

        /// <summary>Lowers a fault by <paramref name="by"/> (negative raises it); it is gone below <see cref="Gone"/>. New strength.</summary>
        public float Reduce(FaultId id, float by)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id != id) continue;
                float s = Math.Min(1f, list[i].strength - by);
                if (s <= Gone) { list.RemoveAt(i); return 0f; }
                list[i] = new FaultState { id = id, strength = s };
                return s;
            }
            return 0f;
        }

        public float Total
        {
            get { float t = 0f; foreach (var f in list) t += f.strength; return t; }
        }

        /// <summary>The strongest fault that shows on the figure; false when none.</summary>
        public bool Strongest(out FaultState state, bool visibleOnly = true)
        {
            state = default;
            bool found = false;
            foreach (var f in list)
            {
                if (visibleOnly && TechniqueFaults.Get(f.id).look == FaultLook.None) continue;
                if (!found || f.strength > state.strength) { state = f; found = true; }
            }
            return found;
        }

        /// <summary>The strongest fault that spoils this stroke (0 strength when none).</summary>
        public FaultState Worst(StrokeKind k)
        {
            var best = default(FaultState);
            foreach (var f in list) if (f.strength > best.strength && TechniqueFaults.Get(f.id).affects(k)) best = f;
            return best;
        }

        /// <summary>Training gain factor: 1 − perPoint × total strength, at least <paramref name="floor"/>.</summary>
        public float GainFactor(float perPoint, float floor) => Math.Max(floor, 1f - perPoint * Total);

        public PlayerFaults Clone()
        {
            var c = new PlayerFaults();
            c.list.AddRange(list);
            return c;
        }
    }
}
