using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// MATCH-006 (DR-131): root of an arena scene (built by ArenaBuilder): the places of the players, the officials, the crowd
    /// and the coach. A place looks along its forward; a seat's height above the floor is how much higher than a chair it is.
    /// </summary>
    public sealed class ArenaInfo : MonoBehaviour
    {
        public string title;
        [Tooltip("Our player's place (A) and the opponent's (B), behind the table's ends.")]
        public Transform spotA, spotB;
        [Tooltip("Where you stand at the start: outside the barriers, looking along its forward.")]
        public Transform coach;
        public Transform otherCoach, umpire;
        public Transform[] benchUs, benchThem;
        public Transform[] seats;
        [Tooltip("The opening shot: the camera glides from the first to the second and looks at the third.")]
        public Transform shotFrom, shotTo, shotLook;
        [Tooltip("Inside the barrier (arena x–z): how near to it a player comes for a time-out.")]
        public float courtHalfX = 5f, courtHalfZ = 3f;
        public TMP_Text boardNames, boardPoints, boardGames;
        [Tooltip("Lights the people and the court while the arena is shown (the club's sun is off then).")]
        public Light courtLight;

        /// <summary>The middle of the table, on the floor.</summary>
        public Vector3 Centre => (spotA.position + spotB.position) * 0.5f;
    }
}
