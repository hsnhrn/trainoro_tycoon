using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>One character body (prefab) and its role-coloured materials.</summary>
    public sealed class CharacterBody
    {
        public GameObject prefab;
        /// <summary>Coach look (track jacket): preferred for coach figures, never picked for members unless nothing else is free.</summary>
        public bool coach;
        /// <summary>Which coach this body dresses (CHAR-003: Coach_A performance coach in a tracksuit, Coach_B club coach in a polo).</summary>
        public Trainoro.Simulation.CoachRole coachRole;
        /// <summary>Capsule shirt material → this body's material of the same role (member, visitor, squad, coach).</summary>
        public readonly Dictionary<Material, Material> materialFor = new Dictionary<Material, Material>();

        public Material For(Material shirt) =>
            shirt != null && materialFor.TryGetValue(shirt, out var m) ? m : null;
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
        public readonly List<CharacterBody> members = new List<CharacterBody>();
        public readonly List<CharacterBody> coaches = new List<CharacterBody>();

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

        // Animator state names (People.controller, CharacterBuilder).
        public static readonly int Idle = Animator.StringToHash("Idle");
        public static readonly int Walk = Animator.StringToHash("Walk");
        public static readonly int Sit = Animator.StringToHash("Sit");
        public static readonly int Play = Animator.StringToHash("Play");
        public static readonly int Talk = Animator.StringToHash("Talk");
        /// <summary>ANIM-001 changing-room loops (optional states: an older controller without them falls back).</summary>
        public static readonly int Locker = Animator.StringToHash("Locker");
        public static readonly int ChangeShoes = Animator.StringToHash("ChangeShoes");
        public static readonly int WalkSpeed = Animator.StringToHash("WalkSpeed");

        /// <summary>Walk_Loop covers about this many metres per second at speed 1 (tuned by eye against foot sliding).</summary>
        public float walkClipSpeed = 1.3f;
        /// <summary>Normalized time of ball contact in TT_Rally_Forehand (frame ~21 of 40).</summary>
        public float contactTime = 0.53f;
    }
}
