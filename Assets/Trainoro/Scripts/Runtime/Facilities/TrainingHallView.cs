using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>DR-048: a building plot on another side of the hall (east / south / north).</summary>
    [Serializable]
    public class SidePlotSpec
    {
        public RoomPlot plot;
        [Tooltip("Hall-local x / z of the plot's south-west corner (cell 0, 0); 1 m cells.")]
        public Vector2 origin;
        [Tooltip("Hall grid cell (0.5 m) of plot cell 0 along the hall edge (= RoomPlot.hallCellShift; the catalog stores it).")]
        public int hallShift;

        public RoomPlot Plot { get { var p = plot; p.hallCellShift = hallShift; return p; } }
    }

    /// <summary>
    /// Scene presence of an upgradeable hall. Holds its authoring data (id, definition, grid, starter layout)
    /// and shows the bound <see cref="FacilityState"/>: spawns a prefab per placed item, shows children with
    /// <see cref="UpgradeLevelVisual"/> as levels unlock and scales child lights by the level's lighting multiplier.
    /// <see cref="GameBootstrap"/> creates the state and binds it.
    /// </summary>
    public class TrainingHallView : MonoBehaviour
    {
        [Serializable]
        public class StarterItem
        {
            public EquipmentDefinition equipment;
            public Vector2Int cell;
            [Range(0, 3)] public int rotation;
        }

        [Tooltip("Stable save id. Never change it once players have saves.")]
        public string facilityId = "training_hall";
        public FacilityDefinition definition;
        [Min(1)] public int startLevel = 1;
        [Min(0)] public int startMembers = 3;

        [Header("Placement grid (local space, 0.5 m cells)")]
        [Tooltip("Local position of the grid's min corner (cell 0,0) on the floor.")]
        public Vector3 gridOrigin = new Vector3(-10.5f, 0f, -6.5f);
        public Vector2Int gridSize = new Vector2Int(42, 26);
        [Tooltip("Cells nothing may be placed on (entrance, walkways).")]
        public List<GridRect> blockedAreas = new List<GridRect>();
        [Tooltip("Placed for free when a new game starts.")]
        public List<StarterItem> starterItems = new List<StarterItem>();
        [Header("Building plot (ROOM-001)")]
        [Tooltip("The hall has a plot beside it where the player builds rooms (reception, changing room, …).")]
        public bool hasRoomPlot;
        public RoomPlot roomPlot;
        [Tooltip("Hall-local x / z of the plot's south-west corner (cell 0, 0); 1 m cells.")]
        public Vector2 plotOrigin;
        [Tooltip("DR-048: plots on the hall's other free sides (east / south / north). The west plot stays in roomPlot.")]
        public List<SidePlotSpec> sidePlots = new List<SidePlotSpec>();
        [Tooltip("Transparent material for optimal (green) table play zones shown in build mode.")]
        public Material zoneMaterial;
        [Tooltip("Transparent materials for medium (yellow) and small (orange) play zones.")]
        public Material zoneMediumMaterial, zoneSmallMaterial;

        public FacilityState State { get; private set; }
        /// <summary>LOC-001: the view now shows another hall (one view draws the active hall; the others are simulated only).</summary>
        public event Action<FacilityState> Rebound;

        UpgradeLevelVisual[] _visuals;
        Light[] _lights;
        float[] _baseIntensities;
        int _appliedLevel = -1;
        Transform _equipmentRoot;
        readonly Dictionary<int, GameObject> _itemViews = new Dictionary<int, GameObject>();
        readonly Dictionary<int, GameObject> _zonePlates = new Dictionary<int, GameObject>();
        readonly Dictionary<int, int> _wearStage = new Dictionary<int, int>(); // ART-003: wear stage shown per item
        bool _zonesVisible;

        public bool IsValid(out string error)
        {
            if (string.IsNullOrWhiteSpace(facilityId)) { error = "facilityId is empty"; return false; }
            if (definition == null || definition.levels == null || definition.levels.Count == 0)
            { error = "no FacilityDefinition with levels"; return false; }
            if (gridSize.x <= 0 || gridSize.y <= 0) { error = "grid size must be positive"; return false; }
            error = null;
            return true;
        }

        /// <summary>New-game state: grid with blocked areas and starter items.</summary>
        public FacilityState CreateState()
        {
            var layout = new HallLayout(gridSize.x, gridSize.y);
            foreach (var b in blockedAreas) layout.Block(b);
            foreach (var s in starterItems)
            {
                if (s.equipment == null) continue;
                if (!layout.TryPlace(s.equipment, s.cell.x, s.cell.y, s.rotation, out _, out var error))
                    Debug.LogError($"[Trainoro] {name}: starter {s.equipment.displayName} at {s.cell} invalid ({error}).", this);
            }
            return WithRooms(new FacilityState(facilityId, definition, layout, startLevel, startMembers));
        }

        /// <summary>Gives a new state this view's plot with the starter rooms (if the view has a plot).</summary>
        public FacilityState WithRooms(FacilityState state)
        {
            if (hasRoomPlot && roomPlot.IsValid)
            {
                state.AttachRooms(RoomLayout.WithStarterRooms(Plot, definition.rooms));
                // ROOM-003: rooms on the hall floor too (1 m grid over the 0.5 m equipment grid).
                if (gridSize.x >= 6 && gridSize.y >= 6)
                    state.AttachHallRooms(new RoomLayout(RoomPlot.HallFloor(gridSize.x / 2, gridSize.y / 2), definition.rooms));
                foreach (var s in sidePlots)
                    if (s != null && s.plot.IsValid && s.plot.side != PlotSide.West) state.AttachSidePlot(new RoomLayout(SidePlot(s), definition.rooms));
            }
            return state;
        }

        /// <summary>DR-048: a side plot with its link to the hall grid (where its hall doors' floor is).</summary>
        public RoomPlot SidePlot(SidePlotSpec s)
        {
            var p = s.plot;
            p.hallCellShift = p.AlongX ? Mathf.RoundToInt((s.origin.x - gridOrigin.x) / HallLayout.CellSize)
                                       : Mathf.RoundToInt((s.origin.y - gridOrigin.z) / HallLayout.CellSize);
            return p;
        }

        /// <summary>Hall-local x / z of the south-west corner of the plot on this side (the west plot: <see cref="plotOrigin"/>).</summary>
        public Vector2 PlotOriginOf(PlotSide side)
        {
            if (side == PlotSide.West) return plotOrigin;
            foreach (var s in sidePlots) if (s != null && s.plot.side == side) return s.origin;
            return plotOrigin;
        }

        /// <summary>The plot with its link to the hall grid (ROOM-003: where a hall door's floor is).</summary>
        public RoomPlot Plot
        {
            get
            {
                var p = roomPlot;
                p.hallCellShift = Mathf.RoundToInt((plotOrigin.y - gridOrigin.z) / HallLayout.CellSize);
                return p;
            }
        }

        /// <summary>LOC-001 phase A: a bought or rented hall: same size and blocked areas as this one, empty, no members.</summary>
        public FacilityState CreateEmptyState(string id)
        {
            var layout = new HallLayout(gridSize.x, gridSize.y);
            foreach (var b in blockedAreas) layout.Block(b);
            return WithRooms(new FacilityState(id, definition, layout, 1, 0));
        }

        public void Bind(FacilityState state)
        {
            Unbind();
            State = state;
            CacheVisuals();
            _appliedLevel = -1;
            if (State == null) return;

            // KI-121: where the plots stand, so a door from one plot's room into the next plot's room counts.
            State.SetPlotOrigin(PlotSide.West, plotOrigin.x, plotOrigin.y);
            foreach (var s in sidePlots) if (s != null && s.plot.IsValid) State.SetPlotOrigin(s.plot.side, s.origin.x, s.origin.y);
            State.Changed += OnStateChanged;
            State.Layout.ItemAdded += SpawnNew;
            State.Layout.ItemMoved += PlaceItemView;
            State.Layout.ItemRemoved += DespawnItem;
            State.Layout.ItemRecolored += ApplyColor;
            State.Layout.ItemAddonsChanged += RefreshAddons;
            State.Layout.SpaceChanged += RefreshZonePlates;
            foreach (var item in State.Layout.Items) SpawnItem(item);
            SetZonesVisible(_zonesVisible);
            SeparatorJoints.For(this).MarkDirty(); // BUILD-008
            FloorItemMesh.For(this).MarkDirty(); // KI-127
            ContactShadows.For(this).MarkDirty(); // GFX-001
            OnStateChanged();
            Rebound?.Invoke(State);
        }

        void OnDestroy() => Unbind();

        /// <summary>KI-127: another hall is shown: this one lets go of its items, rooms and merged meshes. Showing it again
        /// (<see cref="Bind"/>) builds them anew; the hall itself is only simulated meanwhile.</summary>
        public void Release()
        {
            Unbind();
            SeparatorJoints.For(this).Clear();
            FloorItemMesh.For(this).Clear();
            ContactShadows.For(this).Clear();
            foreach (var r in GetComponentsInChildren<RoomsView>(true)) r.Clear();
        }

        /// <summary>The merged mesh this item is drawn in is made again at the end of the frame.</summary>
        void MarkMerged(PlacedItem item) => MarkMerged(item.Definition.category == EquipmentCategory.Separator);
        public void MarkMerged(bool separator)
        {
            if (separator) SeparatorJoints.For(this).MarkDirty(); else FloorItemMesh.For(this).MarkDirty();
            ContactShadows.For(this).MarkDirty(); // GFX-001
        }

        void Unbind()
        {
            if (State == null) return;
            State.Changed -= OnStateChanged;
            State.Layout.ItemAdded -= SpawnNew;
            State.Layout.ItemMoved -= PlaceItemView;
            State.Layout.ItemRemoved -= DespawnItem;
            State.Layout.ItemRecolored -= ApplyColor;
            State.Layout.ItemAddonsChanged -= RefreshAddons;
            State.Layout.SpaceChanged -= RefreshZonePlates;
            // LOC-001: the next hall brings its own items.
            foreach (var go in _itemViews.Values) if (go != null) { go.SetActive(false); Destroy(go); }
            _itemViews.Clear();
            foreach (var plate in _zonePlates.Values) if (plate != null) Destroy(plate);
            _zonePlates.Clear();
            _wearStage.Clear();
            State = null;
        }

        // ---------------------------------------------------------------- Grid <-> world

        /// <summary>Min cell for a footprint centred as closely as possible on a world point.</summary>
        public Vector2Int WorldToCell(Vector3 world, Vector2Int footprint)
        {
            var local = transform.InverseTransformPoint(world) - gridOrigin;
            return new Vector2Int(
                Mathf.RoundToInt(local.x / HallLayout.CellSize - footprint.x / 2f),
                Mathf.RoundToInt(local.z / HallLayout.CellSize - footprint.y / 2f));
        }

        /// <summary>The grid cell under a world point (no footprint centring).</summary>
        public Vector2Int WorldToCellExact(Vector3 world)
        {
            var local = transform.InverseTransformPoint(world) - gridOrigin;
            return new Vector2Int(Mathf.FloorToInt(local.x / HallLayout.CellSize), Mathf.FloorToInt(local.z / HallLayout.CellSize));
        }

        /// <summary>World centre of a grid rectangle, on the floor.</summary>
        public Vector3 RectToWorld(GridRect r) => CellToWorld(r.x, r.y, new Vector2Int(r.w, r.h));

        /// <summary>World position of the centre of a footprint, on the floor.</summary>
        public Vector3 CellToWorld(int x, int y, Vector2Int footprint)
        {
            var local = gridOrigin + new Vector3((x + footprint.x / 2f) * HallLayout.CellSize, 0f,
                                                 (y + footprint.y / 2f) * HallLayout.CellSize);
            return transform.TransformPoint(local);
        }

        public Quaternion RotationToWorld(int rotation) => transform.rotation * Quaternion.Euler(0f, rotation * 90f, 0f);

        /// <summary>Plane of the hall floor, for pointer picking.</summary>
        public Plane FloorPlane => new Plane(transform.up, transform.TransformPoint(gridOrigin));

        public GameObject GetItemView(int itemId) => _itemViews.TryGetValue(itemId, out var go) ? go : null;

        // ---------------------------------------------------------------- Item views

        /// <summary>CON-001: an item the player just placed pops up (loading a save doesn't).</summary>
        void SpawnNew(PlacedItem item)
        {
            SpawnItem(item);
            if (Application.isPlaying && _itemViews.TryGetValue(item.Id, out var go) && go != null) go.AddComponent<PlacePop>();
        }

        void SpawnItem(PlacedItem item)
        {
            if (_itemViews.ContainsKey(item.Id)) return;
            if (item.Definition.prefab == null)
            {
                Debug.LogWarning($"[Trainoro] {item.Definition.displayName} has no prefab.", item.Definition);
                return;
            }
            if (_equipmentRoot == null)
            {
                _equipmentRoot = new GameObject("Equipment").transform;
                _equipmentRoot.SetParent(transform, false);
            }
            var go = Instantiate(item.Definition.prefab, _equipmentRoot);
            go.name = $"{item.Definition.id}_{item.Id}";
            var marker = go.GetComponent<PlacedItemView>();
            if (marker == null) marker = go.AddComponent<PlacedItemView>();
            marker.ItemId = item.Id;
            marker.Hall = this;
            EnsurePickable(go);
            _itemViews.Add(item.Id, go);
            ApplyColor(item); // also applies the wear look
            UpdateWear(item);
            PlaceItemView(item);
            RefreshAddons(item);
            MarkMerged(item);
        }

        /// <summary>
        /// Room furniture on the hall floor (gym mat, umpire chair, trophy cabinet…) comes without colliders: inside
        /// rooms it is merged and picked by grid cell. EDIT HALL picks by collider, so give it a box round its meshes,
        /// or it can't be selected, moved or sold.
        /// </summary>
        static void EnsurePickable(GameObject go)
        {
            if (go.GetComponentInChildren<Collider>(true) != null) return;
            var root = go.transform;
            bool any = false;
            var b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var lb = r.localBounds;
                var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            if (!any) return;
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            // Real height (the NavMesh is baked from colliders: people on a mat stand on it, not above it).
            box.size = Vector3.Max(b.size, new Vector3(0.05f, 0.01f, 0.05f));
        }

        // ---------------------------------------------------------------- Court add-ons (BUILD-004)

        const string AddonPrefix = "Addon_";

        /// <summary>
        /// Shows a table's add-ons as children of its view (they move, rotate and are sold with it): the ball robot on
        /// the +X table end facing the far end, the court basket beside the table near that end. No colliders, so a
        /// tap on them selects the table.
        /// </summary>
        void RefreshAddons(PlacedItem item)
        {
            if (!_itemViews.TryGetValue(item.Id, out var go)) return;
            for (int i = go.transform.childCount - 1; i >= 0; i--)
            {
                var c = go.transform.GetChild(i);
                if (c.name.StartsWith(AddonPrefix)) { c.gameObject.SetActive(false); Destroy(c.gameObject); } // off now: not merged again
            }
            MarkMerged(item);
            foreach (var a in item.Addons)
            {
                if (a.prefab == null) continue;
                var v = Instantiate(a.prefab, go.transform, false);
                v.name = AddonPrefix + a.id;
                foreach (var col in v.GetComponentsInChildren<Collider>(true)) Destroy(col);
                var marker = v.GetComponent<PlacedItemView>();
                if (marker != null) Destroy(marker);
                var (pos, yaw) = AddonPose(item.Definition, a.addonSlot);
                v.transform.localPosition = pos;
                v.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        /// <summary>Local pose of an add-on on a table (long side +X; the table is the footprint minus ~0.12 m per end).</summary>
        public static (Vector3 pos, float yaw) AddonPose(EquipmentDefinition table, AddonSlot slot)
        {
            float halfLength = table.footprint.x * HallLayout.CellSize / 2f - 0.12f;
            float halfFootprintWidth = table.footprint.y * HallLayout.CellSize / 2f;
            switch (slot)
            {
                case AddonSlot.Robot: return (new Vector3(halfLength - 0.01f, 0.76f, 0f), 180f); // pivot = clamp at the table end edge (ART-004), aiming at the far end
                case AddonSlot.Basket: return (new Vector3(halfLength * 0.45f, 0f, -(halfFootprintWidth + 0.4f)), 0f);
                case AddonSlot.Camera: return (new Vector3(-halfLength * 0.6f, 0f, halfFootprintWidth + 0.35f), 165f); // the side away from the coach and the basket, filming the table
                default: return (Vector3.zero, 0f);
            }
        }

        void ApplyColor(PlacedItem item)
        {
            MarkMerged(item); // rebuilt at the end of the frame
            if (!_itemViews.TryGetValue(item.Id, out var go) || !item.Definition.IsColorable) return;
            var mat = item.Definition.colorOptions[item.ColorIndex];
            foreach (var c in go.GetComponentsInChildren<ColorableRenderer>(true)) c.Apply(mat);
            _wearStage.Remove(item.Id); // the new colour is unworn: re-apply the wear look
            UpdateWear(item);
        }

        /// <summary>ART-003 / ART-020: worn materials below 60 / 30 % condition; a table's net frays and goes (SYS-003).</summary>
        void UpdateWear(PlacedItem item)
        {
            if (!_itemViews.TryGetValue(item.Id, out var go)) return;
            int stage = WearLook.Stage(item.Condition);
            int net = item.Definition.isTable ? WearLook.NetStage(item.Net) : 0; // SYS-003: a frayed or missing net
            int key = stage + 3 * net;
            if (_wearStage.TryGetValue(item.Id, out int shown) && shown == key) return;
            _wearStage[item.Id] = key;
            WearLook.Apply(go, stage, net);
            MarkMerged(item); // its worn look is in the merged mesh
        }

        // ---------------------------------------------------------------- Play zones (build mode)

        /// <summary>Shows translucent plates for every table's play zone (build mode only).</summary>
        public void SetZonesVisible(bool visible)
        {
            _zonesVisible = visible;
            if (State == null) return;
            if (visible) foreach (var item in State.Layout.Items) UpdateZonePlate(item);
            else
            {
                foreach (var plate in _zonePlates.Values) if (plate != null) Destroy(plate);
                _zonePlates.Clear();
            }
        }

        void UpdateZonePlate(PlacedItem item)
        {
            if (!_zonesVisible || !item.Definition.HasPlayZone || zoneMaterial == null) return;
            var mat = ZoneMaterialFor(item.Space);
            if (!_zonePlates.TryGetValue(item.Id, out var plate) || plate == null)
            {
                plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.name = $"PlayZone_{item.Id}";
                Destroy(plate.GetComponent<Collider>());
                var r = plate.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                plate.transform.SetParent(transform, true);
                _zonePlates[item.Id] = plate;
            }
            plate.GetComponent<Renderer>().sharedMaterial = mat;
            var zone = item.Space == SpaceTier.None ? item.MinZone : item.Zone;
            plate.transform.SetPositionAndRotation(RectToWorld(zone) + transform.up * 0.02f, transform.rotation);
            plate.transform.localScale = new Vector3(zone.w * HallLayout.CellSize, 0.004f, zone.h * HallLayout.CellSize);
        }

        Material ZoneMaterialFor(SpaceTier tier)
        {
            switch (tier)
            {
                case SpaceTier.Medium: return zoneMediumMaterial != null ? zoneMediumMaterial : zoneMaterial;
                case SpaceTier.Small:
                case SpaceTier.None: // no space left (a wall across it): out of play, show it as the worst tier
                    return zoneSmallMaterial != null ? zoneSmallMaterial : zoneMaterial;
                default: return zoneMaterial;
            }
        }

        void RefreshZonePlates()
        {
            if (!_zonesVisible || State == null) return;
            foreach (var item in State.Layout.Items) UpdateZonePlate(item);
        }

        void RemoveZonePlate(PlacedItem item)
        {
            if (!_zonePlates.TryGetValue(item.Id, out var plate)) return;
            _zonePlates.Remove(item.Id);
            if (plate != null) Destroy(plate);
        }

        void PlaceItemView(PlacedItem item)
        {
            if (!_itemViews.TryGetValue(item.Id, out var go)) return;
            go.transform.SetPositionAndRotation(
                CellToWorld(item.X, item.Y, item.Definition.FootprintFor(item.Rotation)),
                RotationToWorld(item.Rotation));
            UpdateZonePlate(item);
            MarkMerged(item);
        }

        void DespawnItem(PlacedItem item)
        {
            RemoveZonePlate(item);
            MarkMerged(item);
            if (!_itemViews.TryGetValue(item.Id, out var go)) return;
            _itemViews.Remove(item.Id);
            _wearStage.Remove(item.Id);
            if (go != null) Destroy(go);
        }

        // ---------------------------------------------------------------- Level visuals

        void CacheVisuals()
        {
            if (_visuals != null) return;
            _visuals = GetComponentsInChildren<UpgradeLevelVisual>(true);
            _lights = GetComponentsInChildren<Light>(true);
            _baseIntensities = new float[_lights.Length];
            for (int i = 0; i < _lights.Length; i++) _baseIntensities[i] = _lights[i].intensity;
        }

        void OnStateChanged()
        {
            long t = DayCost.Begin();
            OnStateChangedNow();
            DayCost.End("view", t);
        }

        void OnStateChangedNow()
        {
            foreach (var item in State.Layout.Items) UpdateWear(item); // daily wear / repairs (cheap: only stage changes swap materials)
            if (State.Level == _appliedLevel) return; // Changed fires daily; level visuals only change with level.
            _appliedLevel = State.Level;

            foreach (var v in _visuals)
                if (v != null) v.gameObject.SetActive(State.Level >= v.minLevel);

            float mul = State.Current.lightingMultiplier;
            for (int i = 0; i < _lights.Length; i++)
                if (_lights[i] != null) _lights[i].intensity = _baseIntensities[i] * mul;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            var size = new Vector3(gridSize.x, 0f, gridSize.y) * HallLayout.CellSize;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Gizmos.DrawWireCube(gridOrigin + size / 2f, size);
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
            foreach (var b in blockedAreas)
            {
                var bs = new Vector3(b.w, 0f, b.h) * HallLayout.CellSize;
                Gizmos.DrawWireCube(gridOrigin + new Vector3(b.x, 0f, b.y) * HallLayout.CellSize + bs / 2f, bs);
            }
        }
    }
}
