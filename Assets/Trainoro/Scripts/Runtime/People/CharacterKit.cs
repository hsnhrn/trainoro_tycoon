using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// M6: the skinned character that replaces the capsule figures (one prefab, role-coloured materials, one shared
    /// AnimatorController). Built once by <see cref="ClubLifeDirector"/>; <see cref="Person"/> falls back to the capsule
    /// when no kit is given (tests, missing art).
    /// </summary>
    public sealed class CharacterKit
    {
        public GameObject prefab;
        public RuntimeAnimatorController controller;
        /// <summary>Capsule shirt material → character material of the same role (member, visitor, squad, coach).</summary>
        public readonly Dictionary<Material, Material> materialFor = new Dictionary<Material, Material>();

        public bool Valid => prefab != null && controller != null;

        public Material For(Material shirt) =>
            shirt != null && materialFor.TryGetValue(shirt, out var m) ? m : null;

        // Animator state names (People.controller, CharacterBuilder).
        public static readonly int Idle = Animator.StringToHash("Idle");
        public static readonly int Walk = Animator.StringToHash("Walk");
        public static readonly int Sit = Animator.StringToHash("Sit");
        public static readonly int Play = Animator.StringToHash("Play");
        public static readonly int Talk = Animator.StringToHash("Talk");
        public static readonly int WalkSpeed = Animator.StringToHash("WalkSpeed");

        /// <summary>Walk_Loop covers about this many metres per second at speed 1 (tuned by eye against foot sliding).</summary>
        public float walkClipSpeed = 1.3f;
        /// <summary>Normalized time of ball contact in TT_Rally_Forehand (frame ~21 of 40).</summary>
        public float contactTime = 0.53f;
    }
}
