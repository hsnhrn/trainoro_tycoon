using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>WARN-001: places nobody can walk to, as the people in the hall find them.</summary>
    public partial class ClubLifeDirector
    {
        /// <summary>The walkable floor follows a change with a delay: a closed way counts after this long.</summary>
        const float CutOffAfter = 5f;

        readonly Dictionary<PlacedItem, float> _noWay = new Dictionary<PlacedItem, float>();
        readonly Dictionary<Room, float> _noWayIn = new Dictionary<Room, float>();
        readonly List<PlacedItem> _served = new List<PlacedItem>();
        readonly List<Room> _roomsToTry = new List<Room>();
        FacilityState _problemsOf;
        int _serveTurn, _roomTurn;

        void NoteWay(PlacedItem item, bool open)
        {
            if (open) _noWay.Remove(item);
            else if (!_noWay.ContainsKey(item)) _noWay[item] = Time.time;
        }

        /// <summary>
        /// Adds the tables, seats, machines and rooms of the shown hall nobody can walk to. Call it every second or two: it
        /// also tries one more machine and one more room each time (path searches are not free).
        /// </summary>
        internal void AddCutOff(List<ClubProblem> into)
        {
            var f = _hall != null ? _hall.State : null;
            if (f == null || _path == null || _roomsView == null || GameBootstrap.Visiting) return;
            if (f != _problemsOf) { _problemsOf = f; _noWay.Clear(); _noWayIn.Clear(); }
            if (!Reachable(_door)) return; // no walkable floor yet
            TryNext(f);

            foreach (var slot in _tables.Values)
            {
                if (slot.reachable || slot.cutOffAt < 0f || Time.time - slot.cutOffAt < CutOffAfter) continue; // (no space: its own sign)
                if (slot.item != null) into.Add(ClubProblems.CutOff(f, slot.room, slot.item));
            }
            _gone.Clear();
            foreach (var kv in _noWay)
            {
                var room = f.RoomOfItem(kv.Key);
                if (room == null && f.Layout.Find(kv.Key.Id) != kv.Key) { _gone.Add(kv.Key); continue; } // sold
                if (Time.time - kv.Value >= CutOffAfter) into.Add(ClubProblems.CutOff(f, room, kv.Key));
            }
            foreach (var i in _gone) _noWay.Remove(i);
            foreach (var kv in _noWayIn)
            {
                var l = f.LayoutOf(kv.Key.Id);
                if (l != null && l.Find(kv.Key.Id) == kv.Key && l.Status(kv.Key).Reached && Time.time - kv.Value >= CutOffAfter) into.Add(ClubProblems.RoomCutOff(f, kv.Key));
            }
        }
        readonly List<PlacedItem> _gone = new List<PlacedItem>();

        void TryNext(FacilityState f)
        {
            _served.Clear();
            foreach (var i in f.Layout.Items)
                if (!i.Definition.isTable && !i.Definition.onWall && i.Definition.waitingPlaces <= 0 && Serves(i.Definition.roomRole)) _served.Add(i);
            if (_served.Count > 0) { var i = _served[_serveTurn++ % _served.Count]; NoteWay(i, WayTo(i)); }

            _roomsToTry.Clear();
            foreach (var l in f.RoomLayouts) foreach (var r in l.Rooms) if (r.IsBuilt && r.InUse && l.Status(r).Reached) _roomsToTry.Add(r);
            if (_roomsToTry.Count == 0) return;
            var room = _roomsToTry[_roomTurn++ % _roomsToTry.Count];
            if (WayInto(f.LayoutOf(room.Id), room)) _noWayIn.Remove(room);
            else if (!_noWayIn.ContainsKey(room)) _noWayIn[room] = Time.time;
        }

        /// <summary>Things on the hall floor that people walk up to.</summary>
        static bool Serves(RoomRole role)
        {
            switch (role)
            {
                case RoomRole.VendingMachine: case RoomRole.WaterCooler: case RoomRole.ProShop: case RoomRole.RentalRack:
                case RoomRole.FanShop: case RoomRole.SmoothieBar: case RoomRole.Locker: return true;
                default: return false;
            }
        }

        /// <summary>Someone can stand beside it on at least one side.</summary>
        bool WayTo(PlacedItem item)
        {
            if (!ItemCentre(item, out var c)) return true;
            var fp = item.Definition.FootprintFor(item.Rotation);
            float hx = fp.x * HallLayout.CellSize * 0.5f + 0.45f, hz = fp.y * HallLayout.CellSize * 0.5f + 0.45f;
            var right = _hall.transform.right * hx; var ahead = _hall.transform.forward * hz;
            return WayAt(c + right) || WayAt(c - right) || WayAt(c + ahead) || WayAt(c - ahead);
        }

        bool WayAt(Vector3 at) => NavMesh.SamplePosition(at, out var hit, 0.35f, NavMesh.AllAreas) && Reachable(hit.position);

        /// <summary>A spot just inside one of its doors can be walked to.</summary>
        bool WayInto(RoomLayout layout, Room room)
        {
            bool any = false;
            foreach (var o in layout.Openings)
            {
                if (!o.IsDoor || layout.IsBlocked(o)) continue;
                layout.RoomsOf(o, out var a, out var b);
                if (a != room && b != room) continue;
                float side = room.Contains(o.X, o.Y) ? 0.8f : -0.8f; // the room lies behind its wall line, or before it
                var at = _roomsView.DoorWorld(layout, o) + _roomsView.transform.TransformDirection(o.Vertical ? new Vector3(side, 0f, 0f) : new Vector3(0f, 0f, side));
                if (!NavMesh.SamplePosition(at, out var hit, 0.5f, NavMesh.AllAreas)) continue; // can't tell
                any = true;
                if (Reachable(hit.position)) return true;
            }
            return !any;
        }

        /// <summary>The place of a problem on the floor of the shown hall; false: it has none.</summary>
        internal bool PlaceOf(ClubProblem p, out Vector3 at, out float height)
        {
            at = default; height = 1.6f;
            if (p == null || _hall == null || p.Hall != _hall.State) return false;
            if (p.Door != null && _roomsView != null) { at = _roomsView.DoorWorld(p.Layout, p.Door); height = 2f; return true; }
            if (p.Item != null) return ItemCentre(p.Item, out at);
            if (p.Room == null || _roomsView == null) return false;
            at = _roomsView.transform.TransformPoint(_roomsView.CentreOf(p.Room));
            return true;
        }
    }
}
