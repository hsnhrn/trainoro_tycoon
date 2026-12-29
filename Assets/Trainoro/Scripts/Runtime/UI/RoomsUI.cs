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
    /// ROOM-001/002/004: EDIT HALL → ROOMS. The player designs the club's rooms on the hall's plot (or the hall floor) with a
    /// tool strip:
    /// • <b>Walls</b>: drag along the grid to draw a wall (or take one down); whatever walls close off is a room. Tap a
    ///   room to see it or Demolish it;
    /// • <b>Doors</b> / <b>Windows</b>: tap a wall to put one there (Place), tap one to remove it;
    /// • <b>Floor &amp; walls</b>: tap a room, pick its floor and wall colour;
    /// • <b>Furniture</b>: tap a room, tap an item to move, turn or sell it; new furniture comes from the SHOP (DR-045);
    /// • <b>Name plate</b>: tap a room, pick what it is and give it a name. The plate is what makes it a changing room…
    /// The bar shows what a room is missing. The camera goes over the plot (roofs open); two fingers / right mouse move it.
    /// Runtime-built prototype UI like <see cref="BuildUI"/>. Design tools: RoomsUI.Design.cs.
    /// </summary>
    public partial class RoomsUI : MonoBehaviour
    {
        enum Tool { Build, Doors, Windows, Finish, Furniture, Plate }
        /// <summary>Walls tool: looking / selecting, drawing walls, taking walls down, placing a ready-made room (ROOM-008).</summary>
        enum Mode { Browse, Draw, Erase, Template }

        static readonly (Tool tool, string label)[] Tools =
        {
            (Tool.Build, "Walls"), (Tool.Doors, "Doors"), (Tool.Windows, "Windows"),
            (Tool.Finish, "Floor & walls"), (Tool.Furniture, "Furniture"), (Tool.Plate, "Name plate"),
        };

        static readonly Color CardBg = new Color(0.12f, 0.24f, 0.54f, 1f);
        static readonly Color PickedBg = new Color(0.20f, 0.42f, 0.86f, 1f);
        static readonly Color BuildGreen = new Color(0.18f, 0.62f, 0.3f);
        static readonly Color DemolishRed = new Color(0.7f, 0.2f, 0.18f);

        ClubSimulation _sim;
        TrainingHallUI _hallUi;
        BuildModeController _build;
        TrainingHallView _hall;
        RoomsView _rooms;

        GameObject _canvasRoot, _list, _bar;
        RectTransform _content;
        TMP_Text _barText, _buildLabel, _hint;
        GameObject _buildBtn, _cancelBtn, _moveBtn, _demolishBtn, _rotateBtn, _sellBtn, _removeBtn, _replaceBtn;
        TMP_Text _replaceLabel;
        Image _buildImage;
        readonly List<(Tool tool, Image bg)> _tabs = new List<(Tool, Image)>();

        Tool _tool;
        Mode _mode;
        Room _selected;
        bool _dragging;
        /// <summary>A wall run is marked: grid points <see cref="_runA"/> → <see cref="_runB"/> (plot metres).</summary>
        bool _hasRun;
        Vector2Int _runA, _runB;
        bool _press;
        Vector2 _pressPos;
        string _lastText;
        (Mode, Vector2Int, Vector2Int, bool, int, int) _evalKey;
        bool _evalOk;
        string _evalReason;
        WallPlan _evalPlan;
        bool _listDirty = true;
        (Tool, int, int, int, int, int, int) _listKey;

        RectOutline _outline, _selection, _plot;

        public bool IsOpen { get; private set; }

        /// <summary>A rooms editor is open (the hall panel ignores world clicks meanwhile).</summary>
        public static bool AnyOpen { get; private set; }

        /// <summary>The hall shown has a plot to build rooms on.</summary>
        public bool Available => _hall != null && _hall.State != null && _hall.State.Rooms != null && _hall.GetComponent<RoomsView>() != null;

        /// <summary>The zone being edited: a plot beside the hall (DR-048: on any of its free sides), or (ROOM-003) the hall floor.</summary>
        RoomLayout Layout => _zone != null && _hall.State.LayoutOf(_zone.IdBase + 1) == _zone ? _zone : _hall.State.Rooms;

        RoomLayout _zone;
        bool _inHall => Layout.Plot.inHall;
        /// <summary>Tells layouts apart in the UI's change keys (west 0, hall floor 1, east 2…).</summary>
        int ZoneKey => Layout.IdBase / RoomLayout.HallIdBase;

        void SetZone(RoomLayout zone)
        {
            if (zone == null) zone = _hall.State.Rooms;
            if (_zone == zone && _rooms != null && _rooms.Zone == Layout) return;
            _zone = zone;
            if (_rooms != null) _rooms.Zone = Layout;
            if (_selected == null) _listDirty = true; // a selected room's list doesn't depend on where the pointer is
        }

        void SetZone(bool inHall) => SetZone(inHall && _hall.State.HallRooms != null ? _hall.State.HallRooms : _hall.State.Rooms);

        /// <summary>The layout a room belongs to (plot or hall floor), whatever zone the pointer is over.</summary>
        RoomLayout LayoutFor(Room room) => room != null && _hall != null && _hall.State != null ? _hall.State.LayoutOf(room.Id) ?? Layout : Layout;

        /// <summary>The layout a room is in (null: the west plot).</summary>
        RoomLayout ZoneOf(Room room) => room != null ? _hall.State.LayoutOf(room.Id) ?? _hall.State.Rooms : _hall.State.Rooms;

        /// <summary>Over the hall floor (inside the hall's walls; the strip along a plot's wall counts as that plot, where
        /// its hall doors are)?</summary>
        bool OverHall(Vector3 local)
        {
            var v = _hall;
            float x0 = v.gridOrigin.x - 0.5f, z0 = v.gridOrigin.z - 0.5f;
            float x1 = v.gridOrigin.x + v.gridSize.x * HallLayout.CellSize + 0.5f, z1 = v.gridOrigin.z + v.gridSize.y * HallLayout.CellSize + 0.5f;
            float m(PlotSide s) => _hall.State.PlotOn(s) != null ? 0.3f : 0f;
            return local.x > x0 + m(PlotSide.West) && local.x < x1 - m(PlotSide.East) && local.z > z0 + m(PlotSide.South) && local.z < z1 - m(PlotSide.North);
        }

        /// <summary>The zone under a hall-local point: the hall floor, else the plot it is on (or nearest to).</summary>
        RoomLayout ZoneAt(Vector3 local)
        {
            var f = _hall.State;
            if (f.HallRooms != null && OverHall(local)) return f.HallRooms;
            RoomLayout best = f.Rooms;
            float bestD = float.MaxValue;
            foreach (var p in f.PlotLayouts)
            {
                var o = _hall.PlotOriginOf(p.Plot.side);
                float dx = Mathf.Max(0f, Mathf.Max(o.x - local.x, local.x - (o.x + p.Plot.width)));
                float dz = Mathf.Max(0f, Mathf.Max(o.y - local.z, local.z - (o.y + p.Plot.depth)));
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        /// <summary>While a rectangle or an item is being dragged / moved the zone stays put.</summary>
        bool ZoneLocked => _dragging || (_mode != Mode.Browse && _hasRun) || _movingItem || (_mode == Mode.Template && _tplHas && PointerInput.TouchMode);

        public void Bind(ClubSimulation sim, TrainingHallUI hallUi, BuildModeController build)
        {
            _sim = sim;
            _hallUi = hallUi;
            _build = build;
        }

        public void OnHallShown(TrainingHallView view)
        {
            if (IsOpen) Close();
            _hall = view;
        }

        void OnDestroy()
        {
            _outline?.Destroy();
            _selection?.Destroy();
            _plot?.Destroy();
            DestroyDesignGhosts();
            if (IsOpen) AnyOpen = false;
            if (_sim != null) _sim.Ledger.MoneyChanged -= OnMoney;
        }

        // ---------------------------------------------------------------- Open / close

        /// <summary>
        /// KI-091: the room item the pointer's ray is on, in any built room of any zone: a wall item where the ray meets
        /// it (it hangs over the floor behind its wall, seen from the room), or a floor item's box: the nearest one hit.
        /// </summary>
        public static PlacedItem ItemOnRay(TrainingHallView view, Ray ray, out Room room)
        {
            var hits = ItemsOnRay(view, ray);
            room = hits.Count > 0 ? hits[0].room : null;
            return hits.Count > 0 ? hits[0].item : null;
        }

        /// <summary>KI-092: every room item whose box the ray meets, nearest first (a TV and the machine under it).</summary>
        public static List<(PlacedItem item, Room room)> ItemsOnRay(TrainingHallView view, Ray ray)
        {
            var found = new List<(PlacedItem item, Room room, float d)>();
            var result = new List<(PlacedItem item, Room room)>();
            if (view == null || view.State == null) return result;
            var rooms = view.GetComponent<RoomsView>();
            if (rooms == null) return result;
            var t = view.transform;
            var lr = new Ray(t.InverseTransformPoint(ray.origin), t.InverseTransformDirection(ray.direction));
            foreach (var lay in view.State.RoomLayouts)
                foreach (var r in lay.Rooms)
                {
                    if (!r.IsBuilt) continue;
                    foreach (var i in r.Furniture.Items)
                    {
                        var def = i.Definition;
                        var fp = def.FootprintFor(i.Rotation);
                        var c = rooms.RoomItemCentre(r, i.X, i.Y, fp);
                        var size = new Vector3(fp.x, 0f, fp.y) * HallLayout.CellSize;
                        // Its box: a wall item between its measured heights, a floor item from the floor to its top
                        // (unmeasured: 1–2 m on a wall, 1 m on the floor; at least 5 cm so a mat can be hit).
                        bool measured = def.heightRange.y > 0f;
                        float lo = def.onWall ? (measured ? def.heightRange.x : 1f) : 0f;
                        float hi = measured ? Mathf.Max(def.heightRange.y, lo + 0.05f) : lo + 1f;
                        var box = new Bounds(new Vector3(c.x, (lo + hi) / 2f, c.z), new Vector3(size.x, hi - lo, size.z));
                        if (box.IntersectRay(lr, out float d)) found.Add((i, r, d));
                    }
                }
            found.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var f in found) result.Add((f.item, f.room));
            return result;
        }

        /// <summary>KI-091: EDIT HALL → a press on furniture in a room opens ROOMS with that item selected (no camera jump).</summary>
        public bool OpenOnItem(TrainingHallView view, Ray ray)
        {
            if (ItemOnRay(view, ray, out _) == null) return false;
            Open(view, focus: false);
            if (!IsOpen) return false;
            _ray = ray;
            LocalUnder(ray, out var local);
            _openedOnItemFrame = Time.frameCount;
            return SelectItemAt(local, _rooms.CellAt(local));
        }

        public void Open(TrainingHallView view) => Open(view, true);

        public void Open(TrainingHallView view, bool focus)
        {
            _hall = view;
            if (!Available) return;
            _rooms = _hall.GetComponent<RoomsView>();
            if (_canvasRoot == null) BuildCanvas();
            IsOpen = AnyOpen = true;
            _shop = false;
            _canvasRoot.SetActive(true);
            if (_hallUi != null) _hallUi.HidePanel();
            _sim.Ledger.MoneyChanged -= OnMoney;
            _sim.Ledger.MoneyChanged += OnMoney;
            _tool = Tool.Build;
            SetZone(_hall.State.Rooms);
            ToBrowse(null);
            if (focus) FocusPlot();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = AnyOpen = false;
            _shop = _shopHallFloor = false;
            _dragging = _press = false;
            _sim.Ledger.MoneyChanged -= OnMoney;
            _plot?.Hide();
            _outline?.Hide();
            _selection?.Hide();
            ClearDesign();
            DestroyDesignGhosts();
            if (_canvasRoot != null) _canvasRoot.SetActive(false);
            _selected = null;
            _mode = Mode.Browse;
        }

        void OnMoney(int balance, int delta, string reason) { if (_tool != Tool.Plate) _listDirty = true; }

        void FocusPlot()
        {
            var orbit = FindFirstObjectByType<OrbitCameraController>();
            if (orbit == null || _rooms == null) return;
            var plot = Layout.Plot;
            var centre = _rooms.CentreOf(new GridRect(0, 0, plot.width, plot.depth));
            orbit.JumpTo(_hall.transform.TransformPoint(centre + Vector3.up * 0.8f));
        }

        void FocusRoom(Room room)
        {
            var orbit = FindFirstObjectByType<OrbitCameraController>();
            if (orbit == null || _rooms == null || room == null) return;
            orbit.JumpTo(_hall.transform.TransformPoint(_rooms.CentreOf(room) + Vector3.up * 0.8f));
        }

        // ---------------------------------------------------------------- Actions

        void PickTool(Tool tool)
        {
            if (_tool == tool) return;
            _tool = tool;
            ClearDesign();
            ToBrowse(tool == Tool.Build ? null : _selected);
        }

        void PickWallMode(Mode mode)
        {
            _selected = null;
            _selection?.Hide();
            _mode = mode;
            _hasRun = false;
            Refresh();
        }

        void ToBrowse(Room select)
        {
            _mode = Mode.Browse;
            _selected = select;
            _hasRun = false;
            _dragging = false;
            _outline?.Hide();
            Refresh();
        }

        void Select(Room room)
        {
            if (room == _selected) return;
            _selected = room;
            ClearDesign();
            if (room != null) ClubAudio.Ui(Sfx.UiClick);
            if (room != null && _tool == Tool.Furniture) FocusRoom(room);
            Refresh();
        }

        /// <summary>
        /// UI-004: a tap on furniture in any room selects it (Furniture tool) for Move / Rotate / Sell, whatever tool is
        /// on. False when there is no item there.
        /// </summary>
        bool SelectItemAt(Vector3 local, Vector2Int cell)
        {
            var item = ItemOnRay(_hall, _ray, out var room); // KI-091: the item the pointer is on (a TV high on a wall too)
            if (item == null)
            {
                room = RoomAt(cell);
                if (room == null || !room.IsBuilt) return false;
                item = ItemAt(room, local);
            }
            if (item == null) return false;
            SetZone(ZoneOf(room));
            if (_tool != Tool.Furniture) { _tool = Tool.Furniture; ClearDesign(); }
            _mode = Mode.Browse;
            _hasRun = false;
            _selected = room;
            _selItem = item;
            _pick = null;
            _movingItem = false;
            ClubAudio.Ui(Sfx.UiClick);
            Refresh();
            return true;
        }

        void StartMove()
        {
            if (_tool == Tool.Furniture) StartMoveItem();
        }

        void Confirm()
        {
            if (_tool != Tool.Build) { ConfirmDesign(); return; }
            if (_mode == Mode.Template) { ConfirmTemplate(); return; }
            if (_mode == Mode.Browse || !_hasRun) return;
            var f = _hall.State;
            if (!Evaluate(out string reason)) { Fail(reason); return; }
            var plan = _evalPlan;
            int before = Layout.Rooms.Count;
            if (!f.TryApplyWalls(plan, Layout, _sim.Ledger, out reason)) { Fail(reason); return; }
            ClubAudio.Ui(Sfx.UiCash);
            Toast(WallToast(plan));
            _hasRun = false;
            _evalKey = default;
            Refresh();
        }

        string WallToast(WallPlan plan)
        {
            int m = plan.Segments.Count;
            if (plan.Remove)
                return $"{m} m of wall taken down (+${plan.Refund:N0})" + (plan.RoomsGone > 0 ? $" · {plan.RoomsGone} room{(plan.RoomsGone == 1 ? "" : "s")} opened up" : "");
            string t = $"{m} m of wall: ready in {plan.Days} day{(plan.Days == 1 ? "" : "s")}";
            if (plan.RoomsAdded > 0) t += $" · {plan.RoomsAdded} new room{(plan.RoomsAdded == 1 ? "" : "s")}: add a door, furniture and a name plate";
            return t;
        }

        void Demolish()
        {
            if (_selected == null) return;
            string title = LayoutFor(_selected).Title(_selected);
            if (_hall.State.TryDemolishRoom(_selected.Id, _sim.Ledger, out int refund, out string reason))
            {
                ClubAudio.Ui(Sfx.UiCash);
                Toast($"{title}: its walls were taken down (+${refund:N0})");
                ToBrowse(null);
            }
            else Fail(reason);
        }

        void Cancel()
        {
            if (_tool != Tool.Build && CancelDesign()) return;
            if (_mode == Mode.Browse) { if (_selected != null) { ClearDesign(); ToBrowse(null); } return; }
            if (_hasRun) { _hasRun = false; Refresh(); return; }
            ToBrowse(null);
        }

        void Fail(string reason)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast(reason);
        }

        void Toast(string message) { if (_hallUi != null && !string.IsNullOrEmpty(message)) _hallUi.Toast(message); }

        RoomTypeDef Def(RoomType t) => _hall.State.RoomRules.Find(t);

        // ---------------------------------------------------------------- Pointer

        void Update()
        {
            if (!IsOpen) return;
            if (!Available) { Close(); return; }
            if (_shop) { ShopUpdate(); return; } // DR-045: placing an item bought in the shop
            if (_selected != null)
            {
                // ROOM-004: a wall change can give the room a new shape (a new object, same id) or close it away.
                var now = _hall.State.FindRoom(_selected.Id);
                if (now == null) { _selected = null; ClearDesign(); _listDirty = true; }
                else if (now != _selected) { _selected = now; _selItem = null; _listDirty = true; }
            }
            if (_selected != null) SetZone(ZoneOf(_selected));
            var kb = Keyboard.current;
            bool typing = _nameInput != null && _nameInput.isFocused;
            if (kb != null && !typing)
            {
                if (kb.escapeKey.wasPressedThisFrame) Cancel();
                if (kb.enterKey.wasPressedThisFrame && (_mode != Mode.Browse || _tool != Tool.Build)) Confirm();
                if (kb.eKey.wasPressedThisFrame && _tool == Tool.Build && _mode != Mode.Template) PickWallMode(_mode == Mode.Erase ? Mode.Draw : Mode.Erase);
                if (kb.deleteKey.wasPressedThisFrame) Delete();
                if (kb.rKey.wasPressedThisFrame) { if (_tool == Tool.Build && _mode == Mode.Template) TemplateRotate(); else if (_tool == Tool.Furniture) Rotate(); }
            }
            if (_refocusCaret >= 0 && _nameInput != null && _nameInput.isFocused)
            {
                _nameInput.stringPosition = _nameInput.selectionStringAnchorPosition = Mathf.Min(_refocusCaret, _nameInput.text.Length);
                _refocusCaret = -1;
            }
            HandlePointer();
            UpdateVisuals();
            UpdateDesignVisuals();
            RefreshListIfNeeded();
            string text = BarText();
            if (text != _lastText) { _lastText = text; _barText.text = text; }
            UpdateButtons();
        }

        void Delete()
        {
            if (_tool == Tool.Build) { if (_mode == Mode.Browse) Demolish(); }
            else DeleteDesign();
        }

        void HandlePointer()
        {
            var ptr = PointerInput.Current;
            if (!ptr.active) return;
            var mouse = PointerInput.TouchMode ? null : Mouse.current;
            if (mouse != null && PointerInput.RightClicked && !_dragging && (_mode != Mode.Browse || DesignPending)) { Cancel(); return; }
            if (ptr.touchCount >= 2 && !_dragging) { _press = false; return; } // camera gesture

            var cam = Camera.main;
            if (cam == null) return;
            _ray = cam.ScreenPointToRay(ptr.position);
            bool hasLocal = LocalUnder(_ray, out var local);
            if (hasLocal && !ZoneLocked && !PointerInput.IsOverUI(ptr.position)) SetZone(ZoneAt(local)); // not through the panels
            var cell = hasLocal ? _rooms.CellAt(local) : default;
            // ROOM-008: the mouse carries a ready-made room's outline.
            if (_tool == Tool.Build && _mode == Mode.Template && hasLocal && !PointerInput.TouchMode && !_press && !PointerInput.IsOverUI(ptr.position))
                TemplateAt(local);

            if (_dragging)
            {
                PointerInput.ClaimWorldPointer();
                if (_tool == Tool.Build) { if (hasLocal) _runB = RunEnd(GridPointAt(local)); }
                // KI-092: a placed item held by a press stays put until the pointer really moves (a click keeps it where it
                // is); a wall item follows the pointer at its own height, not at the floor behind its wall.
                else if (!_dragMove || (ptr.position - _pressPos).magnitude > PointerInput.DragThreshold)
                { if (DragPoint(_ray, hasLocal, local, out var at)) DesignDrag(at); }
                if (!ptr.isDown)
                {
                    _dragging = false;
                    if (_tool != Tool.Build) DesignRelease();
                    else if (!PointerInput.TouchMode && _hasRun && _runA != _runB) Confirm(); // mouse: release builds
                }
                return;
            }
            if (_press)
            {
                if (!ptr.isDown)
                {
                    // A tap (not a pan): select / pick what is under it.
                    _press = false;
                    if ((ptr.position - _pressPos).magnitude <= PointerInput.DragThreshold && hasLocal)
                    {
                        if (_tool == Tool.Build && _mode == Mode.Template)
                        {
                            SetZone(ZoneAt(local)); // a tap may move it to another plot or the hall floor
                            TemplateAt(local);
                            if (!PointerInput.TouchMode) Confirm(); // mouse: the click builds; touch: Build does
                        }
                        else if (_tool == Tool.Build) { if (_mode == Mode.Browse && !SelectItemAt(local, cell)) Select(RoomAt(cell)); }
                        else DesignTap(local, cell);
                    }
                }
                return;
            }
            if (!ptr.pressedThisFrame || Time.frameCount <= _templateFrame + 1 || PointerInput.IsOverUI(ptr.position)) return; // KI-199: not the tap on the shop card itself
            if (_tool != Tool.Build)
            {
                _pressPos = ptr.position;
                if (hasLocal && DesignPress(local)) { PointerInput.ClaimWorldPointer(); _dragging = true; return; }
                _press = true;
                _pressPos = ptr.position;
                return;
            }
            if (_mode == Mode.Browse || _mode == Mode.Template || !hasLocal || !InPlot(cell, 1))
            {
                // Browse: the press may become a camera pan; a tap selects on release.
                _press = true;
                _pressPos = ptr.position;
                return;
            }
            PointerInput.ClaimWorldPointer();
            _dragging = true;
            _hasRun = true;
            _runA = _runB = GridPointAt(local);
        }

        /// <summary>The grid point (wall corner, plot metres) nearest a hall-local point, inside the zone.</summary>
        Vector2Int GridPointAt(Vector3 local)
        {
            var p = _rooms.PlotAt(local);
            var plot = Layout.Plot;
            return new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(p.x), 0, plot.width), Mathf.Clamp(Mathf.RoundToInt(p.y), 0, plot.depth));
        }

        /// <summary>A wall runs straight: the end snaps to the start's row or column (the longer way).</summary>
        Vector2Int RunEnd(Vector2Int p) =>
            Mathf.Abs(p.y - _runA.y) > Mathf.Abs(p.x - _runA.x) ? new Vector2Int(_runA.x, p.y) : new Vector2Int(p.x, _runA.y);

        /// <summary>Hall-local floor point under a ray.</summary>
        Ray _ray; // the pointer's last ray (doors / windows aim at the wall face, not the floor behind it)

        /// <summary>
        /// The floor point of the wall the ray meets first, if any; else <paramref name="floor"/>. A click on a wall's face
        /// would otherwise land on the floor up to a few metres behind it (the camera looks down at an angle). Walls are
        /// searched up to their height on the hall floor; on the plot only up to the cutaway stubs (outer walls near the
        /// camera may be cut down).
        /// </summary>
        /// <summary>KI-092: where a held item follows the pointer: a wall item where the ray crosses its middle height (that
        /// point is in front of its wall, in the room), anything else the floor point.</summary>
        bool DragPoint(Ray ray, bool hasLocal, Vector3 floor, out Vector3 at)
        {
            at = floor;
            if (_pick == null || !_pick.onWall || _pick.heightRange.y <= 0f || _hall == null) return hasLocal;
            var t = _hall.transform;
            float h = (_pick.heightRange.x + _pick.heightRange.y) / 2f;
            var plane = new Plane(t.up, t.TransformPoint(new Vector3(0f, h, 0f)));
            if (!plane.Raycast(ray, out float d)) return hasLocal;
            at = t.InverseTransformPoint(ray.GetPoint(d));
            at.y = 0f;
            return true;
        }

        Vector3 WallAim(Ray ray, Vector3 floor)
        {
            if (_hall == null || _rooms == null) return floor;
            float top = _inHall ? _rooms.partitionHeight : 1.2f;
            var t = _hall.transform;
            // March down the ray's height; the first wall it enters is the one seen. Keep going while inside that wall and
            // take the point nearest its centre line (a ray running along a wall would otherwise snap to its far end).
            bool found = false; float best = float.MaxValue; Vector3 at = floor; int line = 0; bool lineV = false;
            for (float h = top; h >= 0f; h -= 0.05f)
            {
                var plane = new Plane(t.up, t.TransformPoint(new Vector3(0f, h, 0f)));
                if (!plane.Raycast(ray, out float d)) continue;
                var local = t.InverseTransformPoint(ray.GetPoint(d));
                var p = _rooms.PlotAt(local);
                int lx = Mathf.RoundToInt(p.x), ly = Mathf.RoundToInt(p.y);
                float ox = Mathf.Abs(p.x - lx), oy = Mathf.Abs(p.y - ly);
                bool v = ox <= 0.15f && Layout.IsWall(lx, Mathf.FloorToInt(p.y), true);
                bool hz = oy <= 0.15f && Layout.IsWall(Mathf.FloorToInt(p.x), ly, false);
                if (found)
                {
                    bool same = lineV ? v && lx == line : hz && ly == line;
                    if (!same) break;
                }
                else if (v || hz) { found = true; lineV = v && (!hz || ox <= oy); line = lineV ? lx : ly; }
                else continue;
                float off = lineV ? ox : oy;
                if (off < best) { best = off; at = new Vector3(local.x, 0f, local.z); }
            }
            return at;
        }

        bool LocalUnder(Ray ray, out Vector3 local)
        {
            local = default;
            if (_hall == null || _rooms == null || !_hall.FloorPlane.Raycast(ray, out float dist)) return false;
            local = _hall.transform.InverseTransformPoint(ray.GetPoint(dist));
            return true;
        }

        bool InPlot(Vector2Int c, int margin)
        {
            var p = Layout.Plot;
            return c.x >= -margin && c.y >= -margin && c.x < p.width + margin && c.y < p.depth + margin;
        }

        Room RoomAt(Vector2Int c) => Layout.RoomAt(c.x, c.y);

        // ---------------------------------------------------------------- Evaluation / text

        /// <summary>Can the marked wall run be built / taken down (rules, money)? The plan is kept for the bar and the ghost.</summary>
        bool Evaluate(out string reason)
        {
            var f = _hall.State;
            var key = (_mode, _runA, _runB, _hasRun, Layout.Version * 8 + ZoneKey, _sim.Ledger.Money);
            if (!_evalKey.Equals(key))
            {
                _evalKey = key;
                _evalReason = null;
                _evalPlan = null;
                _evalOk = false;
                if (_hasRun && _mode != Mode.Browse)
                {
                    _evalPlan = f.PlanWalls(Layout, _runA.x, _runA.y, _runB.x, _runB.y, _mode == Mode.Erase);
                    _evalOk = f.CanApplyWalls(_evalPlan, _sim.Ledger, out _evalReason);
                }
            }
            reason = _evalReason;
            return _evalOk;
        }

        /// <summary>What the marked wall run does: rooms closed / opened, furniture and doors that go.</summary>
        string PlanNote(WallPlan plan)
        {
            if (plan == null) return "";
            var notes = new List<string>();
            if (plan.RoomsAdded > 0) notes.Add($"<color=#{Hex(Positive)}>closes {plan.RoomsAdded} new room{(plan.RoomsAdded == 1 ? "" : "s")}</color>");
            if (plan.RoomsGone > 0) notes.Add($"<color=#{Hex(Warning)}>{plan.RoomsGone} room{(plan.RoomsGone == 1 ? "" : "s")} open{(plan.RoomsGone == 1 ? "s" : "")} up</color>");
            if (plan.CellsGained > 0) notes.Add($"+{plan.CellsGained} m² floor ${plan.FloorCost:N0}");
            if (plan.CellsLost > 0 && plan.RoomsGone == 0) notes.Add($"{plan.CellsLost} m² less room");
            if (plan.LostItems.Count > 0) notes.Add($"<color=#{Hex(Warning)}>{plan.LostItems.Count} item{(plan.LostItems.Count == 1 ? "" : "s")} sold</color>");
            if (plan.LostOpenings.Count > 0) notes.Add($"<color=#{Hex(Warning)}>{(plan.LostOpenings.Count == 1 ? "1 door or window" : plan.LostOpenings.Count + " doors / windows")} removed</color>");
            return notes.Count > 0 ? " · " + string.Join(" · ", notes) : "";
        }

        string DemolishNote()
        {
            if (_selected == null) return "";
            int hallDoors = 0;
            foreach (var o in Layout.Openings)
            {
                if (!o.IsDoor || !Layout.LeadsToHall(o)) continue;
                Layout.RoomsOf(o, out var a, out _);
                if (a == _selected) hallDoors++;
            }
            int clubHallDoors = 0;
            foreach (var p in _hall.State.PlotLayouts) clubHallDoors += p.HallDoorCount;
            return hallDoors > 0 && !_inHall && clubHallDoors == hallDoors ? $" · <color=#{Hex(Warning)}>it has the only hall door</color>" : "";
        }

        string BarText()
        {
            bool touch = PointerInput.TouchMode;
            var f = _hall.State;
            if (_tool != Tool.Build) return DesignBarText();
            var rules = f.RoomRules;
            switch (_mode)
            {
                case Mode.Template:
                    return TemplateBarText(touch);
                case Mode.Draw:
                case Mode.Erase:
                {
                    bool erase = _mode == Mode.Erase;
                    if (!_hasRun || _runA == _runB)
                        return erase
                            ? $"<b>Take walls down</b>: {(touch ? "drag a finger" : "click-drag")} along walls of yours. Half their price comes back; a room they closed opens up."
                            : $"<b>Build walls</b>: {(touch ? "drag a finger" : "click-drag")} along the grid lines (${rules.wallPricePerM}/m). Closing off a space makes it a room (+${rules.floorPricePerM2}/m² floor).";
                    bool ok = Evaluate(out string why);
                    var plan = _evalPlan;
                    int m = plan != null && plan.Segments.Count > 0 ? plan.Segments.Count : Mathf.Abs(_runB.x - _runA.x) + Mathf.Abs(_runB.y - _runA.y);
                    string money = plan == null ? "" : plan.Net > 0 ? $"<color=#{Hex(Gold)}>${plan.Net:N0}</color>" : plan.Net < 0 ? $"<color=#{Hex(Positive)}>+${-plan.Net:N0} back</color>" : "free";
                    string days = !erase && plan != null && plan.Days > 0 ? $" · {plan.Days} day{(plan.Days == 1 ? "" : "s")} to build" : "";
                    string next = touch ? (erase ? "Take down" : "Build") + " to confirm" : "Release to " + (erase ? "take it down" : "build it");
                    return $"<b>{(erase ? "Take down" : "Wall")}</b> {m} m · {money}{days}{(ok ? PlanNote(plan) : "")}" +
                           (ok ? $"\n<size=18>{next}</size>" : $"\n<color=#{Hex(Negative)}>{why}</color>");
                }
                default:
                    if (_selected != null)
                        return $"{RoomLine(_selected)} · upkeep ${Upkeep(Def(RoomType.Room), _selected.Area)}/day\n<size=18>{StatusLine(_selected)}{DemolishNote()}</size>";
                    var rooms = f.Rooms;
                    int count = 0; foreach (var p in f.PlotLayouts) count += p.Rooms.Count;
                    int inHall = f.HallRooms != null ? f.HallRooms.Rooms.Count : 0;
                    return $"<b>Rooms</b>: pick Build walls on the left and draw walls on the plot or the hall floor; a closed space becomes a room. {(touch ? "Tap" : "Click")} a room to see it, or its furniture to move, turn or sell it.\n" +
                           $"<size=18>{count + inHall} room{(count + inHall == 1 ? "" : "s")}{(inHall > 0 ? $" ({inHall} in the hall)" : "")} · room upkeep ${f.RoomUpkeep}/day{(rooms.IncludedUpkeep > 0 ? " (starter rooms included in the hall's)" : "")}{ClubProblemsText()}</size>";
            }
        }

        static int Upkeep(RoomTypeDef d, int area) => d != null ? Mathf.RoundToInt(d.upkeepPerM2 * area) : 0;

        /// <summary>"<b>Name</b> (24 m²)".</summary>
        string RoomLine(Room room)
        {
            string title = LayoutFor(room).Title(room);
            string size = room.IsRectangle ? $"{room.Rect.w}×{room.Rect.h} m" : $"{room.Area} m²";
            string building = room.IsBuilt ? "" : $"  <color=#{Hex(Warning)}>walls going up: {room.DaysLeft} day{(room.DaysLeft == 1 ? "" : "s")} left</color>";
            return $"<b>{title}</b> ({size}){building}";
        }

        /// <summary>Works (and what it does) or what it is missing.</summary>
        string StatusLine(Room room)
        {
            var st = LayoutFor(room).Status(room);
            string notes = st.Notes.Count > 0 ? $" · <color=#{Hex(Warning)}>{string.Join(" · ", st.Notes)}</color>" : "";
            if (st.Works) return $"<color=#{Hex(Positive)}>Works</color> · {EffectNow(room)}{notes}";
            return $"<color=#{Hex(Warning)}>{string.Join(" · ", st.Problems)}</color>{notes}";
        }

        string ClubProblemsText()
        {
            var p = _hall.State.RoomProblems();
            return p.Count > 0 ? $"\n<color=#{Hex(Warning)}>{string.Join(" · ", p)}</color>" : "";
        }

        /// <summary>What the room does for the club right now, with its club items (ROOM-007).</summary>
        string EffectNow(Room room)
        {
            string items = ItemsEffect(room);
            string main = PurposeEffect(room);
            return items.Length == 0 ? main : main + " · " + items;
        }

        /// <summary>ROOM-007: what this room's club items add (only those that work here).</summary>
        string ItemsEffect(Room room)
        {
            var f = _hall.State;
            var r = f.RoomRules;
            var parts = new List<string>();
            int Here(RoomRole role)
            {
                if (!RoomSettings.ItemWorksIn(role, room.Purpose)) return 0;
                int n = 0;
                foreach (var i in room.Furniture.Items) if (i.Definition.roomRole == role) n++;
                return n;
            }
            int vending = Here(RoomRole.VendingMachine), shop = Here(RoomRole.ProShop), sofas = Here(RoomRole.LoungeSeat), coolers = Here(RoomRole.WaterCooler);
            if (vending > 0) parts.Add($"{vending} vending machine{(vending == 1 ? "" : "s")}: up to {vending * r.vendingBuyersPerMachine:0} buyers a day × ${r.vendingSpend}");
            if (shop > 0) parts.Add($"pro shop: up to {shop * r.shopBuyersPerRack:0} buyers a day × ${r.shopSpend}");
            if (sofas > 0) parts.Add($"{sofas} sofa{(sofas == 1 ? "" : "s")}: members +{r.loungeHappiness:0.#} each (up to {r.loungeMaxCounted})");
            if (coolers > 0) parts.Add($"water: members +{r.waterHappiness:0.#} per cooler (up to {r.waterMaxCounted})");
            if (Here(RoomRole.TvScreen) > 0) parts.Add($"TV: +{r.tvCafeBoost * 100f:0} % café guests, members +{r.tvHappiness:0.#}");
            if (Here(RoomRole.Computer) > 0) parts.Add($"computers: office bonus ×{f.OfficeComputerFactor:0.##}");
            if (Here(RoomRole.InfoScreen) > 0) parts.Add($"info screen: +{r.infoScreenVisitorBoost * 100f:0} % visitors");
            // SHOP-001
            if (Here(RoomRole.RentalRack) > 0) parts.Add($"racket rental: up to {Here(RoomRole.RentalRack) * r.rentalPerRack:0} visitors a day × ${r.rentalSpend}");
            if (Here(RoomRole.FanShop) > 0) parts.Add($"fan shop: up to {Here(RoomRole.FanShop) * r.fanShopBuyers:0} buyers a day × ${r.fanShopSpend}, more at home matches");
            if (Here(RoomRole.SmoothieBar) > 0) parts.Add($"smoothies: up to {Here(RoomRole.SmoothieBar) * r.smoothieGuests:0} a day × ${r.smoothieSpend}");
            if (Here(RoomRole.SpeedDisplay) > 0) parts.Add($"speed display: visitors +{r.speedDisplayHappiness:0.#}");
            if (Here(RoomRole.ChampionsWall) > 0) parts.Add($"champions wall: members +{f.ChampionsPoints:0.#}");
            if (Here(RoomRole.PressWall) > 0) parts.Add($"press wall: sponsors pay {r.pressWallSponsorBonus * 100f:0} % more");
            if (Here(RoomRole.IceBath) > 0) parts.Add($"ice bath: the squad trains {r.iceBathTraining * 100f:0} % better");
            if (Here(RoomRole.ReactionWall) > 0) parts.Add($"light wall: training quality +{r.reactionWallBonus * 100f:0} %");
            return string.Join(" · ", parts);
        }

        string PurposeEffect(Room room)
        {
            var f = _hall.State;
            switch (room.Purpose)
            {
                case RoomType.Changing:
                {
                    var b = f.EvaluateHappiness();
                    return $"{room.Units(RoomRole.Locker)} lockers here · all changing rooms: {b.lockers} · {b.lockersNeeded} needed at the busiest time ({f.Members} members)";
                }
                case RoomType.Reception:
                    return $"{f.RoomCapacity(RoomType.Reception)} waiting places: up to {f.ReceptionVisitorCap} visitors a day";
                case RoomType.Corridor:
                    return "Joins rooms together";
                // ROOM-006
                case RoomType.Cafe:
                {
                    int guests = f.CafeGuests(f.Members, f.LastDayVisitors);
                    return $"{room.Units(RoomRole.CafeTable)} seats here · all cafés: {f.CafeSeats} seats → ~{guests} guests a day, ≈ ${guests * f.RoomRules.cafeSpendPerGuest:N0} a day (seats cost ${f.CafeUpkeep:N0}); members +{f.RoomRules.cafeHappiness:0} happiness";
                }
                case RoomType.Gym:
                    return $"{room.Units(RoomRole.GymMachine)} machines here · training quality +{f.GymBonus * 100f:0} % (up to +{(f.RoomRules.gymMaxBonus + f.ReactionWallBonus) * 100f:0} %)";
                case RoomType.Physio:
                    return $"{room.Units(RoomRole.TreatmentBed)} beds here · league match bonus +{f.PhysioBonus:0.#} (up to +{f.RoomRules.physioMaxBonus:0.#})";
                case RoomType.Office:
                    return $"This club's coaches do +{f.RoomRules.officeCoachBonus * f.OfficeComputerFactor * 100f:0.#} % (member happiness, squad training)";
                case RoomType.Storage:
                    return $"Kit stored properly: equipment wears {(1f - f.RoomRules.storageWearFactor) * 100f:0} % slower";
                case RoomType.Showers:
                {
                    var b = f.EvaluateHappiness();
                    return $"{room.Units(RoomRole.Shower)} showers here · all: {b.showers} · {b.showersNeeded} wanted at the busiest time → members +{b.showerBonus:0.#} happiness";
                }
                case RoomType.StaffRoom: // STAFF-003
                {
                    int staff = 0;
                    foreach (var m in _sim.Club.Staff.All) if (m.HallId == f.Id) staff++;
                    return $"{room.Units(RoomRole.StaffChair)} rest places · {staff} hall staff take their breaks here: they work {_sim.Club.StaffSettings.staffRoomBoost * 100f:0} % better";
                }
                // ROOM-001 step 6
                case RoomType.TournamentHall:
                {
                    var lg = _sim?.League;
                    int crowd = lg != null ? lg.Spectators(_sim.Club, 1f) : 0;
                    return $"{room.Units(RoomRole.SpectatorStand)} seats · home matches here: home advantage +{f.VenueHomeBonus:0.#}, ~{crowd} spectators a match; the club hosts the tournaments";
                }
                // REGION-001: Crown Bay
                case RoomType.Academy:
                    return $"{f.RoomRules.academyTalents} young stars on trial every week (Club → Squad), potential {f.RoomRules.academyPotential.x}–{f.RoomRules.academyPotential.y} · " +
                           (_sim.Club.AcademyGain > 0f ? $"the squad trains {_sim.Club.AcademyGain * 100f:0} % better" : $"make this your main club: the squad would train {f.RoomRules.academyTrainingBonus * 100f:0} % better");
                case RoomType.Spa:
                    return $"{f.VipPlaces} places for up to {f.VipLimit} VIP members · {f.VipMembers} now, each ${f.VipFee} a day → ${f.VipIncomePerDay:N0} a day";
                case RoomType.TvStudio:
                    return $"The club's show pays ${f.StudioPayPerDay:N0} a day in your division" + (f.StudioShare < 1f ? " (half without a TV camera)" : "") + $" · sponsors pay {f.RoomRules.tvSponsorBonus * 100f:0} % more";
                case RoomType.RobotLab:
                    return $"{room.Units(RoomRole.RobotDock)} robots play table tennis in the hall, against each other and your members";
                default:
                    return Def(room.Purpose)?.description ?? "";
            }
        }

        // ---------------------------------------------------------------- Visuals

        void UpdateVisuals()
        {
            if (_outline == null) return;
            var plot = Layout.Plot;
            _plot.Show(_hall, _rooms, new GridRect(0, 0, plot.width, plot.depth), _build.ghostMedium != null ? _build.ghostMedium : _build.ghostValid, 0.08f);
            if (_tool == Tool.Build && _mode != Mode.Browse && _hasRun && _runA != _runB)
            {
                bool ok = Evaluate(out _);
                var c = _rooms.PlotToLocal((_runA.x + _runB.x) / 2f, (_runA.y + _runB.y) / 2f);
                float w = Mathf.Abs(_runB.x - _runA.x), d = Mathf.Abs(_runB.y - _runA.y);
                _outline.ShowAt(_hall, c, w, d, ok ? (_mode == Mode.Erase ? _build.ghostInvalid : _build.ghostValid) : _build.ghostInvalid, 0.22f);
            }
            else if (_tool == Tool.Build && _mode == Mode.Template && _tplHas && _template != null)
            {
                var tp = TemplatePlanNow();
                float w = _template.WidthFor(_tplRot), d = _template.DepthFor(_tplRot);
                var c = _rooms.PlotToLocal(_tplAt.x + w / 2f, _tplAt.y + d / 2f);
                _outline.ShowAt(_hall, c, w, d, tp == null || !tp.Ok ? _build.ghostInvalid : tp.WayIn || _build.ghostMedium == null ? _build.ghostValid : _build.ghostMedium, 0.22f);
            }
            else _outline.Hide();
            if (_selected != null && _mode == Mode.Browse && Layout.Find(_selected.Id) != null)
                _selection.Show(_hall, _rooms, _selected.Rect, _build.selectionMaterial != null ? _build.selectionMaterial : _build.ghostValid);
            else _selection.Hide();
        }

        void Refresh()
        {
            if (_canvasRoot == null) return;
            if (_selected != null && _hall.State.FindRoom(_selected.Id) == null) _selected = null; // its own zone: the pointer may be over the other one
            _lastText = null;
            _listDirty = true;
            foreach (var (tool, bg) in _tabs) bg.color = tool == _tool ? ButtonBlue : ButtonDark;
            UpdateButtons();
        }

        /// <summary>Rebuilds the left list when what it shows changed (tool, room, rooms, money, picks).</summary>
        void RefreshListIfNeeded()
        {
            var key = (_tool, _selected != null ? _selected.Id : 0, LayoutFor(_selected).Version, (int)_mode, DesignListKey(), _selected != null ? _selected.Floor * 100 + _selected.Wall : -1, _selected == null ? ZoneKey : -1);
            if (!_listDirty && key.Equals(_listKey)) return;
            _listDirty = false;
            _listKey = key;
            bool refocus = _nameInput != null && _nameInput.isFocused;
            int caret = refocus ? _nameInput.stringPosition : -1;
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            _nameInput = null;
            switch (_tool)
            {
                case Tool.Build: BuildList(); break;
                default: DesignList(); break;
            }
            if (refocus && _nameInput != null) // KI-088: keep typing in the new field
            {
                _nameInput.onFocusSelectAll = false;
                _nameInput.Select();
                _nameInput.ActivateInputField();
                _refocusCaret = caret;
            }
        }

        void BuildList()
        {
            var r = _hall.State.RoomRules;
            _hint.text = $"Draw walls, or pick a ready-made room below (walls, door, floor and furniture in one go). Any space walls close off becomes a room. Then give it doors, a floor, furniture (SHOP) and a name plate. {(PointerInput.TouchMode ? "Tap" : "Click")} furniture in a room to move, turn or sell it.";
            Card($"<b>Build walls</b>  <color=#{Hex(Gold)}>${r.wallPricePerM}/m</color>\n" +
                 $"<size=18><color=#{Hex(Muted)}>Straight along the 1 m grid; {r.wallMetresPerDay:0.#} m a day. A closed space of {r.minRoomArea} m² or more is a room: its floor costs ${r.floorPricePerM2}/m². The hall's own walls count.</color></size>",
                 _mode == Mode.Draw, false, () => PickWallMode(Mode.Draw));
            Card($"<b>Take walls down</b>  <color=#{Hex(Positive)}>{r.refund * 100f:0}% back</color>\n" +
                 $"<size=18><color=#{Hex(Muted)}>Only your own walls. A room that opens up loses its name plate; furniture that no longer fits is sold, doors and windows in the wall go{(PointerInput.TouchMode ? "" : " (E switches)")}.</color></size>",
                 _mode == Mode.Erase, false, () => PickWallMode(Mode.Erase));
            TemplateCards(); // ROOM-008
        }

        /// <summary>A tappable card in the left list.</summary>
        Image Card(string text, bool picked, bool locked, System.Action onClick)
        {
            var bg = Skin(Img("Card", _content, picked ? PickedBg : CardBg), "card"); // UI-003
            if (onClick != null)
            {
                var button = bg.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                button.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); onClick(); });
            }
            bg.gameObject.AddComponent<CanvasGroup>().alpha = locked ? 0.55f : 1f;
            var cl = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            cl.padding = new RectOffset(14, 14, 10, 12);
            cl.childControlWidth = cl.childControlHeight = true;
            cl.childForceExpandWidth = true; cl.childForceExpandHeight = false;
            var t = Txt("Text", bg.transform, 22, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            t.lineSpacing = 2f;
            t.text = text;
            return bg;
        }

        void UpdateButtons()
        {
            bool build = _tool == Tool.Build;
            bool editing = build && _mode != Mode.Browse;
            bool ok = editing && _hasRun && _runA != _runB && Evaluate(out _);
            bool confirm = editing && _hasRun && _runA != _runB && !_dragging;
            string label = _mode == Mode.Erase ? "Take down" : "Build";
            if (build && _mode == Mode.Template)
            {
                var tp = TemplatePlanNow();
                ok = tp != null && tp.Ok;
                confirm = _tplHas && !_dragging;
            }
            if (!build) { confirm = DesignConfirm(out ok, out label); }
            SetActive(_buildBtn, confirm);
            if (_buildBtn.activeSelf)
            {
                _buildImage.color = ok ? BuildGreen : ButtonDark;
                if (_buildLabel.text != label) _buildLabel.text = label;
            }
            SetActive(_cancelBtn, editing || _selected != null || DesignPending);
            bool sel = build && _mode == Mode.Browse && _selected != null;
            SetActive(_moveBtn, _tool == Tool.Furniture && _selItem != null && !_movingItem);
            SetActive(_demolishBtn, sel);
            SetActive(_rotateBtn, _tool == Tool.Furniture && (_pick != null || _selItem != null) || build && _mode == Mode.Template);
            SetActive(_sellBtn, _tool == Tool.Furniture && _selItem != null && !_movingItem);
            bool replace = _tool == Tool.Furniture && _selItem != null && !_movingItem; // MAINT-008: a new one in the same place
            SetActive(_replaceBtn, replace);
            if (replace)
            {
                var f = _hall.State;
                string text = $"{(f.WornOut(_selItem) ? "Worn out: replace" : "Replace")}\n−${f.ReplaceCost(_selItem):N0} · {_selItem.Condition:0}/{f.MaxConditionOf(_selItem):0}%";
                if (_replaceLabel.text != text) _replaceLabel.text = text;
            }
            SetActive(_removeBtn, (_tool == Tool.Doors || _tool == Tool.Windows) && _pickedOpening != null);
        }

        static void SetActive(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

        // ---------------------------------------------------------------- Build UI

        void BuildCanvas()
        {
            var canvas = CreateCanvas("RoomsCanvas", transform, 12);
            var root = SafeRoot(canvas);
            _canvasRoot = canvas.gameObject;

            // Left panel: the tool strip, a hint and a scrollable list for the tool.
            var panel = Panel(Img("RoomTools", root, PanelBg));
            _list = panel.gameObject;
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(0, 1); prt.pivot = new Vector2(0, 0.5f);
            prt.offsetMin = new Vector2(16, 160); prt.offsetMax = new Vector2(16 + 520, -110);
            var v = _list.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(14, 14, 12, 14);
            v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var tabs = NewRect("Tools", prt);
            var grid = tabs.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(158, 56);
            grid.spacing = new Vector2(6, 6);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            tabs.gameObject.AddComponent<LayoutElement>().preferredHeight = 56 * 2 + 6;
            foreach (var (tool, label) in Tools)
            {
                var t = tool;
                var b = Btn($"Tool_{tool}", tabs, label, 20, ButtonDark, () => PickTool(t), out _);
                _tabs.Add((tool, b.GetComponent<Image>()));
            }

            _hint = Txt("Hint", prt, 20, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
            _hint.lineSpacing = 2f;

            var viewport = NewRect("Viewport", prt);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            _content = NewRect("Content", viewport);
            _content.anchorMin = new Vector2(0, 1); _content.anchorMax = new Vector2(1, 1); _content.pivot = new Vector2(0.5f, 1);
            _content.offsetMin = _content.offsetMax = Vector2.zero;
            var cv = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.spacing = 10;
            cv.childControlWidth = cv.childControlHeight = true;
            cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.viewport = viewport;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            // Action bar along the bottom, right of the list.
            var bar = Panel(Img("RoomsBar", root, PanelBg));
            _bar = bar.gameObject;
            var brt = bar.rectTransform;
            brt.anchorMin = new Vector2(0, 0); brt.anchorMax = new Vector2(1, 0); brt.pivot = new Vector2(0.5f, 0);
            brt.offsetMin = new Vector2(16 + 520 + 12, 24); brt.offsetMax = new Vector2(-24 - 220 - 12, 24 + 120);
            var h = _bar.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(20, 16, 10, 10);
            h.spacing = 12;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            _barText = Txt("Info", brt, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
            var le = _barText.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            le.preferredWidth = 300; // the rest of the bar; a long text must not squeeze the buttons
            le.preferredHeight = 100;
            _barText.lineSpacing = 5f;

            _moveBtn = BarButton(brt, "Move", "Move", ButtonBlue, StartMove, 146, out _);
            _rotateBtn = BarButton(brt, "Rotate", "Rotate", ButtonBlue, () => { if (_tool == Tool.Build && _mode == Mode.Template) TemplateRotate(); else Rotate(); }, 150, out _);
            _replaceBtn = BarButton(brt, "Replace", "Replace", ButtonDark, ReplaceItem, 200, out _replaceLabel, null); // MAINT-008
            _replaceLabel.fontSize = 18;
            _sellBtn = BarButton(brt, "Sell", "Sell", DemolishRed, SellItem, 130, out _, null);
            _removeBtn = BarButton(brt, "Remove", "Remove", DemolishRed, RemoveOpening, 160, out _, null);
            _demolishBtn = BarButton(brt, "Demolish", "Demolish", DemolishRed, Demolish, 172, out _, null);
            var build = Btn("Build", brt, "Build", 24, BuildGreen, Confirm, out _buildLabel, null);
            Size(build.gameObject, 170, 88);
            IconOn(build, _buildLabel, "confirm", 28);
            _buildBtn = build.gameObject;
            _buildImage = build.GetComponent<Image>();
            _cancelBtn = BarButton(brt, "Cancel", "Cancel", ButtonDark, Cancel, 150, out _, Sfx.UiBack);

            _outline = new RectOutline("RoomOutline");
            _selection = new RectOutline("RoomSelection");
            _plot = new RectOutline("RoomPlot");
        }

        static GameObject BarButton(Transform parent, string name, string label, Color color, System.Action onClick, float width, out TMP_Text text, Sfx? sound = Sfx.UiClick)
        {
            var b = Btn(name, parent, label, 22, color, onClick, out text, sound);
            string icon = ArcadeKit.BarIcon(name);
            if (icon != null) IconOn(b, text, icon, 28); // UI-018
            Size(b.gameObject, width, 88);
            return b.gameObject;
        }

        /// <summary>A frame of 4 thin bars around a plot rectangle, 5 cm above the floor; no colliders or shadows.</summary>
        sealed class RectOutline
        {
            readonly string _name;
            GameObject _root;
            readonly Renderer[] _bars = new Renderer[4];

            public RectOutline(string name) { _name = name; }

            public void Show(TrainingHallView hall, RoomsView rooms, GridRect r, Material mat, float bar = 0.16f) =>
                ShowAt(hall, rooms.CentreOf(r), r.w, r.h, mat, bar);

            /// <summary>Around a hall-local centre, <paramref name="w"/> × <paramref name="d"/> metres.</summary>
            public void ShowAt(TrainingHallView hall, Vector3 centreLocal, float w, float d, Material mat, float bar = 0.16f)
            {
                if (_root == null)
                {
                    _root = new GameObject(_name);
                    for (int i = 0; i < 4; i++)
                    {
                        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.Destroy(b.GetComponent<Collider>());
                        b.transform.SetParent(_root.transform, false);
                        _bars[i] = b.GetComponent<Renderer>();
                        _bars[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                if (!_root.activeSelf) _root.SetActive(true);
                _root.transform.SetPositionAndRotation(hall.transform.TransformPoint(centreLocal + Vector3.up * 0.06f), hall.transform.rotation);
                const float height = 0.1f;
                _bars[0].transform.localPosition = new Vector3(0, 0, d * 0.5f); _bars[0].transform.localScale = new Vector3(w + bar, height, bar);
                _bars[1].transform.localPosition = new Vector3(0, 0, -d * 0.5f); _bars[1].transform.localScale = new Vector3(w + bar, height, bar);
                _bars[2].transform.localPosition = new Vector3(w * 0.5f, 0, 0); _bars[2].transform.localScale = new Vector3(bar, height, d + bar);
                _bars[3].transform.localPosition = new Vector3(-w * 0.5f, 0, 0); _bars[3].transform.localScale = new Vector3(bar, height, d + bar);
                foreach (var b in _bars) if (b.sharedMaterial != mat) b.sharedMaterial = mat;
            }

            public void Hide() { if (_root != null && _root.activeSelf) _root.SetActive(false); }

            public void Destroy() { if (_root != null) Object.Destroy(_root); _root = null; }
        }
    }
}
