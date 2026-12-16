using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// DR-045: everything is bought in the SHOP. A room item picked there is placed by the rooms editor's furniture placer
    /// (this mode, without its panels) whenever the pointer is over a room (or the plot); on the open hall floor the hall's
    /// build mode places it instead (items that may stand there). <see cref="BuildUI"/> owns the session and the bar.
    /// </summary>
    public partial class RoomsUI
    {
        bool _shop, _shopHallFloor;
        int _ownFrame = -1;
        bool _own;

        /// <summary>The SHOP is placing a room item through this editor.</summary>
        public bool ShopPlacing => IsOpen && _shop;

        /// <summary>The item being placed may also stand on the open hall floor (build mode places it there).</summary>
        public bool ShopHallFloor => ShopPlacing && _shopHallFloor;

        /// <summary>The room selected in the editor (0 = none).</summary>
        public int SelectedRoomId => _selected != null ? _selected.Id : 0;

        /// <summary>"Buy furniture for this room" (Furniture tool, name plate): BuildUI opens the shop for it.</summary>
        public event System.Action<Room> ShopRequested;

        /// <summary>An item from the shop was placed in a room: the shop's bar then offers Done.</summary>
        public event System.Action ShopItemBought;

        /// <summary>Set by the shop's bar once something was bought with this pick (hint says Done, not Cancel).</summary>
        public bool ShopBought { get; set; }

        /// <summary>Starts placing <paramref name="def"/> bought in the shop; <paramref name="roomId"/> (if any) gets it first.</summary>
        public void BeginShopPlace(TrainingHallView view, EquipmentDefinition def, int roomId, int colour = 0)
        {
            if (IsOpen) Close();
            _hall = view;
            if (!Available || def == null) return;
            _rooms = _hall.GetComponent<RoomsView>();
            if (_canvasRoot == null) BuildCanvas();
            _canvasRoot.SetActive(false); // the shop's bar is used
            IsOpen = AnyOpen = true;
            _shop = true;
            ShopBought = false;
            _shopHallFloor = RoomSettings.FitsHallFloor(def);
            _tool = Tool.Furniture;
            _mode = Mode.Browse;
            _dragging = _press = false;
            ClearDesign();
            _selected = roomId != 0 ? _hall.State.FindRoom(roomId) : null;
            if (_selected != null && !_selected.IsBuilt) _selected = null;
            PickItem(def);
            _pickColour = Mathf.Max(0, colour); // BUILD-010: a table's colour from the shop card
            bool given = _selected != null;
            // KI-087: an item that only goes in a room shows at once, in the nearest room it suits and fits (it used to stay
            // hidden until the pointer found a room).
            if (!given && !_shopHallFloor) _selected = StartRoom(def);
            if (_selected != null)
            {
                SetZone(ZoneOf(_selected));
                StartSpot(_selected, def);
                _hasItemSpot = true;
                if (given || !OnScreen(_selected)) FocusRoom(_selected);
            }
            _own = _selected != null || !_shopHallFloor;
            _ownFrame = -1;
        }

        /// <summary>
        /// The rooms placer has the pointer: over the plot, or over a room on the hall floor (the open hall floor belongs to
        /// build mode). Touch: decided where the finger is down, kept after it lifts. Evaluated once a frame.
        /// </summary>
        public bool ShopOwnsPointer()
        {
            if (!ShopPlacing) return false;
            if (!_shopHallFloor) return true;
            if (_ownFrame == Time.frameCount || _dragging) return _own;
            _ownFrame = Time.frameCount;
            var ptr = PointerInput.Current;
            bool track = ptr.active && ptr.touchCount < 2 && (!PointerInput.TouchMode || ptr.isDown) && !PointerInput.IsOverUI(ptr.position);
            var cam = Camera.main;
            if (track && cam != null && LocalUnder(cam.ScreenPointToRay(ptr.position), out var local))
            {
                if (!OverHall(local)) _own = true;
                else if (_hall.State.HallRooms == null) _own = false;
                else
                {
                    SetZone(true);
                    var c = _rooms.CellAt(local);
                    var room = _hall.State.HallRooms.RoomAt(c.x, c.y);
                    _own = room != null && room.IsBuilt;
                }
            }
            return _own;
        }

        void ShopUpdate()
        {
            if (_selected != null)
            {
                var now = _hall.State.FindRoom(_selected.Id);
                if (now == null) { _selected = null; _hasItemSpot = false; }
                else _selected = now;
            }
            var kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame && !IsTyping()) Rotate();
            if (ShopOwnsPointer())
            {
                ShopPointer();
                ShopHover();
            }
            else { _hasItemSpot = false; _dragging = false; }
            UpdateDesignVisuals();
            if (_selected != null && _hasItemSpot)
                _selection.Show(_hall, _rooms, _selected.Rect, _build.selectionMaterial != null ? _build.selectionMaterial : _build.ghostValid);
            else _selection.Hide();
        }

        /// <summary>Press inside a room: the item jumps under the pointer and follows it; a mouse release places it.</summary>
        void ShopPointer()
        {
            var ptr = PointerInput.Current;
            if (!ptr.active) return;
            var mouse = PointerInput.TouchMode ? null : Mouse.current;
            // Right click stops; with a hall-floor item build mode already does that.
            if (mouse != null && PointerInput.RightClicked && !_dragging && !_shopHallFloor) { _build.Cancel(); return; }
            if (ptr.touchCount >= 2 && !_dragging) return; // camera gesture
            var cam = Camera.main;
            if (cam == null) return;
            _ray = cam.ScreenPointToRay(ptr.position);
            bool hasLocal = LocalUnder(_ray, out var local);
            if (hasLocal && !_dragging && !PointerInput.IsOverUI(ptr.position)) SetZone(ZoneAt(local));
            if (_dragging)
            {
                PointerInput.ClaimWorldPointer();
                if (hasLocal && _selected != null && InsideRoom(_selected, local, 0.5f)) DesignDrag(local);
                if (!ptr.isDown) { _dragging = false; DesignRelease(); }
                return;
            }
            if (!ptr.pressedThisFrame || PointerInput.IsOverUI(ptr.position)) return;
            if (hasLocal && DesignPress(local)) { PointerInput.ClaimWorldPointer(); _dragging = true; }
        }

        /// <summary>Mouse: the item follows the pointer into whichever built room it points at; outside rooms it hides.</summary>
        void ShopHover()
        {
            if (_dragging || PointerInput.TouchMode || Mouse.current == null) return;
            var pos = Mouse.current.position.ReadValue();
            var cam = Camera.main;
            if (cam == null || PointerInput.IsOverUI(pos) || !LocalUnder(cam.ScreenPointToRay(pos), out var hover)) return;
            SetZone(ZoneAt(hover));
            var p = _rooms.PlotAt(hover);
            var room = Layout.RoomAt(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
            if (room != null && room.IsBuilt) { _selected = room; DesignDrag(hover); }
            else if (_shopHallFloor) _hasItemSpot = false; // build mode shows it on the hall floor
            // KI-087: otherwise it stays where it was until it is placed
        }

        /// <summary>KI-087: the built room to show a newly picked item in: one it suits with a free spot, else any with a
        /// free spot, else any; the nearest to the middle of the screen.</summary>
        Room StartRoom(EquipmentDefinition def)
        {
            var cam = Camera.main;
            var mid = Vector3.zero;
            if (cam != null) LocalUnder(cam.ScreenPointToRay(new Vector3(Screen.width / 2f, Screen.height / 2f)), out mid);
            Room best = null;
            float bestScore = float.MaxValue;
            foreach (var lay in _hall.State.RoomLayouts)
                foreach (var r in lay.Rooms)
                {
                    if (!r.IsBuilt) continue;
                    float score = (_rooms.CentreOf(r) - mid).sqrMagnitude;
                    if (!HasFreeSpot(lay, r, def)) score += 1e6f;
                    else if (!Suits(_hall.State.RoomRules, r.Purpose, def)) score += 1e4f;
                    if (score < bestScore) { bestScore = score; best = r; }
                }
            return best;
        }

        static bool HasFreeSpot(RoomLayout lay, Room room, EquipmentDefinition def)
        {
            if (def.onWall) return lay.NearestWallSpot(room, def, 0f, 0f, 0, out _, out _, out _);
            var f = room.Furniture;
            for (int rot = 0; rot < 2; rot++)
            {
                var fp = def.FootprintFor(rot);
                for (int y = 0; y + fp.y <= f.Depth; y++)
                    for (int x = 0; x + fp.x <= f.Width; x++)
                        if (lay.CheckItem(room, def, x, y, rot) == PlacementError.None) return true;
            }
            return false;
        }

        /// <summary>Where a picked item first shows in a room: a free spot nearest the middle (a wall item on a wall, a
        /// taken one if the walls are full), else the middle.</summary>
        void StartSpot(Room room, EquipmentDefinition def)
        {
            var f = room.Furniture;
            float cx = f.Width / 2f, cy = f.Depth / 2f;
            var lay = LayoutFor(room);
            if (def.onWall)
            {
                if (lay.NearestWallSpot(room, def, cx, cy, 0, out int wx, out int wy, out int wr)
                    || lay.NearestWallSpot(room, def, cx, cy, 0, out wx, out wy, out wr, freeOnly: false))
                { _itemX = wx; _itemY = wy; _rot = wr; return; }
            }
            var fp = def.FootprintFor(_rot);
            _itemX = Mathf.Max(0, (f.Width - fp.x) / 2);
            _itemY = Mathf.Max(0, (f.Depth - fp.y) / 2);
            if (def.onWall || lay.CheckItem(room, def, _itemX, _itemY, _rot) == PlacementError.None) return;
            float best = float.MaxValue;
            for (int y = 0; y + fp.y <= f.Depth; y++)
                for (int x = 0; x + fp.x <= f.Width; x++)
                {
                    float dx = x + fp.x / 2f - cx, dy = y + fp.y / 2f - cy, d = dx * dx + dy * dy;
                    if (d >= best || lay.CheckItem(room, def, x, y, _rot) != PlacementError.None) continue;
                    best = d; _itemX = x; _itemY = y;
                }
        }

        bool OnScreen(Room room)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            var v = cam.WorldToViewportPoint(_hall.transform.TransformPoint(_rooms.CentreOf(room)));
            return v.z > 0f && v.x > 0.1f && v.x < 0.9f && v.y > 0.1f && v.y < 0.9f;
        }

        /// <summary>Touch Place (the shop's bar).</summary>
        public void ShopConfirm()
        {
            if (ShopPlacing && _hasItemSpot && _selected != null) ConfirmDesign();
        }

        public void ShopRotate() { if (ShopPlacing) Rotate(); }

        /// <summary>The item has a valid spot in a room (the Place button's colour).</summary>
        public bool ShopSpotValid => ShopPlacing && _selected != null && _hasItemSpot && EvaluateItem(out _);

        /// <summary>The shop's bar while the rooms placer has the pointer.</summary>
        public string ShopBarText()
        {
            var p = _pick;
            if (!ShopPlacing || p == null) return "";
            bool touch = PointerInput.TouchMode;
            string colour = p.IsColorable ? $" ({p.ColorName(_pickColour)})" : "";
            string head = $"<b>{p.displayName}{colour}</b> · <color=#{Hex(Gold)}>${p.PriceFor(_pickColour):N0}</color>{UnitsText(p)}";
            if (LineShown && LinePick)
                return $"{head}\n<size=18>Line of {_lineCells.Count}: {_lineValid} fit (−${_lineValid * p.PriceFor(_pickColour):N0}) · let go to place</size>";
            string stop = touch ? (ShopBought ? "Done finishes" : "Cancel stops") : "right click / Esc stops";
            if (_selected == null || !_hasItemSpot)
                return $"{head}\n<size=18>{(touch ? "Drag a finger" : "Point")} into a room{(_shopHallFloor ? " or onto the hall floor" : " (it hangs on a room's wall)")} to place it{(LinePick || p.category == EquipmentCategory.Separator ? " · drag to lay a line" : "")} · {stop}</size>";
            var layout = LayoutFor(_selected);
            string title = layout.Title(_selected);
            bool suits = Suits(_hall.State.RoomRules, _selected.Purpose, p);
            string where = $" → into <b>{title}</b>{(suits ? $"  <color=#{Hex(Positive)}>for this {title}</color>" : "")}";
            bool ok = EvaluateItem(out string why);
            string how = touch ? "Drag to adjust · Rotate · Place" : $"Click to place · R rotates · {stop}";
            if (LinePick) how += " · press and drag to lay a line";
            if (ok && layout.CoversDoor(_selected, p, _itemX, _itemY, _rot))
                how = $"<color=#{Hex(Negative)}>Blocks a door: rooms behind it can't be reached</color> · " + how;
            return head + where + (ok ? $"\n<size=18>{how}</size>" : $"\n<color=#{Hex(Negative)}>{why}</color>");
        }

        /// <summary>EDIT HALL → ROOMS opened for a room's furniture (back from the shop).</summary>
        public void SelectForFurniture(int roomId)
        {
            if (!IsOpen || _shop) return;
            var room = _hall.State.FindRoom(roomId);
            if (room == null) return;
            _tool = Tool.Furniture;
            ClearDesign();
            SetZone(ZoneOf(room));
            ToBrowse(room);
            FocusRoom(room);
        }

        void RequestShop(Room room) => ShopRequested?.Invoke(room);

        /// <summary>KI-084: undo / redo put the layout back; drop what the editor held (the shop's pick stays).</summary>
        public void AfterLayoutRestored()
        {
            if (!IsOpen) return;
            _dragging = _press = false;
            if (_shop)
            {
                _hasItemSpot = false;
                if (_selected != null) _selected = _hall.State.FindRoom(_selected.Id);
                return;
            }
            ClearDesign();
            var keep = _selected != null ? _hall.State.FindRoom(_selected.Id) : null;
            _listDirty = true;
            ToBrowse(keep);
        }
    }
}
