using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>CAM-006: what you can use in your own club, like a visiting player.</summary>
    public enum ClubService
    {
        None, Coffee, Smoothie, Vending, Water, Lounge, Bike, Treadmill, Rower, Bench, Dumbbells, Mat, ReactionWall,
        Shower, Physio, Locker, Shoes, ProShop, RentalRack, FanShop,
    }

    /// <summary>What a service does for your own games and drills.</summary>
    public enum FormEffect { None, Stronger, MoreTime, HeadStart, Lasting }

    /// <summary>CAM-006: the services' names, effects and times. All free; the money comes from the guests.</summary>
    public static class ClubServices
    {
        /// <summary>The service at a place of the club: its marker's kind ("Gym", "Snack"…) and the furniture there. None: not for you.</summary>
        public static ClubService For(string kind, RoomRole role, string itemId)
        {
            switch (role)
            {
                case RoomRole.VendingMachine: return ClubService.Vending;
                case RoomRole.WaterCooler: return ClubService.Water;
                case RoomRole.ProShop: return ClubService.ProShop;
                case RoomRole.RentalRack: return ClubService.RentalRack;
                case RoomRole.FanShop: return ClubService.FanShop;
                case RoomRole.SmoothieBar: return ClubService.Smoothie;
                case RoomRole.ReactionWall: return ClubService.ReactionWall;
            }
            switch (kind)
            {
                case "Cafe": return ClubService.Coffee;
                case "Shower": return ClubService.Shower;
                case "Physio": return ClubService.Physio;
                case "Lounge": return ClubService.Lounge;
                case "Gym":
                    return itemId == "room.bike" ? ClubService.Bike : itemId == "room.treadmill" ? ClubService.Treadmill : itemId == "room.rower" ? ClubService.Rower
                        : itemId == "room.dumbbells" ? ClubService.Dumbbells : itemId == "room.gymmat" ? ClubService.Mat : ClubService.Bench;
                default: return ClubService.None;
            }
        }

        public static FormEffect Effect(ClubService s)
        {
            switch (s)
            {
                case ClubService.Bike: case ClubService.Treadmill: case ClubService.Rower: case ClubService.Bench: case ClubService.Dumbbells:
                case ClubService.Mat: case ClubService.ReactionWall: return FormEffect.Stronger;
                case ClubService.Coffee: case ClubService.Smoothie: return FormEffect.MoreTime;
                case ClubService.Vending: case ClubService.Water: case ClubService.Lounge: return FormEffect.HeadStart;
                case ClubService.Shower: case ClubService.Physio: return FormEffect.Lasting;
                default: return FormEffect.None;
            }
        }

        /// <summary>The button.</summary>
        public static string Label(ClubService s)
        {
            switch (s)
            {
                case ClubService.Coffee: return "DRINK A COFFEE";
                case ClubService.Smoothie: return "DRINK A SMOOTHIE";
                case ClubService.Vending: return "GET A SNACK";
                case ClubService.Water: return "DRINK SOME WATER";
                case ClubService.Lounge: return "SIT DOWN";
                case ClubService.Bike: return "TRAIN ON THE BIKE";
                case ClubService.Treadmill: return "RUN ON THE TREADMILL";
                case ClubService.Rower: return "TRAIN ON THE ROWER";
                case ClubService.Bench: return "TRAIN ON THE BENCH";
                case ClubService.Dumbbells: return "LIFT DUMBBELLS";
                case ClubService.Mat: return "WARM UP ON THE MAT";
                case ClubService.ReactionWall: return "TRY THE REACTION WALL";
                case ClubService.Shower: return "TAKE A SHOWER";
                case ClubService.Physio: return "GET A TREATMENT";
                case ClubService.Locker: return "USE A LOCKER";
                case ClubService.Shoes: return "TIE YOUR SHOES";
                case ClubService.ProShop: return "LOOK ROUND THE PRO SHOP";
                case ClubService.RentalRack: return "LOOK AT THE RENTAL BATS";
                case ClubService.FanShop: return "LOOK ROUND THE FAN SHOP";
                default: return "";
            }
        }

        /// <summary>Real seconds until it has done you good.</summary>
        public static float Seconds(ClubService s) =>
            s == ClubService.Vending || s == ClubService.Water || s == ClubService.Smoothie ? 4f
            : s == ClubService.Locker || s == ClubService.Shoes || s == ClubService.ProShop || s == ClubService.RentalRack || s == ClubService.FanShop ? 5f : 8f;

        /// <summary>You stay until you walk off (else it ends by itself).</summary>
        public static bool Stays(ClubService s) => Seconds(s) > 5f;

        /// <summary>What the effect means, for the toast and the day's line.</summary>
        public static string Words(FormEffect e)
        {
            switch (e)
            {
                case FormEffect.Stronger: return "stronger shots";
                case FormEffect.MoreTime: return "more time to react";
                case FormEffect.HeadStart: return "power shot sooner";
                case FormEffect.Lasting: return "lasts until tomorrow";
                default: return "";
            }
        }
    }

    /// <summary>
    /// CAM-006: how fit you are for your own games and drills: what you used in the club today, each effect once a day. A
    /// shower or a treatment keeps the day's effects for the next day too. Never counts in league matches. Plain C#.
    /// </summary>
    public sealed class ManagerForm
    {
        /// <summary>The day of the last use + 1 (0: never), per <see cref="FormEffect"/> from Stronger on.</summary>
        readonly int[] _days = new int[4];

        bool On(FormEffect e, int day) => day >= 0 && _days[(int)e - 1] == day + 1;

        /// <summary>It helps you on this day.</summary>
        public bool Active(FormEffect e, int day)
        {
            if (e == FormEffect.None) return false;
            if (On(e, day)) return true;
            return e != FormEffect.Lasting && On(e, day - 1) && On(FormEffect.Lasting, day - 1);
        }

        /// <summary>You used it. False: it had already done its good today.</summary>
        public bool Use(FormEffect e, int day)
        {
            if (e == FormEffect.None || On(e, day)) return false;
            _days[(int)e - 1] = day + 1;
            return true;
        }

        /// <summary>"Today: stronger shots · more time to react"; null when there is nothing.</summary>
        public string Line(int day)
        {
            var parts = new List<string>();
            for (var e = FormEffect.Stronger; e <= FormEffect.HeadStart; e++) if (Active(e, day)) parts.Add(ClubServices.Words(e));
            if (parts.Count == 0) return null;
            if (Active(FormEffect.Lasting, day)) parts.Add(ClubServices.Words(FormEffect.Lasting));
            return "Your games today: " + string.Join(" · ", parts);
        }

        public int[] ToSaveData() => (int[])_days.Clone();

        public void Restore(int[] saved)
        {
            for (int i = 0; i < _days.Length; i++) _days[i] = saved != null && i < saved.Length ? Math.Max(0, saved[i]) : 0;
        }
    }
}
