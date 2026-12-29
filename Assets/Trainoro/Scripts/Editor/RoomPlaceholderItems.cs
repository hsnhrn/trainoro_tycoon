using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ROOM-006: furniture for the café, gym, physio room, office, storage and shower room (front = +Z, back against the
    /// footprint's back edge). Uses the ART-007 models from ArtSource/RoomFurniture when present, else boxes at real sizes.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string PlaceholderMeshFolder = "Assets/Trainoro/Art/Meshes/RoomPlaceholders";
        const string RoomFurnitureSource = "ArtSource/RoomFurniture/export";
        const string RoomFurnitureFolder = "Assets/Trainoro/Art/Models/RoomFurniture";

        /// <summary>ART-007 material suffixes: the shared ART-003 palette plus three new flat colours (Blender's linear values).</summary>
        static readonly string[] RoomFurnitureMaterialKeys = { "City", "Plant", "CafeFabric", "GymMat", "ShowerTile", "LoungeFabric", "Screen", "White", "Rubber", "Metal", "Glass", "Wood", "Accent", "Water",
                                                                "Seat", "Barrier", "Gold", // ART-012
                                                                "TableTop", "Net", "TableFrame", // ART-015 tournament table
                                                                "CupTeal", "DumbbellRubber", "DumbbellSteel", // ART-014 held props
                                                                "Led", "Marble", "Velvet", "Ball", // REGION-001 Crown Bay
                                                                "Fresh" }; // SHOP-001

        struct PBox
        {
            public Vector3 c, s; public string mat;
            public PBox(float cx, float cy, float cz, float sx, float sy, float sz, string mat)
            { c = new Vector3(cx, cy, cz); s = new Vector3(sx, sy, sz); this.mat = mat; }
        }

        /// <summary>Model key, id, name, role, places, price, description, boxes (z = 0 is the back; +Z the front).</summary>
        static readonly (string model, string id, string name, RoomRole role, int units, int price, string description, PBox[] boxes)[] PlaceholderItems =
        {
            // STAFF-004: back bar + 1.05 m staff aisle + counter (2.0 m deep), so the barista always has room.
            ("CafeCounter", "room.cafecounter", "Café counter", RoomRole.CafeCounter, 0, 900, "A café needs one: drinks and snacks are served here. Its back bar and the staff aisle behind the counter come with it.", new[]
            {
                new PBox(0f, 0.45f, 0.125f, 1.96f, 0.9f, 0.25f, "Wood"), new PBox(0f, 1.45f, 0.03f, 1.96f, 1.1f, 0.05f, "Metal"),
                new PBox(0f, 0.5f, 1.65f, 1.9f, 1.0f, 0.6f, "Wood"), new PBox(0f, 1.03f, 1.65f, 2.0f, 0.06f, 0.7f, "Dark"),
                new PBox(-0.55f, 1.2f, 1.5f, 0.35f, 0.3f, 0.3f, "Metal"), new PBox(0.5f, 1.15f, 1.55f, 0.5f, 0.18f, 0.3f, "Light"),
            }),
            ("CafeTable", "room.cafetable", "Café table + 4 chairs", RoomRole.CafeTable, 4, 300, "4 café seats: more guests a day.", new[]
            {
                new PBox(0f, 0.37f, 0.72f, 0.08f, 0.74f, 0.08f, "Metal"), new PBox(0f, 0.75f, 0.72f, 0.75f, 0.04f, 0.75f, "Wood"),
                new PBox(-0.6f, 0.23f, 0.72f, 0.42f, 0.46f, 0.42f, "Fabric"), new PBox(0.6f, 0.23f, 0.72f, 0.42f, 0.46f, 0.42f, "Fabric"),
                new PBox(0f, 0.23f, 0.12f, 0.42f, 0.46f, 0.42f, "Fabric"), new PBox(0f, 0.23f, 1.32f, 0.42f, 0.46f, 0.42f, "Fabric"),
            }),
            ("ExerciseBike", "room.bike", "Exercise bike", RoomRole.GymMachine, 1, 700, "1 gym machine: players warm up and train fitness.", new[]
            {
                new PBox(0f, 0.06f, 0.45f, 0.5f, 0.12f, 0.9f, "Dark"), new PBox(0f, 0.45f, 0.25f, 0.08f, 0.7f, 0.08f, "Metal"),
                new PBox(0f, 0.85f, 0.25f, 0.3f, 0.08f, 0.28f, "Fabric"), new PBox(0f, 0.6f, 0.75f, 0.08f, 1.0f, 0.08f, "Metal"),
                new PBox(0f, 1.1f, 0.75f, 0.5f, 0.06f, 0.1f, "Dark"), new PBox(0f, 0.35f, 0.55f, 0.06f, 0.4f, 0.4f, "Light"),
            }),
            ("WeightBench", "room.weightbench", "Weight bench", RoomRole.GymMachine, 1, 500, "1 gym machine: strength training.", new[]
            {
                new PBox(0f, 0.43f, 0.7f, 0.32f, 0.1f, 1.2f, "Fabric"), new PBox(0f, 0.2f, 0.7f, 0.1f, 0.4f, 1.0f, "Metal"),
                new PBox(-0.5f, 0.6f, 0.15f, 0.06f, 1.2f, 0.06f, "Metal"), new PBox(0.5f, 0.6f, 0.15f, 0.06f, 1.2f, 0.06f, "Metal"),
                new PBox(0f, 1.05f, 0.15f, 1.4f, 0.04f, 0.04f, "Metal"), new PBox(-0.6f, 1.05f, 0.15f, 0.05f, 0.35f, 0.35f, "Dark"),
                new PBox(0.6f, 1.05f, 0.15f, 0.05f, 0.35f, 0.35f, "Dark"),
            }),
            ("GymMat", "room.gymmat", "Gym mat", RoomRole.GymMachine, 1, 150, "1 gym place: stretching and core work.", new[]
            {
                new PBox(0f, 0.015f, 0.9f, 0.9f, 0.03f, 1.8f, "Mat"),
            }),
            ("TreatmentBed", "room.physiobed", "Treatment bed", RoomRole.TreatmentBed, 1, 800, "A physio room needs one: the squad recovers better.", new[]
            {
                new PBox(0f, 0.6f, 0.4f, 1.9f, 0.12f, 0.7f, "Fabric"), new PBox(-0.8f, 0.27f, 0.4f, 0.06f, 0.54f, 0.6f, "Metal"),
                new PBox(0.8f, 0.27f, 0.4f, 0.06f, 0.54f, 0.6f, "Metal"), new PBox(-0.82f, 0.7f, 0.4f, 0.3f, 0.08f, 0.5f, "Light"),
            }),
            ("OfficeDesk", "room.officedesk", "Office desk", RoomRole.OfficeDesk, 1, 400, "An office needs one: a base for the coaches.", new[]
            {
                new PBox(0f, 0.74f, 0.35f, 1.4f, 0.04f, 0.7f, "Wood"), new PBox(-0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"),
                new PBox(0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"), new PBox(0.25f, 0.95f, 0.2f, 0.5f, 0.35f, 0.04f, "Dark"),
                new PBox(0f, 0.25f, 1.0f, 0.48f, 0.5f, 0.48f, "Fabric"),
            }),
            ("StorageShelf", "room.shelf", "Storage shelf", RoomRole.StorageShelf, 1, 250, "Storage needs one: kit is stored properly and wears slower.", new[]
            {
                new PBox(-0.48f, 1.0f, 0.22f, 0.04f, 2.0f, 0.42f, "Metal"), new PBox(0.48f, 1.0f, 0.22f, 0.04f, 2.0f, 0.42f, "Metal"),
                new PBox(0f, 0.1f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"), new PBox(0f, 0.75f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"),
                new PBox(0f, 1.4f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"), new PBox(0f, 1.98f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"),
                new PBox(-0.2f, 0.28f, 0.22f, 0.4f, 0.32f, 0.36f, "Light"), new PBox(0.2f, 0.92f, 0.22f, 0.45f, 0.3f, 0.36f, "Mat"),
            }),
            ("ShowerStall", "room.shower", "Shower stall", RoomRole.Shower, 1, 600, "1 shower (in a shower room or a changing room): members like a shower after playing.", new[]
            {
                new PBox(0f, 0.04f, 0.45f, 0.9f, 0.08f, 0.9f, "Tile"), new PBox(0f, 1.05f, 0.03f, 0.9f, 2.1f, 0.06f, "Tile"),
                new PBox(-0.42f, 1.05f, 0.45f, 0.06f, 2.1f, 0.9f, "Tile"), new PBox(0.42f, 1.05f, 0.45f, 0.06f, 2.1f, 0.9f, "Tile"),
                new PBox(0f, 1.95f, 0.18f, 0.18f, 0.04f, 0.18f, "Metal"),
            }),
        };

        const string ClubItemSource = "ArtSource/ClubItems/export";
        const string ClubItemFolder = "Assets/Trainoro/Art/Models/ClubItems";

        /// <summary>
        /// ROOM-007 club items (ART-010 models from ArtSource/ClubItems when present, else these boxes). Same conventions;
        /// wall items have their back on the footprint's back edge and hang at their real height.
        /// </summary>
        static readonly (string model, string id, string name, RoomRole role, int units, int price, bool onWall, string description, PBox[] boxes)[] ClubPlaceholderItems =
        {
            ("VendingDrinks", "room.vending.drinks", "Drinks vending machine", RoomRole.VendingMachine, 0, 1200, false,
             "Cold drinks: up to 15 buyers a day spend $2 each (costs $1 a day). Works in any room or on the hall floor.", new[]
            {
                new PBox(0f, 0.925f, 0.4f, 0.9f, 1.85f, 0.8f, "Accent"), new PBox(-0.1f, 1.15f, 0.81f, 0.55f, 1.2f, 0.02f, "Screen"),
                new PBox(0.3f, 1.15f, 0.81f, 0.18f, 0.45f, 0.02f, "Dark"), new PBox(-0.1f, 0.3f, 0.81f, 0.55f, 0.18f, 0.02f, "Dark"),
            }),
            ("VendingSnacks", "room.vending.snacks", "Snack vending machine", RoomRole.VendingMachine, 0, 1200, false,
             "Snacks and energy bars: up to 15 buyers a day spend $2 each (costs $1 a day). Works in any room or on the hall floor.", new[]
            {
                new PBox(0f, 0.925f, 0.4f, 0.9f, 1.85f, 0.8f, "Dark"), new PBox(-0.1f, 1.1f, 0.81f, 0.6f, 1.3f, 0.02f, "Screen"),
                new PBox(0.32f, 1.15f, 0.81f, 0.16f, 0.4f, 0.02f, "Light"), new PBox(-0.1f, 0.25f, 0.81f, 0.6f, 0.15f, 0.02f, "Light"),
            }),
            ("LoungeSofa", "room.sofa", "Lounge sofa", RoomRole.LoungeSeat, 3, 600, false,
             "3 seats to relax: members +1.5 happiness per sofa (up to 3) in a café, a reception or on the hall floor.", new[]
            {
                new PBox(0f, 0.24f, 0.5f, 1.8f, 0.48f, 0.8f, "Lounge"), new PBox(0f, 0.58f, 0.12f, 2.0f, 0.76f, 0.24f, "Lounge"),
                new PBox(-0.95f, 0.33f, 0.45f, 0.1f, 0.66f, 0.9f, "Lounge"), new PBox(0.95f, 0.33f, 0.45f, 0.1f, 0.66f, 0.9f, "Lounge"),
            }),
            ("WallTv", "room.tv", "Wall TV", RoomRole.TvScreen, 0, 800, true,
             "Matches on the big screen: +10 % café guests and members +1 happiness. Hangs on a café wall.", new[]
            {
                new PBox(0f, 1.75f, 0.03f, 1.25f, 0.72f, 0.06f, "Dark"), new PBox(0f, 1.75f, 0.065f, 1.18f, 0.66f, 0.01f, "Screen"),
            }),
            ("ComputerDesk", "room.computer", "Computer workstation", RoomRole.Computer, 1, 900, false,
             "Coaches plan better sessions: the office bonus is 25 % bigger per computer (up to 2). Works in an office.", new[]
            {
                new PBox(0f, 0.74f, 0.33f, 1.2f, 0.04f, 0.65f, "Wood"), new PBox(-0.56f, 0.36f, 0.33f, 0.05f, 0.72f, 0.6f, "Metal"),
                new PBox(0.56f, 0.36f, 0.33f, 0.05f, 0.72f, 0.6f, "Metal"), new PBox(0f, 1.0f, 0.15f, 0.55f, 0.34f, 0.03f, "Screen"),
                new PBox(0f, 0.8f, 0.15f, 0.06f, 0.1f, 0.06f, "Dark"), new PBox(0f, 0.77f, 0.42f, 0.45f, 0.02f, 0.15f, "Dark"),
                new PBox(0.42f, 0.22f, 0.3f, 0.2f, 0.44f, 0.45f, "Dark"), new PBox(0f, 0.25f, 0.95f, 0.48f, 0.5f, 0.48f, "Fabric"),
            }),
            ("InfoScreen", "room.infoscreen", "Info screen", RoomRole.InfoScreen, 0, 700, true,
             "Timetable, prices and results at the door: +5 % visitors. Hangs on a reception wall.", new[]
            {
                new PBox(0f, 1.55f, 0.03f, 0.62f, 1.06f, 0.06f, "Dark"), new PBox(0f, 1.55f, 0.065f, 0.56f, 1.0f, 0.01f, "Screen"),
            }),
            ("FilingCabinet", "room.filing", "Filing cabinet", RoomRole.StorageShelf, 1, 200, false,
             "Counts as a storage shelf: kit and paperwork stored properly (storage room).", new[]
            {
                new PBox(0f, 0.66f, 0.31f, 0.47f, 1.32f, 0.62f, "Metal"), new PBox(0f, 0.33f, 0.625f, 0.4f, 0.26f, 0.01f, "Light"),
                new PBox(0f, 0.66f, 0.625f, 0.4f, 0.26f, 0.01f, "Light"), new PBox(0f, 0.99f, 0.625f, 0.4f, 0.26f, 0.01f, "Light"),
            }),
            ("ProShopRack", "room.proshop", "Pro-shop rack", RoomRole.ProShop, 0, 1100, false,
             "Bats, balls and rubbers for sale: up to 8 buyers a day spend $6 each (costs $2 a day). In a reception or on the hall floor.", new[]
            {
                new PBox(0f, 0.9f, 0.04f, 1.2f, 1.8f, 0.08f, "Light"), new PBox(0f, 0.05f, 0.25f, 1.2f, 0.1f, 0.5f, "Dark"),
                new PBox(0f, 0.5f, 0.27f, 1.15f, 0.03f, 0.42f, "Wood"), new PBox(0f, 0.95f, 0.22f, 1.15f, 0.03f, 0.32f, "Wood"),
                new PBox(0f, 1.4f, 0.18f, 1.15f, 0.03f, 0.24f, "Wood"), new PBox(-0.3f, 0.6f, 0.27f, 0.4f, 0.18f, 0.3f, "Accent"),
                new PBox(0.3f, 1.05f, 0.22f, 0.4f, 0.16f, 0.22f, "Fabric"), new PBox(0f, 1.5f, 0.18f, 0.6f, 0.17f, 0.16f, "Accent"),
            }),
            ("Treadmill", "room.treadmill", "Treadmill", RoomRole.GymMachine, 1, 1400, false,
             "1 gym machine: running fitness for the squad.", new[]
            {
                new PBox(0f, 0.12f, 0.85f, 0.8f, 0.24f, 1.7f, "Dark"), new PBox(0f, 0.25f, 0.8f, 0.55f, 0.02f, 1.4f, "Mat"),
                new PBox(-0.36f, 0.75f, 1.6f, 0.06f, 1.05f, 0.06f, "Metal"), new PBox(0.36f, 0.75f, 1.6f, 0.06f, 1.05f, 0.06f, "Metal"),
                new PBox(0f, 1.32f, 1.62f, 0.76f, 0.24f, 0.16f, "Dark"), new PBox(-0.38f, 1.05f, 1.3f, 0.04f, 0.04f, 0.55f, "Metal"),
                new PBox(0.38f, 1.05f, 1.3f, 0.04f, 0.04f, 0.55f, "Metal"),
            }),
            ("Rower", "room.rower", "Rowing machine", RoomRole.GymMachine, 1, 900, false,
             "1 gym machine: whole-body endurance.", new[]
            {
                new PBox(0f, 0.25f, 0.25f, 2.0f, 0.06f, 0.12f, "Metal"), new PBox(0.88f, 0.35f, 0.25f, 0.4f, 0.5f, 0.45f, "Dark"),
                new PBox(-0.45f, 0.42f, 0.25f, 0.35f, 0.06f, 0.3f, "Fabric"), new PBox(0.5f, 0.3f, 0.25f, 0.2f, 0.05f, 0.4f, "Dark"),
                new PBox(-1.0f, 0.12f, 0.25f, 0.1f, 0.24f, 0.5f, "Metal"),
            }),
            ("DumbbellRack", "room.dumbbells", "Dumbbell rack", RoomRole.GymMachine, 1, 600, false,
             "1 gym place: free weights for strength.", new[]
            {
                new PBox(-0.6f, 0.45f, 0.25f, 0.06f, 0.9f, 0.5f, "Metal"), new PBox(0.6f, 0.45f, 0.25f, 0.06f, 0.9f, 0.5f, "Metal"),
                new PBox(0f, 0.4f, 0.32f, 1.2f, 0.04f, 0.3f, "Metal"), new PBox(0f, 0.75f, 0.2f, 1.2f, 0.04f, 0.25f, "Metal"),
                new PBox(0f, 0.48f, 0.32f, 1.1f, 0.12f, 0.14f, "Dark"), new PBox(0f, 0.83f, 0.2f, 1.1f, 0.1f, 0.12f, "Dark"),
            }),
            ("WaterCooler", "room.water", "Water cooler", RoomRole.WaterCooler, 0, 250, false,
             "Free water: members +1 happiness per cooler (up to 2). Works in any room or on the hall floor.", new[]
            {
                new PBox(0f, 0.5f, 0.17f, 0.33f, 1.0f, 0.33f, "Light"), new PBox(0f, 1.2f, 0.17f, 0.27f, 0.4f, 0.27f, "Water"),
                new PBox(0f, 0.85f, 0.34f, 0.12f, 0.06f, 0.02f, "Dark"),
            }),
            ("Scoreboard", "room.scoreboard", "LED scoreboard", RoomRole.Scoreboard, 0, 2500, false,
             "Big score display with sponsor spots: +$8 a day sponsor money and +3 % visitors. Hall floor only (one counts).", new[]
            {
                new PBox(-0.7f, 0.7f, 0.22f, 0.08f, 1.4f, 0.08f, "Metal"), new PBox(0.7f, 0.7f, 0.22f, 0.08f, 1.4f, 0.08f, "Metal"),
                new PBox(-0.7f, 0.03f, 0.22f, 0.12f, 0.06f, 0.45f, "Dark"), new PBox(0.7f, 0.03f, 0.22f, 0.12f, 0.06f, 0.45f, "Dark"),
                new PBox(0f, 1.75f, 0.22f, 1.6f, 0.8f, 0.12f, "Dark"), new PBox(0f, 1.75f, 0.285f, 1.5f, 0.7f, 0.01f, "Screen"),
            }),
            ("UmpireChair", "room.umpire", "Umpire chair", RoomRole.UmpireChair, 0, 350, false,
             "Proper matches draw a crowd: +2 % visitors per chair (one per table). Hall floor only.", new[]
            {
                new PBox(-0.25f, 0.55f, 0.2f, 0.05f, 1.1f, 0.05f, "Metal"), new PBox(0.25f, 0.55f, 0.2f, 0.05f, 1.1f, 0.05f, "Metal"),
                new PBox(-0.25f, 0.55f, 0.6f, 0.05f, 1.1f, 0.05f, "Metal"), new PBox(0.25f, 0.55f, 0.6f, 0.05f, 1.1f, 0.05f, "Metal"),
                new PBox(0f, 1.12f, 0.4f, 0.55f, 0.06f, 0.5f, "Fabric"), new PBox(0f, 1.45f, 0.17f, 0.55f, 0.6f, 0.05f, "Fabric"),
                new PBox(0f, 1.3f, 0.75f, 0.6f, 0.04f, 0.3f, "Wood"), new PBox(0f, 0.4f, 0.65f, 0.45f, 0.04f, 0.15f, "Metal"),
                new PBox(0f, 0.75f, 0.65f, 0.45f, 0.04f, 0.15f, "Metal"),
            }),
            // STAFF-003 / ART-024
            ("StaffChair", "room.staffchair", "Staff chair", RoomRole.StaffChair, 1, 120, false,
             "Somewhere for the staff to sit between customers (reception, café, physio room, office, staff room); anyone may sit on it elsewhere. A staff room needs one.", new[]
            {
                new PBox(0f, 0.44f, 0.27f, 0.44f, 0.06f, 0.42f, "Fabric"), new PBox(0f, 0.69f, 0.03f, 0.42f, 0.3f, 0.05f, "Fabric"),
                new PBox(-0.19f, 0.2f, 0.25f, 0.03f, 0.4f, 0.38f, "Metal"), new PBox(0.19f, 0.2f, 0.25f, 0.03f, 0.4f, 0.38f, "Metal"),
            }),
            // STAFF-004: the staff room's kitchen and table.
            ("StaffKitchen", "room.kitchenette", "Staff kitchen", RoomRole.Kitchenette, 0, 1800, false,
             "Fridge, sink, hob and oven, microwave, coffee machine and kettle. In a staff room the staff make a coffee on their break: staff work 15 % better instead of 10 %.", new[]
            {
                new PBox(-0.3f, 0.45f, 0.31f, 1.8f, 0.9f, 0.62f, "Light"), new PBox(-0.3f, 1.78f, 0.18f, 1.8f, 0.65f, 0.36f, "Light"),
                new PBox(0.9f, 0.93f, 0.31f, 0.6f, 1.85f, 0.62f, "Light"), new PBox(-0.5f, 1.08f, 0.22f, 0.24f, 0.36f, 0.32f, "Dark"),
            }),
            ("StaffTable", "room.stafftable", "Staff table + 4 chairs", RoomRole.StaffTable, 4, 380, false,
             "4 rest places: the staff sit down for a coffee on their break (in reception, café, physio, office or staff room; anyone elsewhere). A staff room works with it.", new[]
            {
                new PBox(0f, 0.73f, 0.72f, 0.8f, 0.04f, 0.8f, "Wood"), new PBox(0f, 0.43f, 0.12f, 0.38f, 0.05f, 0.26f, "Fabric"),
                new PBox(0f, 0.43f, 1.32f, 0.38f, 0.05f, 0.26f, "Fabric"), new PBox(-0.6f, 0.43f, 0.72f, 0.26f, 0.05f, 0.38f, "Fabric"),
                new PBox(0.6f, 0.43f, 0.72f, 0.26f, 0.05f, 0.38f, "Fabric"),
            }),
            ("OfficeTableScreen", "room.worktable.screen", "Office table – screen", RoomRole.WorkDesk, 1, 650, false,
             "A table with a screen, keyboard and folders. Staff work at it between customers; in an office it counts as a desk and a computer.", new[]
            {
                new PBox(0f, 0.74f, 0.35f, 1.4f, 0.04f, 0.7f, "Wood"), new PBox(-0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"),
                new PBox(0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"), new PBox(-0.12f, 1.01f, 0.16f, 0.56f, 0.33f, 0.05f, "Screen"),
                new PBox(0.47f, 0.9f, 0.2f, 0.25f, 0.3f, 0.23f, "Accent"), new PBox(0f, 0.25f, 1.0f, 0.48f, 0.5f, 0.48f, "Dark"),
            }),
            ("OfficeTablePaper", "room.worktable.paper", "Office table – paperwork", RoomRole.WorkDesk, 1, 450, false,
             "A table with a notebook, files, folders and a lamp. Staff do their paperwork here between customers; in an office it counts as a desk.", new[]
            {
                new PBox(0f, 0.74f, 0.35f, 1.4f, 0.04f, 0.7f, "Wood"), new PBox(-0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"),
                new PBox(0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"), new PBox(-0.18f, 0.77f, 0.45f, 0.44f, 0.02f, 0.3f, "Light"),
                new PBox(0.44f, 0.9f, 0.14f, 0.16f, 0.31f, 0.26f, "Accent"), new PBox(0f, 0.25f, 1.0f, 0.48f, 0.5f, 0.48f, "Dark"),
            }),
        };

        const string TournamentSource = "ArtSource/TournamentHall/export";
        const string TournamentFolder = "Assets/Trainoro/Art/Models/TournamentHall";

        /// <summary>
        /// ROOM-001 step 6: tournament hall furniture (ART-012 models from ArtSource/TournamentHall when present, else
        /// these boxes). The stand's lowest row is at the front (+Z). The trophy cabinet is the existing room item.
        /// </summary>
        static readonly (string model, string id, string name, RoomRole role, int units, int price, string description, PBox[] boxes)[] TournamentItems =
        {
            ("CompetitionTable", "room.comptable", "Competition table", RoomRole.CompetitionTable, 0, 1500,
             "A tournament hall needs one: home league matches and tournaments are played on it.", new[]
            {
                new PBox(0f, 0.745f, 0.7625f, 2.74f, 0.03f, 1.525f, "Comp"), new PBox(0f, 0.84f, 0.7625f, 0.02f, 0.1525f, 1.7f, "Light"),
                new PBox(-1.0f, 0.365f, 0.7625f, 0.08f, 0.73f, 1.2f, "Dark"), new PBox(1.0f, 0.365f, 0.7625f, 0.08f, 0.73f, 1.2f, "Dark"),
            }),
            ("SpectatorStand", "room.stand", "Spectator stand", RoomRole.SpectatorStand, 15, 2400,
             "15 seats in 3 rows: spectators pay to watch home matches and tournaments. A tournament hall needs one.", new[]
            {
                new PBox(0f, 0.2f, 1.75f, 3.0f, 0.4f, 0.7f, "Dark"), new PBox(0f, 0.4f, 1.05f, 3.0f, 0.8f, 0.7f, "Dark"),
                new PBox(0f, 0.6f, 0.35f, 3.0f, 1.2f, 0.7f, "Dark"),
                new PBox(0f, 0.6f, 1.8f, 2.8f, 0.06f, 0.42f, "Seat"), new PBox(0f, 1.0f, 1.1f, 2.8f, 0.06f, 0.42f, "Seat"),
                new PBox(0f, 1.4f, 0.4f, 2.8f, 0.06f, 0.42f, "Seat"), new PBox(0f, 1.55f, 0.04f, 3.0f, 0.7f, 0.04f, "Metal"),
            }),
            ("CourtBarrier", "room.barrier", "Court barrier", RoomRole.CourtBarrier, 0, 120,
             "A 2 m surround panel: a tournament hall needs at least 4 round its court.", new[]
            {
                new PBox(0f, 0.38f, 0.03f, 2.0f, 0.64f, 0.04f, "Barrier"), new PBox(0f, 0.42f, 0.052f, 1.6f, 0.35f, 0.004f, "Light"),
                new PBox(-0.9f, 0.03f, 0.03f, 0.06f, 0.06f, 0.06f, "Metal"), new PBox(0.9f, 0.03f, 0.03f, 0.06f, 0.06f, 0.06f, "Metal"),
            }),
            ("ScorerTable", "room.scorer", "Scorer's table", RoomRole.ScorerTable, 0, 400,
             "Official scoring: +1 home advantage, with an umpire chair on the hall floor. Works in a tournament hall.", new[]
            {
                new PBox(0f, 0.735f, 0.25f, 1.2f, 0.03f, 0.5f, "Wood"), new PBox(0f, 0.4f, 0.47f, 1.15f, 0.6f, 0.02f, "Barrier"),
                new PBox(-0.55f, 0.36f, 0.25f, 0.04f, 0.72f, 0.45f, "Metal"), new PBox(0.55f, 0.36f, 0.25f, 0.04f, 0.72f, 0.45f, "Metal"),
                new PBox(0f, 0.88f, 0.2f, 0.35f, 0.25f, 0.06f, "Dark"), new PBox(0f, 0.88f, 0.235f, 0.3f, 0.2f, 0.01f, "Light"),
            }),
            ("TeamBench", "room.teambench", "Team bench", RoomRole.TeamBench, 3, 250,
             "The players wait here between games. Works in a tournament hall.", new[]
            {
                new PBox(0f, 0.43f, 0.27f, 2.0f, 0.06f, 0.36f, "Barrier"), new PBox(0f, 0.66f, 0.05f, 2.0f, 0.4f, 0.05f, "Barrier"),
                new PBox(-0.9f, 0.22f, 0.25f, 0.05f, 0.44f, 0.4f, "Metal"), new PBox(0.9f, 0.22f, 0.25f, 0.05f, 0.44f, 0.4f, "Metal"),
            }),
            ("WinnersPodium", "room.podium", "Winners' podium", RoomRole.WinnersPodium, 0, 600,
             "Where tournament winners stand. Decoration for a tournament hall.", new[]
            {
                new PBox(0f, 0.2f, 0.3f, 0.6f, 0.4f, 0.6f, "Light"), new PBox(-0.6f, 0.14f, 0.3f, 0.6f, 0.28f, 0.6f, "Light"),
                new PBox(0.6f, 0.09f, 0.3f, 0.6f, 0.18f, 0.6f, "Light"), new PBox(0f, 0.41f, 0.3f, 0.6f, 0.02f, 0.6f, "Accent"),
                new PBox(0f, 0.2f, 0.605f, 0.12f, 0.2f, 0.01f, "Gold"),
            }),
        };

        static readonly Dictionary<string, (Color colour, float smooth, float metal)> PlaceholderMats = new Dictionary<string, (Color, float, float)>
        {
            { "Wood", (new Color(0.6f, 0.44f, 0.3f), 0.35f, 0f) },
            { "Dark", (new Color(0.16f, 0.17f, 0.19f), 0.4f, 0f) },
            { "Metal", (new Color(0.7f, 0.72f, 0.74f), 0.6f, 0.7f) },
            { "Light", (new Color(0.9f, 0.9f, 0.88f), 0.4f, 0f) },
            { "Fabric", (new Color(0.22f, 0.36f, 0.55f), 0.15f, 0f) },
            { "Mat", (new Color(0.2f, 0.55f, 0.5f), 0.2f, 0f) },
            { "Tile", (new Color(0.86f, 0.9f, 0.92f), 0.7f, 0f) },
            // ROOM-007
            { "Accent", (new Color(0.72f, 0.16f, 0.13f), 0.45f, 0f) },
            { "Screen", (new Color(0.05f, 0.08f, 0.12f), 0.85f, 0f) },
            { "Lounge", (new Color(0.36f, 0.42f, 0.38f), 0.15f, 0f) },
            { "Water", (new Color(0.55f, 0.75f, 0.9f), 0.8f, 0f) },
            // ROOM-001 step 6
            { "Comp", (new Color(0.12f, 0.28f, 0.55f), 0.45f, 0f) },
            { "Seat", (new Color(0.19f, 0.38f, 0.71f), 0.35f, 0f) },
            { "Barrier", (new Color(0.15f, 0.19f, 0.35f), 0.15f, 0f) },
            { "Gold", (new Color(0.93f, 0.79f, 0.42f), 0.7f, 0.9f) },
        };

        /// <summary>Builds the ROOM-006 props and their equipment (added to <paramref name="furniture"/> and the kit).</summary>
        static void BuildPlaceholderItems(RoomKit kit, List<EquipmentDefinition> furniture, Quaternion toPlusZ)
        {
            EnsureFolder(PlaceholderMeshFolder);
            ImportRoomFurniture();
            foreach (var it in PlaceholderItems)
            {
                var def = BuildRoomItem(kit, toPlusZ, RoomFurnitureFolder, it.model, it.id, it.name, it.role, it.units, it.price, false, it.description, it.boxes);
                def.staffAisle = it.role == RoomRole.CafeCounter ? new Vector2(0.25f, 1.30f) : Vector2.zero; // STAFF-004
                EditorUtility.SetDirty(def);
                furniture.Add(def);
            }
            // ROOM-007: club items (ART-010)
            ImportModels(ClubItemSource, ClubItemFolder, System.Linq.Enumerable.Select(ClubPlaceholderItems, c => c.model));
            foreach (var it in ClubPlaceholderItems)
            {
                // STAFF-004: the staff kitchen brings its own 0.85 m of floor to stand at it (only its 0.70 m back part is solid).
                bool kitchen = it.role == RoomRole.Kitchenette;
                var def = BuildRoomItem(kit, toPlusZ, ClubItemFolder, it.model, it.id, it.name, it.role, it.units, it.price, it.onWall, it.description, it.boxes,
                                        kitchen ? 1.5f : 0f);
                def.staffAisle = kitchen ? new Vector2(0.70f, 1.5f) : Vector2.zero;
                EditorUtility.SetDirty(def);
                if (it.role == RoomRole.LoungeSeat)
                {
                    // On the hall floor a sofa is a lounge: members waiting for a table sit on it (HAP-006).
                    def.waitingPlaces = it.units; def.seatForward = 0.1f; def.seatLength = 1.6f; def.seatAlongOffset = 0f;
                    EditorUtility.SetDirty(def);
                }
                else if (it.role == RoomRole.StaffChair)
                {
                    // STAFF-003: on the hall floor anyone waiting may sit on it (seat 0.265 m from the back of a 0.48 m chair).
                    def.waitingPlaces = 1; def.seatForward = 0.025f; def.seatLength = 0.45f; def.seatAlongOffset = 0f;
                    EditorUtility.SetDirty(def);
                }
                furniture.Add(def);
            }
            BuildHeldProps(); // ART-014
            ImportModels(ClubItemSource, ClubItemFolder, new[] { "Newspaper" });
            BuildHeldProp(ClubItemFolder, "Newspaper"); // STAFF-003: staff read it on a staff chair
            // ROOM-001 step 6: tournament hall (ART-012)
            ImportModels(TournamentSource, TournamentFolder, System.Linq.Enumerable.Select(TournamentItems, c => c.model));
            ImportTournamentTable();
            foreach (var it in TournamentItems)
                furniture.Add(BuildRoomItem(kit, toPlusZ, TournamentFolder, it.model, it.id, it.name, it.role, it.units, it.price, false, it.description, it.boxes));
            furniture.AddRange(BuildCrownItems(kit, toPlusZ)); // REGION-001
            // ART-012 trophy cabinet replaces the ART-003 annex one (same id, same 3 × 1 footprint, so placed cabinets stay).
            ImportModels(TournamentSource, TournamentFolder, new[] { "TrophyCabinet" });
            if (System.IO.File.Exists($"{TournamentFolder}/TrophyCabinet.fbx"))
            {
                int i = furniture.FindIndex(d => d != null && d.id == "room.trophies");
                var old = i >= 0 ? furniture[i] : null;
                var def = BuildRoomItem(kit, toPlusZ, TournamentFolder, "TrophyCabinet", "room.trophies", "Trophy cabinet", RoomRole.TrophyCabinet, 0,
                                        old != null ? old.price : 600, false, old != null ? old.description : "Shows off the club's cups.", null);
                (def.comfort, def.waitingPlaces) = HallFloorEffect(RoomRole.TrophyCabinet);
                EditorUtility.SetDirty(def);
                if (i >= 0) furniture[i] = def; else furniture.Add(def);
            }
        }

        /// <summary>ART-014: the cup and dumbbell people hold in the café / gym (Resources/RoomProps, loaded by Person).</summary>
        static void BuildHeldProps()
        {
            ImportModels(RoomFurnitureSource, RoomFurnitureFolder, new[] { "Cup", "Dumbbell" });
            EnsureFolder("Assets/Trainoro/Resources/RoomProps");
            // The machines' moving parts (rower seat / handle, bench bar keys), read by RoomMachine at runtime.
            const string parts = RoomFurnitureSource + "/moving_parts.json", partsDst = "Assets/Trainoro/Resources/RoomProps/moving_parts.json";
            if (System.IO.File.Exists(parts)) { System.IO.File.Copy(parts, partsDst, true); AssetDatabase.ImportAsset(partsDst); }
            foreach (var key in new[] { "Cup", "Dumbbell" })
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{RoomFurnitureFolder}/{key}.fbx");
                if (model == null) { Debug.LogWarning($"[Trainoro] Held prop {key} missing (ART-014)."); continue; }
                var root = new GameObject(key);
                try
                {
                    PlaceRoomFurniture(model, root.transform, Quaternion.identity, key);
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    PrefabUtility.SaveAsPrefabAsset(root, $"Assets/Trainoro/Resources/RoomProps/{key}.prefab");
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        /// <summary>STAFF-003: one more held prop from an imported model folder (Resources/RoomProps/&lt;key&gt;, loaded by Person).</summary>
        static void BuildHeldProp(string folder, string key)
        {
            EnsureFolder("Assets/Trainoro/Resources/RoomProps");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{key}.fbx");
            if (model == null) { Debug.LogWarning($"[Trainoro] Held prop {key} missing."); return; }
            var root = new GameObject(key);
            try
            {
                PlaceRoomFurniture(model, root.transform, Quaternion.identity, key);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, $"Assets/Trainoro/Resources/RoomProps/{key}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>One room item: the model (or its boxes), footprint from its size, prefab, kit prop and equipment.</summary>
        static EquipmentDefinition BuildRoomItem(RoomKit kit, Quaternion toPlusZ, string modelFolder, string modelKey, string id, string name,
                                                 RoomRole role, int units, int price, bool onWall, string description, PBox[] boxes,
                                                 float minDepth = 0f)
        {
            var root = new GameObject(modelKey);
            try
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{modelFolder}/{modelKey}.fbx");
                if (model != null) PlaceRoomFurniture(model, root.transform, toPlusZ, modelKey);
                else BuildBoxes(root, modelKey, boxes);
                var bounds = Measure(root);
                var fp = new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / HallLayout.CellSize - 0.1f)),
                                        Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(bounds.size.z, minDepth) / HallLayout.CellSize - 0.1f)));
                float shiftZ = bounds.min.z + fp.y * HallLayout.CellSize / 2f, shiftX = bounds.center.x;
                if (role == RoomRole.CompetitionTable)
                {
                    // ART-015: the net-cord sensor makes the model one-sided; matches are played on the playing surface, so
                    // its centre (not the outer bounds) goes on the footprint centre, like every other table.
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                        if (r.name.EndsWith("_TableTop")) { shiftX = r.bounds.center.x - root.transform.position.x; shiftZ = r.bounds.center.z - root.transform.position.z; }
                }
                foreach (Transform child in root.transform) child.localPosition -= new Vector3(shiftX, 0f, shiftZ);
                var prop = SaveRoomProp(root, modelKey, !onWall);
                kit.props.RemoveAll(p => p.key == modelKey);
                kit.props.Add(prop);
                var def = Equip(id, name, description, price, fp, 1, EquipmentCategory.Room, prop.prefab, d => d.roomUnits = units);
                def.roomRole = role;
                def.onWall = onWall;
                def.heightRange = new Vector2(Mathf.Max(0f, bounds.min.y), bounds.max.y); // KI-086
                def.prefab = prop.prefab;
                def.footprint = fp;
                EditorUtility.SetDirty(def);
                return def;
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>
        /// ART-015: Codex's tournament table (ArtSource/TournamentTable, exported as Table_Tournament) becomes the
        /// CompetitionTable model, so the kit prop key, id and 6 × 4 footprint stay and placed tables keep their place.
        /// </summary>
        static void ImportTournamentTable()
        {
            const string src = "ArtSource/TournamentTable/export/Table_Tournament.fbx";
            string dst = $"{TournamentFolder}/CompetitionTable.fbx";
            if (!System.IO.File.Exists(src)) return;
            EnsureFolder(TournamentFolder);
            if (!System.IO.File.Exists(dst) || System.IO.File.GetLastWriteTimeUtc(dst) < System.IO.File.GetLastWriteTimeUtc(src))
            {
                System.IO.File.Copy(src, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            }
            MakeReadable(dst);
        }

        /// <summary>Copies the ART-007 FBXs into the project (only when newer) and makes them readable (merged at runtime).</summary>
        static void ImportRoomFurniture() =>
            ImportModels(RoomFurnitureSource, RoomFurnitureFolder, System.Linq.Enumerable.Select(PlaceholderItems, p => p.model));

        /// <summary>Copies exported FBXs into the project (only when newer) and makes them readable (merged at runtime).</summary>
        static void ImportModels(string source, string folder, IEnumerable<string> models)
        {
            if (!System.IO.Directory.Exists(source)) return;
            EnsureFolder(folder);
            var keys = new List<string>(models);
            foreach (var key in keys)
            {
                string src = ModelSource(source, System.IO.Path.GetFileName(folder), key), dst = $"{folder}/{key}.fbx";
                if (!System.IO.File.Exists(src)) continue;
                if (!System.IO.File.Exists(dst) || System.IO.File.GetLastWriteTimeUtc(dst) < System.IO.File.GetLastWriteTimeUtc(src))
                    System.IO.File.Copy(src, dst, true);
            }
            AssetDatabase.Refresh();
            foreach (var key in keys) if (System.IO.File.Exists($"{folder}/{key}.fbx")) MakeReadable($"{folder}/{key}.fbx");
        }

        /// <summary>One ART-007 model under <paramref name="parent"/>, turned to face +Z, parts on the shared materials.</summary>
        static void PlaceRoomFurniture(GameObject model, Transform parent, Quaternion toPlusZ, string name)
        {
            var inst = (GameObject)Object.Instantiate(model, parent);
            inst.name = name;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = toPlusZ;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = null;
                foreach (var k in RoomFurnitureMaterialKeys) if (r.name.EndsWith("_" + k)) { key = k; break; }
                if (key != null) r.sharedMaterial = RoomFurnitureMaterial(key);
                else Debug.LogWarning($"[Trainoro] Room furniture {name}: part '{r.name}' has no known material suffix.");
            }
        }

        static Material RoomFurnitureMaterial(string key)
        {
            // ART-007 uses "Screen" for dark upholstery too (office chair): no glow, the screens read as switched off.
            if (key == "Screen") key = "RoomFurnitureDark";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            // New ART-007 colours: Blender's linear values, converted so they look like the review renders.
            switch (key)
            {
                case "CafeFabric": m = Mat("CafeFabric", new Color(0.54f, 0.199f, 0.101f).gamma, 0.15f); break;
                case "GymMat": m = Mat("GymMat", new Color(0.038f, 0.169f, 0.181f).gamma, 0.2f); break;
                case "RoomFurnitureDark": m = Mat("RoomFurnitureDark", new Color(0.05f, 0.08f, 0.12f).gamma, 0.5f); break;
                case "ShowerTile": m = Mat("ShowerTile", new Color(0.69f, 0.81f, 0.80f).gamma, 0.7f); break;
                // ART-010 (ROOM-007): club colour on vending machines / shop, water bottle
                case "Accent": m = Mat("ClubAccent", new Color(0.72f, 0.16f, 0.13f), 0.45f); break;
                case "Water": m = Mat("CoolerWater", new Color(0.55f, 0.75f, 0.9f), 0.8f); break;
                // ART-012 (ROOM-001 step 6): Blender's linear values, as above
                case "Seat": m = Mat("StandSeat", new Color(0.03f, 0.12f, 0.45f).gamma, 0.35f); break;
                case "Barrier": m = Mat("CourtBarrier", new Color(0.02f, 0.03f, 0.10f).gamma, 0.15f); break;
                case "Gold": m = Mat("TrophyGold", new Color(0.85f, 0.60f, 0.15f).gamma, 0.7f, 1f); break;
                // ART-015 tournament table undercarriage: club red, semi-gloss painted steel (Blender's linear value)
                case "TableFrame": m = Mat("TableFrame", new Color(0.45f, 0.03f, 0.04f).gamma, 0.65f, 0.3f); break;
                // ART-014 held props (Blender's linear values)
                case "CupTeal": m = Mat("PropCup", new Color(0.19f, 0.62f, 0.60f).gamma, 0.5f); break;
                case "DumbbellRubber": m = Mat("PropDumbbellRubber", new Color(0.056f, 0.076f, 0.085f).gamma, 0.3f); break;
                case "DumbbellSteel": m = Mat("PropDumbbellSteel", new Color(0.39f, 0.45f, 0.46f).gamma, 0.6f, 0.8f); break;
                // REGION-001 Crown Bay (Blender's linear values)
                case "Led": m = Mat("Crown_Led", new Color(0.1f, 0.55f, 0.75f), 0.4f, 0f, false, new Color(0.1f, 0.75f, 1f) * 1.6f); break;
                case "Marble": m = Mat("Crown_Marble", new Color(0.88f, 0.86f, 0.83f).gamma, 0.75f); break;
                case "Velvet": m = Mat("Crown_Velvet", new Color(0.03f, 0.05f, 0.16f).gamma, 0.2f); break;
                case "Fresh": m = Mat("Shop_Fresh", new Color(0.08f, 0.22f, 0.05f).gamma, 0.35f); break; // SHOP-001
                case "Ball": m = Mat("Crown_Ball", new Color(0.95f, 0.35f, 0.05f).gamma, 0.55f); break;
                default: m = Mat("RoomPH_Light", new Color(0.9f, 0.9f, 0.88f), 0.4f); Debug.LogWarning($"[Trainoro] Room furniture: no material '{key}'."); break;
            }
            return _mats[key] = m;
        }

        /// <summary>The placeholder: one child per material, boxes merged into one mesh each.</summary>
        static void BuildBoxes(GameObject root, string model, PBox[] boxes)
        {
            var byMat = new Dictionary<string, List<PBox>>();
            foreach (var b in boxes)
            {
                if (!byMat.TryGetValue(b.mat, out var l)) byMat[b.mat] = l = new List<PBox>();
                l.Add(b);
            }
            foreach (var kv in byMat)
            {
                var (colour, smooth, metal) = PlaceholderMats[kv.Key];
                var go = new GameObject(kv.Key);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveBoxMesh($"{model}_{kv.Key}", kv.Value);
                go.AddComponent<MeshRenderer>().sharedMaterial = Mat($"RoomPH_{kv.Key}", colour, smooth, metal);
            }
        }

        /// <summary>One readable mesh of boxes (24 vertices each, flat normals, metre UVs), saved as an asset.</summary>
        static Mesh SaveBoxMesh(string name, List<PBox> boxes)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var b in boxes)
            {
                foreach (var d in dirs)
                {
                    var u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, d).normalized;
                    var w = Vector3.Cross(d, u);
                    var h = b.s * 0.5f;
                    Vector3 P(float a, float c) => b.c + Vector3.Scale(d, h) + Vector3.Scale(u * a, h) + Vector3.Scale(w * c, h);
                    int i = v.Count;
                    foreach (var (a, c) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                    {
                        var p = P(a, c);
                        v.Add(p); n.Add(d); uv.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)));
                    }
                    // Front faces point along d: cross(p1 − p0, p2 − p0) must point along d.
                    bool along = Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), d) > 0f;
                    if (along) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }
            string path = $"{PlaceholderMeshFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
