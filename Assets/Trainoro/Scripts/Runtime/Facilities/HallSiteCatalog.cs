using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// LOC-001 phase B: which scene shows a hall of a given locality and size, and its placement grid (so an empty hall
    /// can be created before its scene is loaded). Filled by the Site builder.
    /// </summary>
    [CreateAssetMenu(menuName = "Trainoro/Hall Site Catalog")]
    public sealed class HallSiteCatalog : ScriptableObject
    {
        [Serializable]
        public class Site
        {
            public string localityId;
            public HallSize size;
            public string sceneName;
            public Vector2Int gridSize = new Vector2Int(42, 26);
            public List<GridRect> blockedAreas = new List<GridRect>();
            [Tooltip("ROOM-001: the site's building plot (rooms are built there).")]
            public bool hasRoomPlot;
            public RoomPlot roomPlot;

            public FacilityState CreateEmptyState(string id, FacilityDefinition definition)
            {
                var layout = new HallLayout(gridSize.x, gridSize.y);
                foreach (var b in blockedAreas) layout.Block(b);
                var state = new FacilityState(id, definition, layout, 1, 0);
                if (hasRoomPlot && roomPlot.IsValid) state.AttachRooms(RoomLayout.WithStarterRooms(roomPlot, definition.rooms));
                return state;
            }
        }

        public List<Site> sites = new List<Site>();

        public Site Find(string localityId, HallSize size)
        {
            foreach (var s in sites) if (s != null && s.localityId == localityId && s.size == size) return s;
            return null;
        }
    }
}
