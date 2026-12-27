using System.Linq;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// ROOM-008: ready-made rooms. Walls tool (or SHOP → Ready-made rooms): pick one, its outline goes on a free spot next
    /// to the hall; move it (mouse: hover, touch: tap), turn it (R / Rotate) and Build: walls, a way in, name plate, floor
    /// and furniture in one go, for one price. Plans and builds through <see cref="RoomTemplates"/>.
    /// </summary>
    public partial class RoomsUI
    {
        RoomTemplate _template;
        int _tplRot;
        Vector2Int _tplAt;
        bool _tplHas;
        (string, Vector2Int, int, int, int) _tplKey;
        TemplatePlan _tplPlan;

        /// <summary>The picture of a ready-made room (rendered by Trainoro → Rooms → Build Room Kit), or null.</summary>
        public static Sprite TemplateIcon(RoomTemplate t) => t != null ? Resources.Load<Sprite>($"RoomTemplates/Icon_template.{t.id}") : null;

        /// <summary>SHOP → Ready-made rooms: the editor is open (BuildUI opened it); start placing <paramref name="id"/>.</summary>
        public void BeginTemplate(string id)
        {
            if (!IsOpen || _shop) return;
            var t = _hall.State.RoomRules.FindTemplate(id);
            if (t == null) return;
            if (_tool != Tool.Build) { _tool = Tool.Build; ClearDesign(); }
            PickTemplate(t);
        }

        void PickTemplate(RoomTemplate t)
        {
            _selected = null;
            _selection?.Hide();
            _template = t;
            _mode = Mode.Template;
            _hasRun = false;
            _tplRot = 0;
            _tplKey = default;
            _tplHas = AutoSpot(t, out var zone, out _tplAt, out _tplRot);
            if (_tplHas)
            {
                SetZone(zone);
                var orbit = FindFirstObjectByType<OrbitCameraController>();
                if (orbit != null && _rooms != null)
                    orbit.JumpTo(_hall.transform.TransformPoint(_rooms.PlotToLocal(_tplAt.x + t.WidthFor(_tplRot) / 2f, _tplAt.y + t.DepthFor(_tplRot) / 2f) + Vector3.up * 0.8f));
            }
            Refresh();
        }

        /// <summary>A first spot that works: a plot (or the hall floor) where it fits, a side on the hall first.</summary>
        bool AutoSpot(RoomTemplate t, out RoomLayout zone, out Vector2Int at, out int rot)
        {
            var f = _hall.State;
            zone = null; at = default; rot = 0;
            bool found = false;
            var zones = new System.Collections.Generic.List<RoomLayout>(f.PlotLayouts);
            if (f.HallRooms != null) zones.Add(f.HallRooms);
            foreach (var z in zones)
                for (int r = 0; r < 2; r++)
                {
                    int w = t.WidthFor(r), d = t.DepthFor(r);
                    for (int y = 0; y + d <= z.Plot.depth; y++)
                        for (int x = 0; x + w <= z.Plot.width; x++)
                        {
                            var p = RoomTemplates.Plan(f, z, t, x, y, r, _sim.Ledger);
                            if (!p.Ok && (p.Walls == null || !p.Walls.Ok)) continue; // money aside, does it fit?
                            if (!found) { found = true; zone = z; at = new Vector2Int(x, y); rot = r; }
                            if (p.WayIn || RoomTemplates.LikelyWayIn(z, x, y, w, d)) { zone = z; at = new Vector2Int(x, y); rot = r; return true; } // a door fits there
                        }
                }
            return found;
        }

        /// <summary>Puts the template's outline centred on a hall-local point (snapped to the 1 m grid, inside the zone).</summary>
        void TemplateAt(Vector3 local)
        {
            if (_template == null) return;
            var p = _rooms.PlotAt(local);
            var plot = Layout.Plot;
            int w = _template.WidthFor(_tplRot), d = _template.DepthFor(_tplRot);
            _tplAt = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(p.x - w / 2f), 0, Mathf.Max(0, plot.width - w)),
                                    Mathf.Clamp(Mathf.RoundToInt(p.y - d / 2f), 0, Mathf.Max(0, plot.depth - d)));
            _tplHas = true;
        }

        void TemplateRotate()
        {
            if (_template == null) return;
            // Turn about its centre.
            float cx = _tplAt.x + _template.WidthFor(_tplRot) / 2f, cy = _tplAt.y + _template.DepthFor(_tplRot) / 2f;
            _tplRot ^= 1;
            ClubAudio.Ui(Sfx.UiClick);
            if (_tplHas) TemplateAt(_rooms.PlotToLocal(cx, cy));
        }

        /// <summary>The plan for the outline where it is now (cached).</summary>
        TemplatePlan TemplatePlanNow()
        {
            if (_template == null || !_tplHas) return null;
            var key = (_template.id, _tplAt, _tplRot, Layout.Version * 8 + ZoneKey, _sim.Ledger.Money);
            if (_tplPlan == null || !_tplKey.Equals(key))
            {
                _tplKey = key;
                _tplPlan = RoomTemplates.Plan(_hall.State, Layout, _template, _tplAt.x, _tplAt.y, _tplRot, _sim.Ledger);
            }
            return _tplPlan;
        }

        void ConfirmTemplate()
        {
            var t = _template;
            if (t == null || !_tplHas) return;
            var f = _hall.State;
            var zone = Layout;
            var lookup = _sim.EquipmentLookup ?? (System.Func<string, EquipmentDefinition>)(id => f.RoomRules.FindItem(id));
            if (!RoomTemplates.TryBuild(f, zone, t, _tplAt.x, _tplAt.y, _tplRot, _sim.Ledger, lookup, out var room, out bool wayIn, out string reason))
            { Fail(reason); return; }
            ClubAudio.Ui(Sfx.UiCash);
            string title = zone.Title(room);
            string when = room.IsBuilt ? "ready" : $"ready in {room.DaysLeft} day{(room.DaysLeft == 1 ? "" : "s")}";
            Toast($"{title} ({t.WidthFor(_tplRot)}×{t.DepthFor(_tplRot)} m): {when}" + (wayIn ? "" : " · no door fitted: add one with Doors"));
            _template = null;
            _tplHas = false;
            ToBrowse(room);
        }

        string TemplateBarText(bool touch)
        {
            var t = _template;
            if (t == null) return "";
            string head = $"<b>{t.displayName}</b> {t.WidthFor(_tplRot)}×{t.DepthFor(_tplRot)} m";
            if (!_tplHas) return $"{head}: {(touch ? "tap" : "point at")} a free spot on a plot or the hall floor.";
            var p = TemplatePlanNow();
            string how = touch ? "Tap to move it · Rotate turns it · Build to buy" : "Move the mouse · R turns it · click to build";
            if (p == null) return head;
            string cost = $"<color=#{Hex(Gold)}>{(p.Cost > 0 ? $"${p.Cost:N0}" : $"~${RoomTemplates.ListPrice(t, _hall.State.RoomRules):N0}")}</color>";
            string days = p.Walls != null && p.Walls.Days > 0 ? $" · walls {p.Walls.Days} day{(p.Walls.Days == 1 ? "" : "s")}" : "";
            string noDoor = p.WayIn ? "" : $"\n<color=#{Hex(Warning)}>No door fits here (not next to the hall, or hall equipment in front): add one with Doors afterwards, or move it</color>";
            return p.Ok ? $"{head} · {cost}{days} · walls, door, floor, name plate and furniture{noDoor}\n<size=18>{how}</size>"
                        : $"{head} · {cost}\n<color=#{Hex(Negative)}>{p.Reason}</color>  <size=18>{how}</size>";
        }

        /// <summary>The Walls tool's list: ready-made rooms (picture, size, price) under the wall cards.</summary>
        void TemplateCards()
        {
            var f = _hall.State;
            var r = f.RoomRules;
            var head = Txt("ReadyMade", _content, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            head.text = "Ready-made rooms";
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            foreach (var t in r.Templates.OrderBy(t => (RoomTemplates.CanSell(f, t, out _) ? 0 : 100) + RoomTemplates.StepOf(t, r))) // SHOP-001: locked ones last
            {
                var tt = t;
                string why = TemplateLock(f, t);
                var def = r.Find(t.purpose);
                bool open = RoomTemplates.CanSell(f, t, out string need);
                string what = t.purpose == RoomType.Room ? "walls and a door: you choose the rest" : TemplateContents(r, t, def);
                var card = Card($"<b>{t.displayName}</b>  <color=#{Hex(Gold)}>~${RoomTemplates.ListPrice(t, r):N0}</color>  <color=#{Hex(Muted)}>{t.width}×{t.depth} m</color>\n" +
                                $"<size=18><color=#{Hex(Muted)}>{what}</color>{(why != null ? $"\n<color=#{Hex(open ? Negative : Gold)}>{why}</color>" : "")}</size>",
                                _mode == Mode.Template && _template == t, why != null,
                                () => { if (open) PickTemplate(tt); else ShowLocked(ShopEntry.RoomId(tt), tt.displayName, TemplateIcon(tt), RoomTemplates.StepOf(tt, r), need); });
                var icon = TemplateIcon(t);
                if (icon != null)
                {
                    var img = Img("Picture", card.transform, Color.white);
                    img.sprite = icon;
                    img.preserveAspect = true;
                    img.raycastTarget = false;
                    img.gameObject.AddComponent<LayoutElement>().preferredHeight = 150;
                    img.transform.SetAsFirstSibling();
                }
            }
        }

        void ShowLocked(string id, string name, Sprite icon, int step, string need) =>
            ShopStepUI.ShowLocked(FindAnyObjectByType<GameBootstrap>(), id, name, icon, step, need);

        /// <summary>Why the club can't have this ready-made room now (null: it can, money aside).</summary>
        public static string TemplateLock(FacilityState f, RoomTemplate t)
        {
            if (!RoomTemplates.CanSell(f, t, out string locked)) return locked; // SHOP-001, REGION-001
            var def = f.RoomRules.Find(t.purpose);
            if (t.purpose == RoomType.Room || def == null) return null;
            if (def.maxCount > 0 && f.RoomCount(t.purpose) >= def.maxCount)
                return def.maxCount == 1 ? $"The club has a {def.displayName.ToLowerInvariant()} already" : $"At most {def.maxCount} of these";
            return null;
        }

        /// <summary>"30 seats · 19 items: competition table, stands…".</summary>
        public static string TemplateContents(RoomSettings r, RoomTemplate t, RoomTypeDef def)
        {
            int units = 0, items = 0;
            var names = new System.Collections.Generic.List<string>();
            foreach (var it in t.items)
            {
                var d = r.FindItem(it.id);
                if (d == null) continue;
                int n = Mathf.Max(1, it.count);
                items += n;
                if (def != null && def.capacityRole != RoomRole.None && d.roomRole == def.capacityRole) units += n * Mathf.Max(1, d.roomUnits);
                string name = n > 1 ? $"{n} × {d.displayName.ToLowerInvariant()}" : d.displayName.ToLowerInvariant();
                if (!names.Contains(name)) names.Add(name);
            }
            string cap = units > 0 && def != null && !string.IsNullOrEmpty(def.unitName) ? $"{units} {def.unitName} · " : "";
            return $"{cap}{items} item{(items == 1 ? "" : "s")}: {string.Join(", ", names)}";
        }
    }
}
