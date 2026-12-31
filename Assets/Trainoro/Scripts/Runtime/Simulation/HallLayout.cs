using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    public enum PlacementError { None, OutOfBounds, Blocked, Overlaps, InPlayZone, UnknownItem, NotOnWall, TooTallForWall, NoStaffWay }

    /// <summary>How much free space a table has. None = too cramped (cannot be placed).</summary>
    public enum SpaceTier { None = 0, Small = 1, Medium = 2, Optimal = 3 }

    /// <summary>An item placed on a hall grid.</summary>
    public sealed class PlacedItem
    {
        public int Id { get; }
        public EquipmentDefinition Definition { get; }
        public int X { get; internal set; }
        public int Y { get; internal set; }
        /// <summary>0..3 in 90° steps.</summary>
        public int Rotation { get; internal set; }
        /// <summary>Index into <see cref="EquipmentDefinition.colorOptions"/>.</summary>
        public int ColorIndex { get; internal set; }

        /// <summary>Tables: space tier reached right now (recomputed on every layout change). None for other items.</summary>
        public SpaceTier Space { get; internal set; }

        /// <summary>Wear state 0–100 (100 = new). Tables wear with use; maintenance repairs it (ECO-001).</summary>
        public float Condition { get; internal set; } = 100f;

        /// <summary>SYS-003: days since it was bought (or replaced); old items can't be repaired to 100 %.</summary>
        public float Age { get; internal set; }

        /// <summary>SYS-003: tables: what is left of the net, 0–100; at 0 a spare is fitted, without one nobody plays.</summary>
        public float Net { get; internal set; } = 100f;

        /// <summary>MAINT-002 / MAINT-006: below this condition equipment is broken and nobody uses it until it is repaired
        /// (user, 2026-12-10: "if equipment is broken less than 50% then players don't use it").</summary>
        public const float BrokenBelow = 50f;

        /// <summary>MAINT-002 / MAINT-006: broken: a club item has no effect, a table gives no playing places.</summary>
        public bool Broken => Condition < BrokenBelow;

        readonly List<EquipmentDefinition> _addons = new List<EquipmentDefinition>();
        /// <summary>BUILD-004: court add-ons on this table (ball robot, court basket), at most one per slot.</summary>
        public IReadOnlyList<EquipmentDefinition> Addons => _addons;

        public EquipmentDefinition AddonIn(AddonSlot slot)
        {
            foreach (var a in _addons) if (a.addonSlot == slot) return a;
            return null;
        }

        /// <summary>Σ training bonus of the add-ons (0 without).</summary>
        public float TrainingBonus { get { float b = 0f; foreach (var a in _addons) b += a.trainingBonus; return b; } }
        /// <summary>Σ comfort of the item and its add-ons.</summary>
        public float Comfort { get { float c = Definition.comfort; foreach (var a in _addons) c += a.comfort; return c; } }
        /// <summary>Purchase value of the add-ons (repairs and selling).</summary>
        public int AddonValue { get { int v = 0; foreach (var a in _addons) v += a.price; return v; } }
        public int AddonSellValue { get { int v = 0; foreach (var a in _addons) v += a.SellValue; return v; } }

        internal void AddAddon(EquipmentDefinition a) => _addons.Add(a);
        /// <summary>KI-161: the same item in a room whose walls changed: its wear, age, net and add-ons go with it.</summary>
        internal void CopyStateFrom(PlacedItem o)
        {
            Condition = o.Condition; Age = o.Age; Net = o.Net;
            _addons.Clear(); _addons.AddRange(o._addons);
        }

        internal bool RemoveAddon(AddonSlot slot, out EquipmentDefinition removed)
        {
            removed = AddonIn(slot);
            return removed != null && _addons.Remove(removed);
        }

        public GridRect Rect => Definition.RectAt(X, Y, Rotation);
        /// <summary>Reserved (small) play zone: nothing physical may be inside it. Empty for non-tables.</summary>
        public GridRect MinZone => Definition.MinZoneAt(X, Y, Rotation);
        /// <summary>Play zone of the tier the table currently reaches (empty for non-tables).</summary>
        public GridRect Zone => Definition.ZoneAt(X, Y, Rotation, Space);

        internal PlacedItem(int id, EquipmentDefinition definition, int x, int y, int rotation, int colorIndex)
        {
            Id = id; Definition = definition; X = x; Y = y; Rotation = rotation; ColorIndex = colorIndex;
        }
    }

    /// <summary>
    /// Occupancy grid of one hall (0.5 m cells). Validates bounds, blocked areas (entrance), physical overlaps
    /// and table play zones; knows nothing about money or hall levels (see <see cref="FacilityState"/>).
    /// Hard rules: physical footprints may not overlap each other or any table's small (reserved) zone; small zones
    /// may not overlap each other; touching edges is fine. Each table then reaches the largest space tier whose zone is
    /// in the hall, clear of blocked areas and other items' footprints, and clear of other tables' zones of the same
    /// tier ("the space between tables is shared").
    /// </summary>
    public sealed class HallLayout
    {
        public const float CellSize = 0.5f;

        public int Width { get; }
        public int Depth { get; }
        public IReadOnlyList<PlacedItem> Items => _items;
        public IReadOnlyList<GridRect> BlockedAreas => _blocked;
        public int NextId { get; private set; } = 1;

        public event Action<PlacedItem> ItemAdded;
        public event Action<PlacedItem> ItemMoved;
        public event Action<PlacedItem> ItemRemoved;
        public event Action<PlacedItem> ItemRecolored;
        /// <summary>BUILD-004: a court add-on was put on or taken off a table.</summary>
        public event Action<PlacedItem> ItemAddonsChanged;
        /// <summary>Raised after tiers were recomputed and at least one table's tier changed.</summary>
        public event Action SpaceChanged;

        readonly List<PlacedItem> _items = new List<PlacedItem>();
        readonly List<GridRect> _blocked = new List<GridRect>();

        public HallLayout(int width, int depth)
        {
            if (width <= 0 || depth <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Grid must be at least 1x1.");
            Width = width;
            Depth = depth;
        }

        public void Block(GridRect area) => _blocked.Add(area);

        readonly List<GridRect> _extraBlocked = new List<GridRect>();

        /// <summary>ROOM-003: areas kept free that change at runtime (the floor in front of the hall doors). Replaces the
        /// previous set; tables' space is recomputed.</summary>
        public void SetExtraBlocks(IEnumerable<GridRect> areas)
        {
            _extraBlocked.Clear();
            if (areas != null) _extraBlocked.AddRange(areas);
            RecomputeSpace();
        }

        public IReadOnlyList<GridRect> ExtraBlocks => _extraBlocked;

        /// <summary>Overlaps a fixed blocked area (not the runtime ones).</summary>
        public bool OverlapsFixedBlock(GridRect r)
        {
            foreach (var b in _blocked) if (r.Overlaps(b)) return true;
            return false;
        }

        bool IsBlocked(GridRect r, bool extra = true)
        {
            foreach (var b in _blocked) if (r.Overlaps(b)) return true;
            if (extra) foreach (var b in _extraBlocked) if (r.Overlaps(b)) return true;
            return false;
        }

        /// <summary>No item and no table's play zone on this area (blocked areas don't count).</summary>
        public bool AreaFree(GridRect area)
        {
            foreach (var i in _items)
                if (area.Overlaps(i.Rect) || area.Overlaps(i.MinZone)) return false;
            return true;
        }

        /// <summary>No item's footprint in the area (tables' play space allowed). Walls and rooms may cut into a table's
        /// space: the table just loses space (and earnings) then.</summary>
        public bool FootprintsFree(GridRect area)
        {
            foreach (var i in _items)
                if (area.Overlaps(i.Rect)) return false;
            return true;
        }

        public int TableCount
        {
            get
            {
                int n = 0;
                foreach (var i in _items) if (i.Definition.isTable) n++;
                return n;
            }
        }

        public PlacedItem Find(int id)
        {
            foreach (var i in _items) if (i.Id == id) return i;
            return null;
        }

        /// <summary>Checks an item at a position; <paramref name="ignoreId"/> skips the item being moved.</summary>
        public PlacementError Check(EquipmentDefinition def, int x, int y, int rotation, int ignoreId = 0) =>
            Check(def.RectAt(x, y, rotation), def.MinZoneAt(x, y, rotation), ignoreId, true, def);

        /// <summary>Checks a physical footprint with an optional play zone (empty rect = none).</summary>
        public PlacementError Check(GridRect rect, GridRect zone = default, int ignoreId = 0) => Check(rect, zone, ignoreId, true);

        /// <summary>Room for a person (a café seat, a walk-up place): inside, not walled off, no other item there. Door
        /// clearances don't count (people may sit or stand in them).</summary>
        public bool SpaceFree(GridRect rect, int ignoreId = 0) => Check(rect, default, ignoreId, false) == PlacementError.None;

        PlacementError Check(GridRect rect, GridRect zone, int ignoreId, bool extraBlocks, EquipmentDefinition def = null, bool ignoreZones = false)
        {
            bool hasZone = !zone.IsEmpty;
            if (!rect.IsInside(Width, Depth)) return PlacementError.OutOfBounds;
            if (hasZone && !zone.IsInside(Width, Depth)) return PlacementError.OutOfBounds;
            if (IsBlocked(rect, extraBlocks) || hasZone && IsBlocked(zone, extraBlocks)) return PlacementError.Blocked;

            foreach (var i in _items)
            {
                if (i.Id == ignoreId) continue;
                if (EquipmentDefinition.Stack(def, i.Definition)) continue; // KI-086: a wall item hangs over low furniture
                var other = i.Rect;
                if (rect.Overlaps(other))
                    return def != null && def.onWall != i.Definition.onWall ? PlacementError.TooTallForWall : PlacementError.Overlaps;
                if (ignoreZones) continue;
                var otherZone = i.MinZone;
                if (rect.Overlaps(otherZone)) return PlacementError.InPlayZone;
                if (hasZone && (zone.Overlaps(other) || zone.Overlaps(otherZone))) return PlacementError.InPlayZone;
            }
            return PlacementError.None;
        }

        /// <summary>KI-087: the item this one would collide with at that spot (null if none): names it in the "why not".</summary>
        public PlacedItem Blocker(EquipmentDefinition def, int x, int y, int rotation, int ignoreId = 0)
        {
            if (def == null) return null;
            var rect = def.RectAt(x, y, rotation);
            foreach (var i in _items)
            {
                if (i.Id == ignoreId || EquipmentDefinition.Stack(def, i.Definition)) continue;
                if (rect.Overlaps(i.Rect) || rect.Overlaps(i.MinZone)) return i;
            }
            return null;
        }

        /// <summary>STAFF-004: a café counter's staff aisle needs a way in at one end.</summary>
        public const string StaffWayText = "Keep 1 m of floor free at one end of the counter or desk: the staff walk in there";

        public static string Describe(PlacementError e)
        {
            switch (e)
            {
                case PlacementError.None: return null;
                case PlacementError.OutOfBounds: return "Doesn't fit inside the hall";
                case PlacementError.Blocked: return "In the way: keep the entrance, door fronts and rooms clear";
                case PlacementError.Overlaps: return "Overlaps another item";
                case PlacementError.InPlayZone: return "Too cramped: tables need at least their small play zone free";
                case PlacementError.NotOnWall: return "Hangs on a wall: put its back against a wall without a door or window";
                case PlacementError.TooTallForWall: return "Too tall: only low furniture fits under a wall item";
                case PlacementError.NoStaffWay: return StaffWayText;
                default: return "Item not found";
            }
        }

        /// <summary>Places an item without cost checks (starter layout, purchases after validation).</summary>
        public bool TryPlace(EquipmentDefinition def, int x, int y, int rotation, out PlacedItem item, out PlacementError error, int colorIndex = 0)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            rotation = NormalizeRotation(rotation);
            item = null;
            error = Check(def, x, y, rotation);
            if (error != PlacementError.None) return false;
            item = new PlacedItem(NextId++, def, x, y, rotation, ClampColor(def, colorIndex));
            _items.Add(item);
            RecomputeSpace();
            ItemAdded?.Invoke(item);
            return true;
        }

        /// <summary>ECO-007: another item of the same size in this one's place, new but with its id, colour and add-ons.</summary>
        internal bool TrySwap(int id, EquipmentDefinition def, out PlacedItem swapped, out PlacementError error)
        {
            swapped = null;
            var old = Find(id);
            if (old == null || def == null || def.footprint != old.Definition.footprint) { error = PlacementError.UnknownItem; return false; }
            error = PlacementError.None; // the same floor: whatever stood here legally may be swapped
            int at = _items.IndexOf(old);
            _items.RemoveAt(at);
            ItemRemoved?.Invoke(old);
            swapped = new PlacedItem(id, def, old.X, old.Y, old.Rotation, ClampColor(def, old.ColorIndex));
            foreach (var a in old.Addons) swapped.AddAddon(a);
            _items.Insert(at, swapped);
            RecomputeSpace();
            ItemAdded?.Invoke(swapped);
            return true;
        }

        public bool TryMove(int id, int x, int y, int rotation, out PlacementError error)
        {
            var item = Find(id);
            if (item == null) { error = PlacementError.UnknownItem; return false; }
            rotation = NormalizeRotation(rotation);
            error = Check(item.Definition, x, y, rotation, id);
            if (error != PlacementError.None) return false;
            item.X = x; item.Y = y; item.Rotation = rotation;
            RecomputeSpace();
            ItemMoved?.Invoke(item);
            return true;
        }

        public bool TryRecolor(int id, int colorIndex)
        {
            var item = Find(id);
            if (item == null || !item.Definition.IsColorable) return false;
            int c = ClampColor(item.Definition, colorIndex);
            if (c == item.ColorIndex) return false;
            item.ColorIndex = c;
            ItemRecolored?.Invoke(item);
            return true;
        }

        /// <summary>
        /// BUILD-004: puts a court add-on on a table. Fails for non-tables, non-add-ons and a taken slot. Add-ons sit
        /// inside the court (on the table end / beside it), so they never take grid space.
        /// </summary>
        public bool TrySetAddon(int id, EquipmentDefinition addon)
        {
            var item = Find(id);
            if (item == null || addon == null || !addon.IsAddon || !item.Definition.isTable || item.AddonIn(addon.addonSlot) != null) return false;
            item.AddAddon(addon);
            ItemAddonsChanged?.Invoke(item);
            return true;
        }

        public bool TryRemoveAddon(int id, AddonSlot slot, out EquipmentDefinition removed)
        {
            removed = null;
            var item = Find(id);
            if (item == null || !item.RemoveAddon(slot, out removed)) return false;
            ItemAddonsChanged?.Invoke(item);
            return true;
        }

        public bool Remove(int id, out PlacedItem item)
        {
            item = Find(id);
            if (item == null) return false;
            _items.Remove(item);
            RecomputeSpace();
            ItemRemoved?.Invoke(item);
            return true;
        }

        // ---------------------------------------------------------------- Space tiers

        readonly struct Extra
        {
            public readonly EquipmentDefinition def;
            public readonly int x, y, rotation;
            public Extra(EquipmentDefinition def, int x, int y, int rotation) { this.def = def; this.x = x; this.y = y; this.rotation = rotation; }
            public bool IsSet => def != null;
        }

        /// <summary>
        /// Tier a table would reach at a position (ghost preview). None if the spot is invalid or the item is not a table.
        /// <paramref name="ignoreId"/> skips the item being moved.
        /// </summary>
        public SpaceTier SpaceTierAt(EquipmentDefinition def, int x, int y, int rotation, int ignoreId = 0)
        {
            if (def == null || !def.HasPlayZone) return SpaceTier.None;
            rotation = NormalizeRotation(rotation);
            if (Check(def, x, y, rotation, ignoreId) != PlacementError.None) return SpaceTier.None;
            return ComputeTier(def, x, y, rotation, 0, ignoreId, default);
        }

        /// <summary>Number of placed tables whose tier would drop if this item were placed (or moved) here.</summary>
        public int PreviewDowngrades(EquipmentDefinition def, int x, int y, int rotation, int ignoreId = 0)
        {
            if (def == null) return 0;
            rotation = NormalizeRotation(rotation);
            var extra = new Extra(def, x, y, rotation);
            int n = 0;
            foreach (var t in _items)
            {
                if (t.Id == ignoreId || !t.Definition.HasPlayZone) continue;
                if (ComputeTier(t.Definition, t.X, t.Y, t.Rotation, t.Id, ignoreId, extra) < t.Space) n++;
            }
            return n;
        }

        /// <summary>Number of tables at each tier (index = (int)SpaceTier).</summary>
        public int CountTables(SpaceTier tier)
        {
            int n = 0;
            foreach (var i in _items) if (i.Definition.isTable && i.Space == tier) n++;
            return n;
        }

        SpaceTier ComputeTier(EquipmentDefinition def, int x, int y, int rotation, int selfId, int ignoreId, Extra extra)
        {
            for (var tier = SpaceTier.Optimal; tier >= SpaceTier.Small; tier--)
            {
                var zone = def.ZoneAt(x, y, rotation, tier);
                if (ZoneIsClear(zone, tier, selfId, ignoreId, extra)) return tier;
            }
            // The small zone is guaranteed by Check for placed tables; a hypothetical extra item may still break it.
            return SpaceTier.None;
        }

        bool ZoneIsClear(GridRect zone, SpaceTier tier, int selfId, int ignoreId, Extra extra)
        {
            if (!zone.IsInside(Width, Depth)) return false;
            if (IsBlocked(zone)) return false;
            foreach (var i in _items)
            {
                if (i.Id == selfId || i.Id == ignoreId) continue;
                if (zone.Overlaps(i.Rect)) return false;
                if (i.Definition.HasPlayZone && zone.Overlaps(i.Definition.ZoneAt(i.X, i.Y, i.Rotation, tier))) return false;
            }
            if (extra.IsSet)
            {
                if (zone.Overlaps(extra.def.RectAt(extra.x, extra.y, extra.rotation))) return false;
                if (extra.def.HasPlayZone && zone.Overlaps(extra.def.ZoneAt(extra.x, extra.y, extra.rotation, tier))) return false;
            }
            return true;
        }

        /// <summary>Recomputes every table's tier; raises <see cref="SpaceChanged"/> if any changed.</summary>
        void RecomputeSpace()
        {
            bool changed = false;
            foreach (var i in _items)
            {
                var tier = i.Definition.HasPlayZone ? ComputeTier(i.Definition, i.X, i.Y, i.Rotation, i.Id, 0, default) : SpaceTier.None;
                if (tier != i.Space) { i.Space = tier; changed = true; }
            }
            if (changed) SpaceChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Save / load

        internal void Clear()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                _items.RemoveAt(i);
                ItemRemoved?.Invoke(item);
            }
        }

        /// <summary>Re-creates a saved item under its saved id.</summary>
        internal bool TryRestore(int id, EquipmentDefinition def, int x, int y, int rotation, int colorIndex, out PlacementError error)
        {
            rotation = NormalizeRotation(rotation);
            if (id <= 0 || Find(id) != null) { error = PlacementError.UnknownItem; return false; }
            // Runtime blocks (door fronts, hall rooms and walls) may legally cover a saved table's space: keep the table.
            // KI-089: with the item's definition, so a wall item over low furniture (KI-086) survives a load.
            error = Check(def.RectAt(x, y, rotation), def.MinZoneAt(x, y, rotation), 0, false, def);
            // BUILD-010: an item that only collides with a play zone (an old tournament hall whose competition table became a
            // real table with a play zone) is kept; the table then has no play space until the player makes room.
            if (error == PlacementError.InPlayZone || error == PlacementError.OutOfBounds && def.RectAt(x, y, rotation).IsInside(Width, Depth))
                error = Check(def.RectAt(x, y, rotation), default, 0, false, def, ignoreZones: true);
            if (error != PlacementError.None) return false;
            var item = new PlacedItem(id, def, x, y, rotation, ClampColor(def, colorIndex));
            _items.Add(item);
            if (id >= NextId) NextId = id + 1;
            RecomputeSpace();
            ItemAdded?.Invoke(item);
            return true;
        }

        internal void EnsureNextId(int next)
        {
            if (next > NextId) NextId = next;
        }

        static int ClampColor(EquipmentDefinition def, int c)
        {
            int n = def.colorOptions != null ? def.colorOptions.Count : 0;
            return n == 0 ? 0 : c < 0 ? 0 : c >= n ? n - 1 : c;
        }

        static int NormalizeRotation(int r) => ((r % 4) + 4) % 4;
    }
}
