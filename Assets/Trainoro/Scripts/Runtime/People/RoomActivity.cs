using UnityEngine;

namespace Trainoro
{
    /// <summary>ANIM-003 / ART-014: what a person holds while using a room item.</summary>
    public enum HeldProp { None, Cup, Dumbbells }

    /// <summary>
    /// ANIM-003: on a room visit marker (Annex/RoomSpots): the person's exact place and facing for the activity clip
    /// (in the marker parent's space), the clip's Animator state, the machine it drives, the prop and the sounds.
    /// </summary>
    public sealed class ActivitySpot : MonoBehaviour
    {
        public int state;
        public Vector3 rootPos;
        public Quaternion rootRot = Quaternion.identity;
        public RoomMachine machine;
        public HeldProp prop;
        /// <summary>Played on loop while in use (bike, treadmill, shower).</summary>
        public Sfx? loop;
        /// <summary>Played once each clip cycle at <see cref="cycleAt"/> (rowing stroke, weights, cup put down).</summary>
        public Sfx? cycle;
        public float cycleAt;
        /// <summary>Played once on arrival (coffee machine, vending drop).</summary>
        public Sfx? arrive;
    }

    /// <summary>
    /// ANIM-003 use points (room_anims.json; the bike's from ART-014 moving_parts.json): the person's root in the
    /// furniture model's own axes (metres, yaw in degrees; 0 = facing the model's +Z), per room item.
    /// </summary>
    public static class RoomActivities
    {
        public struct Use
        {
            public Vector3 pos;
            public float yaw;
            public int state;
            public HeldProp prop;
            public Sfx? loop, cycle;
            public float cycleAt;
        }

        /// <summary>Café: chair 1 of the table, model space; the other three chairs are this turned round the table's centre.</summary>
        public static readonly Vector3 CafeChair = new Vector3(0f, 0f, 0.12f);
        /// <summary>Centre of the café table in its model's space (ART-007).</summary>
        public static readonly Vector3 CafeTableCentre = new Vector3(0f, 0f, 0.73f);
        /// <summary>TT_Cafe_Drink: the cup is in the hand between these normalized times (frames 37–109 of 151), else on the table.</summary>
        public const float CupFrom = 36f / 150f, CupTo = 108f / 150f;
        /// <summary>TT_Cafe_Drink: the cup's centre when on the table, relative to the person's root.</summary>
        public static readonly Vector3 CupOnTable = new Vector3(0.118f, 0.798f, 0.357f);

        public static bool For(string itemId, out Use u)
        {
            u = default;
            switch (itemId)
            {
                case "room.bike": u = new Use { pos = new Vector3(0f, 0.0035f, 0.25f), state = CharacterKit.GymBike, loop = Sfx.GymBike }; return true;
                case "room.treadmill": u = new Use { pos = new Vector3(0f, 0f, 0.88f), state = CharacterKit.GymTreadmill, loop = Sfx.GymTreadmill }; return true;
                case "room.rower": u = new Use { pos = new Vector3(0.45f, 0f, 0.275f), yaw = -90f, state = CharacterKit.GymRow, cycle = Sfx.GymRow, cycleAt = 0.05f }; return true;
                case "room.weightbench": u = new Use { pos = new Vector3(0f, 0f, 0.763f), state = CharacterKit.GymBench, cycle = Sfx.GymWeight, cycleAt = 0.5f }; return true;
                case "room.dumbbells": u = new Use { pos = new Vector3(0f, 0f, 0.97f), yaw = -180f, state = CharacterKit.GymDumbbell, prop = HeldProp.Dumbbells, cycle = Sfx.GymWeight, cycleAt = 0.95f }; return true;
                case "room.computer": u = new Use { pos = new Vector3(0f, 0f, 0.95f), yaw = -180f, state = CharacterKit.DeskType }; return true;
                case "room.physiobed": u = new Use { pos = new Vector3(0.05f, 0f, 0.35f), yaw = -90f, state = CharacterKit.PhysioLie }; return true;
            }
            return false;
        }
    }
}
