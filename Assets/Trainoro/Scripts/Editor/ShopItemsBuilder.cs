using System.Collections.Generic;
using System.Linq;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// SHOP-001 part C: the 12 items the shop's steps unlock (models: ArtSource/ShopItems). Trainoro → Shop → Build New Items.
    /// Prices and effects are written on first creation only; tune them in the assets afterwards.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string ShopItemSource = "ArtSource/ShopItems/export", ShopItemFolder = "Assets/Trainoro/Art/Models/ShopItems";

        static readonly (string model, string id, string name, RoomRole role, int units, int price, float comfort, string description)[] ShopRoomItems =
        {
            ("RentalRack", "room.rental", "Racket rental rack", RoomRole.RentalRack, 0, 350, 0f, "Visitors without a racket rent one: $2 each, up to 12 a day. In the reception or on the hall floor."),
            ("MassageChair", "room.massagechair", "Massage chair", RoomRole.MassageChair, 0, 1800, 2f, "One waiting place that feels like a holiday: comfort for the hall."),
            ("SpeedDisplay", "room.speeddisplay", "Ball speed display", RoomRole.SpeedDisplay, 0, 2500, 0f, "Shows how fast the ball flies: visitors +3 happiness. One counts."),
            ("ChampionsWall", "room.championswall", "Champions wall", RoomRole.ChampionsWall, 0, 4000, 0f, "Your players and their cups: members +1 happiness, and more with every trophy the club wins (up to +4)."),
            ("FanShop", "room.fanshop", "Fan shop", RoomRole.FanShop, 0, 9000, 0f, "Shirts, caps and scarves: up to 15 buyers a day × $10, and a quarter of the crowd at home matches."),
            ("SmoothieBar", "room.smoothiebar", "Smoothie bar", RoomRole.SmoothieBar, 0, 12000, 1f, "Fresh fruit after the game: up to 30 drinks a day × $5. In a café, a gym or on the hall floor."),
            ("IceBath", "room.icebath", "Ice bath", RoomRole.IceBath, 0, 18000, 0f, "The squad recovers faster: it trains 5 % better, and the bath counts like a treatment bed. For the physio room."),
            ("ReactionWall", "room.reactionwall", "Reaction light wall", RoomRole.ReactionWall, 0, 22000, 0f, "Hit the light before it goes out: training quality +5 % on top of the gym machines. For the gym."),
            ("PressWall", "room.presswall", "Press wall", RoomRole.PressWall, 0, 45000, 0f, "Interviews in front of the sponsors' names: every sponsor pays 10 % more. One per club counts."),
        };

        [MenuItem("Trainoro/Shop/Build New Items")]
        public static void BuildShopItems()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            var hallDef = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(CatalogPath);
            if (kit == null || hallDef == null || catalog == null) { Debug.LogError("[Trainoro] Build the hall and the room kit first."); return; }
            LoadMaterials();
            var turn = RoomModelsToPlusZ();
            ImportModels(ShopItemSource, ShopItemFolder, ShopRoomItems.Select(c => c.model).Concat(new[] { "TableOld", "CourtCamera", "LedBoard" }));

            var made = new List<EquipmentDefinition>();
            foreach (var it in ShopRoomItems)
            {
                var def = BuildRoomItem(kit, turn, ShopItemFolder, it.model, it.id, it.name, it.role, it.units, it.price, false, it.description, null);
                def.comfort = it.comfort;
                if (it.role == RoomRole.MassageChair) { def.waitingPlaces = 1; def.seatForward = 0.08f; def.seatLength = 0.5f; }
                EditorUtility.SetDirty(def);
                made.Add(def);
                if (!hallDef.rooms.furniture.Contains(def)) hallDef.rooms.furniture.Add(def);
            }

            // The court items: hall equipment like the other tables, separators and add-ons.
            var tired = Mat("TableTop_Old", new Color(0.20f, 0.36f, 0.31f), 0.12f);
            var old = SavePrefab("Table_Old", t =>
            {
                CourtModel("TableOld", t, turn);
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.EndsWith("_TableTop")) r.sharedMaterial = tired;
                AddObstacle(t.gameObject, new Vector3(0, TableHeight / 2f, 0), new Vector3(TableLength, TableHeight, TableWidth));
            });
            var table = Table("table_old", "Second-hand table", "Faded, taped and cheap: a start for a small budget. Members notice, and it wears out faster.", 250, 1, 0.8f, 1f,
                new Vector2Int(6, 4), new[] { new Vector2Int(14, 8), new Vector2Int(12, 7), new Vector2Int(10, 6) }, old, new List<Material>(), new List<string>());
            table.durability = 0.7f;
            var camera = SavePrefab("CourtCamera", t =>
            {
                CourtModel("CourtCamera", t, turn);
                AddObstacle(t.gameObject, new Vector3(0, 0.7f, 0), new Vector3(0.45f, 1.4f, 0.45f));
            });
            var board = SavePrefab("LedBoard", t =>
            {
                CourtModel("LedBoard", t, turn);
                AddObstacle(t.gameObject, new Vector3(0, BarrierHeight / 2f, 0), new Vector3(BarrierLength, BarrierHeight, 0.1f));
            }, castShadows: false);
            var film = Addon(Equip("court_camera", "Court video camera", "Players see their own strokes right after the rally. +10 % training on its court.", 1500, new Vector2Int(1, 1), 3,
                EquipmentCategory.Addon, camera), AddonSlot.Camera, 0.10f, 0.5f);
            var led = Equip("led_board", "LED court board", "A barrier that is a screen: every sponsor pays 0.5 % more for each board, up to 5 %. Drag to build a line.", 3000, new Vector2Int(3, 1), 8,
                EquipmentCategory.Separator, board, d => d.sponsorBonus = 0.005f);
            led.roomRole = RoomRole.CourtBarrier; // counts round a tournament court
            foreach (var d in new[] { table, film, led })
            {
                EditorUtility.SetDirty(d);
                made.Add(d);
                if (!catalog.items.Contains(d)) catalog.items.Insert(d == table ? 0 : catalog.items.FindLastIndex(x => x != null && x.category == d.category) + 1, d);
            }
            EditorUtility.SetDirty(kit);
            EditorUtility.SetDirty(hallDef);
            EditorUtility.SetDirty(catalog);
            GenerateIcons(made);
            SyncCatalog();
            ShopStepsBuilder.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] Shop items: {made.Count} built; " + string.Join(", ", made.Select(d => $"{d.id} {d.footprint.x}×{d.footprint.y}")));
        }

        /// <summary>A model that stands centred on its place, on the shared room materials.</summary>
        static void CourtModel(string name, Transform t, Quaternion turn) =>
            PlaceRoomFurniture(AssetDatabase.LoadAssetAtPath<GameObject>($"{ShopItemFolder}/{name}.fbx"), t, turn, name);
    }
}
