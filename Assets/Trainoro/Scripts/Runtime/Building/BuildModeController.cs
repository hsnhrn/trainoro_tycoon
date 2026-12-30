using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// Build mode: ghost preview of the item under the pointer, place / move / rotate / recolour / sell through
    /// <see cref="FacilityState"/>. Placed items: click to select, press and drag to move (release drops, red spot snaps
    /// back), R rotates the selection in place. Tables are coloured by the space they would get (green optimal, yellow medium,
    /// orange small, red too cramped = cannot be placed) and show that play zone; other items are green / red. Separators are placed
    /// as a line: press, drag along a row, release. Mouse + keyboard for now (left click/drag, R rotate,
    /// Esc / right click cancel, Del sells). Touch (phones): tap to select, drag an item to move it; when buying, the
    /// ghost starts at the screen centre, a finger on the floor moves it and the UI's ✓ button places it; one finger
    /// draws separator lines; two fingers always go to the camera.
    /// </summary>
    public class BuildModeController : MonoBehaviour
    {
        public enum Mode { Off, Idle, Placing, Moving, Fitting }

        [Tooltip("Transparent green: valid placement / optimal table space.")]
        public Material ghostValid;
        [Tooltip("Transparent yellow: table with medium space.")]
        public Material ghostMedium;
        [Tooltip("Transparent orange: table with small space.")]
        public Material ghostSmall;
        [Tooltip("Transparent red: invalid placement / too cramped.")]
        public Material ghostInvalid;
        [Tooltip("Faint zone plates per tier: optimal, medium, small (falls back to the ghost materials).")]
        public Material zoneOptimal, zoneMedium, zoneSmall;
        [Tooltip("Bright material for the selection frame and pointer.")]
        public Material selectionMaterial;

        public Mode CurrentMode { get; private set; } = Mode.Off;
        public bool IsActive => CurrentMode != Mode.Off;
        /// <summary>Item selected in Idle mode, or being moved.</summary>
        public PlacedItem Selected { get; private set; }
        /// <summary>Item type being placed (Placing) or moved (Moving).</summary>
        public EquipmentDefinition GhostDefinition { get; private set; }
        /// <summary>Why the current ghost position is invalid (null when valid or no ghost).</summary>
        public string InvalidReason { get; private set; }
        /// <summary>BUILD-004: court add-on bought in the shop, waiting for the player to tap a table (Mode.Fitting).</summary>
        public EquipmentDefinition FitDefinition { get; private set; }
        /// <summary>Colour used for new placements of colourable items.</summary>
        public int SelectedColor { get; private set; }
        /// <summary>Touch placing: the ghost stays put between touches and the UI's ✓ button places it.</summary>
        public bool TouchPlacing => CurrentMode == Mode.Placing && PointerInput.TouchMode && GhostDefinition != null
                                    && GhostDefinition.category != EquipmentCategory.Separator;
        /// <summary>True when the ghost is at a valid, affordable spot.</summary>
        public bool GhostValid => _hasCell && InvalidReason == null;
        /// <summary>True while a placed item is being dragged to a new spot.</summary>
        public bool IsDraggingItem => _dragMove;
        /// <summary>True while dragging out a separator line.</summary>
        public bool IsDraggingLine => _dragging;
        /// <summary>Segments in the current line preview (valid ones only are bought).</summary>
        public int LineValidCount { get; private set; }
        public int LineCount { get; private set; }
        /// <summary>Space tier the table ghost would get (None for non-tables or invalid spots).</summary>
        public SpaceTier GhostTier { get; private set; }
        /// <summary>Placed tables whose space would drop if the ghost were placed here.</summary>
        public int GhostDowngrades { get; private set; }

        public event Action StateChanged;
        /// <summary>Short player-facing messages (purchase done, refused, ...).</summary>
        public event Action<string> Notice;

        /// <summary>Something was bought and placed (item, line or add-on): the shop's bar then offers Done.</summary>
        public event Action Bought;

        /// <summary>KI-091: a press on nothing of the hall's: furniture in a room there? True when it was taken (BuildUI opens ROOMS).</summary>
        public Func<Ray, bool> RoomItemPressed;

        class Ghost
        {
            public GameObject root, plate, zone;
            public Renderer[] renderers;
            public int state = -1; // 0 invalid, 1..3 = SpaceTier (3 also = valid non-table)
        }

        ClubSimulation _sim;
        TrainingHallView _hall;
        public FacilityState Facility => _hall != null ? _hall.State : null;

        readonly List<Ghost> _ghosts = new List<Ghost>();
        readonly RaycastHit[] _hits = new RaycastHit[32];
        int _rotation;
        Vector2Int _cell;
        bool _hasCell;
        bool _dragging;                 // separator line drag
        bool _pressPending, _dragMove;  // Idle press on an item / that press turned into a drag-move
        Vector2 _pressPos;
        Vector2Int _grabOffset;
        PlacedItem _movingItem;         // item hidden while its ghost is shown (independent of Selected)
        bool _emptyPress;               // press on the floor in Idle: deselect on release if it didn't become a pan
        Vector2 _emptyPressPos;
        bool _ghostDrag;                // touch placing: finger is moving the ghost
        Vector2Int _lineStart;
        List<Vector2Int> _lineCells = new List<Vector2Int>();
        int _lineRotation;
        bool _fitPress;                 // Fitting: press on the world, fit on release unless it became a camera pan
        Vector2 _fitPressPos;

        /// <summary>
        /// DR-045: true while another placer owns the pointer (the SHOP placing a room item into a room). Build mode then
        /// hides its ghost and ignores presses; keys (Esc, R) still work.
        /// </summary>
        public System.Func<bool> PointerElsewhere;

        bool Elsewhere => PointerElsewhere != null && PointerElsewhere();

        public void Bind(ClubSimulation simulation, TrainingHallView hall)
        {
            _sim = simulation;
            _hall = hall;
        }

        /// <summary>LOC-001: build mode acts on the hall now shown (it leaves build mode first).</summary>
        public void OnHallShown(TrainingHallView view, FacilityState f)
        {
            if (IsActive) SetActive(false);
            _marker?.Hide();
            _hall = view;
        }

        // ---------------------------------------------------------------- Public API (UI)

        public void SetActive(bool on)
        {
            if (on == IsActive) return;
            if (!on) RestoreMovingItem();
            ClearGhosts();
            Selected = null;
            CurrentMode = on && Facility != null ? Mode.Idle : Mode.Off;
            if (_hall != null) _hall.SetZonesVisible(IsActive);
            StateChanged?.Invoke();
        }

        public void SetColor(int index)
        {
            SelectedColor = Mathf.Max(0, index);
            StateChanged?.Invoke();
        }

        /// <param name="colorIndex">Colour to buy in (−1 keeps the current choice).</param>
        public void BeginPlace(EquipmentDefinition def, int colorIndex = -1)
        {
            if (Facility == null || def == null) return;
            if (colorIndex >= 0) SelectedColor = colorIndex;
            if (!Facility.CanBuy(def, _sim.Ledger, out string reason, SelectedColor)) { Notice?.Invoke(reason); return; }
            RestoreMovingItem();
            ClearGhosts();
            Selected = null;
            GhostDefinition = def;
            _rotation = 0;
            CurrentMode = Mode.Placing;
            if (TouchPlacing) PlaceGhostAtScreenCentre();
            StateChanged?.Invoke();
        }

        /// <summary>
        /// BUILD-004: a court add-on picked in the shop. The player taps (clicks) tables to fit it; it stays armed while
        /// another table can take one and the money lasts.
        /// </summary>
        public void BeginFit(EquipmentDefinition addon)
        {
            if (Facility == null || addon == null || !addon.IsAddon) return;
            if (!Facility.CanFitAddonSomewhere(addon, _sim.Ledger, out string reason)) { Notice?.Invoke(reason); return; }
            RestoreMovingItem();
            ClearGhosts();
            Selected = null;
            FitDefinition = addon;
            CurrentMode = Mode.Fitting;
            StateChanged?.Invoke();
        }

        /// <summary>BUILD-010: the table under the pointer: on the hall floor, or in a room (<paramref name="room"/> set).</summary>
        PlacedItem PickTable(Ray ray, out Room room)
        {
            room = null;
            var hall = PickItem(ray);
            if (hall != null && hall.Definition.isTable) return hall;
            var inRoom = RoomsUI.ItemOnRay(_hall, ray, out var r);
            if (inRoom != null && inRoom.Definition.isTable) { room = r; return inRoom; }
            return null;
        }

        void FitOn(PlacedItem table, Room room)
        {
            var addon = FitDefinition;
            if (table == null || !table.Definition.isTable)
            {
                ClubAudio.Ui(Sfx.UiError);
                Notice?.Invoke($"Tap a table to fit the {addon.displayName.ToLowerInvariant()}");
                return;
            }
            if (!Facility.TryBuyAddon(table.Id, addon, _sim.Ledger, out string reason, room != null ? room.Id : 0))
            {
                ClubAudio.Ui(Sfx.UiError);
                Notice?.Invoke(reason);
                return;
            }
            ClubAudio.Ui(Sfx.UiPlace);
            ClubAudio.Ui(Sfx.UiCash);
            Notice?.Invoke($"{addon.displayName} fitted to the {table.Definition.displayName.ToLowerInvariant()} for ${addon.price:N0}: +{addon.trainingBonus * 100f:0}% training on this court");
            Bought?.Invoke();
            if (!Facility.CanFitAddonSomewhere(addon, _sim.Ledger, out _)) { ClearGhosts(); CurrentMode = Mode.Idle; }
            StateChanged?.Invoke();
        }

        /// <summary>Mouse: shows the add-on on the table under the pointer (green: can fit, red: can't).</summary>
        void UpdateFitGhost(Ray ray, bool overUi)
        {
            Room room = null;
            var table = overUi ? null : PickTable(ray, out room);
            EnsureFitGhost();
            var g = _ghosts[0];
            if (table == null) { ShowGhost(g, false); InvalidReason = null; return; }
            Vector3 at; Quaternion turn;
            if (room == null)
            {
                var view = _hall.GetItemView(table.Id);
                if (view == null) { ShowGhost(g, false); return; }
                at = view.transform.position; turn = view.transform.rotation;
            }
            else
            {
                // BUILD-010: a table in a room (merged into the room's meshes): its centre and turn from the room grid.
                var rooms = _hall.GetComponent<RoomsView>();
                if (rooms == null) { ShowGhost(g, false); return; }
                at = _hall.transform.TransformPoint(rooms.RoomItemCentre(room, table.X, table.Y, table.Definition.FootprintFor(table.Rotation)));
                turn = _hall.transform.rotation * Quaternion.Euler(0f, table.Rotation * 90f, 0f);
            }
            ShowGhost(g, true);
            g.plate.SetActive(false);
            var (pos, yaw) = TrainingHallView.AddonPose(table.Definition, FitDefinition.addonSlot);
            g.root.transform.SetPositionAndRotation(at + turn * pos, turn * Quaternion.Euler(0f, yaw, 0f));
            bool ok = Facility.CanBuyAddon(table.Id, FitDefinition, _sim.Ledger, out string reason, room != null ? room.Id : 0);
            InvalidReason = ok ? null : reason;
            SetGhostState(g, ok ? 3 : 0);
        }

        void EnsureFitGhost()
        {
            if (_ghosts.Count > 0) return;
            _ghosts.Add(CreateGhost(FitDefinition));
        }

        /// <summary>Touch: buys the item at the ghost's spot (the ✓ button).</summary>
        public void ConfirmPlacement()
        {
            if (CurrentMode == Mode.Placing && GhostDefinition != null && GhostDefinition.category != EquipmentCategory.Separator)
                ConfirmPlace();
        }

        void PlaceGhostAtScreenCentre()
        {
            var cam = Camera.main;
            if (cam == null || _hall == null) return;
            var ray = cam.ScreenPointToRay(new Vector2(Screen.width * 0.42f, Screen.height * 0.45f));
            if (!PointerCell(ray, out var point)) return;
            var c = _hall.WorldToCell(point, GhostDefinition.FootprintFor(_rotation));
            _cell = new Vector2Int(Mathf.Clamp(c.x, 0, _hall.gridSize.x - 1), Mathf.Clamp(c.y, 0, _hall.gridSize.y - 1));
            _hasCell = true;
            EnsureGhosts(1);
            EvaluateGhostAt(_ghosts[0], _cell);
        }

        public void BeginMoveSelected()
        {
            if (Selected == null) return;
            ClearGhosts();
            GhostDefinition = Selected.Definition;
            _rotation = Selected.Rotation;
            _movingItem = Selected;
            SetItemViewVisible(Selected.Id, false);
            CurrentMode = Mode.Moving;
            StateChanged?.Invoke();
        }

        public void RecolorSelected(int colorIndex)
        {
            if (Selected == null || Facility == null) return;
            if (Facility.TryRecolor(Selected.Id, colorIndex, _sim.Ledger, out int cost, out string reason))
                Notice?.Invoke($"{Selected.Definition.displayName} repainted {Selected.Definition.ColorName(Selected.ColorIndex).ToLowerInvariant()}" +
                               (cost > 0 ? $" for ${cost:N0}" : " (free)"));
            else if (reason != null && reason != "Already that colour") Notice?.Invoke(reason);
            StateChanged?.Invoke();
        }

        public void Rotate()
        {
            if (_dragging) return;
            if (CurrentMode == Mode.Idle && Selected != null) { RotateSelectedInPlace(); return; }
            if (GhostDefinition == null) return;
            _rotation = (_rotation + 1) % 4;
            _grabOffset = Vector2Int.zero; // the footprint changed: centre the ghost on the pointer again
            if (TouchPlacing && _ghosts.Count > 0 && _hasCell && !Elsewhere) EvaluateGhostAt(_ghosts[0], _cell); // ghost stays where it is
            else _hasCell = false;
        }

        /// <summary>Turns the selected item 90° around its centre (free); a notice if it doesn't fit.</summary>
        void RotateSelectedInPlace()
        {
            if (Facility == null || Selected == null) return;
            var item = Selected;
            var f = item.Definition.FootprintFor(item.Rotation);
            int rot = (item.Rotation + 1) % 4;
            int x = item.X + (f.x - f.y) / 2, y = item.Y + (f.y - f.x) / 2; // keep the centre (footprint swaps)
            if (!Facility.TryMove(item.Id, x, y, rot, out string reason)) Notice?.Invoke($"Can't rotate here: {reason}");
            StateChanged?.Invoke();
        }

        /// <summary>Line drag → cancel drag; Placing/Moving → Idle; Idle with selection → deselect; Idle → leave build mode.</summary>
        public void Cancel()
        {
            if (_dragging) { _dragging = false; return; }
            if (CurrentMode == Mode.Placing || CurrentMode == Mode.Moving || CurrentMode == Mode.Fitting)
            {
                RestoreMovingItem();
                ClearGhosts();
                CurrentMode = Mode.Idle;
                StateChanged?.Invoke();
            }
            else if (Selected != null) { Selected = null; StateChanged?.Invoke(); }
            else SetActive(false);
        }

        /// <summary>BUILD-004: takes an add-on off the selected table for its refund.</summary>
        public void SellAddonOfSelected(AddonSlot slot)
        {
            if (Selected == null || Facility == null) return;
            var addon = Selected.AddonIn(slot);
            if (addon != null && Facility.TrySellAddon(Selected.Id, slot, _sim.Ledger, out int refund))
                Notice?.Invoke($"Sold {addon.displayName.ToLowerInvariant()} for ${refund:N0}");
            StateChanged?.Invoke();
        }

        public void SellSelected()
        {
            if (Selected == null || Facility == null) return;
            string name = Selected.Definition.displayName;
            if (Facility.TrySell(Selected.Id, _sim.Ledger, out int refund))
                Notice?.Invoke($"Sold {name} for ${refund:N0}");
            Selected = null;
            StateChanged?.Invoke();
        }

        /// <summary>ECO-007: the best table the shop sells in the selected one's place, with its add-ons.</summary>
        public void SwapSelectedTable()
        {
            if (Selected == null || Facility == null) return;
            var better = Facility.BetterTableFor(Selected);
            int cost = Facility.SwapCost(Selected, better);
            if (Facility.TrySwapTable(Selected, _sim.Ledger, out var fresh, out string reason))
            {
                Selected = fresh;
                Notice?.Invoke($"New {better.displayName.ToLowerInvariant()} in place (−${cost:N0})");
            }
            else Notice?.Invoke(reason);
            StateChanged?.Invoke();
        }

        /// <summary>SYS-003: a new one of the selected item in its place (new condition, age 0).</summary>
        public void ReplaceSelected()
        {
            if (Selected == null || Facility == null) return;
            int cost = Facility.ReplaceCost(Selected);
            string name = Selected.Definition.displayName;
            Notice?.Invoke(Facility.TryReplace(Selected, _sim.Ledger, out string reason) ? $"New {name.ToLowerInvariant()} in place (−${cost:N0})" : reason);
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Frame update

        void Update()
        {
            if (!IsActive) return;
            if (Facility == null) { SetActive(false); return; }

            var kb = Keyboard.current;
            if (kb != null && !UIKit.IsTyping()) // KI-088: not while a name is being typed
            {
                if (kb.escapeKey.wasPressedThisFrame) { Cancel(); return; }
                if (kb.rKey.wasPressedThisFrame) Rotate();
                if (kb.deleteKey.wasPressedThisFrame && CurrentMode == Mode.Idle) SellSelected();
            }

            var ptr = PointerInput.Current;
            if (!ptr.active) return;
            var mouse = PointerInput.TouchMode ? null : Mouse.current;
            if (mouse != null && PointerInput.RightClicked && (CurrentMode == Mode.Placing || CurrentMode == Mode.Moving || CurrentMode == Mode.Fitting))
            {
                Cancel();
                return;
            }
            if (_pressPending && !ptr.isDown) _pressPending = false; // a plain click / tap: selection only
            if (_emptyPress && !ptr.isDown)
            {
                _emptyPress = false;
                if ((ptr.position - _emptyPressPos).magnitude <= PointerInput.DragThreshold && Selected != null)
                {
                    Selected = null; // tap on the floor (not a pan): deselect
                    StateChanged?.Invoke();
                }
            }
            if (ptr.touchCount >= 2 && !_dragMove && !_dragging) { _pressPending = false; _ghostDrag = false; return; } // camera gesture
            if (Elsewhere)
            {
                foreach (var g in _ghosts) ShowGhost(g, false);
                _hasCell = false; _ghostDrag = false; _pressPending = false; _emptyPress = false;
                InvalidReason = null; GhostTier = SpaceTier.None; GhostDowngrades = 0;
                return;
            }

            var cam = Camera.main;
            if (cam == null) return;
            bool overUi = PointerInput.IsOverUI(ptr.position);
            var ray = cam.ScreenPointToRay(ptr.position);

            bool lineTool = CurrentMode == Mode.Placing && GhostDefinition != null && GhostDefinition.category == EquipmentCategory.Separator;

            if (CurrentMode == Mode.Fitting)
            {
                if (!PointerInput.TouchMode) UpdateFitGhost(ray, overUi);
                if (ptr.pressedThisFrame && !overUi) { _fitPress = true; _fitPressPos = ptr.position; } // not claimed: the camera may pan
                else if (_fitPress && !ptr.isDown)
                {
                    _fitPress = false;
                    if ((ptr.position - _fitPressPos).magnitude <= PointerInput.DragThreshold) { var t = PickTable(ray, out var room); FitOn(t, room); }
                }
                return;
            }

            if (lineTool && _dragging)
            {
                PointerInput.ClaimWorldPointer();
                UpdateLine(ray);
                if (!ptr.isDown) ConfirmLine();
                return;
            }
            if (_dragMove)
            {
                PointerInput.ClaimWorldPointer();
                UpdateSingleGhost(ray, false);
                if (!ptr.isDown) ConfirmDragMove();
                return;
            }
            if (_pressPending)
            {
                PointerInput.ClaimWorldPointer();
                if ((ptr.position - _pressPos).magnitude > PointerInput.DragThreshold) BeginDrag();
                return;
            }
            if (_ghostDrag)
            {
                PointerInput.ClaimWorldPointer();
                if (PointerCell(ray, out var gp)) _cell = _hall.WorldToCell(gp, GhostDefinition.FootprintFor(_rotation));
                _hasCell = true;
                EvaluateGhostAt(_ghosts[0], _cell);
                if (!ptr.isDown) _ghostDrag = false;
                return;
            }

            if (GhostDefinition != null)
            {
                if (TouchPlacing) { EnsureGhosts(1); if (_hasCell) EvaluateGhostAt(_ghosts[0], _cell); }
                else if (!PointerInput.TouchMode) UpdateSingleGhost(ray, overUi);
            }

            if (!ptr.pressedThisFrame || overUi) return;
            switch (CurrentMode)
            {
                case Mode.Placing:
                    if (lineTool) { PointerInput.ClaimWorldPointer(); StartLine(ray); }
                    else if (TouchPlacing)
                    {
                        // Finger on the floor: the ghost jumps under it and follows until the finger lifts.
                        PointerInput.ClaimWorldPointer();
                        _ghostDrag = true;
                        if (PointerCell(ray, out var p0)) _cell = _hall.WorldToCell(p0, GhostDefinition.FootprintFor(_rotation));
                        _hasCell = true;
                        EvaluateGhostAt(_ghosts[0], _cell);
                    }
                    else ConfirmPlace();
                    break;
                case Mode.Moving: ConfirmMove(); break;
                case Mode.Idle: PressInIdle(ray, ptr.position); break;
            }
        }

        bool PointerCell(Ray ray, out Vector3 point)
        {
            point = default;
            if (!_hall.FloorPlane.Raycast(ray, out float dist)) return false;
            point = ray.GetPoint(dist);
            return true;
        }

        void UpdateSingleGhost(Ray ray, bool overUi)
        {
            EnsureGhosts(1);
            var g = _ghosts[0];
            Vector3 point = default;
            bool show = !overUi && PointerCell(ray, out point);
            ShowGhost(g, show);
            if (!show) { _hasCell = false; InvalidReason = null; GhostTier = SpaceTier.None; GhostDowngrades = 0; return; }

            var footprint = GhostDefinition.FootprintFor(_rotation);
            _cell = _hall.WorldToCell(point, footprint) + (_dragMove ? _grabOffset : Vector2Int.zero);
            _hasCell = true;
            // Re-evaluated every frame (money and layout can change under a still pointer); a few hundred rect tests.
            EvaluateGhostAt(g, _cell);
        }

        /// <summary>Validity, space tier, neighbour downgrades, position and colour of a single ghost at a cell.</summary>
        void EvaluateGhostAt(Ghost g, Vector2Int cell)
        {
            ShowGhost(g, true);
            _cell = cell;
            InvalidReason = CheckGhost(_cell, _rotation);
            int ignore = CurrentMode == Mode.Moving && _movingItem != null ? _movingItem.Id : 0;
            GhostTier = InvalidReason == null && GhostDefinition.HasPlayZone
                ? Facility.Layout.SpaceTierAt(GhostDefinition, _cell.x, _cell.y, _rotation, ignore) : SpaceTier.None;
            GhostDowngrades = InvalidReason == null ? Facility.Layout.PreviewDowngrades(GhostDefinition, _cell.x, _cell.y, _rotation, ignore) : 0;
            PositionGhost(g, _cell, _rotation, GhostTier);
            SetGhostState(g, InvalidReason != null ? 0 : GhostDefinition.HasPlayZone ? (int)GhostTier : 3);
        }

        string CheckGhost(Vector2Int cell, int rotation)
        {
            int ignore = CurrentMode == Mode.Moving && _movingItem != null ? _movingItem.Id : 0;
            var error = Facility.Layout.Check(GhostDefinition, cell.x, cell.y, rotation, ignore);
            if (error != PlacementError.None) return HallLayout.Describe(error);
            if (CurrentMode == Mode.Placing && !Facility.CanBuy(GhostDefinition, _sim.Ledger, out string reason, SelectedColor)) return reason;
            return null;
        }

        void ConfirmPlace()
        {
            if (!_hasCell) return;
            var def = GhostDefinition;
            if (!Facility.TryBuy(def, _cell.x, _cell.y, _rotation, _sim.Ledger, out _, out string reason, SelectedColor))
            {
                ClubAudio.Ui(Sfx.UiError);
                Notice?.Invoke(reason);
                return;
            }
            ClubAudio.Ui(Sfx.UiPlace);
            ClubAudio.Ui(Sfx.UiCash);
            Notice?.Invoke($"Bought {def.displayName} for ${def.PriceFor(SelectedColor):N0}");
            Bought?.Invoke();
            // Keep placing the same item while the player can buy more; otherwise back to idle.
            if (!Facility.CanBuy(def, _sim.Ledger, out _, SelectedColor))
            {
                ClearGhosts();
                CurrentMode = Mode.Idle;
            }
            StateChanged?.Invoke();
        }

        void ConfirmMove()
        {
            if (!_hasCell || _movingItem == null) return;
            if (!Facility.TryMove(_movingItem.Id, _cell.x, _cell.y, _rotation, out string reason))
            {
                ClubAudio.Ui(Sfx.UiError);
                Notice?.Invoke(reason);
                return;
            }
            ClubAudio.Ui(Sfx.UiPlace);
            RestoreMovingItem();
            ClearGhosts();
            CurrentMode = Mode.Idle;
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Drag to move

        /// <summary>Idle press: select the item under the pointer (or deselect) and arm a possible drag.</summary>
        void PressInIdle(Ray ray, Vector2 screenPos)
        {
            var hit = PickItem(ray);
            if (hit == null && RoomItemPressed != null && RoomItemPressed(ray)) { PointerInput.ClaimWorldPointer(); return; } // KI-091
            if (hit == null)
            {
                // Floor: deselect on release unless the finger/mouse panned the camera meanwhile.
                _emptyPress = true;
                _emptyPressPos = screenPos;
                return;
            }
            PointerInput.ClaimWorldPointer();
            if (hit != Selected)
            {
                Selected = hit;
                StateChanged?.Invoke();
            }
            _pressPending = true;
            _pressPos = screenPos;
            // Keep the grab point under the pointer so the item doesn't jump when the drag starts.
            _grabOffset = PointerCell(ray, out var point)
                ? new Vector2Int(hit.X, hit.Y) - _hall.WorldToCell(point, hit.Definition.FootprintFor(hit.Rotation))
                : Vector2Int.zero;
        }

        void BeginDrag()
        {
            _pressPending = false;
            if (Selected == null) return;
            var offset = _grabOffset;
            BeginMoveSelected(); // hides the item, shows the ghost, Mode.Moving (clears drag state)
            _grabOffset = offset;
            _dragMove = true;
        }

        /// <summary>Release after a drag: move there if valid, otherwise the item stays where it was.</summary>
        void ConfirmDragMove()
        {
            _dragMove = false;
            var item = _movingItem;
            if (item == null) { ClearGhosts(); CurrentMode = Mode.Idle; StateChanged?.Invoke(); return; }
            string reason = null;
            bool moved = _hasCell && Facility.TryMove(item.Id, _cell.x, _cell.y, _rotation, out reason);
            if (!moved) Notice?.Invoke($"{item.Definition.displayName} not moved: {reason ?? "drop it inside the hall"}");
            Selected = item;
            RestoreMovingItem();
            ClearGhosts();
            CurrentMode = Mode.Idle;
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Separator line

        void StartLine(Ray ray)
        {
            if (!PointerCell(ray, out var point)) return;
            _lineStart = _hall.WorldToCellExact(point);
            _dragging = true;
            UpdateLine(ray);
        }

        void UpdateLine(Ray ray)
        {
            var end = PointerCell(ray, out var point) ? _hall.WorldToCellExact(point) : _lineStart;
            _lineCells = BarrierLine.Segments(_lineStart, end, GhostDefinition.footprint, out _lineRotation);
            EnsureGhosts(_lineCells.Count);

            int valid = 0;
            int affordable = _sim.Ledger.Money / Mathf.Max(1, GhostDefinition.price);
            for (int i = 0; i < _ghosts.Count; i++)
            {
                var g = _ghosts[i];
                bool used = i < _lineCells.Count;
                ShowGhost(g, used);
                if (!used) continue;
                PositionGhost(g, _lineCells[i], _lineRotation, SpaceTier.None);
                bool ok = Facility.Layout.Check(GhostDefinition, _lineCells[i].x, _lineCells[i].y, _lineRotation) == PlacementError.None
                          && valid < affordable;
                if (ok) valid++;
                SetGhostState(g, ok ? 3 : 0);
            }
            LineCount = _lineCells.Count;
            LineValidCount = valid;
            GhostTier = SpaceTier.None;
            GhostDowngrades = 0;
            InvalidReason = valid > 0 ? null : affordable <= 0 ? "Not enough money" : "No free spot along that line"; // KI-097: say which
        }

        void ConfirmLine()
        {
            _dragging = false;
            var def = GhostDefinition;
            if (Facility.TryBuyLine(def, _lineCells, _lineRotation, _sim.Ledger, out int bought, out int skipped, out string reason, SelectedColor))
            {
                string extra = skipped > 0 ? $" ({skipped} blocked)" : reason != null ? $" ({reason.ToLowerInvariant()})" : "";
                Notice?.Invoke($"Placed {bought} {def.displayName.ToLowerInvariant()}{(bought == 1 ? "" : "s")} for ${bought * def.price:N0}{extra}");
                if (bought > 0) Bought?.Invoke();
            }
            else Notice?.Invoke(reason);
            ClearGhosts(keepDefinition: true);
            if (!Facility.CanBuy(def, _sim.Ledger, out _))
            {
                ClearGhosts();
                CurrentMode = Mode.Idle;
            }
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Selection

        PlacedItem PickItem(Ray ray)
        {
            // The see-through hall shell (walls, window frames) sits between the camera and the floor,
            // so take the nearest hit that belongs to a placed item instead of the first hit.
            PlacedItem hit = null;
            int count = Physics.RaycastNonAlloc(ray, _hits, 500f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].distance >= best) continue;
                var view = _hits[i].collider.GetComponentInParent<PlacedItemView>();
                if (view == null || view.Hall != _hall) continue;
                var item = Facility.Layout.Find(view.ItemId);
                if (item == null) continue;
                best = _hits[i].distance;
                hit = item;
            }
            return hit;
        }

        // ---------------------------------------------------------------- Ghosts

        void EnsureGhosts(int count)
        {
            while (_ghosts.Count < count) _ghosts.Add(CreateGhost(GhostDefinition));
        }

        Ghost CreateGhost(EquipmentDefinition def)
        {
            var g = new Ghost();
            if (def.prefab != null)
            {
                g.root = Instantiate(def.prefab);
                foreach (var c in g.root.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var o in g.root.GetComponentsInChildren<NavMeshObstacle>(true)) Destroy(o);
                foreach (var v in g.root.GetComponentsInChildren<PlacedItemView>(true)) Destroy(v);
            }
            else g.root = new GameObject();
            g.root.name = "BuildGhost";
            g.renderers = g.root.GetComponentsInChildren<Renderer>(true);
            foreach (var r in g.renderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            g.plate = Plate("BuildFootprint", ghostValid);
            if (def.HasPlayZone) g.zone = Plate("BuildPlayZone", ZoneMaterial(SpaceTier.Optimal));
            SetGhostState(g, 3);
            return g;
        }

        static GameObject Plate(string name, Material mat)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            Destroy(p.GetComponent<Collider>());
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }

        void PositionGhost(Ghost g, Vector2Int cell, int rotation, SpaceTier tier)
        {
            var def = GhostDefinition;
            var footprint = def.FootprintFor(rotation);
            var up = _hall.transform.up;
            g.root.transform.SetPositionAndRotation(_hall.CellToWorld(cell.x, cell.y, footprint), _hall.RotationToWorld(rotation));
            g.plate.transform.SetPositionAndRotation(_hall.CellToWorld(cell.x, cell.y, footprint) + up * 0.035f, _hall.transform.rotation);
            g.plate.transform.localScale = new Vector3(footprint.x * HallLayout.CellSize, 0.01f, footprint.y * HallLayout.CellSize);
            if (g.zone != null)
            {
                // Show the zone the table would get; when too cramped, the minimum it needs.
                var z = def.ZoneAt(cell.x, cell.y, rotation, tier == SpaceTier.None ? SpaceTier.Small : tier);
                g.zone.transform.SetPositionAndRotation(_hall.RectToWorld(z) + up * 0.025f, _hall.transform.rotation);
                g.zone.transform.localScale = new Vector3(z.w * HallLayout.CellSize, 0.006f, z.h * HallLayout.CellSize);
            }
        }

        static void ShowGhost(Ghost g, bool show)
        {
            g.root.SetActive(show);
            g.plate.SetActive(show);
            if (g.zone != null) g.zone.SetActive(show);
        }

        /// <summary>Ghost material for a state: 0 red, 1 orange (small), 2 yellow (medium), 3 green.</summary>
        public Material GhostMaterial(int state)
        {
            switch (state)
            {
                case 1: return ghostSmall != null ? ghostSmall : ghostValid;
                case 2: return ghostMedium != null ? ghostMedium : ghostValid;
                case 3: return ghostValid;
                default: return ghostInvalid;
            }
        }

        /// <summary>Faint zone plate material for a tier (None = red).</summary>
        public Material ZoneMaterial(SpaceTier tier)
        {
            switch (tier)
            {
                case SpaceTier.Optimal: return zoneOptimal != null ? zoneOptimal : ghostValid;
                case SpaceTier.Medium: return zoneMedium != null ? zoneMedium : GhostMaterial(2);
                case SpaceTier.Small: return zoneSmall != null ? zoneSmall : GhostMaterial(1);
                default: return ghostInvalid;
            }
        }

        void SetGhostState(Ghost g, int state)
        {
            if (g.state == state) return;
            g.state = state;
            var mat = GhostMaterial(state);
            if (mat == null) return;
            foreach (var r in g.renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            g.plate.GetComponent<Renderer>().sharedMaterial = mat;
            if (g.zone != null) g.zone.GetComponent<Renderer>().sharedMaterial = ZoneMaterial(state == 0 ? SpaceTier.None : (SpaceTier)state);
        }

        void ClearGhosts(bool keepDefinition = false)
        {
            foreach (var g in _ghosts)
            {
                if (g.root != null) Destroy(g.root);
                if (g.plate != null) Destroy(g.plate);
                if (g.zone != null) Destroy(g.zone);
            }
            _ghosts.Clear();
            _fitPress = false;
            if (!keepDefinition) FitDefinition = null;
            _dragging = false;
            _dragMove = _pressPending = _ghostDrag = false;
            _lineCells = new List<Vector2Int>();
            LineCount = LineValidCount = 0;
            InvalidReason = null;
            GhostTier = SpaceTier.None;
            GhostDowngrades = 0;
            _hasCell = false;
            if (!keepDefinition) GhostDefinition = null;
        }

        /// <summary>Shows the item hidden for a move again (no-op if none).</summary>
        /// <summary>KI-084: undo / redo changed the hall's items: stop a move, drop a selection that is gone.</summary>
        public void AfterLayoutRestored()
        {
            _dragging = _pressPending = _dragMove = false;
            if (CurrentMode == Mode.Moving) { RestoreMovingItem(); ClearGhosts(); CurrentMode = Mode.Idle; }
            if (Selected != null && (Facility == null || Facility.Layout.Find(Selected.Id) != Selected)) Selected = null;
            StateChanged?.Invoke();
        }

        void RestoreMovingItem()
        {
            if (_movingItem != null) SetItemViewVisible(_movingItem.Id, true);
            _movingItem = null;
        }

        void SetItemViewVisible(int itemId, bool visible)
        {
            var go = _hall.GetItemView(itemId);
            if (go != null) go.SetActive(visible);
            SeparatorJoints.For(_hall).MarkDirty(); // BUILD-008: no joint posts around a separator being dragged
            FloorItemMesh.For(_hall).MarkDirty();
        }

        // ---------------------------------------------------------------- Selection marker

        FootprintMarker _marker;

        /// <summary>Glowing frame around the selected item's footprint + a bobbing pointer above it (Idle only).</summary>
        void LateUpdate()
        {
            bool show = IsActive && CurrentMode == Mode.Idle && Selected != null && _hall != null && Facility != null
                        && Facility.Layout.Find(Selected.Id) != null;
            if (!show) { _marker?.Hide(); return; }
            if (_marker == null) _marker = new FootprintMarker(selectionMaterial != null ? selectionMaterial : ghostValid);
            _marker.Show(_hall, Selected.Rect);
        }

        void OnDestroy()
        {
            _marker?.Destroy();
        }

        void OnDisable()
        {
            if (_hall != null) RestoreMovingItem();
            ClearGhosts();
        }
    }
}
