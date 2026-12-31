using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Café cup: moves the right hand (IK) to <see cref="target"/> by <see cref="weight"/>, so the hand really reaches
    /// the cup on the table. The clip, retargeted to the club's bodies, stops short and high of it. On the character
    /// (OnAnimatorIK runs only next to the Animator); Person sets the values.
    /// </summary>
    public sealed class HandReach : MonoBehaviour
    {
        public Animator anim;
        public Vector3 target;
        public float weight;
        /// <summary>The hand moved: the right (café cup) or the left (ANIM-007: the coach's hand on the player's blade).</summary>
        public AvatarIKGoal goal = AvatarIKGoal.RightHand;

        void OnAnimatorIK(int layer)
        {
            if (anim == null) return;
            anim.SetIKPositionWeight(goal, weight);
            if (weight > 0f) anim.SetIKPosition(goal, target);
        }
    }

    /// <summary>ANIM-003 / ART-014: what a person holds while using a room item.</summary>
    public enum HeldProp { None, Cup, Dumbbells, Mop, ServeCup, Newspaper }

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

    /// <summary>CAM-006: the furniture a visit place belongs to.</summary>
    public sealed class ServiceSpot : MonoBehaviour
    {
        public Simulation.ClubService service;
        /// <summary>HR-001: a computer you can work at.</summary>
        public bool computer;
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
        /// <summary>TT_Cafe_Drink: the sip (cup at the mouth) between these normalized times, tipped up to this many degrees.</summary>
        public const float SipFrom = 0.32f, SipTo = 0.62f, SipTilt = 40f;
        const float ReachRamp = 0.08f;

        /// <summary>
        /// How much the right hand is pulled to the cup on the table (0–1) at this point of TT_Cafe_Drink: in over the
        /// reach before the pick-up and the put-down, out again after each. −1 (not playing) gives 0.
        /// </summary>
        public static float ReachWeight(float ph)
        {
            if (ph < 0f) return 0f;
            float Ramp(float at) => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(ph - at) / ReachRamp);
            return Mathf.Max(Ramp(CupFrom), Ramp(CupTo));
        }

        /// <summary>
        /// CHAR-008 TT_Staff_CafeServe (4 s, checks.json cup_staging): the cup's centre on the counter before the pick-up and
        /// after the set-down, relative to the server's root (base + half the cup's 0.093 m), and when it's in the hand.
        /// </summary>
        public static readonly Vector3 ServeCupFrom = new Vector3(0.19f, 1.0965f, 0.259f), ServeCupTo = new Vector3(0.05f, 1.0965f, 0.394f);
        public const float ServePickUp = 1.88f / 4f, ServeSetDown = 2.68f / 4f;
        /// <summary>The customer takes the cup: it is gone from here to the end of the loop (a new one is made each loop).</summary>
        public const float ServeTaken = 0.9f;

        /// <summary>STAFF-003 (ART-024): the office tables' chair and the staff chair's seat, in the model's space.</summary>
        public static readonly Vector3 DeskChair = new Vector3(0f, 0f, 1.0f), StaffChairSeat = new Vector3(0f, 0f, 0.265f);
        /// <summary>STAFF-004 staff kitchen: wiping the hob, 0.19 m in front of the worktop's front edge (0.62 m), facing it.</summary>
        public static readonly Vector3 KitchenAt = new Vector3(0.05f, 0f, 0.81f);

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
                case "room.officedesk": u = new Use { pos = DeskChair, yaw = -180f, state = CharacterKit.DeskType }; return true; // KI-211: sat bent under the table top
                // STAFF-003 office tables: on their chair (1.0 m in front of the back edge), facing the table.
                case "room.worktable.screen": u = new Use { pos = new Vector3(0f, 0f, 1.0f), yaw = -180f, state = CharacterKit.DeskType }; return true;
                case "room.worktable.paper": u = new Use { pos = new Vector3(0f, 0f, 1.0f), yaw = -180f, state = CharacterKit.StaffDesk }; return true;
                // STAFF-003 staff chair: on the seat (0.265 m in front of the back), reading the paper.
                case "room.kitchenette": u = new Use { pos = KitchenAt, yaw = -180f, state = CharacterKit.StaffTidyKitchen }; return true;
                case "room.staffchair": u = new Use { pos = new Vector3(0f, 0f, 0.265f), state = CharacterKit.StaffSitRead, prop = HeldProp.Newspaper }; return true;
                case "room.physiobed": u = new Use { pos = new Vector3(0.05f, 0f, 0.35f), yaw = -90f, state = CharacterKit.PhysioLie }; return true;
            }
            return false;
        }
    }
}
