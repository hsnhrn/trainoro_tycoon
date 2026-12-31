using System.Linq;
using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// ROOM-002: the design tools of the rooms editor: doors and windows on walls, floor and wall colour, furniture inside
    /// a room (its own 0.5 m grid, like hall build mode) and the name plate (what the room is + an optional own name).
    /// </summary>
    public partial class RoomsUI
    {
        TMP_InputField _nameInput;
        RoomType _plateShown;      // KI-088: the purpose highlighted when the plate list was built
        int _refocusCaret = -1;    // KI-088: the name field had the focus before a rebuild: caret to restore

        // Doors / windows
        OpeningKind _doorKind = OpeningKind.Door;
        bool _hasSpot, _spotV;
        int _spotX, _spotY;
        RoomOpening _pickedOpening;
        (OpeningKind, int, int, bool, int, int) _spotKey;
        bool _spotOk;
        string _spotWhy;
        GameObject _openingGhost;

        // Furniture
        EquipmentDefinition _pick;
        int _pickColour; // BUILD-010: colour of a colourable item bought from the shop
        int _rot, _itemX, _itemY;
        bool _hasItemSpot, _movingItem;
        PlacedItem _selItem;
        GameObject _ghost;
        EquipmentDefinition _ghostDef;
        Material _ghostMat;
        RectOutline _itemOutline;

        // Court barriers: press-drag-release lays a line of them (like the separators on the hall floor).
        bool _lining;
        Vector2Int _lineStart, _lineEnd;
        List<Vector2Int> _lineCells = new List<Vector2Int>();
        int _lineRot;
        readonly List<GameObject> _lineGhosts = new List<GameObject>();
        EquipmentDefinition _lineGhostDef;

        // Name plate
        RoomType _platePurpose;
        bool _platePicked;
        string _plateName;

        OpeningKind Kind => _tool == Tool.Windows ? OpeningKind.Window : _doorKind;

        bool DesignPending => _hasSpot || _pickedOpening != null || _pick != null || _selItem != null || _movingItem || _platePicked;

        int DesignListKey()
        {
            int k = (int)_doorKind;
            k = k * 31 + (_pick != null ? _pick.GetHashCode() : 0);
            k = k * 31 + (_platePicked ? (int)_platePurpose + 1 : 0);
            k = k * 31 + (_selItem != null ? _selItem.Id : 0);
            return k;
        }

        void ClearDesign()
        {
            _hasSpot = false;
            _pickedOpening = null;
            _pick = null;
            _selItem = null;
            _movingItem = false;
            _hasItemSpot = false;
            _platePicked = false;
            _plateName = null;
        }

        /// <summary>Drops what the tool is holding (Esc / Cancel); false when there was nothing.</summary>
        bool CancelDesign()
        {
            if (_movingItem) { _movingItem = false; _pick = null; _hasItemSpot = false; Refresh(); return true; }
            if (_pick != null || _selItem != null || _hasSpot || _pickedOpening != null || _platePicked)
            {
                _pick = null; _selItem = null; _hasSpot = false; _pickedOpening = null; _hasItemSpot = false; _platePicked = false;
                Refresh();
                return true;
            }
            return false;
        }

        void DestroyDesignGhosts()
        {
            if (_ghost != null) Destroy(_ghost);
            _ghost = null; _ghostDef = null;
            ClearLineGhosts();
            _lining = false;
            if (_openingGhost != null) Destroy(_openingGhost);
            _openingGhost = null;
            _itemOutline?.Destroy();
        }

        void DeleteDesign()
        {
            if (_tool == Tool.Furniture && _selItem != null && !_movingItem) SellItem();
            else if ((_tool == Tool.Doors || _tool == Tool.Windows) && _pickedOpening != null) RemoveOpening();
        }

        // ---------------------------------------------------------------- Pointer

        /// <summary>A press in the world: true when the tool drags something (a furniture ghost).</summary>
        bool DesignPress(Vector3 local)
        {
            if (_tool != Tool.Furniture) return false;
            // Holding an item over another room: it goes there instead.
            if (_pick != null && !_movingItem && (_selected == null || !InsideRoom(_selected, local, 0f)))
            {
                var other = Layout.RoomAt(Mathf.FloorToInt(_rooms.PlotAt(local).x), Mathf.FloorToInt(_rooms.PlotAt(local).y));
                if (other != null && other.IsBuilt) _selected = other;
            }
            if (_selected == null) return false;
            // Press on a placed item: drag it to move it (it drops where the pointer lets go).
            if (_pick == null && !_movingItem)
            {
                // KI-091: the item the pointer is on (a wall item seen in front of its wall), in this room
                var onRay = ItemOnRay(_hall, _ray, out var rayRoom);
                var hit = onRay != null && rayRoom == _selected && (_selItem == null || !ItemsAt(_selected, local).Contains(_selItem)) ? onRay : ItemAt(_selected, local);
                // KI-086: a click on the selected item may pick the one under / over it; not the press that just opened ROOMS
                // on this item from EDIT HALL (KI-092: same frame).
                _clickCycles = hit != null && hit == _selItem && Time.frameCount != _openedOnItemFrame;
                _pressLocal = local;
                _pressRay = _ray;
                // KI-092: a press on a placed item holds it (a drag moves it, a click keeps it selected), wherever the
                // floor point under the pointer is: for a TV high on a wall it lies behind the wall, outside the room.
                if (hit != null) { _selItem = hit; StartMoveItem(); _dragMove = true; return true; }
            }
            if (_pick == null || !InsideRoom(_selected, local, 0.5f)) return false;
            if (LinePick)
            {
                _lining = true;
                _lineStart = _lineEnd = LineCell(local);
                UpdateLineCells();
            }
            DesignDrag(local);
            return true;
        }

        /// <summary>The held item is laid in lines: barriers / separators (KI-097, BUILD-010), as on the hall floor.</summary>
        bool LinePick => _pick != null && !_movingItem && _selected != null
                         && (_pick.category == EquipmentCategory.Separator || _pick.roomRole == RoomRole.CourtBarrier);

        Vector2Int LineCell(Vector3 local)
        {
            var g = _rooms.RoomGridAt(_selected, local);
            return new Vector2Int(Mathf.FloorToInt(g.x), Mathf.FloorToInt(g.y));
        }

        /// <summary>A real line: the drag covers more than one barrier.</summary>
        bool LineShown => _lining && _lineCells.Count > 1;

        void UpdateLineCells()
        {
            var fp = _pick.FootprintFor(0);
            _lineCells = BarrierLine.Segments(_lineStart, _lineEnd, fp, out _lineRot, 32);
        }

        /// <summary>Buys every barrier of the dragged line that fits (and that the money covers).</summary>
        void PlaceLine()
        {
            var f = _hall.State;
            int bought = 0, blocked = 0;
            string firstWhy = null;
            foreach (var c in _lineCells)
            {
                if (f.TryPlaceRoomItem(_selected.Id, _pick, c.x, c.y, _lineRot, _sim.Ledger, out _, out string why, _pickColour)) bought++;
                else { blocked++; firstWhy ??= why; }
            }
            if (bought > 0)
            {
                ClubAudio.Ui(Sfx.UiCash);
                string name = _pick.displayName.ToLowerInvariant();
                Toast($"Placed {bought} {name}{(bought == 1 ? "" : "s")} (−${bought * _pick.PriceFor(_pickColour):N0}){(blocked > 0 ? $" · {blocked} didn't fit" : "")}");
                if (_shop) ShopItemBought?.Invoke();
            }
            else Fail(firstWhy ?? "No free spot along that line");
            _hasItemSpot = false; // keep the item picked to lay another line
            Refresh();
        }

        bool _dragMove, _clickCycles;
        Vector3 _pressLocal;
        Ray _pressRay;
        int _openedOnItemFrame = -1;

        /// <summary>The pointer let go after a press in the world: a mouse click places the held item (like the hall's build
        /// mode); a dragged placed item drops where it is. On touch a new item waits for Place.</summary>
        void DesignRelease()
        {
            if (_lining)
            {
                bool line = LineShown;
                _lining = false;
                if (line && _tool == Tool.Furniture && _pick != null && _selected != null) { _dragMove = false; PlaceLine(); return; }
            }
            if (_tool != Tool.Furniture || _pick == null || !_hasItemSpot) { _dragMove = false; return; }
            bool drop = _dragMove || !PointerInput.TouchMode;
            _dragMove = false;
            if (!drop) return;
            if (!EvaluateItem(out string why))
            {
                if (_movingItem) { Fail(why); _movingItem = false; _pick = null; _hasItemSpot = false; } // snaps back
                else Fail(why);
                return;
            }
            if (_movingItem && _selItem != null && _itemX == _selItem.X && _itemY == _selItem.Y && _rot == _selItem.Rotation)
            {
                _movingItem = false; _pick = null; _hasItemSpot = false; // just a click on it: stays selected
                if (_clickCycles && _selected != null)
                {
                    var next = NextItemOnRay(_selected, _pressRay, _selItem) ?? NextItemAt(_selected, _pressLocal, _selItem); // KI-086 / KI-092
                    if (next != null) { _selItem = next; ClubAudio.Ui(Sfx.UiClick); Refresh(); }
                }
                _clickCycles = false;
                return;
            }
            ConfirmDesign();
        }

        void DesignDrag(Vector3 local)
        {
            if (_tool != Tool.Furniture || _pick == null || _selected == null) return;
            if (_lining && LinePick) { _lineEnd = LineCell(local); UpdateLineCells(); }
            var g = _rooms.RoomGridAt(_selected, local);
            var fp = _pick.FootprintFor(_rot);
            var f = _selected.Furniture;
            _itemX = Mathf.Clamp(Mathf.RoundToInt(g.x - fp.x / 2f), 0, Mathf.Max(0, f.Width - fp.x));
            _itemY = Mathf.Clamp(Mathf.RoundToInt(g.y - fp.y / 2f), 0, Mathf.Max(0, f.Depth - fp.y));
            // KI-082: wall items slide along the walls, turned to face into the room.
            int ignore = _movingItem && _selItem != null ? _selItem.Id : 0;
            var lay = LayoutFor(_selected);
            if (_pick.onWall && (lay.NearestWallSpot(_selected, _pick, g.x, g.y, ignore, out int wx, out int wy, out int wr)
                                 || lay.NearestWallSpot(_selected, _pick, g.x, g.y, ignore, out wx, out wy, out wr, freeOnly: false)))
            { _itemX = wx; _itemY = wy; _rot = wr; } // KI-087: walls full: still on the nearest wall (red, with the reason)
            _hasItemSpot = true;
        }

        void DesignTap(Vector3 local, Vector2Int cell)
        {
            switch (_tool)
            {
                case Tool.Doors:
                case Tool.Windows:
                {
                    var aim = WallAim(_ray, local);
                    cell = _rooms.CellAt(local); // in the zone just aimed at
                    var o = OpeningAt(aim);
                    if (o != null) { _pickedOpening = o; _hasSpot = false; ClubAudio.Ui(Sfx.UiClick); break; }
                    _pickedOpening = null;
                    _hasSpot = NearestWall(aim, Kind, out _spotX, out _spotY, out _spotV);
                    if (!_hasSpot) { if (!SelectItemAt(local, cell)) Select(RoomAt(cell)); break; }
                    if (!PointerInput.TouchMode) ConfirmDesign(); // mouse: a click fits it (touch: Place)
                    break;
                }
                case Tool.Furniture:
                {
                    if (_pick == null && SelectItemAt(local, cell)) break; // KI-092: the item the pointer is on (a TV on its wall)
                    var room = RoomAt(cell);
                    if (room != null && room == _selected)
                    {
                        if (_pick != null) break;
                        var item = ItemAt(room, local);
                        if (item != _selItem) { _selItem = item; if (item != null) ClubAudio.Ui(Sfx.UiClick); }
                    }
                    else Select(room);
                    break;
                }
                default:
                    if (!SelectItemAt(local, cell)) Select(RoomAt(cell));
                    break;
            }
        }

        bool InsideRoom(Room room, Vector3 local, float margin)
        {
            var g = _rooms.RoomGridAt(room, local) * HallLayout.CellSize; // metres from the room's corner (its own zone)
            var r = room.Rect;
            return g.x >= -margin && g.x <= r.w + margin && g.y >= -margin && g.y <= r.h + margin;
        }

        /// <summary>The item under the pointer: the selected one if it is there (KI-086: a wall item can hang over a low
        /// floor item), else a wall item before a floor item.</summary>
        PlacedItem ItemAt(Room room, Vector3 local)
        {
            PlacedItem first = null;
            foreach (var i in ItemsAt(room, local))
            {
                if (i == _selItem) return i;
                if (first == null || i.Definition.onWall && !first.Definition.onWall) first = i;
            }
            return first;
        }

        /// <summary>KI-086: another item under the pointer than <paramref name="current"/> (null if it is alone there).</summary>
        PlacedItem NextItemAt(Room room, Vector3 local, PlacedItem current)
        {
            var hits = ItemsAt(room, local);
            int at = hits.IndexOf(current);
            return hits.Count < 2 || at < 0 ? null : hits[(at + 1) % hits.Count];
        }

        /// <summary>KI-092: the next item of this room on the click's ray after <paramref name="current"/> (null if it is alone).</summary>
        PlacedItem NextItemOnRay(Room room, Ray ray, PlacedItem current)
        {
            var hits = new List<PlacedItem>();
            foreach (var h in ItemsOnRay(_hall, ray)) if (h.room == room) hits.Add(h.item);
            int at = hits.IndexOf(current);
            return hits.Count < 2 || at < 0 ? null : hits[(at + 1) % hits.Count];
        }

        List<PlacedItem> ItemsAt(Room room, Vector3 local)
        {
            var g = _rooms.RoomGridAt(room, local);
            int x = Mathf.FloorToInt(g.x), y = Mathf.FloorToInt(g.y);
            var hits = new List<PlacedItem>();
            foreach (var i in room.Furniture.Items)
            {
                var r = i.Rect;
                if (x >= r.x && x < r.XMax && y >= r.y && y < r.YMax) hits.Add(i);
            }
            return hits;
        }

        /// <summary>The wall line nearest the point (within 0.6 m) and where an opening of <paramref name="kind"/> centred there starts.</summary>
        bool NearestWall(Vector3 local, OpeningKind kind, out int x, out int y, out bool vertical)
        {
            var p = _rooms.PlotAt(local);
            int len = RoomLayout.LengthOf(kind);
            int lx = Mathf.RoundToInt(p.x), ly = Mathf.RoundToInt(p.y);
            float dv = Mathf.Abs(p.x - lx), dh = Mathf.Abs(p.y - ly);
            // Prefer a line that is a real wall here (different rooms, or a room and outside, on its two sides).
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y);
            bool wallV = Layout.IsWall(lx, cy, true); // ROOM-004: the walls the player drew
            bool wallH = Layout.IsWall(cx, ly, false);
            vertical = wallV != wallH ? wallV : dv <= dh;
            if (vertical) { x = lx; y = Mathf.RoundToInt(p.y - len / 2f); }
            else { y = ly; x = Mathf.RoundToInt(p.x - len / 2f); }
            return (vertical ? dv : dh) <= 0.6f;
        }

        /// <summary>A placed door (Doors tool) or window (Windows tool) under the point.</summary>
        RoomOpening OpeningAt(Vector3 local)
        {
            var p = _rooms.PlotAt(local);
            RoomOpening best = null;
            float bestD = 0.6f;
            foreach (var o in Layout.Openings)
            {
                if ((o.Kind == OpeningKind.Window) != (_tool == Tool.Windows)) continue;
                float across = o.Vertical ? Mathf.Abs(p.x - o.X) : Mathf.Abs(p.y - o.Y);
                float along = o.Vertical ? p.y : p.x, a0 = o.Vertical ? o.Y : o.X;
                if (along < a0 - 0.2f || along > a0 + o.Length + 0.2f || across > bestD) continue;
                best = o; bestD = across;
            }
            return best;
        }

        // ---------------------------------------------------------------- Actions

        void PickItem(EquipmentDefinition def)
        {
            _pick = def;
            _pickColour = 0;
            _rot = _pick != null && _selected != null ? DefaultRotation() : 0;
            _hasItemSpot = false;
            _selItem = null;
            _movingItem = false;
        }

        /// <summary>New items start facing south (back to the north wall), towards the usual camera view.</summary>
        int DefaultRotation() => 2;

        void StartMoveItem()
        {
            if (_selItem == null || _selected == null) return;
            _movingItem = true;
            _pick = _selItem.Definition;
            _rot = _selItem.Rotation;
            _itemX = _selItem.X;
            _itemY = _selItem.Y;
            _hasItemSpot = true;
        }

        /// <summary>
        /// KI-135: Rotate always turns the item. Being placed or moved: the ghost turns about its centre (red where it
        /// doesn't fit; Place / Apply only where it does). Standing in the room: it turns in place if it fits there,
        /// else it is picked up turned, to be moved to a spot with room (nothing changes until it is put down).
        /// </summary>
        void Rotate()
        {
            if (_selected == null) return;
            if (_pick != null)
            {
                int old = _rot;
                _rot = (_rot + 1) % 4;
                if (_hasItemSpot) TurnAboutCentre(_pick, old, _rot, ref _itemX, ref _itemY);
                ClubAudio.Ui(Sfx.UiClick);
                return;
            }
            if (_selItem == null) return;
            var def = _selItem.Definition;
            int r0 = _selItem.Rotation, r1 = (r0 + 1) % 4;
            int x = _selItem.X, y = _selItem.Y;
            TurnAboutCentre(def, r0, r1, ref x, ref y);
            var f = _hall.State;
            if (f.TryMoveRoomItem(_selected.Id, _selItem.Id, x, y, r1, out _)
                || f.TryMoveRoomItem(_selected.Id, _selItem.Id, _selItem.X, _selItem.Y, r1, out _))
            {
                ClubAudio.Ui(Sfx.UiClick);
                return;
            }
            StartMoveItem(); // no room to turn where it stands: carry it turned, put it down where it fits
            _rot = r1; _itemX = x; _itemY = y;
            ClubAudio.Ui(Sfx.UiClick);
            Toast($"No room to turn the {def.displayName.ToLowerInvariant()} here: move it to a free spot, then {(PointerInput.TouchMode ? "Apply" : "click")}");
        }

        /// <summary>Keeps a turned item's centre where it was, inside the room.</summary>
        void TurnAboutCentre(EquipmentDefinition def, int from, int to, ref int x, ref int y)
        {
            var a = def.FootprintFor(from);
            var b = def.FootprintFor(to);
            x += (a.x - b.x) / 2;
            y += (a.y - b.y) / 2;
            x = Mathf.Clamp(x, 0, Mathf.Max(0, _selected.Furniture.Width - b.x));
            y = Mathf.Clamp(y, 0, Mathf.Max(0, _selected.Furniture.Depth - b.y));
        }

        /// <summary>MAINT-008: a new one of the same in the same place and colour (new condition, age 0), for the new
        /// one's price less what the old one sells for: no selling, buying and placing again.</summary>
        void ReplaceItem()
        {
            if (_selItem == null || _selected == null) return;
            string name = _selItem.Definition.displayName.ToLowerInvariant();
            int cost = _hall.State.ReplaceCost(_selItem);
            if (_hall.State.TryReplace(_selItem, _sim.Ledger, out string why))
            {
                ClubAudio.Ui(Sfx.UiCash);
                Toast($"New {name} in place (−${cost:N0})");
            }
            else Fail(why);
        }

        void SellItem()
        {
            if (_selItem == null || _selected == null) return;
            string name = _selItem.Definition.displayName;
            if (_hall.State.TrySellRoomItem(_selected.Id, _selItem.Id, _sim.Ledger, out int refund))
            {
                ClubAudio.Ui(Sfx.UiCash);
                Toast($"Sold the {name.ToLowerInvariant()} (+${refund:N0})");
                _selItem = null;
            }
        }

        void RemoveOpening()
        {
            if (_pickedOpening == null) return;
            string what = Describe(_pickedOpening.Kind);
            if (_hall.State.TryRemoveOpening(_pickedOpening.Id, _sim.Ledger, out int refund))
            {
                ClubAudio.Ui(Sfx.UiCash);
                Toast($"{Cap(what)} removed (+${refund:N0})");
            }
            _pickedOpening = null;
        }

        void ConfirmDesign()
        {
            var f = _hall.State;
            string why;
            switch (_tool)
            {
                case Tool.Doors:
                case Tool.Windows:
                    if (!_hasSpot) return;
                    if (f.TryPlaceOpening(Layout, Kind, _spotX, _spotY, _spotV, _sim.Ledger, out var o, out why))
                    {
                        ClubAudio.Ui(Sfx.UiCash);
                        string blocker = Layout.BlockerOf(o);
                        Toast($"{Cap(Describe(Kind))} fitted (−${o.Paid:N0})" + (blocker != null ? $" · blocked by {blocker}" : ""));
                        _hasSpot = false;
                    }
                    else Fail(why);
                    break;
                case Tool.Furniture:
                    if (_pick == null || !_hasItemSpot || _selected == null) return;
                    if (_movingItem)
                    {
                        if (_hall.State.TryMoveRoomItem(_selected.Id, _selItem.Id, _itemX, _itemY, _rot, out why))
                        {
                            ClubAudio.Ui(Sfx.UiClick);
                            _movingItem = false; _pick = null; _hasItemSpot = false;
                        }
                        else Fail(why);
                    }
                    else if (f.TryPlaceRoomItem(_selected.Id, _pick, _itemX, _itemY, _rot, _sim.Ledger, out _, out why, _pickColour))
                    {
                        ClubAudio.Ui(Sfx.UiCash);
                        Toast($"Bought a {_pick.displayName.ToLowerInvariant()} (−${_pick.PriceFor(_pickColour):N0})");
                        _hasItemSpot = false; // keep the item picked to place another
                        if (_shop)
                        {
                            StartSpot(_selected, _pick); // KI-087: the next one shows at once at a free spot nearby
                            _hasItemSpot = true;
                            ShopItemBought?.Invoke();
                        }
                    }
                    else Fail(why);
                    break;
                case Tool.Plate:
                {
                    if (_selected == null) return;
                    var purpose = PlateTarget();
                    string name = PlateName();
                    // A typed purpose ("Gym") becomes the purpose; the plate then just says it, no extra own name.
                    if (name != null && f.RoomRules.PurposeNamed(name) is RoomTypeDef typed && typed.type == purpose) name = null; // "cafe" → the plate says "Café"
                    bool changed = purpose != _selected.Purpose;
                    if (f.TrySetRoomPlate(_selected.Id, purpose, name, out why))
                    {
                        ClubAudio.Ui(Sfx.UiConfirm);
                        _platePicked = false;
                        _plateName = null;
                        _listDirty = true;
                        if (purpose == RoomType.Room) { Toast(string.IsNullOrEmpty(_selected.Name) ? "Name plate taken down" : $"Name plate: {LayoutFor(_selected).Title(_selected)}"); break; }
                        var def = f.RoomRules.Find(purpose);
                        var status = LayoutFor(_selected).Status(_selected);
                        if (status.Works) { Toast(changed ? $"This room is now a {def.displayName}, and it works" : $"Name plate: {LayoutFor(_selected).Title(_selected)}"); break; }
                        bool needsItem = status.Problems.Exists(p => p.StartsWith("Needs "));
                        if (needsItem)
                        {
                            // Next step: furnish it. The shop opens with the items it needs first (DR-045).
                            Toast($"This room is now a {def.displayName}. Next: buy {RoomLayout.RoleName(def.requiredRole, true)} so people can use it");
                            RequestShop(_selected);
                        }
                        else Toast($"This room is now a {def.displayName}. Still missing: {string.Join(", ", status.Problems)}");
                    }
                    else Fail(why);
                    break;
                }
            }
        }

        bool DesignConfirm(out bool ok, out string label)
        {
            ok = false;
            label = "Place";
            switch (_tool)
            {
                case Tool.Doors:
                case Tool.Windows:
                    if (!_hasSpot) return false;
                    ok = EvaluateSpot(out _, out _);
                    return true;
                case Tool.Furniture:
                    if (_pick == null || !_hasItemSpot || _selected == null) return false;
                    ok = EvaluateItem(out _);
                    if (_movingItem) label = "Apply";
                    return true;
                case Tool.Plate:
                {
                    if (_selected == null) return false;
                    var target = PlateTarget();
                    if (target != _selected.Purpose)
                        label = target == RoomType.Room ? "Take plate down" : $"Make it a {_hall.State.RoomRules.Find(target)?.displayName}";
                    else if (!string.Equals(PlateName() ?? "", _selected.Name ?? "")) label = "Rename";
                    else return false; // nothing to change
                    ok = _hall.State.CanSetRoomPlate(_selected.Id, target, PlateName(), out _);
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>The name in the box (null when empty).</summary>
        string PlateName()
        {
            string n = _nameInput != null ? _nameInput.text : _plateName ?? _selected?.Name;
            return string.IsNullOrWhiteSpace(n) ? null : n;
        }

        /// <summary>The purpose the plate will give: the picked card, else a purpose typed as the name ("Gym"), else the current one.</summary>
        RoomType PlateTarget()
        {
            if (_selected == null) return RoomType.Room;
            if (_platePicked) return _platePurpose;
            var typed = _hall.State.RoomRules.PurposeNamed(PlateName());
            if (typed != null && _selected.Type != RoomType.Corridor && _hall.State.CanSetRoomPlate(_selected.Id, typed.type, null, out _)) return typed.type;
            return _selected.Purpose;
        }

        string _spotBlocker; // KI-215: a door that fits here would still be blocked by this

        bool EvaluateSpot(out int price, out string why)
        {
            var key = (Kind, _spotX, _spotY, _spotV, Layout.Version * 8 + ZoneKey, _sim.Ledger.Money);
            if (!_spotKey.Equals(key))
            {
                _spotKey = key;
                _spotOk = _hall.State.CanPlaceOpening(Layout, Kind, _spotX, _spotY, _spotV, _sim.Ledger, out _, out _spotWhy);
                _spotBlocker = _spotOk ? Layout.BlockerAt(Kind, _spotX, _spotY, _spotV) : null;
            }
            price = _hall.State.RoomRules.OpeningPrice(Kind);
            why = _spotWhy;
            return _spotOk;
        }

        bool EvaluateItem(out string why)
        {
            why = null;
            if (_pick == null || _selected == null) return false;
            if (_movingItem)
            {
                why = LayoutFor(_selected).WhyNot(_selected, _pick, _itemX, _itemY, _rot, _selItem != null ? _selItem.Id : 0); // KI-087
                return why == null;
            }
            return _hall.State.CanPlaceRoomItem(_selected.Id, _pick, _itemX, _itemY, _rot, _sim.Ledger, out why, _pickColour);
        }

        static string Describe(OpeningKind k) => RoomLayout.OpeningName(k);
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ---------------------------------------------------------------- Visuals

        void UpdateDesignVisuals()
        {
            // Desktop: a picked item follows the mouse (into whichever built room it points at); doors / windows preview
            // on the wall under the mouse.
            if (!_shop && !_dragging && !PointerInput.TouchMode && Mouse.current != null)
            {
                var pos = Mouse.current.position.ReadValue();
                var cam = Camera.main;
                var hoverRay = cam != null ? cam.ScreenPointToRay(pos) : default;
                if (cam != null && !PointerInput.IsOverUI(pos) && LocalUnder(hoverRay, out var hover))
                {
                    if (!ZoneLocked && !OpeningTool && (_tool != Tool.Furniture || _pick != null)) SetZone(ZoneAt(hover));
                    if (_tool == Tool.Furniture && _pick != null && !_movingItem)
                    {
                        if (_selected == null || !InsideRoom(_selected, hover, 0f))
                        {
                            var p = _rooms.PlotAt(hover);
                            var other = Layout.RoomAt(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                            if (other != null && other.IsBuilt) _selected = other;
                        }
                        if (_selected != null && InsideRoom(_selected, hover, 0f)) DesignDrag(hover);
                        else if (_selected != null) SetZone(ZoneOf(_selected));
                    }
                    else if ((_tool == Tool.Doors || _tool == Tool.Windows) && _pickedOpening == null)
                        _hasSpot = NearestWall(WallAim(hoverRay, hover), Kind, out _spotX, out _spotY, out _spotV);
                }
            }

            // Door / window ghost, or the picked one.
            bool showOpening = (_tool == Tool.Doors || _tool == Tool.Windows) && (_hasSpot || _pickedOpening != null);
            if (showOpening)
            {
                if (_openingGhost == null)
                {
                    _openingGhost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    _openingGhost.name = "OpeningGhost";
                    Destroy(_openingGhost.GetComponent<Collider>());
                    _openingGhost.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                _openingGhost.SetActive(true);
                bool picked = !_hasSpot;
                var kind = picked ? _pickedOpening.Kind : Kind;
                int x = picked ? _pickedOpening.X : _spotX, y = picked ? _pickedOpening.Y : _spotY;
                bool vertical = picked ? _pickedOpening.Vertical : _spotV;
                int len = RoomLayout.LengthOf(kind);
                float y0 = kind == OpeningKind.Window ? 0.9f : 0f;
                float y1 = kind == OpeningKind.StreetDoor ? 2.5f : kind == OpeningKind.HallDoor ? 2.56f : 2.1f;
                var c = vertical ? _rooms.PlotToLocal(x, y + len / 2f) : _rooms.PlotToLocal(x + len / 2f, y);
                c.y = (y0 + y1) / 2f;
                _openingGhost.transform.SetPositionAndRotation(_hall.transform.TransformPoint(c), _hall.transform.rotation);
                _openingGhost.transform.localScale = vertical ? new Vector3(0.4f, y1 - y0, len - 0.1f) : new Vector3(len - 0.1f, y1 - y0, 0.4f);
                var mat = picked ? (_build.selectionMaterial != null ? _build.selectionMaterial : _build.ghostMedium)
                                 : EvaluateSpot(out _, out _) ? _build.ghostValid : _build.ghostInvalid;
                var r = _openingGhost.GetComponent<Renderer>();
                if (r.sharedMaterial != mat) r.sharedMaterial = mat;
            }
            else if (_openingGhost != null && _openingGhost.activeSelf) _openingGhost.SetActive(false);

            // Furniture ghost and footprint / selection outline.
            if (_itemOutline == null) _itemOutline = new RectOutline("RoomItemOutline");
            bool showLine = _tool == Tool.Furniture && LineShown && LinePick && _pick.prefab != null;
            if (showLine) ShowLineGhosts(); else HideLineGhosts();
            bool showGhost = !showLine && _tool == Tool.Furniture && _pick != null && _hasItemSpot && _selected != null && _pick.prefab != null;
            if (showGhost)
            {
                if (_ghost == null || _ghostDef != _pick)
                {
                    if (_ghost != null) Destroy(_ghost);
                    _ghost = Instantiate(_pick.prefab);
                    _ghost.name = "RoomItemGhost";
                    foreach (var col in _ghost.GetComponentsInChildren<Collider>(true)) Destroy(col);
                    _ghostDef = _pick;
                    _ghostMat = null;
                }
                _ghost.SetActive(true);
                var fp = _pick.FootprintFor(_rot);
                var c = _rooms.RoomItemCentre(_selected, _itemX, _itemY, fp);
                _ghost.transform.SetPositionAndRotation(_hall.transform.TransformPoint(c), _hall.transform.rotation * Quaternion.Euler(0f, _rot * 90f, 0f));
                bool ok = EvaluateItem(out _);
                var mat = ok ? _build.ghostValid : _build.ghostInvalid;
                if (_ghostMat != mat)
                {
                    _ghostMat = mat;
                    foreach (var r in _ghost.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                _itemOutline.ShowAt(_hall, c, fp.x * HallLayout.CellSize, fp.y * HallLayout.CellSize, mat, 0.05f);
            }
            else
            {
                if (_ghost != null && _ghost.activeSelf) _ghost.SetActive(false);
                if (_tool == Tool.Furniture && _selItem != null && _selected != null)
                {
                    var r = _selItem.Rect;
                    var c = _rooms.RoomItemCentre(_selected, r.x, r.y, new Vector2Int(r.w, r.h));
                    _itemOutline.ShowAt(_hall, c, r.w * HallLayout.CellSize, r.h * HallLayout.CellSize,
                                        _build.selectionMaterial != null ? _build.selectionMaterial : _build.ghostValid, 0.06f);
                }
                else _itemOutline.Hide();
            }
        }

        void ShowLineGhosts()
        {
            if (_lineGhostDef != _pick) ClearLineGhosts();
            _lineGhostDef = _pick;
            while (_lineGhosts.Count < _lineCells.Count)
            {
                var g = Instantiate(_pick.prefab);
                g.name = "RoomLineGhost";
                foreach (var col in g.GetComponentsInChildren<Collider>(true)) Destroy(col);
                foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _lineGhosts.Add(g);
            }
            var fp = _pick.FootprintFor(_lineRot);
            var lay = LayoutFor(_selected);
            int affordable = _sim.Ledger.Money / Mathf.Max(1, _pick.PriceFor(_pickColour)), valid = 0;
            for (int i = 0; i < _lineGhosts.Count; i++)
            {
                var g = _lineGhosts[i];
                bool used = i < _lineCells.Count;
                if (g.activeSelf != used) g.SetActive(used);
                if (!used) continue;
                var cell = _lineCells[i];
                var c = _rooms.RoomItemCentre(_selected, cell.x, cell.y, fp);
                g.transform.SetPositionAndRotation(_hall.transform.TransformPoint(c), _hall.transform.rotation * Quaternion.Euler(0f, _lineRot * 90f, 0f));
                bool ok = valid < affordable && _hall.State.CanPlaceRoomItem(_selected.Id, _pick, cell.x, cell.y, _lineRot, _sim.Ledger, out _, _pickColour);
                if (ok) valid++;
                var mat = ok ? _build.ghostValid : _build.ghostInvalid;
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial == mat) continue;
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = mat;
                    r.sharedMaterials = mats;
                }
            }
            _lineValid = valid;
        }

        int _lineValid;

        void HideLineGhosts()
        {
            foreach (var g in _lineGhosts) if (g != null && g.activeSelf) g.SetActive(false);
        }

        void ClearLineGhosts()
        {
            foreach (var g in _lineGhosts) if (g != null) Destroy(g);
            _lineGhosts.Clear();
            _lineGhostDef = null;
        }

        // ---------------------------------------------------------------- Text

        string DesignBarText()
        {
            bool touch = PointerInput.TouchMode;
            string tap = touch ? "Tap" : "Click";
            var rules = _hall.State.RoomRules;
            switch (_tool)
            {
                case Tool.Doors:
                case Tool.Windows:
                {
                    if (_pickedOpening != null)
                    {
                        Layout.RoomsOf(_pickedOpening, out var a, out var b);
                        string where = b != null ? $"between {Layout.Title(a)} and {Layout.Title(b)}" : a != null ? $"in {Layout.Title(a)}" : "";
                        return $"<b>{Cap(Describe(_pickedOpening.Kind))}</b> {where}\n<size=18>Remove gives <color=#{Hex(Positive)}>${_hall.State.OpeningRefund(_pickedOpening):N0}</color> back</size>";
                    }
                    if (_hasSpot)
                    {
                        bool ok = EvaluateSpot(out int price, out string why);
                        return $"<b>{Cap(Describe(Kind))}</b> · <color=#{Hex(Gold)}>${price:N0}</color>" +
                               (ok && _spotBlocker != null ? $"\n<color=#{Hex(Warning)}>It would be blocked by {_spotBlocker}: move that first, or pick another spot</color>" : "") +
                               (ok ? $"\n<size=18>{(touch ? "Place to fit it · tap another wall to move it" : "Click to fit it")}</size>" : $"\n<color=#{Hex(Negative)}>{why}</color>");
                    }
                    string what = _tool == Tool.Windows ? "a window" : _doorKind == OpeningKind.StreetDoor ? "a street door"
                        : _doorKind == OpeningKind.HallDoor ? "a hall door" : "a door";
                    return $"{tap} a wall for {what}, or {tap.ToLowerInvariant()} one to remove it.{SelectedStatus()}";
                }
                case Tool.Finish:
                    if (_selected == null) return $"{tap} a room to choose its floor and wall colour.\n<size=18>Floors cost per m²; wall colours are free.</size>";
                    return $"{RoomLine(_selected)}\n<size=18>Floor: {rules.Floor(_selected.Floor).name} · walls: {(_rooms.kit != null ? _rooms.kit.WallColourName(_selected.Wall) : "")}</size>";
                case Tool.Furniture:
                {
                    if (_selected == null) return $"{tap} a room to furnish it.{ClubProblemsText()}";
                    if (_pick != null)
                    {
                        string head = $"<b>{_pick.displayName}</b>{(_movingItem ? " (moving)" : $" · <color=#{Hex(Gold)}>${_pick.price:N0}</color>")}{UnitsText(_pick)}";
                        if (LineShown && LinePick)
                            return $"{head}\n<size=18>Line of {_lineCells.Count}: {_lineValid} fit (−${_lineValid * _pick.PriceFor(_pickColour):N0}) · let go to place</size>";
                        if (!_hasItemSpot) return $"{head}\n<size=18>{(touch ? "Drag a finger" : "Point")} inside a room to place it{(LinePick ? " · drag a line to lay several" : "")}</size>";
                        bool ok = EvaluateItem(out string why);
                        string how = touch ? $"Drag to adjust · Rotate · {(_movingItem ? "Apply" : "Place")}" : $"Click to {(_movingItem ? "drop" : "place")} · R rotates · right click / Esc stops";
                        if (LinePick) how += " · press and drag to lay a line";
                        if (ok && LayoutFor(_selected).CoversDoor(_selected, _pick, _itemX, _itemY, _rot))
                            how = $"<color=#{Hex(Negative)}>Blocks a door: rooms behind it can't be reached</color> · " + how;
                        return head + (ok ? $"\n<size=18>{how}</size>" : $"\n<color=#{Hex(Negative)}>{why}</color>");
                    }
                    if (_selItem != null)
                        return $"<b>{_selItem.Definition.displayName}</b>{UnitsText(_selItem.Definition)}\n<size=18>Drag it to move it · Rotate · Sell for <color=#{Hex(Positive)}>${_selItem.Definition.SellValueFor(_selItem.ColorIndex):N0}</color></size>";
                    return $"{RoomLine(_selected)}\n<size=18>{StatusLine(_selected)}</size>";
                }
                case Tool.Plate:
                {
                    if (_selected == null) return $"{tap} a room to put up its name plate.{ClubProblemsText()}";
                    var target = PlateTarget();
                    if (target != _selected.Purpose && target != RoomType.Room)
                    {
                        var def = _hall.State.RoomRules.Find(target);
                        string needs = def.requiredRole != RoomRole.None ? $"It needs {RoomLayout.RoleName(def.requiredRole, true)}{(target == RoomType.Reception ? " and a street door" : "")}; people use it once it's furnished and has a way in." : "";
                        return $"<b>Make this room a {def.displayName}?</b>\n<size=18>{needs} Press <b>Make it a {def.displayName}</b>.</size>";
                    }
                    return $"{RoomLine(_selected)}\n<size=18>{StatusLine(_selected)}</size>";
                }
            }
            return "";
        }

        string SelectedStatus() => _selected != null ? $"\n<size=18>{RoomLine(_selected)}: {StatusLine(_selected)}</size>" : $"<size=18>{ClubProblemsText()}</size>";

        /// <summary>ROOM-006: the item is what a room with this name plate needs or counts (showers also in a changing room).</summary>
        internal static bool Suits(RoomSettings rules, RoomType purpose, EquipmentDefinition d)
        {
            var def = rules.Find(purpose);
            if (def == null || def.shell) return false;
            if (d.roomRole == RoomRole.None) return false;
            // ROOM-007: a club item made for this kind of room (vending machines and coolers fit anywhere: not singled out).
            if (RoomSettings.ItemWorks(d.roomRole, out var purposes, out _) && purposes != null && purposes.Length > 0)
                return RoomSettings.ItemWorksIn(d.roomRole, purpose);
            return d.roomRole == def.requiredRole || d.roomRole == def.capacityRole
                   || purpose == RoomType.Changing && (d.roomRole == RoomRole.Shower || d.roomRole == RoomRole.Bench);
        }

        static string UnitsText(EquipmentDefinition d)
        {
            if (d.roomUnits <= 0) return "";
            switch (d.roomRole)
            {
                case RoomRole.Locker: return $" · {d.roomUnits} lockers";
                case RoomRole.WaitingChairs: return $" · {d.roomUnits} waiting places";
                case RoomRole.Bench: return $" · {d.roomUnits} seats";
                case RoomRole.CafeTable: return $" · {d.roomUnits} café seats";
                case RoomRole.GymMachine: return $" · {d.roomUnits} gym machine";
                case RoomRole.TreatmentBed: return $" · {d.roomUnits} bed";
                case RoomRole.OfficeDesk: return $" · {d.roomUnits} desk";
                case RoomRole.StorageShelf: return $" · {d.roomUnits} shelf";
                case RoomRole.Shower: return $" · {d.roomUnits} shower";
                case RoomRole.LoungeSeat: return $" · {d.roomUnits} seats";
                case RoomRole.RobotDock: return $" · {d.roomUnits} robot";
                case RoomRole.AcademyDesk: case RoomRole.StudioCamera: case RoomRole.StudioDesk: return "";
                default: return $" · {d.roomUnits} places";
            }
        }

        // ---------------------------------------------------------------- Left list

        void DesignList()
        {
            var f = _hall.State;
            var rules = f.RoomRules;
            string tap = PointerInput.TouchMode ? "Tap" : "Click";
            switch (_tool)
            {
                case Tool.Doors:
                    _hint.text = $"Any door goes on any wall: what it joins (rooms, the hall, the street) follows from where it is. People come in from the hall; a door with furniture or hall equipment in front is blocked and doesn't count. {tap} a wall{(PointerInput.TouchMode ? ", then Place" : " to fit it")}; {tap.ToLowerInvariant()} a door to remove it (half back).";
                    Card($"<b>Hall door</b>  <color=#{Hex(Gold)}>${rules.hallDoorPrice:N0}</color>\n<size=18><color=#{Hex(Muted)}>Wide door (2 m), any wall. Into the hall it keeps the hall floor in front free of equipment.</color></size>",
                         _doorKind == OpeningKind.HallDoor, false, () => { _doorKind = OpeningKind.HallDoor; _hasSpot = false; });
                    Card($"<b>Door</b>  <color=#{Hex(Gold)}>${rules.doorPrice:N0}</color>\n<size=18><color=#{Hex(Muted)}>Single door (1 m), any wall: between rooms, into the hall or outside.</color></size>",
                         _doorKind == OpeningKind.Door, false, () => { _doorKind = OpeningKind.Door; _hasSpot = false; });
                    Card($"<b>Street door</b>  <color=#{Hex(Gold)}>${rules.streetDoorPrice:N0}</color>\n<size=18><color=#{Hex(Muted)}>Entrance door (2 m) with a canopy, any wall. The reception needs a door to the street: the club's way in.</color></size>",
                         _doorKind == OpeningKind.StreetDoor, false, () => { _doorKind = OpeningKind.StreetDoor; _hasSpot = false; });
                    break;
                case Tool.Windows:
                    _hint.text = $"{tap} a wall{(PointerInput.TouchMode ? ", then Place" : " to fit it")}; {tap.ToLowerInvariant()} a window to remove it (half back).";
                    Card($"<b>Window</b>  <color=#{Hex(Gold)}>${rules.windowPrice:N0}</color>\n<size=18><color=#{Hex(Muted)}>2 m wide, on any of your walls: outside for daylight, or between rooms.</color></size>", true, false, null);
                    break;
                case Tool.Finish:
                    if (!RoomHint("choose its floor and wall colour")) break;
                    _hint.text = $"{LayoutFor(_selected).Title(_selected)}: {_selected.Area} m²";
                    Label("Floor");
                    for (int i = 0; i < rules.floors.Count; i++)
                    {
                        int index = i;
                        var fl = rules.Floor(i);
                        bool current = _selected.Floor == i;
                        int price = f.FloorPrice(_selected, i);
                        string cost = current ? $"<color=#{Hex(Positive)}>current</color>" : price > 0 ? $"<color=#{Hex(Gold)}>${price:N0}</color> (${fl.pricePerM2}/m²)" : "free";
                        if (!current && !f.Sells(fl.unlockStep, fl.crownOnly, out string need)) // SHOP-001, REGION-001
                        {
                            Card($"<b>{fl.name}</b>  <color=#{Hex(Gold)}>{need}</color>", false, true, () => ShowLocked("floor." + index, fl.name, null, fl.unlockStep, need));
                            continue;
                        }
                        Card($"<b>{fl.name}</b>  {cost}", current, !current && price > _sim.Ledger.Money, () => SetFinish(index, _selected.Wall));
                    }
                    Label("Walls (free)");
                    Swatches();
                    break;
                case Tool.Furniture:
                {
                    if (!RoomHint("see its furniture")) break;
                    string title = LayoutFor(_selected).Title(_selected);
                    if (!_selected.IsBuilt) { _hint.text = $"{title} is still being built."; break; }
                    // DR-045: buying is in the SHOP; here placed items are moved, turned or sold.
                    _hint.text = $"{tap} an item to move, turn or sell it. New furniture comes from the SHOP. Furniture in front of a door blocks it.";
                    var room = _selected;
                    Card($"<b>Buy furniture for {title}</b>\n<size=18><color=#{Hex(Muted)}>Opens the SHOP on Room furniture, with what this room needs first.</color></size>",
                         false, false, () => RequestShop(room));
                    if (_selected.Furniture.Items.Count == 0) { Label("Nothing in it yet"); break; }
                    Label("In this room");
                    foreach (var i in _selected.Furniture.Items)
                    {
                        var item = i;
                        Card($"<b>{i.Definition.displayName}</b><size=18>{UnitsText(i.Definition)}  <color=#{Hex(Muted)}>sells for ${i.Definition.SellValueFor(i.ColorIndex):N0}</color></size>",
                             _selItem == i, false, () => { _selItem = item; _movingItem = false; _pick = null; _listDirty = true; });
                    }
                    break;
                }
                case Tool.Plate:
                    if (!RoomHint("put up its name plate")) break;
                    _hint.text = "Pick what this room is for, then press Make it… below. Its furniture decides how well it works.";
                    var picked = PlateTarget();
                    if (_selected.Type == RoomType.Corridor)
                        PlateCard(rules.Find(RoomType.Corridor), picked);
                    else
                    {
                        PlateCard(rules.Find(RoomType.Room), picked, "No name plate", "Not used for anything yet.");
                        foreach (var d in rules.Purposes().OrderBy(d => (f.Sells(d.unlockStep, d.crownOnly, out _) ? 0 : 100) + d.unlockStep)) PlateCard(d, picked); // SHOP-001: locked ones last
                    }
                    Label("Own name (optional)");
                    _nameInput = InputField("Name", _content, 480, 60, 22, "e.g. Ladies changing", ClubNames.MaxLength);
                    _nameInput.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
                    _nameInput.text = _plateName ?? _selected.Name ?? "";
                    _plateShown = picked;
                    // A typed purpose ("Gym") highlights its card. KI-088: the list (and this field with it) is rebuilt only
                    // when that changes, not on every letter: each rebuild took the keyboard focus away after one letter.
                    _nameInput.onValueChanged.AddListener(t => { _plateName = t; if (!_platePicked && PlateTarget() != _plateShown) _listDirty = true; });
                    break;
            }
        }

        /// <summary>No room selected: the hint asks for one; false then.</summary>
        bool RoomHint(string what)
        {
            if (_selected != null) return true;
            _hint.text = $"{(PointerInput.TouchMode ? "Tap" : "Click")} a room on the plot to {what}.";
            return false;
        }

        void PlateCard(RoomTypeDef d, RoomType picked, string title = null, string description = null)
        {
            if (d == null) return;
            var type = d.type;
            bool ok = _hall.State.CanSetRoomPlate(_selected.Id, type, null, out string why) || type == _selected.Purpose;
            bool open = ok || _hall.State.Sells(d.unlockStep, d.crownOnly, out _); // SHOP-001
            string lockText = ok ? "" : $"\n<color=#{Hex(open ? Negative : Gold)}>{why}</color>";
            string need = d.requiredRole != RoomRole.None ? $"\nNeeds: {RoomLayout.RoleName(d.requiredRole)}" + (type == RoomType.Reception ? " and a street door" : "") : "";
            Card($"<b>{title ?? d.displayName}</b>\n<size=18><color=#{Hex(Muted)}>{description ?? d.description}{need}</color></size>{lockText}",
                 picked == type, !ok, ok ? () => { _platePurpose = type; _platePicked = true; } : open ? (System.Action)null : () => ShowLocked("room." + type, d.displayName, null, d.unlockStep, why));
        }

        void Label(string text)
        {
            var t = Txt("Label", _content, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            t.text = text;
        }

        void Swatches()
        {
            var kit = _rooms.kit;
            int n = kit != null && kit.wallColours != null ? kit.wallColours.Count : 0;
            if (n == 0) return;
            var row = NewRect("Walls", _content);
            var grid = row.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(52, 52);
            grid.spacing = new Vector2(8, 8);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                var m = kit.wallColours[i];
                var colour = m != null && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                colour.a = 1f;
                var img = Img($"Wall_{i}", row, colour);
                var b = img.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); SetFinish(_selected.Floor, index); });
                if (_selected.Wall == i)
                {
                    var o = img.gameObject.AddComponent<Outline>();
                    o.effectColor = Accent;
                    o.effectDistance = new Vector2(4, 4);
                }
            }
        }

        void SetFinish(int floor, int wall)
        {
            if (_selected == null) return;
            int price = _hall.State.FloorPrice(_selected, floor);
            if (_hall.State.TrySetRoomFinish(_selected.Id, floor, wall, _sim.Ledger, out string why))
            {
                if (price > 0) { ClubAudio.Ui(Sfx.UiCash); Toast($"New floor: {_hall.State.RoomRules.Floor(floor).name.ToLowerInvariant()} (−${price:N0})"); }
            }
            else Fail(why);
        }
    }
}
