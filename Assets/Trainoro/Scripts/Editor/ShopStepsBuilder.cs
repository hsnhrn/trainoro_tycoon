using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>SHOP-001 (DR-110): the one list of what each step unlocks, written into the item, room and floor assets.</summary>
    public static class ShopStepsBuilder
    {
        static readonly string[][] Items =
        {
            new[] { "table_club", "table_mini", "barrier", "court_basket", "scorer_desk", "room.locker", "room.bench", "room.coatrail", "room.desk",
                    "room.chairs", "room.doormat", "room.noticeboard", "room.plant", "table_old" },
            // The TV is part of the ready-made café, so it opens with it.
            new[] { "table_training", "bench", "lounge", "room.sofa", "room.water", "room.cafecounter", "room.cafetable", "room.tv", "room.shower", "room.shelf", "room.rental" },
            // The whole ready-made gym opens at once.
            new[] { "table_competition", "ball_robot", "ball_basket", "room.gymmat", "room.bike", "room.dumbbells", "room.weightbench", "room.treadmill", "room.rower",
                    "room.vending.drinks", "room.vending.snacks", "court_camera" },
            new[] { "room.physiobed", "room.officedesk", "room.computer", "room.filing", "room.worktable.paper", "room.worktable.screen", "room.staffchair",
                    "room.stafftable", "room.kitchenette", "room.infoscreen", "room.proshop", "room.massagechair", "room.speeddisplay" },
            new[] { "room.comptable", "room.stand", "room.barrier", "room.umpire", "room.scorer", "room.teambench", "room.podium", "room.scoreboard", "room.trophies", "room.championswall" },
            new[] { "room.fanshop", "room.smoothiebar" },
            new[] { "room.icebath", "room.reactionwall" },
            new[] { "led_board", "room.presswall" },
            new string[0], // 9: everything marked crownOnly
        };

        static readonly Dictionary<RoomType, int> Rooms = new Dictionary<RoomType, int>
        {
            { RoomType.Room, 1 }, { RoomType.Corridor, 1 }, { RoomType.Reception, 1 }, { RoomType.Changing, 1 },
            { RoomType.Cafe, 2 }, { RoomType.Showers, 2 }, { RoomType.Storage, 2 }, { RoomType.Gym, 3 },
            { RoomType.Physio, 4 }, { RoomType.Office, 4 }, { RoomType.StaffRoom, 4 }, { RoomType.TournamentHall, 5 },
        };

        // Concrete, tiles, sports vinyl, wood, carpet; the rest is Crown Bay's.
        static readonly int[] Floors = { 1, 1, 3, 2, 4 };

        [MenuItem("Trainoro/Shop/Write Unlock Steps")]
        public static void Apply()
        {
            var step = new Dictionary<string, int>();
            for (int i = 0; i < Items.Length; i++) foreach (var id in Items[i]) step.Add(id, i + 1);
            foreach (var guid in AssetDatabase.FindAssets("t:EquipmentDefinition"))
            {
                var d = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (d.crownOnly || d.id == "court_ittf") d.unlockStep = ShopSteps.Crown;
                else if (step.TryGetValue(d.id, out int s)) d.unlockStep = s;
                else { Debug.LogError($"[Trainoro] {d.id} has no shop step: add it to ShopStepsBuilder."); continue; }
                EditorUtility.SetDirty(d);
            }
            var hall = AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
            foreach (var t in hall.rooms.types) t.unlockStep = t.crownOnly ? ShopSteps.Crown : Rooms[t.type];
            for (int i = 0; i < hall.rooms.floors.Count; i++) hall.rooms.floors[i].unlockStep = i < Floors.Length ? Floors[i] : ShopSteps.Crown;
            EditorUtility.SetDirty(hall);
            AssetDatabase.SaveAssets();
            Debug.Log("[Trainoro] Shop steps written.");
        }
    }
}
