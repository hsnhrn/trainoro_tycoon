using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// KI-084: a hall's built layout (hall equipment, rooms, walls, doors, room furniture) at one moment, made from the
    /// save data. The keys leave out what changes by itself (wear, build days left), so a day passing is not an edit.
    /// </summary>
    public sealed class LayoutSnapshot
    {
        internal readonly List<PlacedItemSaveData> Items;
        internal readonly int NextItemId;
        internal readonly RoomsSaveData Rooms, HallRooms;
        internal readonly List<SidePlotSaveData> SidePlots;
        internal readonly string ItemsKey, RoomsKey, HallRoomsKey, SidePlotsKey;

        internal LayoutSnapshot(List<PlacedItemSaveData> items, int nextItemId, RoomsSaveData rooms, RoomsSaveData hallRooms, List<SidePlotSaveData> sidePlots)
        {
            Items = items ?? new List<PlacedItemSaveData>();
            NextItemId = nextItemId;
            Rooms = rooms;
            HallRooms = hallRooms;
            SidePlots = sidePlots;
            var sb = new StringBuilder();
            foreach (var i in Items) sb.Append(ItemKey(i)).Append(';');
            ItemsKey = sb.ToString();
            RoomsKey = Key(rooms);
            HallRoomsKey = Key(hallRooms);
            sb.Clear();
            if (sidePlots != null) foreach (var p in sidePlots) if (p != null) sb.Append(p.side).Append(':').Append(Key(p.rooms)).Append('|');
            SidePlotsKey = sb.ToString();
        }

        /// <summary>Same built layout (wear and build progress aside).</summary>
        public bool SameAs(LayoutSnapshot o) =>
            o != null && ItemsKey == o.ItemsKey && RoomsKey == o.RoomsKey && HallRoomsKey == o.HallRoomsKey && SidePlotsKey == o.SidePlotsKey;

        internal static string ItemKey(PlacedItemSaveData d) =>
            $"{d.id},{d.equipmentId},{d.x},{d.y},{d.rotation},{d.colorIndex},{(d.addons != null ? string.Join("+", d.addons) : "")}";

        internal static string ItemKey(PlacedItem i)
        {
            var addons = new List<string>();
            foreach (var a in i.Addons) addons.Add(a.id);
            return $"{i.Id},{i.Definition.id},{i.X},{i.Y},{i.Rotation},{i.ColorIndex},{(addons.Count > 0 ? string.Join("+", addons) : "")}";
        }

        static string Key(RoomsSaveData d)
        {
            if (d == null) return "";
            var copy = JsonUtility.FromJson<RoomsSaveData>(JsonUtility.ToJson(d));
            foreach (var r in copy.rooms)
            {
                r.daysLeft = 0;
                foreach (var i in r.items) { i.condition = 0f; i.age = 0f; i.net = 0f; } // wear and age aren't building
            }
            foreach (var w in copy.walls) w.daysLeft = 0;
            return JsonUtility.ToJson(copy);
        }
    }

    /// <summary>
    /// KI-084: undo / redo of what the player builds while editing (shop placing, EDIT HALL, ROOMS), until DONE.
    /// It watches one hall: after each change (<see cref="Flush"/>, once a frame) the layout before it and the build money
    /// it moved (equipment, construction, sold equipment) become one step. Undo puts the layout back and returns the money
    /// (a purchase is refunded in full, a sale's money is taken back); redo does it again. Plain C#.
    /// </summary>
    public sealed class EditHistory
    {
        sealed class Step
        {
            public LayoutSnapshot before, after;
            public readonly Dictionary<FinanceCategory, int> money = new Dictionary<FinanceCategory, int>();
            public int Net { get { int n = 0; foreach (var m in money.Values) n += m; return n; } }
        }

        public const int MaxSteps = 50;

        FacilityState _facility;
        Ledger _ledger;
        Func<string, EquipmentDefinition> _lookup;
        LayoutSnapshot _last;
        bool _dirty, _restoring;
        readonly Dictionary<FinanceCategory, int> _pending = new Dictionary<FinanceCategory, int>();
        readonly List<Step> _undo = new List<Step>();
        readonly List<Step> _redo = new List<Step>();

        public FacilityState Facility => _facility;
        public bool CanUndo { get { Flush(); return _undo.Count > 0; } }
        public bool CanRedo { get { Flush(); return _redo.Count > 0; } }
        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        /// <summary>Starts a fresh history for <paramref name="facility"/> (what is there now is the starting point).</summary>
        public void Begin(FacilityState facility, Ledger ledger, Func<string, EquipmentDefinition> equipmentLookup)
        {
            End();
            if (facility == null || ledger == null) return;
            _facility = facility;
            _ledger = ledger;
            _lookup = equipmentLookup;
            _last = facility.CaptureLayout();
            _facility.Changed += OnChanged;
            _ledger.Recorded += OnRecorded;
        }

        /// <summary>DONE: the edits stay, the history is dropped.</summary>
        public void End()
        {
            if (_facility != null) _facility.Changed -= OnChanged;
            if (_ledger != null) _ledger.Recorded -= OnRecorded;
            _facility = null;
            _ledger = null;
            _last = null;
            _dirty = false;
            _pending.Clear();
            _undo.Clear();
            _redo.Clear();
        }

        void OnChanged() { if (!_restoring) _dirty = true; }

        void OnRecorded(int delta, FinanceCategory category)
        {
            if (_restoring) return;
            if (category != FinanceCategory.Equipment && category != FinanceCategory.Construction && category != FinanceCategory.Sales) return;
            _pending.TryGetValue(category, out int m);
            _pending[category] = m + delta;
            _dirty = true;
        }

        /// <summary>Turns the changes since the last call into an undo step (if the layout changed). Cheap when nothing did.</summary>
        public void Flush()
        {
            if (!_dirty || _facility == null || _facility.Batching) return; // ROOM-008: a ready-made room is one step
            _dirty = false;
            var now = _facility.CaptureLayout();
            if (!now.SameAs(_last))
            {
                var step = new Step { before = _last, after = now };
                foreach (var kv in _pending) if (kv.Value != 0) step.money[kv.Key] = kv.Value;
                _undo.Add(step);
                if (_undo.Count > MaxSteps) _undo.RemoveAt(0);
                _redo.Clear();
            }
            _last = now;
            _pending.Clear();
        }

        /// <summary>Takes back the last step. <paramref name="money"/>: what came back to the club (negative: a sale's money taken back).</summary>
        public bool Undo(out int money, out string reason)
        {
            money = 0;
            reason = null;
            Flush();
            if (_undo.Count == 0) { reason = "Nothing to undo"; return false; }
            var step = _undo[_undo.Count - 1];
            int net = -step.Net;
            if (net < 0 && !_ledger.CanAfford(-net)) { reason = $"Not enough money to undo (needs ${-net:N0})"; return false; }
            _undo.RemoveAt(_undo.Count - 1);
            step.after = _facility.CaptureLayout(); // KI-168: the same layout, with the building days and wear of today
            Apply(step.before, step, -1, "Undo");
            _redo.Add(step);
            money = net;
            return true;
        }

        /// <summary>Does the last undone step again. <paramref name="money"/>: what it costs (negative: what it earns).</summary>
        public bool Redo(out int money, out string reason)
        {
            money = 0;
            reason = null;
            Flush();
            if (_redo.Count == 0) { reason = "Nothing to redo"; return false; }
            var step = _redo[_redo.Count - 1];
            int net = step.Net;
            if (net < 0 && !_ledger.CanAfford(-net)) { reason = $"Not enough money (needs ${-net:N0})"; return false; }
            _redo.RemoveAt(_redo.Count - 1);
            step.before = _facility.CaptureLayout(); // KI-168
            Apply(step.after, step, 1, "Redo");
            _undo.Add(step);
            money = -net;
            return true;
        }

        void Apply(LayoutSnapshot to, Step step, int sign, string what)
        {
            _restoring = true;
            try
            {
                _facility.RestoreLayout(to, _lookup);
                foreach (var kv in step.money) _ledger.Add(sign * kv.Value, $"{what}: {_facility.DisplayName} build", kv.Key, _facility.Id);
            }
            finally { _restoring = false; }
            _last = _facility.CaptureLayout();
            _pending.Clear();
            _dirty = false;
        }
    }
}
