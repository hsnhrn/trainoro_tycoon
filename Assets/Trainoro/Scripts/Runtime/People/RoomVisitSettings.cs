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
        [Range(0f, 1f)] public float squadGym = 0.3f, squadPhysio = 0.25f, squadShower = 0.35f;
        [Range(0f, 1f)] public float coachOffice = 0.4f;
        [Range(0f, 1f), Tooltip("KI-134: anyone may see the physio (tried before the gym).")]
        public float memberPhysio = 0.25f, visitorPhysio = 0.25f, coachPhysio = 0.25f;
        [Range(0f, 1f), Tooltip("ROOM-007: vending machines, water coolers, pro shop (room or hall floor).")]
        public float memberSnack = 0.25f, visitorSnack = 0.25f, squadSnack = 0.2f;
        [Range(0f, 1f), Tooltip("ROOM-007: lounge sofas in a café or reception.")]
        public float memberLounge = 0.15f, visitorLounge = 0.2f;
        [Tooltip("Real seconds a stop lasts (at 1× speed).")]
        public Vector2 seconds = new Vector2(20f, 45f);

        public IEnumerable<(string kind, float chance)> For(MoodRole role)
        {
            switch (role)
            {
                case MoodRole.Member:
                    yield return ("Shower", memberShower); yield return ("Cafe", memberCafe); yield return ("Physio", memberPhysio);
                    yield return ("Gym", memberGym); yield return ("Snack", memberSnack); yield return ("Lounge", memberLounge);
                    break;
                case MoodRole.Visitor:
                    yield return ("Cafe", visitorCafe); yield return ("Physio", visitorPhysio); yield return ("Snack", visitorSnack); yield return ("Lounge", visitorLounge);
                    break;
                case MoodRole.Squad:
                    yield return ("Physio", squadPhysio); yield return ("Gym", squadGym); yield return ("Shower", squadShower);
                    yield return ("Snack", squadSnack);
                    break;
                default: // coaches
                    yield return ("Office", coachOffice); yield return ("Physio", coachPhysio);
                    break;
            }
        }
    }
}
