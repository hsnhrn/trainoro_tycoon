using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CHAR-009: the manager chooses their own figure: a body (member or coach bodies), street clothes or one of the
    /// three sport designs, and a kit colour. The choice lives in <see cref="Club.Look"/> (saved).
    /// </summary>
    public partial class ClubLifeDirector
    {
        List<CharacterBody> _lookBodies;
        List<string> _lookNames;

        internal ManagerLook CurrentLook => _sim != null && _sim.Club != null ? _sim.Club.Look : ManagerLook.Default;

        /// <summary>Bodies the manager can wear: member bodies first (they have the outfits), then the coach bodies.</summary>
        List<CharacterBody> LookBodies()
        {
            if (_lookBodies != null) return _lookBodies;
            _lookBodies = new List<CharacterBody>();
            _lookNames = new List<string>();
            if (_kit == null) return _lookBodies;
            foreach (var b in _kit.members) if (b.prefab != null) _lookBodies.Add(b);
            foreach (var b in _kit.coaches) if (b.prefab != null) _lookBodies.Add(b);
            foreach (var b in _lookBodies) _lookNames.Add(b.prefab.name);
            return _lookBodies;
        }

        /// <summary>Prefab names of the choosable bodies (empty with capsule figures).</summary>
        public IList<string> ManagerBodyNames { get { LookBodies(); return _lookNames; } }

        public int ManagerBodyCount => LookBodies().Count;

        internal CharacterBody ManagerBody(int i)
        {
            var list = LookBodies();
            return i >= 0 && i < list.Count ? list[i] : null;
        }

        /// <summary>Kit colours of body <paramref name="i"/> (empty for coach bodies: they wear their coach clothes).</summary>
        public IReadOnlyList<Material> ManagerKits(int i)
        {
            var b = ManagerBody(i);
            return b != null && !b.coach ? (IReadOnlyList<Material>)b.kits : System.Array.Empty<Material>();
        }

        public bool ManagerBodyIsCoach(int i) { var b = ManagerBody(i); return b != null && b.coach; }
        public CoachRole ManagerBodyCoachRole(int i) { var b = ManagerBody(i); return b != null ? b.coachRole : CoachRole.Club; }
        public bool ManagerBodyFemale(int i) { var b = ManagerBody(i); return b != null && b.female; }

        /// <summary>Saves a new look. Returns true when the body changed, so the figure has to be rebuilt.</summary>
        public bool SetManagerLook(ManagerLook look)
        {
            if (_sim == null || _sim.Club == null) return false;
            bool bodyChanged = look.Body != CurrentLook.Body;
            _sim.Club.SetLook(look);
            return bodyChanged;
        }

        /// <summary>Puts the chosen outfit and kit colour on the manager's figure (coach bodies: their coach clothes).</summary>
        public void DressManager(Person manager)
        {
            if (manager == null) return;
            var look = CurrentLook;
            int bodyIndex = ManagerLook.BodyIndex(look.Body, ManagerBodyNames);
            if (ManagerBodyIsCoach(bodyIndex)) { manager.Dress(Outfit.Sport, 1, 0, _coachShirt); return; }
            int kits = ManagerKits(bodyIndex).Count;
            manager.Dress(look.Street ? Outfit.Street : Outfit.Sport, Mathf.Max(1, look.Outfit),
                          kits > 0 ? look.Kit % kits : 0, memberShirt);
        }
    }
}
