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
            [Tooltip("ROOM-003: hall grid row (0.5 m) of plot row 0 (= RoomPlot.hallCellShift; the plot's hall doors map to the hall floor with it).")]
            public int roomPlotHallShift;
            [Tooltip("DR-048: plots on the hall's other free sides (with their hall shift).")]
            public List<SidePlotSpec> sidePlots = new List<SidePlotSpec>();

            /// <summary>The plot with its link to the hall grid.</summary>
            public RoomPlot Plot { get { var p = roomPlot; p.hallCellShift = roomPlotHallShift; return p; } }

            /// <summary>An empty hall at this site: its grid, and (ROOM-001 step 4) the plot with the starter rooms and
            /// rooms on the hall floor, like the first hall. Saved rooms replace the starter rooms on load; a hall saved
            /// before its site had a plot keeps them (it gets a reception and a changing room).</summary>
            public FacilityState CreateEmptyState(string id, FacilityDefinition definition)
            {
                var layout = new HallLayout(gridSize.x, gridSize.y);
                foreach (var b in blockedAreas) layout.Block(b);
                var state = new FacilityState(id, definition, layout, 1, 0);
                if (hasRoomPlot && roomPlot.IsValid)
                {
                    state.AttachRooms(RoomLayout.WithStarterRooms(Plot, definition.rooms));
                    if (gridSize.x >= 6 && gridSize.y >= 6)
                        state.AttachHallRooms(new RoomLayout(RoomPlot.HallFloor(gridSize.x / 2, gridSize.y / 2), definition.rooms));
                    foreach (var s in sidePlots)
                        if (s != null && s.plot.IsValid && s.plot.side != PlotSide.West) state.AttachSidePlot(new RoomLayout(s.Plot, definition.rooms));
                }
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
