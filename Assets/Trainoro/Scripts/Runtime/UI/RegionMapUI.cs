using System;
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
    /// REGION-001: the REGION button's map: every club of the region as a pin on an illustrated map (drag, zoom, filters),
    /// a card for the chosen club (team, members, rooms, price) with Visit / Buy, or Show / Make main / Sell for the player's
    /// own clubs. Also the bar shown while visiting a club in 3D.
    /// </summary>
    public sealed class RegionMapUI : MonoBehaviour
    {
        const float MapWidth = 2400f, MapHeight = 1350f, CardWidth = 470f, MinZoom = 0.6f, MaxZoom = 1.8f;
        static readonly Color[] DivisionColours =
        {
            new Color(0.36f, 0.68f, 0.36f), new Color(0.22f, 0.52f, 0.86f), new Color(0.58f, 0.36f, 0.82f), new Color(0.84f, 0.30f, 0.32f), new Color(0.93f, 0.70f, 0.16f),
        };
        static readonly string[] Filters = { "All", "Yours", "Local", "Regional", "National", "International", "Can afford" };

        sealed class Pin { public MapClub club; public RectTransform rt, tag; public Image dot, tagBg; public TMP_Text label; }

        GameBootstrap _boot;
        ClubSimulation _sim;
        TrainingHallUI _hud;
        GameObject _window, _visitBar;
        RectTransform _map, _card, _viewport, _tags;
        ScrollRect _scroll;
        TMP_Text _money, _visitText, _visitBuyLabel;
        Button _visitBuy;
        Image[] _filterImages;
        readonly List<Pin> _pins = new List<Pin>();
        int _filter;
        float _zoom = 0.75f;
        string _selected, _confirm; // _confirm: "buy:<id>" / "sell:<id>" waits for a second tap
        bool _dirty, _centre;

        public bool IsOpen => _window != null && _window.activeSelf;

        public void Bind(GameBootstrap boot, TrainingHallUI hud)
        {
            _boot = boot;
            _sim = boot.Simulation;
            _hud = hud;
            var canvas = CreateCanvas("RegionCanvas", transform, 40);
            var root = SafeRoot(canvas);
            BuildWindow(root);
            BuildVisitBar(root);
            _window.SetActive(false);
            _visitBar.SetActive(false);
            _sim.HallsChanged += MarkDirty;
            _sim.Restored += MarkDirty;
            _sim.DayAdvanced += OnDay;
            _sim.Ledger.MoneyChanged += OnMoney;
        }

        void OnDestroy()
        {
            if (_sim == null) return;
            _sim.HallsChanged -= MarkDirty;
            _sim.Restored -= MarkDirty;
            _sim.DayAdvanced -= OnDay;
            _sim.Ledger.MoneyChanged -= OnMoney;
        }

        void MarkDirty() => _dirty = true;
        void OnDay(int day) => _dirty = true;
        void OnMoney(int balance, int delta, string reason) => _dirty = true;

        public void Toggle() { if (IsOpen) Close(); else Open(); }

        /// <summary>Opens the map, on <paramref name="clubId"/> if given (League and Clubs tabs link here).</summary>
        public void Open(string clubId = null)
        {
            if (_window == null || TrainingHallUI.BlockedByYourGame() || _sim.GameOver) return;
            if (_hud != null)
            {
                _hud.HidePanel();
                if (_hud.build != null && _hud.build.IsActive) _hud.build.SetActive(false);
                if (_hud.club != null) _hud.club.Close();
            }
            _confirm = null;
            _selected = clubId ?? _selected ?? _sim.MapClubOf(_sim.MainFacility)?.Id ?? RegionClubs.HomeId;
            _window.SetActive(true);
            _dirty = _centre = true;
        }

        public void Close() { if (_window != null) _window.SetActive(false); }

        void Update()
        {
            bool bar = _visitWanted && !(_hud != null && _hud.club != null && _hud.club.IsOpen); // the CLUB window needs its place
            if (_visitBar.activeSelf != bar) _visitBar.SetActive(bar);
            if (bar) RefreshVisitBar();
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            var mouse = Mouse.current;
            if (mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f && RectTransformUtility.RectangleContainsScreenPoint(_viewport, mouse.position.ReadValue()))
                Zoom(mouse.scroll.ReadValue().y > 0f ? 1.1f : 1f / 1.1f);
            Pinch();
            if (_zoom < LowestZoom(_viewport.rect.size) - 0.001f) Zoom(1f); // first shown, or the device was unfolded
            var ptr = PointerInput.Current;
            if (_dirty && !(ptr.active && (ptr.isDown || ptr.releasedThisFrame))) { _dirty = false; Refresh(); }
        }

        float _pinch = -1f;

        void Pinch()
        {
            var ts = Touchscreen.current;
            if (ts == null || ts.touches.Count < 2 || !ts.touches[0].press.isPressed || !ts.touches[1].press.isPressed) { _pinch = -1f; _scroll.enabled = true; return; }
            float d = Vector2.Distance(ts.touches[0].position.ReadValue(), ts.touches[1].position.ReadValue());
            _scroll.enabled = false;
            if (_pinch > 1f) Zoom(d / _pinch);
            _pinch = d;
        }

        /// <summary>UI-016: the map always fills its window, also on squarer screens.</summary>
        public static float LowestZoom(Vector2 view) => Mathf.Min(MaxZoom, Mathf.Max(MinZoom, view.x / MapWidth, view.y / MapHeight));

        void Zoom(float by)
        {
            float z = Mathf.Clamp(_zoom * by, LowestZoom(_viewport.rect.size), MaxZoom);
            if (Mathf.Approximately(z, _zoom)) return;
            var centre = MapPointAtCentre();
            _zoom = z;
            Layout();
            CentreOn(centre);
        }

        Vector2 MapPointAtCentre()
        {
            var size = _map.rect.size; var view = _viewport.rect.size;
            var bottomLeft = _map.anchoredPosition; // pivot and anchor at the bottom left
            return new Vector2((view.x * 0.5f - bottomLeft.x) / size.x, (view.y * 0.5f - bottomLeft.y) / size.y);
        }

        void CentreOn(Vector2 p)
        {
            var size = _map.rect.size; var view = _viewport.rect.size;
            float x = Mathf.Clamp(view.x * 0.5f - p.x * size.x, Mathf.Min(0f, view.x - size.x), 0f);
            float y = Mathf.Clamp(view.y * 0.5f - p.y * size.y, Mathf.Min(0f, view.y - size.y), 0f);
            _scroll.StopMovement();
            _map.anchoredPosition = new Vector2(x, y);
        }

        void Layout()
        {
            _map.sizeDelta = new Vector2(MapWidth, MapHeight) * _zoom;
            bool names = _zoom >= 0.7f;
            foreach (var p in _pins)
                p.tag.gameObject.SetActive(names || p.club.Id == _selected || p.club.Ours);
        }

        // ---------------------------------------------------------------- Window

        void BuildWindow(Transform root)
        {
            var img = Img("RegionMap", root, new Color(0.05f, 0.12f, 0.32f, 1f));
            _window = img.gameObject;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;

            var bar = Row("Header", rt, 10);
            var brt = (RectTransform)bar.transform;
            brt.anchorMin = new Vector2(0, 1); brt.anchorMax = new Vector2(1, 1); brt.pivot = new Vector2(0.5f, 1);
            brt.sizeDelta = new Vector2(-40, 56); brt.anchoredPosition = new Vector2(0, -8);
            ArcadeKit.HeaderRibbon(bar.transform, "REGION", 210, 76, 14, 12);
            _filterImages = new Image[Filters.Length];
            for (int i = 0; i < Filters.Length; i++)
            {
                int f = i;
                var b = Btn("Filter_" + Filters[i], bar.transform, Filters[i], 18, ButtonDark, () => { _filter = f; _dirty = true; }, out var lbl);
                Size(b.gameObject, Mathf.Clamp(lbl.GetPreferredValues(Loc.T(Filters[i])).x + 34f, 80f, 170f), 48);
                _filterImages[i] = b.GetComponent<Image>();
            }
            NewRect("Spacer", bar.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _money = SingleLine(Txt("Money", bar.transform, 26, TextAnchor.MiddleRight, FontStyle.Bold, Gold));
            Size(_money.gameObject, 220, 48);
            Size(Btn("Close", bar.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 56, 48);

            _viewport = NewRect("Viewport", rt);
            _viewport.anchorMin = Vector2.zero; _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(20, 16); _viewport.offsetMax = new Vector2(-(CardWidth + 36), -72);
            _viewport.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.36f, 0.48f);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _map = NewRect("Map", _viewport);
            _map.anchorMin = _map.anchorMax = _map.pivot = Vector2.zero;
            var picture = _map.gameObject.AddComponent<Image>();
            picture.sprite = Resources.Load<Sprite>("UI/RegionMap");
            picture.color = picture.sprite != null ? Color.white : new Color(0.42f, 0.58f, 0.38f);
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _map; _scroll.viewport = _viewport;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 0f; // the wheel zooms

            BuildTownNames();
            foreach (var c in _sim.MapClubs) _pins.Add(BuildPin(c));

            var zoom = NewRect("Zoom", rt);
            Place(zoom, new Vector2(0, 0), new Vector2(0, 0), new Vector2(36, 32), new Vector2(64, 138));
            var zv = zoom.gameObject.AddComponent<VerticalLayoutGroup>();
            zv.spacing = 10; zv.childControlWidth = zv.childControlHeight = true; zv.childForceExpandHeight = false;
            Size(Btn("In", zoom, "+", 28, ButtonDark, () => Zoom(1.25f), out _).gameObject, 64, 64);
            Size(Btn("Out", zoom, "−", 28, ButtonDark, () => Zoom(0.8f), out _).gameObject, 64, 64);

            var cardBg = ArcadeKit.Window(Img("Card", rt, Color.white), true, false);
            var crt = cardBg.rectTransform;
            crt.anchorMin = new Vector2(1, 0); crt.anchorMax = new Vector2(1, 1); crt.pivot = new Vector2(1, 0.5f);
            crt.sizeDelta = new Vector2(CardWidth, -88); crt.anchoredPosition = new Vector2(-18, -28);
            var cardView = NewRect("CardView", crt);
            cardView.anchorMin = Vector2.zero; cardView.anchorMax = Vector2.one; cardView.offsetMin = new Vector2(18, 16); cardView.offsetMax = new Vector2(-18, -16);
            cardView.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            cardView.gameObject.AddComponent<RectMask2D>();
            _card = NewRect("Content", cardView);
            _card.anchorMin = new Vector2(0, 1); _card.anchorMax = new Vector2(1, 1); _card.pivot = new Vector2(0.5f, 1);
            _card.offsetMin = _card.offsetMax = Vector2.zero;
            var v = _card.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 8; v.childControlWidth = v.childControlHeight = true; v.childForceExpandHeight = false;
            _card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var cs = cardView.gameObject.AddComponent<ScrollRect>();
            cs.content = _card; cs.viewport = cardView; cs.horizontal = false; cs.movementType = ScrollRect.MovementType.Clamped; cs.scrollSensitivity = 30f;
            Layout();
        }

        void BuildTownNames()
        {
            if (_sim.Region.localities == null) return;
            foreach (var l in _sim.Region.localities)
            {
                Vector2 sum = Vector2.zero; int n = 0; float low = 1f;
                foreach (var c in _sim.MapClubs) if (c.Definition.localityId == l.id) { sum += c.Definition.map; low = Mathf.Min(low, c.Definition.map.y); n++; }
                if (n == 0) continue;
                var t = SingleLine(Txt("Town_" + l.id, _map, 22, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(1f, 1f, 1f, 0.95f)));
                t.text = l.displayName.ToUpperInvariant();
                t.characterSpacing = 6f;
                t.raycastTarget = false;
                t.outlineWidth = 0.22f; t.outlineColor = new Color32(20, 30, 40, 255);
                Place(t.rectTransform, new Vector2(sum.x / n, low), new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(320, 30));
            }
        }

        Pin BuildPin(MapClub c)
        {
            var rt = NewRect("Pin_" + c.Id, _map);
            bool crown = c.Definition.tier == ClubTier.Crown;
            Place(rt, c.Definition.map, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * (crown ? 76 : 56));
            var ring = Skin(rt.gameObject.AddComponent<Image>(), "pill");
            ring.color = new Color(0.05f, 0.07f, 0.1f, 0.95f);
            var dot = Skin(Img("Dot", rt, Color.white), "pill");
            dot.raycastTarget = false;
            var drt = dot.rectTransform;
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = Vector2.one * 5; drt.offsetMax = -Vector2.one * 5;
            var icon = Icon(crown ? "reputation" : "hall");
            if (icon != null)
            {
                var im = Img("Icon", drt, Color.white);
                im.sprite = icon; im.raycastTarget = false; im.preserveAspect = true;
                im.rectTransform.anchorMin = Vector2.zero; im.rectTransform.anchorMax = Vector2.one; im.rectTransform.offsetMin = Vector2.one * 8; im.rectTransform.offsetMax = -Vector2.one * 8;
            }
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = ring;
            btn.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); _selected = c.Id; _confirm = null; _dirty = true; });
            // The name on a dark tag above every pin, so neighbours never cover it.
            if (_tags == null)
            {
                _tags = NewRect("Tags", _map);
                _tags.anchorMin = Vector2.zero; _tags.anchorMax = Vector2.one; _tags.offsetMin = _tags.offsetMax = Vector2.zero;
            }
            var tagBg = Skin(Img("Tag_" + c.Id, _tags, new Color(0.05f, 0.07f, 0.1f, 0.78f)), "pill");
            tagBg.raycastTarget = false;
            Place(tagBg.rectTransform, c.Definition.map, new Vector2(0.5f, 0f), new Vector2(0, crown ? 40 : 30), new Vector2(200, 26));
            var label = SingleLine(Txt("Name", tagBg.transform, 16, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            label.raycastTarget = false;
            label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one; label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            return new Pin { club = c, rt = rt, dot = dot, label = label, tag = tagBg.rectTransform, tagBg = tagBg };
        }

        static int Division(MapClub c) => c.Team != null ? c.Team.Division : c.Definition.StartDivision;

        Color ColourOf(MapClub c) => c.Ours ? Accent : c.Definition.tier == ClubTier.Crown ? DivisionColours[4] : DivisionColours[Division(c)];

        bool Matches(MapClub c)
        {
            switch (_filter)
            {
                case 0: return true;
                case 1: return c.Ours;
                case 6: return !c.Ours && _sim.Ledger.CanAfford(c.NextPrice); // ECO-006: the next stage
                default: return c.Team != null && Division(c) == _filter - 2;
            }
        }

        void Refresh()
        {
            _money.text = TrainingHallUI.MoneyText(_sim.Ledger.Money);
            for (int i = 0; i < _filterImages.Length; i++) _filterImages[i].color = i == _filter ? Accent : ButtonDark;
            foreach (var p in _pins)
            {
                bool on = Matches(p.club), chosen = p.club.Id == _selected;
                var col = ColourOf(p.club);
                p.dot.color = on || chosen ? col : new Color(col.r * 0.5f, col.g * 0.5f, col.b * 0.5f, 0.55f);
                string name = NameOf(p.club);
                if (p.label.text != name) { p.label.text = name; p.tag.sizeDelta = new Vector2(p.label.GetPreferredValues(Loc.T(name)).x + 22f, 26f); }
                p.tagBg.color = new Color(0.05f, 0.07f, 0.1f, on || chosen ? 0.82f : 0.4f);
                p.label.color = on || chosen ? (p.club.Ours ? Accent : Color.white) : new Color(1, 1, 1, 0.45f);
                p.rt.localScale = Vector3.one * (chosen ? 1.25f : 1f);
                if (chosen) { p.rt.SetAsLastSibling(); p.tag.SetAsLastSibling(); }
            }
            _tags.SetAsLastSibling();
            Layout();
            var sel = _sim.MapClubById(_selected);
            if (_centre) { _centre = false; Canvas.ForceUpdateCanvases(); if (sel != null) CentreOn(sel.Definition.map); }
            BuildCard(sel);
        }

        /// <summary>A pin's name: our halls by their own name, others by their club's.</summary>
        string NameOf(MapClub c)
        {
            var hall = _sim.HallOf(c);
            return hall != null ? (c.Definition.home ? _sim.Club.Name : hall.DisplayName) : c.Name;
        }

        // ---------------------------------------------------------------- Club card

        void BuildCard(MapClub c)
        {
            for (int i = _card.childCount - 1; i >= 0; i--) { var g = _card.GetChild(i).gameObject; g.SetActive(false); Destroy(g); }
            if (c == null) { Line("Tap a club on the map.", 20, Muted); return; }
            var hall = _sim.HallOf(c);
            var town = _sim.Locality(c.Definition.localityId);
            var size = _sim.Region.Size(c.Definition.size);
            var lg = _sim.League;
            Line(NameOf(c), 28, c.Ours ? Accent : Color.white, FontStyle.Bold);
            string state = hall == null ? "Run by the computer" : hall == _sim.MainFacility ? "Your main club" : hall.Tenure == HallTenure.Rented ? "Your club (rented hall)" : "Your club";
            Line($"{town?.displayName}  ·  {state}", 18, Muted);
            if (c.Definition.tier == ClubTier.Crown)
            {
                Line("The finest club in the world: a hall of its own kind on the waterfront.", 18, Gold, FontStyle.Italic);
                Line("Only its owner has: the star academy · the Grand Masters · VIP members and spa · a TV studio · robots that play · LED, marble and gold floors", 16, Color.white);
            }
            if (c.NextStage != null) { Separator(_card); StageButtons(c); } // ECO-006: first, so it needs no scrolling

            if (c.Team != null && _sim.LeagueEnabled)
            {
                Separator(_card);
                Pair("League", lg.Settings.divisions[c.Team.Division].title + (lg.Started ? $", {League.Ordinal(lg.Position(c.Team.Id))}" : ""));
                Pair("Team strength", $"{lg.RivalStrength(c.Team):0}  <color=#{Hex(Muted)}>(yours {lg.OurStrength(_sim.Club):0})</color>");
                var best = League.Best(c.Team, 3);
                Line(string.Join("  ·  ", best.ConvertAll(p => $"{p.Name} {p.Skill:0}")), 16, Muted);
            }
            Separator(_card);
            if (hall != null) OwnFacts(c, hall, size); else ComputerFacts(c, size);
            Separator(_card);
            if (hall != null) OwnButtons(c, hall); else ComputerButtons(c);
        }

        void OwnFacts(MapClub c, FacilityState hall, HallSizeDefinition size)
        {
            Pair("Hall", $"{size.label}, level {hall.Level}, {hall.Tables} tables");
            Pair("Members", $"{hall.Members}  <color=#{Hex(Muted)}>(people here who'd join: {_sim.LocalityPotential(hall.LocalityId)})</color>");
            int net = _sim.RunningDayOf(hall).Net; // KI-147: wages and head office included
            Pair("Earns", $"<color=#{Hex(net >= 0 ? Positive : Negative)}>{(net >= 0 ? "+" : "−")}${Math.Abs(net):N0} a day</color>");
            Pair("Rooms", RoomList(hall));
            if (hall.Tenure == HallTenure.Rented) Pair("Rent", hall.NoticeEndDay >= 0 ? $"closes on day {hall.NoticeEndDay}" : $"${hall.RentPerDay:N0} a day");
        }

        void ComputerFacts(MapClub c, HallSizeDefinition size)
        {
            if (c.Sold != null)
            {
                Pair("Hall", $"{size.label}, level {c.Sold.level}: as you left it");
                Pair("Members", $"{c.Sold.members}");
            }
            else
            {
                var b = _sim.Blueprint(c);
                Pair("Hall", $"{size.label}, level {b.Level}, {b.Tables} tables");
                Pair("Members", $"about {ClubBlueprints.EstimatedMembers(b, _sim.MainFacility.Definition)}");
                var rooms = new List<string> { "reception", "changing room" };
                foreach (var id in b.Rooms) { var t = _sim.MainFacility.RoomRules.FindTemplate(id); if (t != null) rooms.Add(t.displayName.ToLowerInvariant()); }
                Pair("Rooms", string.Join(", ", rooms));
                int staff = 0, wages = 0;
                foreach (var s in b.Staff) { staff += s.count; wages += s.count * _sim.Club.StaffJobRules(s.job).WageFor(s.stars); }
                foreach (var k in b.Coaches) wages += _sim.Club.MarketWage(k.role, k.stars);
                Pair("Staff", $"{staff} staff, {b.Coaches.Count} coach{(b.Coaches.Count == 1 ? "" : "es")} (wages ${wages:N0} a day)");
            }
            Pair("Price", $"<b><color=#{Hex(Gold)}>${c.Price:N0}</color></b>");
            // SHOP-001: what owning it would open in the shop.
            int step = ShopSteps.After(_sim, c);
            if (step <= _sim.ShopStep) return;
            var news = ShopEntry.All(_boot).FindAll(e => e.step > _sim.ShopStep && e.step <= step);
            if (news.Count == 0) return;
            news.Sort((a, b) => b.step.CompareTo(a.step));
            Pair("New in the shop", $"<color=#{Hex(Positive)}>{string.Join(", ", news.GetRange(0, Math.Min(4, news.Count)).ConvertAll(e => Loc.T(e.name)))}{(news.Count > 4 ? $" +{news.Count - 4}" : "")}</color>");
        }

        static string RoomList(FacilityState hall)
        {
            var names = new List<string>();
            var counts = new Dictionary<string, int>();
            foreach (var lay in hall.RoomLayouts)
                foreach (var r in lay.Rooms)
                {
                    if (!r.HasPurpose) continue;
                    string n = lay.Title(r).ToLowerInvariant();
                    if (counts.ContainsKey(n)) counts[n]++; else { counts[n] = 1; names.Add(n); }
                }
            return names.Count > 0 ? string.Join(", ", names.ConvertAll(n => counts[n] > 1 ? $"{n} ×{counts[n]}" : n)) : "none";
        }

        void ComputerButtons(MapClub c)
        {
            Button("Visit", "VISIT IN 3D", ButtonBlue, _boot.CanVisit(c), () => _boot.Visit(c));
            if (c.NextStage != null) return; // ECO-006: paid higher up on the card
            bool can = _sim.CanBuyClub(c, out string why);
            bool asked = _confirm == "buy:" + c.Id;
            Button("Buy", asked ? $"CONFIRM: PAY ${c.Price:N0}" : $"BUY  ${c.Price:N0}", asked ? Positive * 0.7f : Accent, can, () => Buy(c));
            if (!can) Line(why, 17, Warning);
            Line(c.Team != null ? "You get the building with everything in it, its members, staff and coaches, and its league team, which plays on under its own name."
                                : "You get the hall back with everything in it.", 16, Muted);
        }

        /// <summary>ECO-006: a club paid in stages: what is paid, what each stage brings, and the button for the next one.</summary>
        void StageButtons(MapClub c)
        {
            int paid = c.StagesPaid, all = c.StageCount;
            Line($"Bought in {all} stages. Each one helps your club at once.", 17, Color.white);
            for (int i = 0; i < all; i++)
            {
                var s = c.Definition.stages[i];
                Line($"{i + 1}  <b>{s.title}</b>{(i < paid ? " (paid)" : "")}: {s.BenefitText}", 16, i < paid ? Positive : i == paid ? Gold : Muted);
            }
            if (paid > 0) Pair("Left to pay", $"${c.LeftToPay:N0}");
            bool can = _sim.CanPayStage(c, out string why), asked = _confirm == "buy:" + c.Id;
            Button("Buy", asked ? $"CONFIRM: PAY ${c.NextPrice:N0}" : $"PAY STAGE {paid + 1}  ${c.NextPrice:N0}", asked ? Positive * 0.7f : Accent, can, () => Buy(c));
            if (!can) Line(why, 17, Warning);
            Line(paid == all - 1 ? "You get the building with everything in it, its members, staff and coaches, and its league team, which plays on under its own name."
                                 : "Paid stages can't be sold back. The last one makes the club yours.", 16, Muted);
        }

        /// <summary>Buys the club, or pays its next stage (the first tap asks). Also used by the visit bar.</summary>
        void Buy(MapClub c)
        {
            if (_confirm != "buy:" + c.Id) { _confirm = "buy:" + c.Id; _dirty = true; return; }
            _confirm = null;
            _dirty = true;
            var stage = c.NextStage; // ECO-006
            FacilityState hall; string reason;
            int price = c.Price;
            bool ok = stage != null ? _sim.TryPayStage(c.Id, out hall, out reason) : _sim.TryBuyClub(c.Id, out hall, out reason);
            if (!ok) { ClubAudio.Ui(Sfx.UiError); _hud?.Toast(reason); return; }
            ClubAudio.Ui(Sfx.UiCash);
            if (hall == null) { _hud?.Toast($"{stage.title} paid: {stage.BenefitText}."); return; } // a stage before the last
            Close();
            _boot.EndVisit(hall);
            if (_hud == null || _hud.club == null || !_hud.club.Desk.Post(NewsDesk.ClubBought(_sim, hall, c, price))) _hud?.Toast($"{hall.DisplayName} is yours!"); // UI-018
        }

        void OwnButtons(MapClub c, FacilityState hall)
        {
            bool shown = _hud != null && _hud.ShownHall == hall, main = hall == _sim.MainFacility;
            Button("Show", shown ? "SHOWN NOW" : "SHOW", ButtonBlue, !shown, () => { Close(); _boot.ShowHall(hall); });
            if (!main)
            {
                Button("Main", "MAKE MAIN CLUB", ButtonDark, true, () =>
                {
                    if (_sim.TrySetMainHall(hall.Id, out string why)) { ClubAudio.Ui(Sfx.UiConfirm); _hud?.Toast($"The squad now trains at {hall.DisplayName}"); }
                    else _hud?.Toast(why);
                });
                Line(_sim.TeamIn(hall) != null ? "This club's own team trains here. Your main squad trains in the main club." : "The squad and its performance coaches train in the main club.", 16, Muted);
            }
            bool last = _sim.IsLastHall(hall), asked = _confirm == "sell:" + c.Id;
            if (hall.Tenure == HallTenure.Rented)
            {
                bool given = hall.NoticeEndDay >= 0;
                Button("Sell", given ? "NOTICE GIVEN" : asked ? "CONFIRM NOTICE" : "GIVE NOTICE", asked ? ArcadeKit.CloseRed * 0.9f : ButtonDark, !given, () => Sell(c, hall));
            }
            else
            {
                int value = _sim.SaleValue(hall);
                Button("Sell", asked ? (last ? $"END THE GAME: SELL FOR ${value:N0}" : $"CONFIRM SALE  ${value:N0}") : $"SELL  ${value:N0}", asked ? ArcadeKit.CloseRed * 0.9f : ButtonDark, true, () => Sell(c, hall));
            }
            if (last)
                Line(asked ? "<b>This is your only club. Leaving it is GAME OVER:</b> you start again from the beginning with a new club. Your money is kept."
                           : "Your only club: leaving it ends the game. Your money is kept for a new start.", asked ? 19 : 16, asked ? Negative : Warning);
            else if (asked) Line(c.Team != null ? "Its members, staff, coaches and league team go with it." : "Its members and staff go with it. The squad plays on from your main club.", 16, Warning);
            if (last && StagesLost(out int lost)) Line($"The ${lost:N0} you paid for Crown Bay is lost with the game.", 16, Warning); // ECO-006
            if (!last && asked && c.HasStages) Line("The benefits of its stages end too. Buying it back starts from stage 1.", 16, Warning);
        }

        /// <summary>ECO-006: money in stages of a club that isn't ours yet.</summary>
        bool StagesLost(out int paid)
        {
            paid = 0;
            foreach (var m in _sim.MapClubs) if (!m.Ours) paid += m.Price - m.LeftToPay;
            return paid > 0;
        }

        void Sell(MapClub c, FacilityState hall)
        {
            if (_confirm != "sell:" + c.Id) { _confirm = "sell:" + c.Id; _dirty = true; return; }
            _confirm = null;
            _dirty = true;
            bool rented = hall.Tenure == HallTenure.Rented;
            string name = hall.DisplayName;
            int value = _sim.SaleValue(hall);
            if (!_sim.TryLeaveHall(hall.Id, out string reason)) { ClubAudio.Ui(Sfx.UiError); _hud?.Toast(reason); return; }
            ClubAudio.Ui(rented ? Sfx.UiConfirm : Sfx.UiCash);
            if (_sim.GameOver) { Close(); return; }
            _hud?.Toast(rented ? $"Notice given: {name} closes on day {hall.NoticeEndDay}" : $"Sold {name} for ${value:N0}");
        }

        void Line(string text, int size, Color colour, FontStyle style = FontStyle.Normal)
        {
            var t = Txt("Line", _card, size, TextAnchor.UpperLeft, style, colour);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.text = text;
        }

        void Pair(string name, string value) => Line($"<color=#{Hex(Muted)}>{name}</color>   {value}", 18, Color.white);

        void Button(string name, string label, Color colour, bool on, Action act)
        {
            var b = Btn(name, _card, label, 21, on ? colour : new Color(0.16f, 0.18f, 0.23f), act, out var lbl, null);
            b.interactable = on;
            if (!on) lbl.color = Muted;
            b.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
        }

        // ---------------------------------------------------------------- Visiting

        void BuildVisitBar(Transform root)
        {
            var img = Panel(Img("VisitBar", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.96f)));
            _visitBar = img.gameObject;
            Place(img.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(1180, 92));
            var h = _visitBar.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 16, 12, 12); h.spacing = 14; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = false;
            _visitText = Txt("Text", _visitBar.transform, 22, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
            _visitText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _visitBuy = Btn("Buy", _visitBar.transform, "BUY", 22, Accent, () => { if (_boot.Visited != null) Buy(_boot.Visited); }, out _visitBuyLabel, null);
            Size(_visitBuy.gameObject, 330, 64);
            Size(Btn("Map", _visitBar.transform, "MAP", 22, ButtonBlue, () => { var c = _boot.Visited; _boot.EndVisit(); Open(c?.Id); }, out _).gameObject, 120, 64);
            Size(Btn("Leave", _visitBar.transform, "LEAVE", 22, ButtonDark, () => _boot.EndVisit(), out _, Sfx.UiBack).gameObject, 140, 64);
        }

        bool _visitWanted;

        /// <summary>The club being visited (null: none).</summary>
        public MapClub Visited => _boot != null ? _boot.Visited : null;

        public void ShowVisitBar(bool on)
        {
            if (_visitBar == null) return;
            _confirm = null;
            _visitWanted = on;
            _visitBar.SetActive(on);
        }

        void RefreshVisitBar()
        {
            var c = _boot.Visited;
            if (c == null) { ShowVisitBar(false); return; }
            var stage = c.NextStage; // ECO-006
            string why;
            bool can = stage != null ? _sim.CanPayStage(c, out why) : _sim.CanBuyClub(c, out why), asked = _confirm == "buy:" + c.Id;
            string look = stage != null ? $"stage {c.StagesPaid + 1} of {c.StageCount}, {stage.title}: {stage.BenefitText}" : "look around: everything you see comes with the club";
            string text = $"<color=#{Hex(Accent)}><b>Visiting {c.Name}</b></color>\n<size=18><color=#{Hex(Muted)}>{_sim.Locality(c.Definition.localityId)?.displayName}  ·  {(can ? look : why)}</color></size>";
            if (_visitText.text != text) _visitText.text = text;
            string label = asked ? $"CONFIRM  ${c.NextPrice:N0}" : stage != null ? $"PAY STAGE {c.StagesPaid + 1}  ${c.NextPrice:N0}" : $"BUY  ${c.Price:N0}";
            if (_visitBuyLabel.text != label) _visitBuyLabel.text = label;
            _visitBuy.interactable = can;
        }
    }
}
