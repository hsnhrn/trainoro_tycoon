using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// ROOM-006: how often people stop in the club's rooms on their way out (tried in this order; the first free place
    /// that the roll allows wins). Purely visual.
    /// </summary>
    [Serializable]
    public class RoomVisitSettings
    {
        [Range(0f, 1f)] public float memberShower = 0.35f, memberCafe = 0.3f, memberGym = 0.15f;
        [Range(0f, 1f)] public float visitorCafe = 0.3f;
        [Range(0f, 1f)] public float squadGym = 0.3f, squadPhysio = 0.2f, squadShower = 0.35f;
        [Range(0f, 1f)] public float coachOffice = 0.4f;
        [Tooltip("Real seconds a stop lasts (at 1× speed).")]
        public Vector2 seconds = new Vector2(20f, 45f);

        public IEnumerable<(string kind, float chance)> For(MoodRole role)
        {
            switch (role)
            {
                case MoodRole.Member:
                    yield return ("Shower", memberShower); yield return ("Cafe", memberCafe); yield return ("Gym", memberGym);
                    break;
                case MoodRole.Visitor:
                    yield return ("Cafe", visitorCafe);
                    break;
                case MoodRole.Squad:
                    yield return ("Gym", squadGym); yield return ("Physio", squadPhysio); yield return ("Shower", squadShower);
                    break;
                default: // coaches
                    yield return ("Office", coachOffice);
                    break;
            }
        }
    }
}
