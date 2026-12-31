using System.Collections.Generic;
using System.Linq;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// Build mode UI, touch-friendly, as two separate jobs:
    /// • SHOP (top-right): shop window with tabs Tables / Separators / Furniture and picture cards (icon, name, price,
    ///   stats, lock reason) plus table colours. Picking a card starts placing (Rotate / Place / Cancel); cancelling or
    ///   running out of money returns to normal play.
    /// • EDIT HALL (bottom-right): select, drag to move, rotate, sell or repaint what is already in the hall; DONE leaves.
    /// • Action bar (bottom-centre): what is happening + the buttons for it.
    /// Runtime-built prototype UI (UI-003 replaces it with prefabs).
    /// </summary>
    public class BuildUI : MonoBehaviour
    {
        /// <summary>BUILD-010: one card per item, or per family of looks (Separator / Court barrier…), with its colours.</summary>
        class Card
        {
            public List<EquipmentDefinition> looks = new List<EquipmentDefinition>();
            public ShopCatalog.Family family;
            public int look;
            public int colour;              // chosen colour (ignored for items without colours)
            public EquipmentDefinition def => looks[Mathf.Clamp(look, 0, looks.Count - 1)];
            public int colorIndex => def.IsColorable ? Mathf.Clamp(colour, 0, def.colorOptions.Count - 1) : -1;
            public GameObject go, lookButton;
            public CanvasGroup group;
            public Image icon;
            public TMP_Text name, lookLabel, price, stats, lockText;
            public GameObject padlock, badge; // SHOP-001
            /// <summary>The first look opens the card.</summary>
            public int Step { get { int s = int.MaxValue; foreach (var d in looks) s = Mathf.Min(s, d.unlockStep); return s; } }
            public readonly List<Image> swatches = new List<Image>();
        }

        /// <summary>BUILD-010: the shop's tabs are what an item is (<see cref="ShopCatalog.Groups"/>); every item goes anywhere.</summary>
        static (ShopGroup cat, string title)[] Tabs => ShopCatalog.Groups;

        static readonly Color PlaceGreen = new Color(0.18f, 0.62f, 0.3f);
        static readonly Color SellRed = new Color(0.7f, 0.2f, 0.18f);

        ClubSimulation _sim;
        BuildModeController _build;
        EquipmentCatalog _catalog;
        TrainingHallView _hall;
        TrainingHallUI _hallUi;
        FacilityState _watched;

        enum Session { None, Shop, Edit, Rooms }

        GameObject _shop, _bar, _shopButton, _editButton, _doneButton, _roomsButton;
        TMP_Text _roomsLabel;
        RoomsUI _roomsUi;
        Session _session;
        bool _refreshing;
        GameObject _rotateBtn, _placeBtn, _cancelBtn, _doneLineBtn, _sellBtn, _replaceBtn, _swapBtn, _barSwatchRow;
        TMP_Text _replaceLabel;
        Image _placeImage;
        TMP_Text _barText, _swapLabel, _sellLabel, _cancelLabel;
        Image _cancelImage;
        /// <summary>Something was bought with the current shop pick: the bar's Cancel becomes Done (user request 2026-12-10).</summary>
        bool _boughtThisPick;
        /// <summary>KI-084: undo / redo of what is built while editing (shop, EDIT HALL, ROOMS), until DONE.</summary>
        readonly EditHistory _history = new EditHistory();
        Button _undoButton, _redoButton;
        int _undoKey = -1;
        readonly List<Card> _cards = new List<Card>();
        /// <summary>ROOM-008: SHOP → Ready-made rooms (a tab after the equipment ones): one card per ready-made room.</summary>
        readonly List<(RoomTemplate t, GameObject go, CanvasGroup group, TMP_Text price, TMP_Text stats, TMP_Text lockText, Image icon, GameObject padlock, GameObject badge)> _tplCards =
            new List<(RoomTemplate, GameObject, CanvasGroup, TMP_Text, TMP_Text, TMP_Text, Image, GameObject, GameObject)>();
        // SHOP-001: "Step 2 of 9…" in the header, a dot on tabs with new things, and what is shown as NEW right now.
        TMP_Text _stepText;
        readonly List<GameObject> _tabDots = new List<GameObject>();
        GameObject _readyDot;
        readonly HashSet<string> _newShown = new HashSet<string>();
        int _stepTextFor = -1;
        ScrollRect _cardScroll;
        bool _readyTab;
        Image _readyTabImage;
        /// <summary>BUILD-004: one button per court add-on (shown for a selected table): buy it, or sell it when fitted.</summary>
        readonly List<(EquipmentDefinition def, GameObject go, Image img, TMP_Text label)> _addonButtons = new List<(EquipmentDefinition, GameObject, Image, TMP_Text)>();
        readonly List<Image> _tabImages = new List<Image>();
        readonly List<Image> _barSwatches = new List<Image>();
        List<Material> _palette = new List<Material>();
        ShopGroup _tab = ShopGroup.Tables;
        bool _shopOpen;
        string _lastBarText;
        /// <summary>DR-045: where the shop was opened from (EDIT HALL or its ROOMS, with the room), to go back after buying.</summary>
        Session _returnTo;
        int _returnRoom;
        /// <summary>The room the shop was opened for: its Room furniture comes first and a picked item starts there.</summary>
        int _forRoom;

        /// <summary>The shop is placing a room item (through the rooms editor; on the hall floor build mode places it).</summary>
        bool RoomShop => _session == Session.Shop && _roomsUi != null && _roomsUi.ShopPlacing;

        public bool ShopOpen => _shopOpen;
        /// <summary>UI-015: what is being placed may stand where it is.</summary>
        public bool PlaceReady => _build != null && (_build.GhostValid || (_roomsUi != null && _roomsUi.ShopSpotValid));
        public bool Editing => _session == Session.Edit || _session == Session.Rooms;

        public void Bind(ClubSimulation simulation, BuildModeController build, EquipmentCatalog catalog,
                         TrainingHallView hall, TrainingHallUI hallUi)
        {
            _sim = simulation;
            _build = build;
            _catalog = catalog;
            _hall = hall;
            _hallUi = hallUi;
        }

        void Start()
        {
            if (_sim == null || _build == null || _catalog == null || _hall == null || _hall.State == null)
            {
                Debug.LogError("[Trainoro] BuildUI was not bound; add a GameBootstrap with catalog + build controller.", this);
                enabled = false;
                return;
            }
            foreach (var d in _catalog.items)
                if (d != null && d.IsColorable) { _palette = d.colorOptions; break; }

            EnsureEventSystem();
            BuildCanvas();
            _roomsUi = gameObject.AddComponent<RoomsUI>();
            _roomsUi.Bind(_sim, _hallUi, _build);
            _roomsUi.OnHallShown(_hall);
            _roomsUi.ShopRequested += room => OpenShopFor(room);
            _roomsUi.ShopItemBought += OnBought;
            _build.Bought += OnBought;
            _build.RoomItemPressed = OpenRoomsOnItem; // KI-091
            _build.PointerElsewhere = () => _roomsUi != null && _roomsUi.ShopOwnsPointer();

            _build.StateChanged += Refresh;
            _build.Notice += OnNotice;
            _sim.Ledger.MoneyChanged += OnMoneyChanged;
            _sim.Restored += Refresh;
            _watched = _hall.State;
            _watched.Changed += Refresh;
            Refresh();
        }

        /// <summary>LOC-001: SHOP and EDIT HALL act on the hall now shown.</summary>
        public void OnHallShown(TrainingHallView view, FacilityState f)
        {
            _hall = view;
            if (_session == Session.Rooms) _session = Session.None;
            if (_roomsUi != null) _roomsUi.OnHallShown(view);
            if (_watched != null) _watched.Changed -= Refresh;
            _watched = f;
            if (_watched != null) _watched.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (_build != null) { _build.StateChanged -= Refresh; _build.Notice -= OnNotice; _build.Bought -= OnBought; }
            if (_roomsUi != null) _roomsUi.ShopItemBought -= OnBought;
            _history.End();
            if (_sim != null) { _sim.Ledger.MoneyChanged -= OnMoneyChanged; _sim.Restored -= Refresh; }
            if (_watched != null) _watched.Changed -= Refresh;
        }

        bool _hiddenForGame;

        void Update()
        {
            if (_bar == null) return;
            var life = ClubLifeDirector.Instance;
            bool game = (life != null && life.ManagerPlaying) || GameBootstrap.Visiting;
            if (game != _hiddenForGame) { _hiddenForGame = game; Refresh(); }
            var kb = Keyboard.current;
            if (_history.Facility != null)
            {
                if (kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && !Typing())
                {
                    if (kb.zKey.wasPressedThisFrame) Step(kb.shiftKey.isPressed);
                    else if (kb.yKey.wasPressedThisFrame) Step(true);
                }
                UpdateUndoButtons();
            }
            if (_shopOpen && kb != null && kb.escapeKey.wasPressedThisFrame) { SetShopOpen(false); return; }
            if (!_build.IsActive || _shopOpen) return;
            string text = BarText();
            if (text != _lastBarText) { _lastBarText = text; _barText.text = text; }
            UpdateBarButtons();
        }

        void OnBought()
        {
            if (_session != Session.Shop) return;
            _boughtThisPick = true;
            if (_roomsUi != null) _roomsUi.ShopBought = true;
            Refresh();
        }

        // ---------------------------------------------------------------- Undo / redo (KI-084)

        static bool Typing()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            return go != null && go.GetComponent<TMP_InputField>() != null;
        }

        /// <summary>History runs while a build session (shop, EDIT HALL, ROOMS) is open on the shown hall; DONE drops it.</summary>
        void SyncHistory()
        {
            var f = _hall != null ? _hall.State : null;
            if (_session == Session.None || f == null) { if (_history.Facility != null) _history.End(); }
            else if (_history.Facility != f) _history.Begin(f, _sim.Ledger, id => _catalog.Find(id));
            UpdateUndoButtons();
        }

        void UpdateUndoButtons()
        {
            bool on = _history.Facility != null && !_shopOpen;
            bool canUndo = on && _history.CanUndo, canRedo = on && _history.CanRedo;
            bool show = canUndo || canRedo;
            int key = !show ? 0 : 1 + (canUndo ? 2 : 0) + (canRedo ? 4 : 0);
            if (key == _undoKey) return;
            _undoKey = key;
            SetActive(_undoButton.gameObject, show);
            SetActive(_redoButton.gameObject, show);
            _undoButton.interactable = canUndo;
            _redoButton.interactable = canRedo;
            _undoButton.GetComponent<Image>().color = canUndo ? ButtonBlue : ButtonDark;
            _redoButton.GetComponent<Image>().color = canRedo ? ButtonBlue : ButtonDark;
        }

        /// <summary>Undo (or redo) the last build step: layout back, money back (a purchase is refunded in full).</summary>
        void Step(bool redo)
        {
            if (_history.Facility == null) return;
            bool ok = redo ? _history.Redo(out int money, out string why) : _history.Undo(out money, out why);
            if (!ok) { OnNotice(why); return; }
            _build.AfterLayoutRestored();
            if (_roomsUi != null) _roomsUi.AfterLayoutRestored();
            string m = money > 0 ? $": ${money:N0} back" : money < 0 ? $": −${-money:N0}" : "";
            OnNotice((redo ? "Redone" : "Undone") + m);
            _undoKey = -1;
            Refresh();
        }

        void OnMoneyChanged(int balance, int delta, string reason) { if (_shopOpen) RefreshCards(); }

        void OnNotice(string message)
        {
            if (_hallUi != null) _hallUi.Toast(message);
        }

        // ---------------------------------------------------------------- Actions

        /// <summary>Opens the shop (leaves edit mode / cancels placing) or closes it.</summary>
        public void SetShopOpen(bool open)
        {
            if (open && TrainingHallUI.BlockedByYourGame()) return;
            if (open)
            {
                if (_session != Session.Shop)
                {
                    // Opened from EDIT HALL (or its ROOMS): go back there after buying.
                    _returnTo = _session == Session.Edit || _session == Session.Rooms ? _session : Session.None;
                    _returnRoom = _session == Session.Rooms && _roomsUi != null ? _roomsUi.SelectedRoomId : 0;
                    _forRoom = _returnRoom;
                }
                LeaveRooms();
                _refreshing = true; // the restart below raises StateChanged; don't let Refresh end the session meanwhile
                if (_build.IsActive) _build.SetActive(false); // drop any selection, placing or move
                _build.SetActive(true);
                _refreshing = false;
                _session = Session.Shop;
            }
            _shopOpen = open;
            if (!open) SeenNew();
            Refresh();
        }

        /// <summary>SHOP-001: the shop on the first tab with something new.</summary>
        public void OpenShopNew()
        {
            SetShopOpen(true);
            if (!_shopOpen) return;
            foreach (var g in Tabs)
                foreach (var c in _cards) if (ShopCatalog.GroupOf(c.looks[0]) == g.cat && IsNew(c)) { SelectTab(g.cat); return; }
            foreach (var c in _tplCards) if (IsNew(c.t)) { SelectReadyTab(); return; }
        }

        bool IsNew(Card c) { foreach (var d in c.looks) if (_sim.IsNewInShop(d.id, d.unlockStep)) return true; return false; }
        bool IsNew(RoomTemplate t) => _sim.IsNewInShop(ShopEntry.RoomId(t), RoomTemplates.StepOf(t, _hall.State.RoomRules));

        /// <summary>What was shown with a NEW badge has been looked at.</summary>
        void SeenNew()
        {
            foreach (var id in _newShown) _sim.MarkSeenInShop(id);
            _newShown.Clear();
        }

        GameBootstrap _boot;
        void ShowLocked(string id, string name, Sprite icon, int step, string need)
        {
            if (_boot == null) _boot = FindAnyObjectByType<GameBootstrap>();
            ClubAudio.Ui(Sfx.UiClick);
            ShopStepUI.ShowLocked(_boot, id, name, icon, step, need);
        }

        /// <summary>DR-045: the shop on Room furniture for a room (its needs first); back to that room in ROOMS afterwards.</summary>
        public void OpenShopFor(Room room, EquipmentDefinition item = null)
        {
            if (room == null) return;
            SetShopOpen(true);
            _returnTo = Session.Rooms;
            _returnRoom = _forRoom = room.Id;
            SelectTab(item != null ? ShopCatalog.GroupOf(item) : TabFor(room)); // KI-219: where the wished item is
        }

        /// <summary>KI-218: EDIT HALL → ROOMS on this room's furniture.</summary>
        public void OpenRoomsFor(int roomId)
        {
            if (TrainingHallUI.BlockedByYourGame()) return;
            if (_session != Session.Rooms) ToggleRooms();
            if (_session == Session.Rooms) _roomsUi.SelectForFurniture(roomId);
        }

        /// <summary>HR-001: the shop on the ready-made rooms (a room the hall doesn't have yet).</summary>
        public void OpenShopForRooms()
        {
            SetShopOpen(true);
            SelectReadyTab();
        }

        /// <summary>The shop session ended (bought, cancelled, closed): back to where it was opened from.</summary>
        void EndShopSession()
        {
            var back = _returnTo;
            int room = _returnRoom;
            _returnTo = Session.None;
            _returnRoom = _forRoom = 0;
            if (_roomsUi != null && _roomsUi.ShopPlacing) _roomsUi.Close();
            _session = Session.None;
            _shopOpen = false;
            _refreshing = true;
            if (_build.IsActive) _build.SetActive(false);
            _refreshing = false;
            if (back == Session.Edit) StartEdit();
            else if (back == Session.Rooms)
            {
                ToggleRooms();
                if (_session == Session.Rooms && room != 0) _roomsUi.SelectForFurniture(room);
            }
        }

        /// <summary>EDIT HALL: move / rotate / sell / repaint what is already placed. No shop in this mode.</summary>
        public void StartEdit()
        {
            if (TrainingHallUI.BlockedByYourGame()) return;
            _shopOpen = false;
            LeaveRooms();
            _session = Session.Edit;
            if (_build.IsActive && _build.CurrentMode != BuildModeController.Mode.Idle) _build.Cancel();
            if (!_build.IsActive) _build.SetActive(true);
            Refresh();
        }

        public void Done()
        {
            LeaveRooms();
            _session = Session.None;
            _shopOpen = false;
            _build.SetActive(false);
            Refresh();
        }

        /// <summary>KI-091: EDIT HALL: a press on furniture in a room switches to ROOMS with that item selected.</summary>
        bool OpenRoomsOnItem(Ray ray)
        {
            if (_session != Session.Edit || _roomsUi == null || !_roomsUi.Available) return false;
            if (RoomsUI.ItemOnRay(_hall, ray, out _) == null) return false;
            _shopOpen = false;
            _refreshing = true;
            if (_build.IsActive) _build.SetActive(false);
            _refreshing = false;
            _session = Session.Rooms;
            if (!_roomsUi.OpenOnItem(_hall, ray)) { StartEdit(); return false; }
            Refresh();
            return true;
        }

        /// <summary>ROOM-001: EDIT HALL → ROOMS (build / change rooms on the plot); ROOMS again goes back to the equipment.</summary>
        public void ToggleRooms()
        {
            if (_session == Session.Rooms) { StartEdit(); return; }
            if (_roomsUi == null || !_roomsUi.Available) return;
            _shopOpen = false;
            _refreshing = true;
            if (_build.IsActive) _build.SetActive(false);
            _refreshing = false;
            _session = Session.Rooms;
            _roomsUi.Open(_hall);
            Refresh();
        }

        void LeaveRooms()
        {
            if (_roomsUi != null) _roomsUi.Close();
            if (_session == Session.Rooms) _session = Session.None;
        }

        void PickCard(EquipmentDefinition def, int colorIndex)
        {
            int c = Mathf.Max(0, colorIndex);
            if (!_hall.State.Sells(def.unlockStep, def.crownOnly, out string need)) { ShowLocked(def.id, def.displayName, def.IconFor(c), def.unlockStep, need); return; } // SHOP-001
            SeenNew();
            _boughtThisPick = false; // a new pick starts at Cancel
            if (def.IsAddon)
            {
                if (!_hall.State.CanFitAddonSomewhere(def, _sim.Ledger, out string why)) { OnNotice(why); return; }
                _shopOpen = false;
                _build.BeginFit(def);
                Refresh();
                return;
            }
            if (_roomsUi != null && _roomsUi.Available)
            {
                // DR-045 / BUILD-010: any item into a room (the rooms editor's placer) or, if it may stand there, onto the hall floor.
                if (!_hall.State.CanBuyRoomItem(def, _sim.Ledger, out string why)) { OnNotice(why); return; }
                _shopOpen = false;
                _roomsUi.BeginShopPlace(_hall, def, _forRoom, c);
                if (RoomSettings.FitsHallFloor(def)) _build.BeginPlace(def, c);
                Refresh();
                return;
            }
            if (!_hall.State.CanBuy(def, _sim.Ledger, out string reason, c)) { OnNotice(reason); return; }
            _shopOpen = false;
            _build.BeginPlace(def, c);
            Refresh();
        }

        /// <summary>BUILD-010: the tab with what the room's name plate needs (or most of what suits it).</summary>
        ShopGroup TabFor(Room room)
        {
            var rules = _hall.State.RoomRules;
            var need = rules?.Find(room.Purpose);
            var counts = new int[ShopCatalog.Groups.Length];
            foreach (var c in _cards)
            {
                foreach (var d in c.looks)
                {
                    if (need != null && need.requiredRole != RoomRole.None && d.roomRole == need.requiredRole) return ShopCatalog.GroupOf(d);
                    if (rules != null && RoomsUI.Suits(rules, room.Purpose, d)) counts[(int)ShopCatalog.GroupOf(d)]++;
                }
            }
            int best = 0;
            for (int i = 1; i < counts.Length; i++) if (counts[i] > counts[best]) best = i;
            return counts[best] > 0 ? (ShopGroup)best : _tab;
        }

        void SelectTab(ShopGroup cat)
        {
            SeenNew();
            _tab = cat;
            _readyTab = false;
            if (_cardScroll != null) _cardScroll.verticalNormalizedPosition = 1f;
            RefreshCards();
        }

        void SelectReadyTab()
        {
            SeenNew();
            _readyTab = true;
            if (_cardScroll != null) _cardScroll.verticalNormalizedPosition = 1f;
            RefreshCards();
        }

        /// <summary>ROOM-008: a ready-made room from the shop: ROOMS opens with its outline on a free spot, Build buys it.</summary>
        void PickTemplate(RoomTemplate t)
        {
            if (_roomsUi == null || !_roomsUi.Available) return;
            if (!RoomTemplates.CanSell(_hall.State, t, out string need)) // SHOP-001
            { ShowLocked(ShopEntry.RoomId(t), t.displayName, RoomsUI.TemplateIcon(t), RoomTemplates.StepOf(t, _hall.State.RoomRules), need); return; }
            string why = RoomsUI.TemplateLock(_hall.State, t);
            if (why != null) { OnNotice(why); return; }
            SeenNew();
            _shopOpen = false;
            _returnTo = Session.None;
            _returnRoom = _forRoom = 0;
            _refreshing = true;
            if (_build.IsActive) _build.SetActive(false);
            _refreshing = false;
            _session = Session.None;
            ToggleRooms();
            if (_session == Session.Rooms) _roomsUi.BeginTemplate(t.id);
        }

        // ---------------------------------------------------------------- Refresh

        void Refresh()
        {
            long t = DayCost.Begin();
            RefreshNow();
            DayCost.End("buildUI", t);
        }

        void RefreshNow()
        {
            if (_bar == null || _refreshing) return;
            // A shop session ends when placing ends (cancelled / out of money) or the window closes without a pick; then
            // back to EDIT HALL if it was opened from there (DR-045). A room-only item keeps build mode idle meanwhile.
            if (_session == Session.Shop && !_shopOpen)
            {
                bool placing = _build.IsActive && _build.CurrentMode != BuildModeController.Mode.Idle
                               || _build.IsActive && _roomsUi != null && _roomsUi.ShopPlacing && !_roomsUi.ShopHallFloor;
                if (!placing)
                {
                    bool back = _returnTo != Session.None;
                    EndShopSession();
                    if (back) return; // StartEdit / ToggleRooms refreshed
                }
            }
            bool rooms = _session == Session.Rooms;
            bool active = _build.IsActive;
            if (!active && !rooms) { _shopOpen = false; _session = Session.None; }
            bool editing = _session == Session.Edit || rooms;
            bool game = _hiddenForGame; // your match is on: no SHOP / EDIT HALL until you STOP
            _shopButton.SetActive(!_shopOpen && !game); // DR-045: also in EDIT HALL (both views): buying is always here
            _editButton.SetActive(!_shopOpen && !editing && _session != Session.Shop && !game); // placing from the shop: only Cancel/Done + SHOP
            _doneButton.SetActive(editing);
            _roomsButton.SetActive(editing && _roomsUi != null && _roomsUi.Available);
            _roomsLabel.text = rooms ? "EQUIPMENT" : "ROOMS";
            _shop.SetActive(_shopOpen);
            _bar.SetActive(active && !_shopOpen);
            if (_shopOpen) RefreshCards();
            SyncHistory();
            if (active && !_shopOpen)
            {
                _lastBarText = BarText();
                _barText.text = _lastBarText;
                UpdateBarButtons();
            }
        }

        void RefreshCards()
        {
            var f = _hall.State;
            // DR-045: opened for a room, what its name plate needs comes first.
            var forRoom = _forRoom != 0 ? f.FindRoom(_forRoom) : null;
            var rules = f.RoomRules;
            // SHOP-001: what is new first, then what else can be bought, then the locked ones in the order they open.
            int Order(int step, bool crown, bool isNew) => !f.Sells(step, crown, out _) ? 100 + step : isNew ? step - 100 : step;
            var sorted = _cards.OrderBy(c => Order(c.Step, c.def.crownOnly, IsNew(c))).ToList(); // stable
            for (int k = 0; k < sorted.Count; k++) sorted[k].go.transform.SetSiblingIndex(k);
            RefreshStep(f);
            if (forRoom != null && rules != null)
            {
                int first = 0;
                foreach (var c in sorted)
                    if (RoomsUI.Suits(rules, forRoom.Purpose, c.def)) c.go.transform.SetSiblingIndex(first++);
            }
            foreach (var c in _cards)
            {
                var d = c.def;
                bool visible = !_readyTab && ShopCatalog.GroupOf(c.looks[0]) == _tab;
                c.go.SetActive(visible);
                if (!visible) continue;
                int colour = Mathf.Max(0, c.colorIndex);
                ShowCard(c);
                string reason;
                bool can = d.IsAddon ? f.CanFitAddonSomewhere(d, _sim.Ledger, out reason)
                         : _roomsUi != null && _roomsUi.Available ? f.CanBuyRoomItem(d, _sim.Ledger, out reason)
                         : f.CanBuy(d, _sim.Ledger, out reason, colour);
                bool open = f.Sells(d.unlockStep, d.crownOnly, out string need);
                bool isNew = open && IsNew(c);
                if (isNew) foreach (var x in c.looks) _newShown.Add(x.id);
                c.group.alpha = can || !open ? 1f : 0.55f;
                Lock(c.icon, c.padlock, c.badge, c.lockText, open, isNew);
                c.price.text = $"${d.PriceFor(colour):N0}";
                c.stats.text = CardStats(d, f);
                if (forRoom != null && RoomsUI.Suits(rules, forRoom.Purpose, d))
                {
                    string title = f.LayoutOf(forRoom.Id)?.Title(forRoom) ?? "room";
                    c.stats.text = $"<color=#{Hex(Positive)}>For {title}</color>  " + c.stats.text;
                }
                c.lockText.text = !open ? need : can ? "" : reason;
            }
            for (int i = 0; i < Tabs.Length; i++)
                _tabImages[i].color = !_readyTab && Tabs[i].cat == _tab ? Accent : ArcadeKit.TabBlue;
            bool rooms = _roomsUi != null && _roomsUi.Available;
            if (_readyTabImage != null)
            {
                _readyTabImage.gameObject.SetActive(rooms);
                _readyTabImage.color = _readyTab ? Accent : ArcadeKit.TabBlue;
            }
            if (rooms && _readyTab)
            {
                int at = _cards.Count;
                foreach (var c in _tplCards.OrderBy(c => Order(RoomTemplates.StepOf(c.t, rules), rules.Find(c.t.purpose)?.crownOnly ?? false, IsNew(c.t)))) c.go.transform.SetSiblingIndex(at++);
            }
            foreach (var c in _tplCards)
            {
                bool visible = _readyTab && rooms;
                c.go.SetActive(visible);
                if (!visible) continue;
                string why = RoomsUI.TemplateLock(f, c.t);
                int price = RoomTemplates.ListPrice(c.t, rules);
                bool can = why == null && _sim.Ledger.CanAfford(price);
                bool open = RoomTemplates.CanSell(f, c.t, out _), isNew = open && IsNew(c.t); // SHOP-001
                if (isNew) _newShown.Add(ShopEntry.RoomId(c.t));
                c.icon.color = c.icon.sprite != null ? Color.white : new Color(1, 1, 1, 0.08f);
                Lock(c.icon, c.padlock, c.badge, c.lockText, open, isNew);
                c.group.alpha = can || !open ? 1f : 0.55f;
                c.price.text = $"~${price:N0}";
                c.stats.text = $"{c.t.width}×{c.t.depth} m · " + RoomsUI.TemplateContents(rules, c.t, rules.Find(c.t.purpose));
                c.lockText.text = why ?? (can ? "" : $"Need ${price - _sim.Ledger.Money:N0} more");
            }
        }

        /// <summary>SHOP-001: a locked card is dark with a padlock and says in gold what opens it.</summary>
        static void Lock(Image icon, GameObject padlock, GameObject badge, TMP_Text text, bool open, bool isNew)
        {
            if (!open) icon.color = new Color(0.32f, 0.34f, 0.4f, icon.color.a);
            SetActive(padlock, !open);
            SetActive(badge, isNew);
            text.color = open ? ArcadeKit.WarnOnBlue : Gold;
            var bg = icon.transform.parent.GetComponent<Image>(); // UI-018: a locked card is dark, its picture has no bright rays
            bg.color = open ? Color.white : new Color(0.3f, 0.34f, 0.46f);
            bg.transform.parent.GetComponent<Image>().color = open ? Color.white : new Color(0.55f, 0.58f, 0.7f);
        }

        static (GameObject padlock, GameObject badge) BuildLock(Image iconBg)
        {
            var disc = Skin(Img("Padlock", iconBg.transform, new Color(0.05f, 0.07f, 0.1f, 0.85f)), "circle");
            disc.raycastTarget = false;
            Place(disc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84, 84));
            var key = Img("Icon", disc.transform, Gold);
            key.sprite = Icon("lock"); key.preserveAspect = true; key.raycastTarget = false;
            Place(key.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 50));
            var badge = Img("New", iconBg.transform, Color.white); // UI-018: a tilted sticker
            badge.sprite = Frame("sticker"); badge.raycastTarget = false;
            Place(badge.rectTransform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-50, -48), new Vector2(100, 100));
            badge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -14f);
            var t = SingleLine(Txt("Text", badge.transform, 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            t.text = "NEW";
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one; t.rectTransform.offsetMin = new Vector2(12, 0); t.rectTransform.offsetMax = new Vector2(-12, 0);
            return (disc.gameObject, badge.gameObject);
        }

        /// <summary>UI-018: the price on a gold tag in the picture's lower left corner.</summary>
        static TMP_Text PriceTag(Image iconBg)
        {
            var tag = Skin(Img("Tag", iconBg.transform, Color.white), "tag");
            tag.raycastTarget = false;
            Place(tag.rectTransform, Vector2.zero, Vector2.zero, new Vector2(8, 8), new Vector2(196, 56));
            var price = SingleLine(Txt("Price", tag.transform, 30, TextAnchor.MiddleCenter, FontStyle.Bold, ArcadeKit.Navy));
            price.rectTransform.anchorMin = Vector2.zero; price.rectTransform.anchorMax = Vector2.one;
            price.rectTransform.offsetMin = new Vector2(38, 2); price.rectTransform.offsetMax = new Vector2(-12, 0);
            return price;
        }

        static string TabIcon(ShopGroup g)
        {
            switch (g)
            {
                case ShopGroup.Tables: return "play_tt";
                case ShopGroup.Barriers: return "hall";
                case ShopGroup.Seating: return "visitor";
                case ShopGroup.MatchDay: return "trophy";
                case ShopGroup.Sport: return "run";
                case ShopGroup.CafeShop: return "shop";
                case ShopGroup.ClubRooms: return "rooms";
                case ShopGroup.Decor: return "paint";
                default: return "plus";
            }
        }

        static GameObject Dot(Transform tab)
        {
            var d = Skin(Img("NewDot", tab, Gold), "circle");
            d.raycastTarget = false;
            Place(d.rectTransform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-14, -12), new Vector2(18, 18));
            return d.gameObject;
        }

        /// <summary>SHOP-001: "Step 2 of 9 · 24 of 75 unlocked · next: Training Center", and the dots on the tabs.</summary>
        void RefreshStep(FacilityState f)
        {
            if (_stepTextFor != _sim.ShopStep)
            {
                _stepTextFor = _sim.ShopStep;
                int all = 0, open = 0;
                foreach (var e in ShopEntry.All(_catalog, f.RoomRules)) { all++; if (e.step <= _sim.ShopStep) open++; }
                _stepText.text = $"Step {_sim.ShopStep} of {ShopSteps.Count}  ·  {open} of {all} unlocked" + (_sim.ShopStep < ShopSteps.Count ? $"  ·  next: {ShopSteps.Name(_sim.ShopStep + 1)}" : "");
            }
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool dot = false;
                foreach (var c in _cards) if (!dot && ShopCatalog.GroupOf(c.looks[0]) == Tabs[i].cat) dot = IsNew(c);
                SetActive(_tabDots[i], dot);
            }
            bool ready = false;
            foreach (var c in _tplCards) ready |= IsNew(c.t);
            SetActive(_readyDot, ready);
        }

        static string CardStats(EquipmentDefinition d, FacilityState f)
        {
            string size = $"{d.footprint.x * HallLayout.CellSize:0.#}×{d.footprint.y * HallLayout.CellSize:0.#} m";
            if (d.isTable)
                return $"{f.TableCapacity(d)} members · quality ×{d.quality:0.00}\nspace {d.ZoneLabel(SpaceTier.Small)} – {d.ZoneLabel(SpaceTier.Optimal)}";
            if (d.category == EquipmentCategory.Separator) return d.sponsorBonus > 0f ? $"{size}\nsponsors pay +{d.sponsorBonus * 100f:0.#} % each · up to +{f.RoomRules.ledBoardMaxSponsorBonus * 100f:0} %" : $"{size}\ndrag to draw a line";
            if (d.IsAddon) return $"+{d.trainingBonus * 100f:0}% training on its court · comfort +{d.comfort:0.#}\none per table: tap a table to fit it";
            if (d.roomRole == RoomRole.Locker)
                return $"{size} · {d.roomUnits} lockers\nfull value only with a changing room";
            var parts = new List<string>();
            if (d.comfort > 0) parts.Add($"comfort +{d.comfort:0.#}");
            if (d.waitingPlaces > 0) parts.Add($"{d.waitingPlaces} waiting place{(d.waitingPlaces == 1 ? "" : "s")}");
            string does = EffectText(d, f);
            if (does != null) parts.Add(does);
            string works = WorksText(d, f.RoomRules);
            if (works != null) parts.Add(works);
            if (d.onWall) parts.Add("hangs on a room's wall");
            return parts.Count > 0 ? $"{size}\n{string.Join(" · ", parts)}" : size;
        }

        /// <summary>SHOP-001: what one of the new club items does, in a few words; null for the others.</summary>
        static string EffectText(EquipmentDefinition d, FacilityState f)
        {
            var r = f.RoomRules;
            switch (d.roomRole)
            {
                case RoomRole.RentalRack: return $"${r.rentalSpend} from every visitor who rents";
                case RoomRole.FanShop: return $"up to {r.fanShopBuyers:0} buyers a day × ${r.fanShopSpend}";
                case RoomRole.SmoothieBar: return $"up to {r.smoothieGuests:0} drinks a day × ${r.smoothieSpend}";
                case RoomRole.SpeedDisplay: return $"visitors +{r.speedDisplayHappiness:0.#} happiness";
                case RoomRole.ChampionsWall: return $"members +{r.championsHappiness:0.#} to +{r.championsMaxHappiness:0.#} happiness";
                case RoomRole.IceBath: return $"squad trains {r.iceBathTraining * 100f:0} % better";
                case RoomRole.ReactionWall: return $"training quality +{r.reactionWallBonus * 100f:0} %";
                case RoomRole.PressWall: return $"sponsors pay +{r.pressWallSponsorBonus * 100f:0} %";
                default: return null;
            }
        }

        /// <summary>BUILD-010: where a club item has its effect ("works in: café, reception, hall floor"); null if anywhere.</summary>
        static string WorksText(EquipmentDefinition d, RoomSettings rules)
        {
            if (!RoomSettings.ItemWorks(d.roomRole, out var purposes, out bool hallFloor) || purposes == null && hallFloor) return null;
            var names = new List<string>();
            if (purposes == null) names.Add("any room");
            else foreach (var p in purposes) names.Add((rules?.Find(p)?.displayName ?? p.ToString()).ToLowerInvariant());
            if (hallFloor) names.Add("hall floor");
            return "works in: " + string.Join(", ", names);
        }

        void UpdateBarButtons()
        {
            var mode = _build.CurrentMode;
            var def = _build.GhostDefinition;
            bool placing = mode == BuildModeController.Mode.Placing && def != null;
            bool line = placing && def.category == EquipmentCategory.Separator;
            bool idleSel = mode == BuildModeController.Mode.Idle && _build.Selected != null;

            bool roomShop = RoomShop;
            bool roomOwns = roomShop && _roomsUi.ShopOwnsPointer();
            SetActive(_rotateBtn, (placing && !line) || idleSel || mode == BuildModeController.Mode.Moving || roomShop);
            bool touchPlace = _build.TouchPlacing || roomShop && PointerInput.TouchMode;
            SetActive(_placeBtn, touchPlace);
            if (touchPlace) _placeImage.color = (roomOwns ? _roomsUi.ShopSpotValid : _build.GhostValid) ? PlaceGreen : ButtonDark;
            SetActive(_cancelBtn, (placing && !line) || mode == BuildModeController.Mode.Fitting || roomShop);
            SetActive(_doneLineBtn, line);
            bool done = _session == Session.Shop && _boughtThisPick;
            string cancelText = done ? "Done" : "Cancel";
            if (_cancelLabel.text != cancelText) { _cancelLabel.text = cancelText; _cancelImage.color = done ? Accent : ButtonDark; }
            SetActive(_sellBtn, idleSel);
            // SYS-003: an ageing or badly worn item can be replaced by a new one in the same place.
            bool replace = idleSel && _build.Facility != null; // MAINT-008: any item can be replaced by a new one in place
            SetActive(_replaceBtn, replace);
            if (replace)
            {
                var f = _build.Facility; var it = _build.Selected;
                string text = $"{(f.WornOut(it) ? "Worn out: replace" : "Replace")}\n−${f.ReplaceCost(it):N0} · {it.Condition:0}/{f.MaxConditionOf(it):0}%";
                if (_replaceLabel.text != text) _replaceLabel.text = text;
            }
            var better = replace ? _build.Facility.BetterTableFor(_build.Selected) : null; // ECO-007
            SetActive(_swapBtn, better != null);
            var barRt = (RectTransform)_bar.transform; // room for one more button beside a robot and a basket
            var wide = new Vector2(better != null ? 1640 : 1470, 120);
            if (barRt.sizeDelta != wide) { barRt.sizeDelta = wide; barRt.anchoredPosition = new Vector2(better != null ? -115 : -90, 24); }
            if (better != null)
            {
                string text = $"{better.displayName}\n−${_build.Facility.SwapCost(_build.Selected, better):N0} · quality ×{better.quality:0.00}";
                if (_swapLabel.text != text) _swapLabel.text = text;
            }
            SetActive(_barSwatchRow, idleSel && _build.Selected.Definition.IsColorable);
            if (idleSel)
            {
                var sel = _build.Selected;
                _sellLabel.text = $"Sell +${sel.Definition.SellValueFor(sel.ColorIndex) + sel.AddonSellValue:N0}";
                HighlightSwatches(_barSwatches, sel.ColorIndex);
            }
            foreach (var b in _addonButtons)
            {
                // Bought in the shop (Court add-ons tab); a selected table only offers to sell what's fitted.
                bool show = idleSel && _build.Selected.Definition.isTable && _build.Selected.AddonIn(b.def.addonSlot) == b.def;
                SetActive(b.go, show);
                if (!show) continue;
                string text = $"Sell {b.def.displayName.ToLowerInvariant()}\n+${b.def.SellValue:N0}";
                if (b.label.text != text) b.label.text = text;
                b.img.color = SellRed;
            }
        }

        static void SetActive(GameObject go, bool on) { if (go.activeSelf != on) go.SetActive(on); }

        string BarText()
        {
            bool touch = PointerInput.TouchMode;
            if (RoomShop && (_roomsUi.ShopOwnsPointer() || _build.CurrentMode != BuildModeController.Mode.Placing)) return _roomsUi.ShopBarText();
            string bad = _build.InvalidReason != null
                ? $"\n<color=#{Hex(Negative)}>{_build.InvalidReason}</color>" : "";
            var def = _build.GhostDefinition;
            switch (_build.CurrentMode)
            {
                case BuildModeController.Mode.Placing when def != null && def.category == EquipmentCategory.Separator:
                    if (_build.IsDraggingLine)
                        return $"Release to buy {_build.LineValidCount} of {_build.LineCount} × {def.displayName} = ${_build.LineValidCount * def.price:N0}{bad}";
                    return $"<b>{def.displayName}</b> ${def.price}: {(touch ? "drag a finger" : "click-drag")} along the floor{(RoomShop ? " or inside a room" : "")} to draw a line";
                case BuildModeController.Mode.Placing when def != null:
                    string what = def.IsColorable ? $"{def.displayName} ({def.ColorName(_build.SelectedColor)})" : def.displayName;
                    if (RoomShop) what += "</b> → on the hall floor<b>"; // DR-045 / BUILD-010: or point into a room
                    return touch
                        ? $"<b>{what}</b> ${def.PriceFor(_build.SelectedColor):N0}: touch the floor to move it, then Place.{SpaceHint(def)}{bad}"
                        : $"<b>{what}</b> ${def.PriceFor(_build.SelectedColor):N0}: click to place · R rotate · right-click / Esc to stop.{SpaceHint(def)}{bad}";
                case BuildModeController.Mode.Fitting when _build.FitDefinition != null:
                    var fit = _build.FitDefinition;
                    return $"<b>{fit.displayName}</b> ${fit.price:N0}: {(touch ? "tap" : "click")} a table to fit it (+{fit.trainingBonus * 100f:0}% training there) · {(touch ? (_boughtThisPick ? "Done" : "Cancel") : "right-click / Esc")} to {(_boughtThisPick && touch ? "finish" : "stop")}{bad}";
                case BuildModeController.Mode.Moving when def != null:
                    return $"Moving <b>{def.displayName}</b>: release to drop{SpaceHint(def)}{bad}";
                default:
                    var sel = _build.Selected;
                    if (sel != null)
                    {
                        string colour = sel.Definition.IsColorable ? $" ({sel.Definition.ColorName(sel.ColorIndex)})" : "";
                        string court = "";
                        if (sel.Definition.isTable)
                        {
                            court = $"Training ×{sel.Definition.quality * (1f + sel.TrainingBonus):0.00}";
                            foreach (var a in sel.Addons) court += $" · {a.displayName.ToLowerInvariant()}";
                            court += " · ";
                        }
                        return $"<b>{sel.Definition.displayName}</b>{colour}\n<size=17>{court}Drag it to move · {(touch ? "tap" : "click")} another item to select it</size>";
                    }
                    return touch
                        ? "<b>Edit hall</b>: tap equipment to select it, drag to move it.\n<size=17>One finger on the floor: move view · two fingers: zoom / rotate</size>"
                        : "<b>Edit hall</b>: click equipment to select it, drag to move it · R rotate · Del sell.\n<size=17>Right-drag: move view · middle-drag: turn · scroll: zoom</size>";
            }
        }

        /// <summary>Space tier of the table ghost and how many tables it would squeeze.</summary>
        string SpaceHint(EquipmentDefinition def)
        {
            if (_build.InvalidReason != null)
                return def.HasPlayZone ? $"\nA table needs at least {def.ZoneLabel(SpaceTier.Small)} free (green {def.ZoneLabel(SpaceTier.Optimal)})." : "";
            string line = "";
            if (def.HasPlayZone)
            {
                switch (_build.GhostTier)
                {
                    case SpaceTier.Optimal: line = $"\n<color=#{Hex(Positive)}>Space: optimal ({def.ZoneLabel(SpaceTier.Optimal)})</color>"; break;
                    case SpaceTier.Medium: line = $"\n<color=#{Hex(Warning)}>Space: medium ({def.ZoneLabel(SpaceTier.Medium)}): members a bit less happy</color>"; break;
                    case SpaceTier.Small: line = $"\n<color=#{Hex(Orange)}>Space: small ({def.ZoneLabel(SpaceTier.Small)}): members unhappy</color>"; break;
                }
            }
            if (_build.GhostDowngrades > 0)
                line += $"  <color=#{Hex(Warning)}>(squeezes {_build.GhostDowngrades} nearby table{(_build.GhostDowngrades == 1 ? "" : "s")})</color>";
            return line;
        }

        void HighlightSwatches(List<Image> swatches, int selected)
        {
            for (int i = 0; i < swatches.Count; i++)
            {
                var outline = swatches[i].GetComponent<Outline>();
                if (outline != null) outline.enabled = i == selected;
            }
        }

        // ---------------------------------------------------------------- Build UI

        void BuildCanvas()
        {
            var root = SafeRoot(CreateCanvas("BuildCanvas", transform, 11));

            // Corner buttons: SHOP top-right (buy new), EDIT HALL / DONE bottom-right (change what's placed)
            var shop = Btn("ShopButton", root, "SHOP", 28, PlaceGreen, () => SetShopOpen(true), out var shopLbl);
            IconOn(shop, shopLbl, "shop", 36); // UI-003
            _shopButton = shop.gameObject;
            Place((RectTransform)shop.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -76), new Vector2(220, 76));
            var edit = Btn("EditButton", root, "EDIT HALL", 26, ButtonBlue, StartEdit, out var editLbl);
            IconOn(edit, editLbl, "edit", 36); // UI-003
            _editButton = edit.gameObject;
            Place((RectTransform)edit.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24), new Vector2(220, 80));
            var done = Btn("DoneButton", root, "DONE", 28, Accent, Done, out var doneLbl, Sfx.UiConfirm);
            IconOn(done, doneLbl, "confirm", 36); // UI-003
            _doneButton = done.gameObject;
            Place((RectTransform)done.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24), new Vector2(220, 80));

            var roomsBtn = Btn("RoomsButton", root, "ROOMS", 26, ButtonBlue, ToggleRooms, out _roomsLabel);
            IconOn(roomsBtn, _roomsLabel, "rooms", 32); // UI-003
            _roomsButton = roomsBtn.gameObject;
            SingleLine(_roomsLabel);
            Place((RectTransform)roomsBtn.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 24 + 80 + 14), new Vector2(220, 80));

            // KI-084: UNDO / REDO under SHOP while editing, once something was built
            _undoButton = Btn("UndoButton", root, "UNDO", 22, ButtonBlue, () => Step(false), out var undoLabel);
            IconOn(_undoButton, undoLabel, "undo", 26); // UI-003
            SingleLine(undoLabel);
            Place((RectTransform)_undoButton.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24 - 104 - 12, -76 - 76 - 12), new Vector2(104, 64));
            _redoButton = Btn("RedoButton", root, "REDO", 22, ButtonBlue, () => Step(true), out var redoLabel);
            IconOn(_redoButton, redoLabel, "redo", 26); // UI-003
            SingleLine(redoLabel);
            Place((RectTransform)_redoButton.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -76 - 76 - 12), new Vector2(104, 64));
            _undoButton.gameObject.SetActive(false);
            _redoButton.gameObject.SetActive(false);

            BuildActionBar(root);
            BuildShopWindow(root);
        }

        void BuildActionBar(Transform root)
        {
            var img = Panel(Img("ActionBar", root, PanelBg));
            _bar = img.gameObject;
            var rt = img.rectTransform;
            Place(rt, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-90, 24), new Vector2(1470, 120)); // wider for the add-on buttons (BUILD-004)
            var h = _bar.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(20, 16, 10, 10);
            h.spacing = 12;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            _barText = Txt("Info", rt, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
            var le = _barText.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1;
            le.preferredWidth = 300; // the rest of the bar; a long text must not squeeze the buttons
            le.preferredHeight = 100;
            _barText.lineSpacing = 5f;

            var swRow = Row("Recolor", rt, 8);
            _barSwatchRow = swRow.gameObject;
            BuildSwatches(swRow.transform, _barSwatches, i => _build.RecolorSelected(i), 56);

            foreach (var d in _catalog.items)
            {
                if (d == null || !d.IsAddon) continue;
                var def = d;
                var go = BarButton(rt, $"Addon_{def.id}", def.displayName, ButtonBlue, () =>
                {
                    if (_build.Selected != null && _build.Selected.AddonIn(def.addonSlot) == def) _build.SellAddonOfSelected(def.addonSlot);
                }, 170, out var label);
                label.fontSizeMax = 20; label.fontSizeMin = 12; // two lines; long names get smaller
                _addonButtons.Add((def, go, go.GetComponent<Image>(), label));
                go.SetActive(false);
            }
            _rotateBtn = BarButton(rt, "Rotate", "Rotate", ButtonDark, () =>
            {
                if (RoomShop) _roomsUi.ShopRotate();
                if (_build.GhostDefinition != null || _build.Selected != null) _build.Rotate();
            }, 150, out _);
            var place = Btn("Place", rt, "Place", 24, PlaceGreen, () =>
            {
                if (RoomShop && _roomsUi.ShopOwnsPointer()) _roomsUi.ShopConfirm();
                else _build.ConfirmPlacement();
            }, out var placeLbl);
            IconOn(place, placeLbl, "confirm", 30); // UI-003
            Size(place.gameObject, 170, 88);
            _placeBtn = place.gameObject;
            _placeImage = place.GetComponent<Image>();
            _cancelBtn = BarButton(rt, "Cancel", "Cancel", ButtonDark, () =>
            {
                if (RoomShop) { _roomsUi.Close(); if (_build.CurrentMode != BuildModeController.Mode.Placing) { Refresh(); return; } }
                _build.Cancel();
            }, 150, out _cancelLabel, Sfx.UiBack);
            _cancelImage = _cancelBtn.GetComponent<Image>();
            _doneLineBtn = BarButton(rt, "DoneLine", "Done", Accent, () => _build.Cancel(), 150, out _);
            _sellBtn = BarButton(rt, "Sell", "Sell", SellRed, () => _build.SellSelected(), 190, out _sellLabel);
            _replaceBtn = BarButton(rt, "Replace", "Replace", ButtonDark, () => _build.ReplaceSelected(), 230, out _replaceLabel);
            _replaceLabel.fontSize = 18;
            _swapBtn = BarButton(rt, "SwapTable", "Better table", PlaceGreen, () => _build.SwapSelectedTable(), 250, out _swapLabel); // ECO-007
            _swapLabel.fontSize = 18;
        }

        static GameObject BarButton(Transform parent, string name, string label, Color color, System.Action onClick, float width, out TMP_Text text, Sfx? sound = Sfx.UiClick)
        {
            var b = Btn(name, parent, label, 22, color, onClick, out text, sound);
            string icon = ArcadeKit.BarIcon(name);
            if (icon != null) IconOn(b, text, icon, 28); // UI-018
            Size(b.gameObject, width, 88);
            return b.gameObject;
        }

        void BuildShopWindow(Transform root)
        {
            var img = ArcadeKit.Window(Img("ShopWindow", root, Color.white), false); // UI-018
            _shop = img.gameObject;
            var rt = img.rectTransform;
            Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -16), new Vector2(1600, 830));
            var v = _shop.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(40, 40, 20, 30);
            v.spacing = 12;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            // Header: title, colours, close
            var header = Row("Header", rt, 14);
            ArcadeKit.HeaderRibbon(header.transform, "SHOP", 330, 104, 40, 20);
            _stepText = SingleLine(Txt("Step", header.transform, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Gold)); // SHOP-001
            var stepLe = _stepText.gameObject.AddComponent<LayoutElement>(); stepLe.flexibleWidth = 1; stepLe.preferredWidth = 600; stepLe.preferredHeight = 64;
            var close = ArcadeKit.RoundClose(header.transform, () => SetShopOpen(false));
            Size(close.gameObject, 72, 72);

            // Tabs (BUILD-010: what an item is; two rows)
            var tabs = NewRect("Tabs", rt);
            var tabGrid = tabs.gameObject.AddComponent<GridLayoutGroup>();
            tabGrid.cellSize = new Vector2(296, 58);
            tabGrid.spacing = new Vector2(10, 10);
            tabGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            tabGrid.constraintCount = 5;
            tabs.gameObject.AddComponent<LayoutElement>().preferredHeight = 58 * 2 + 10;
            foreach (var (cat, label) in Tabs)
            {
                var c = cat;
                var t = Btn($"Tab_{label}", tabs.transform, label, 22, ButtonDark, () => SelectTab(c), out var tabLbl);
                ArcadeKit.Gloss(t, ArcadeKit.TabBlue); // UI-018
                IconOn(t, tabLbl, TabIcon(c), 30);
                _tabImages.Add(t.GetComponent<Image>());
                _tabDots.Add(Dot(t.transform));
            }
            var ready = Btn("Tab_Ready-made rooms", tabs.transform, "Ready-made rooms", 22, ButtonDark, SelectReadyTab, out var readyLbl);
            ArcadeKit.Gloss(ready, ArcadeKit.TabBlue);
            IconOn(ready, readyLbl, "template", 26); // UI-003
            _readyTabImage = ready.GetComponent<Image>();
            _readyDot = Dot(ready.transform);

            // Scrollable card grid
            var viewport = NewRect("Viewport", rt);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var grid = content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(494, 404);
            grid.spacing = new Vector2(18, 18);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            scroll.viewport = viewport;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            _cardScroll = scroll;

            // BUILD-010: one catalogue (the hall's equipment and the room furniture), each item once: a family of looks
            // (Separator / Court barrier…) is one card.
            var shopItems = new List<EquipmentDefinition>(_catalog.items);
            var roomRules = _hall.State.Definition.rooms;
            if (roomRules != null && roomRules.furniture != null) foreach (var d in roomRules.furniture) if (d != null && !shopItems.Contains(d)) shopItems.Add(d);
            shopItems.RemoveAll(d => d == null);
            var carded = new HashSet<EquipmentDefinition>();
            foreach (var d in shopItems)
            {
                if (carded.Contains(d)) continue;
                var card = new Card { family = ShopCatalog.FamilyOf(d.id) };
                if (card.family != null)
                    foreach (var id in card.family.ids) { var x = shopItems.Find(i => i.id == id); if (x != null) card.looks.Add(x); }
                if (card.looks.Count == 0) card.looks.Add(d);
                foreach (var x in card.looks) carded.Add(x);
                BuildCard(content, card);
                _cards.Add(card);
            }
            // ROOM-008: ready-made rooms with a purpose (the empty ones are in ROOMS → Walls).
            if (roomRules != null)
                foreach (var t in roomRules.Templates)
                    if (t.purpose != RoomType.Room) _tplCards.Add(BuildTemplateCard(content, t));
        }

        (RoomTemplate, GameObject, CanvasGroup, TMP_Text, TMP_Text, TMP_Text, Image, GameObject, GameObject) BuildTemplateCard(Transform parent, RoomTemplate t)
        {
            var bg = Skin(Img($"Card_template.{t.id}", parent, Color.white), "card_arcade"); // UI-018
            var go = bg.gameObject;
            var button = go.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); PickTemplate(t); });
            var group = go.AddComponent<CanvasGroup>();
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(14, 14, 14, 14);
            v.spacing = 6;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            var iconBg = Img("IconBg", go.transform, Color.white);
            iconBg.sprite = Frame("sunburst"); // UI-018
            iconBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 206;
            iconBg.raycastTarget = false;
            var icon = Img("Icon", iconBg.transform, Color.white);
            var irt = icon.rectTransform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(70, 6); irt.offsetMax = new Vector2(-6, -6);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var sprite = RoomsUI.TemplateIcon(t);
            if (sprite != null) icon.sprite = sprite;
            else icon.color = new Color(1, 1, 1, 0.08f);
            var name = Txt("Name", go.transform, 26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            name.text = t.displayName;
            var price = PriceTag(iconBg);
            var stats = Txt("Stats", go.transform, 20, TextAnchor.UpperLeft, FontStyle.Normal, ArcadeKit.OnBlue);
            var lockText = Txt("Lock", go.transform, 18, TextAnchor.UpperLeft, FontStyle.Bold, Negative);
            foreach (var x in new[] { name, price, stats, lockText }) x.raycastTarget = false;
            var (padlock, badge) = BuildLock(iconBg);
            return (t, go, group, price, stats, lockText, icon, padlock, badge);
        }

        void BuildCard(Transform parent, Card card)
        {
            var d = card.looks[0];
            var bg = Skin(Img($"Card_{d.id}", parent, Color.white), "card_arcade"); // UI-018
            var go = bg.gameObject;
            var button = go.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(() => PickCard(card.def, card.colorIndex));
            var group = go.AddComponent<CanvasGroup>();
            var v = go.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(14, 14, 12, 12);
            v.spacing = 5;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var iconBg = Img("IconBg", go.transform, Color.white);
            iconBg.sprite = Frame("sunburst"); // UI-018
            iconBg.gameObject.AddComponent<LayoutElement>().preferredHeight = 206;
            iconBg.raycastTarget = false;
            var icon = Img("Icon", iconBg.transform, Color.white);
            var irt = icon.rectTransform;
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(70, 6); irt.offsetMax = new Vector2(-6, -6);
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var name = Txt("Name", go.transform, 26, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            // Looks and colours: small buttons inside the card (a tap on the rest of the card buys).
            int maxColours = 0;
            foreach (var x in card.looks) if (x.IsColorable) maxColours = Mathf.Max(maxColours, x.colorOptions.Count);
            if (card.looks.Count > 1 || maxColours > 0)
            {
                var row = Row("Options", go.transform, 8);
                Size(row.gameObject, 440, 44);
                if (card.looks.Count > 1)
                {
                    var lb = Btn("Look", row.transform, "", 18, ButtonDark, () => { card.look = (card.look + 1) % card.looks.Count; RefreshCards(); }, out var lookLabel);
                    Size(lb.gameObject, 250, 44);
                    card.lookButton = lb.gameObject;
                    card.lookLabel = lookLabel;
                }
                for (int i = 0; i < maxColours; i++)
                {
                    int index = i;
                    var sw = Btn($"Colour_{i}", row.transform, "", 12, Color.grey, () => { card.colour = index; RefreshCards(); }, out _);
                    Size(sw.gameObject, 40, 40);
                    var o = sw.gameObject.AddComponent<Outline>();
                    o.effectColor = Color.white;
                    o.effectDistance = new Vector2(3, -3);
                    card.swatches.Add(sw.GetComponent<Image>());
                }
            }
            var price = PriceTag(iconBg);
            var stats = Txt("Stats", go.transform, 20, TextAnchor.UpperLeft, FontStyle.Normal, ArcadeKit.OnBlue);
            var lockText = Txt("Lock", go.transform, 18, TextAnchor.UpperLeft, FontStyle.Bold, Negative);
            foreach (var t in new[] { name, price, stats, lockText }) t.raycastTarget = false;
            card.go = go; card.group = group; card.icon = icon; card.name = name;
            card.price = price; card.stats = stats; card.lockText = lockText;
            (card.padlock, card.badge) = BuildLock(iconBg);
            ShowCard(card);
        }

        /// <summary>BUILD-010: the card's picture, name, look and colour swatches for its chosen look and colour.</summary>
        static void ShowCard(Card c)
        {
            var d = c.def;
            int colour = Mathf.Max(0, c.colorIndex);
            var sprite = d.IconFor(colour);
            c.icon.sprite = sprite;
            c.icon.color = sprite != null ? Color.white : new Color(1, 1, 1, 0.08f);
            string title = c.family != null ? c.family.title : d.displayName;
            c.name.text = c.colorIndex >= 0 ? $"{title}  <color=#{Hex(Muted)}>{d.ColorName(colour)}</color>" : title;
            if (c.lookLabel != null) c.lookLabel.text = $"Look: {ShopCatalog.LookOf(d.id) ?? d.displayName}  →";
            for (int i = 0; i < c.swatches.Count; i++)
            {
                bool has = d.IsColorable && i < d.colorOptions.Count;
                c.swatches[i].gameObject.SetActive(has);
                if (!has) continue;
                var mat = d.colorOptions[i];
                var col = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.grey;
                col.a = 1f;
                c.swatches[i].color = col;
                c.swatches[i].GetComponent<Outline>().enabled = i == colour;
            }
        }

        void BuildSwatches(Transform parent, List<Image> into, System.Action<int> onPick, float size)
        {
            for (int i = 0; i < _palette.Count; i++)
            {
                int index = i;
                var mat = _palette[i];
                var color = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.grey;
                color.a = 1f;
                var b = Btn($"Swatch_{i}", parent, "", 12, color, () => onPick(index), out _);
                Size(b.gameObject, size, size);
                var o = b.gameObject.AddComponent<Outline>();
                o.effectColor = Color.white;
                o.effectDistance = new Vector2(4, -4);
                o.enabled = false;
                into.Add(b.GetComponent<Image>());
            }
        }
    }
}
