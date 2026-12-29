using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// ROOM-001/002: what <see cref="RoomsView"/> builds rooms from: wall / floor / façade / roof materials, the floor
    /// finishes and wall colours the player picks (same order as <see cref="Simulation.RoomSettings.floors"/> and the
    /// wall colour index), door / window parts, the name plate and props that aren't furniture (the entrance canopy).
    /// Filled by the Room kit builder (Trainoro → Rooms → Build Room Kit). Each prop prefab faces +Z with its pivot on the floor.
    /// </summary>
    [CreateAssetMenu(menuName = "Trainoro/Room Kit")]
    public sealed class RoomKit : ScriptableObject
    {
        [Serializable]
        public class Prop
        {
            public string key;
            public GameObject prefab;
            [Tooltip("Local bounds of the prefab (front = +Z).")]
            public Vector3 center, size;
            [Tooltip("People walk around it (gets a box collider).")]
            public bool solid = true;
        }

        public Material interiorWall;
        [Tooltip("CITY-001: the shared colour picture for wall caps, skirting, door and window frames and name plates (none = the plain look).")]
        public Material city;
        public Material facade;
        public Material roof;
        public Material metal;
        [Tooltip("Fallback floor.")]
        public Material floor;
        [Tooltip("Floor of a room under construction.")]
        public Material buildingSite;

        [Header("Player's choices (ROOM-002)")]
        [Tooltip("Floor finishes, by RoomSettings.floors index.")]
        public List<Material> floorFinishes = new List<Material>();
        [Tooltip("Inner wall colours, by index.")]
        public List<Material> wallColours = new List<Material>();
        public List<string> wallColourNames = new List<string>();
        public Material doorFrame;
        public Material glass;
        public Material plate;
        public TMP_FontAsset plateFont;

        public List<Prop> props = new List<Prop>();

        public Prop Find(string key)
        {
            foreach (var p in props) if (p != null && p.key == key && p.prefab != null) return p;
            return null;
        }

        public Material FloorFinish(int index) => Pick(floorFinishes, index, floor);

        public Material WallColour(int index) => Pick(wallColours, index, interiorWall);

        static Material Pick(List<Material> list, int index, Material fallback)
        {
            if (list == null || list.Count == 0) return fallback;
            var m = list[Mathf.Clamp(index, 0, list.Count - 1)];
            return m != null ? m : fallback;
        }

        public string WallColourName(int index) =>
            wallColourNames != null && index >= 0 && index < wallColourNames.Count ? wallColourNames[index] : $"Colour {index + 1}";
    }
}
