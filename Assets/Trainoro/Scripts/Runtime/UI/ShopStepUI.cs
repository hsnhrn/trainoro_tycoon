using System.Collections.Generic;
using System.Linq;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>SHOP-001: one thing the shop can unlock: an item, a ready-made room, or a part of the hall's look.</summary>
    public readonly struct ShopEntry
    {
        public readonly string id, name;
        public readonly int step;
        public readonly Sprite icon;
        public ShopEntry(string id, string name, int step, Sprite icon) { this.id = id; this.name = name; this.step = step; this.icon = icon; }

        public static string RoomId(RoomTemplate t) => "template." + t.id;

        /// <summary>Everything, in shop order. Rooms after the items, the hall's look last.</summary>
        public static List<ShopEntry> All(EquipmentCatalog catalog, RoomSettings rules)
        {
            var list = new List<ShopEntry>();
            var items = new HashSet<EquipmentDefinition>();
            void Item(EquipmentDefinition d) { if (d != null && items.Add(d)) list.Add(new ShopEntry(d.id, d.displayName, d.unlockStep, d.IconFor(0))); }
            if (catalog != null) foreach (var d in catalog.items) Item(d);
            if (rules != null)
            {
                if (rules.furniture != null) foreach (var d in rules.furniture) Item(d);
                foreach (var t in rules.Templates) if (t.purpose != RoomType.Room) list.Add(new ShopEntry(RoomId(t), t.displayName, RoomTemplates.StepOf(t, rules), RoomsUI.TemplateIcon(t)));
            }
            list.Add(new ShopEntry("look.paint", "Floor colours", FacilityState.PaintStep, Icon("paint")));
            for (int i = 0; i < FacilityState.ExtraNames.Length; i++) list.Add(new ShopEntry("look." + i, FacilityState.ExtraNames[i], FacilityState.ExtraStep((HallExtra)i), Icon("paint")));
            return list;
        }

        public static List<ShopEntry> All(GameBootstrap boot) => All(boot.catalog, boot.Simulation.MainFacility?.RoomRules);
    }

    /// <summary>SHOP-001: "NEW IN THE SHOP" when the club reaches a step, and what a locked card says when it is tapped.</summary>
    public sealed class ShopStepUI : MonoBehaviour
    {
        const int PerRow = 6;
        static ShopStepUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;
        GameBootstrap _boot;
        float _speedBefore = -1f;
        Sprite _picture;

        static ShopStepUI New(GameBootstrap boot)
        {
            _open = new GameObject("ShopStepUI").AddComponent<ShopStepUI>();
            _open._boot = boot;
            return _open;
        }

        /// <summary>The club went from step <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static void ShowNew(GameBootstrap boot, int from, int to)
        {
            if (_open != null || boot == null || boot.Simulation == null) return;
            var news = ShopEntry.All(boot).Where(e => e.step > from && e.step <= to).OrderByDescending(e => e.step).ToList();
            if (news.Count == 0) return;
            var w = New(boot);
            w._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            var t = w.Window();
            var strip = NewRect("Delivery", t); // UI-018: the van has been here
            strip.gameObject.AddComponent<LayoutElement>().preferredHeight = 204f;
            var club = ClubPicture.Photo(PictureCast.Delivery(boot.Simulation), w.transform, 1176f / 204f, 306); // UI-021
            var pic = club != null ? ArcadeKit.Photo(strip, club.Picture) : ArcadeKit.Crop(strip, w._picture = ArcadeKit.Scene("delivery"), 1176f, 204f);
            Place(pic.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1176f, 204f));
            Line(t, $"STEP {to} OF {ShopSteps.Count}  ·  {ShopSteps.Name(to).ToUpperInvariant()}", 24, Muted, 34f);
            Title3D.Create(t, "NEW IN THE SHOP", 60, TitleLook.Gold).gameObject.AddComponent<LayoutElement>().preferredHeight = 74f;
            Pictures(t, news, 2 * PerRow);
            var row = Buttons(t);
            var close = Btn("Close", row, "LATER", 28, ButtonDark, w.Close, out _, Sfx.UiBack);
            Size(close.gameObject, 300, 88);
            var shop = Btn("OpenShop", row, "OPEN SHOP", 30, Accent, () => { w.Close(); boot.buildUI?.OpenShopNew(); }, out _, Sfx.UiConfirm);
            Size(shop.gameObject, 480, 88);
            Celebrate.Big();
        }

        /// <summary>A locked card: what it needs, what comes with it, and the way there.</summary>
        public static void ShowLocked(GameBootstrap boot, string id, string name, Sprite icon, int step, string need)
        {
            if (_open != null || boot == null || boot.Simulation == null) return;
            var w = New(boot);
            var t = w.Window();
            if (icon != null)
            {
                var box = NewRect("Picture", t);
                box.gameObject.AddComponent<LayoutElement>().preferredHeight = 200f;
                var rays = Img("Rays", box, Color.white); // UI-018: on the bright rays of the shop cards
                rays.sprite = Frame("sunburst"); rays.raycastTarget = false;
                Place(rays.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(456f, 200f));
                var img = Img("Icon", box, Color.white);
                img.sprite = icon; img.preserveAspect = true; img.raycastTarget = false;
                Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 180f));
            }
            Line(t, name, 40, Color.white, 54f);
            var sim = boot.Simulation;
            string what = sim.EquipmentLookup?.Invoke(id)?.description;
            if (!string.IsNullOrEmpty(what))
            {
                var l = Txt("What", t, 24, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white);
                l.text = what;
                l.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;
            }
            Line(t, need, 28, Gold, 40f);
            var also = ShopEntry.All(boot).Where(e => e.step == step && e.id != id).ToList();
            if (step > sim.ShopStep && also.Count > 0)
            {
                Line(t, "Comes with it", 22, Muted, 32f);
                Pictures(t, also, PerRow);
            }
            var row = Buttons(t);
            var close = Btn("Close", row, "CLOSE", 28, ButtonDark, w.Close, out _, Sfx.UiBack);
            Size(close.gameObject, 300, 88);
            bool hall = step <= ShopSteps.HallLevels;
            var go = Btn("Go", row, hall ? "SHOW THE UPGRADE" : "OPEN REGION", 30, Accent, () => { w.Close(); Go(boot, step); }, out _);
            Size(go.gameObject, 480, 88);
        }

        static void Go(GameBootstrap boot, int step)
        {
            var hud = FindAnyObjectByType<TrainingHallUI>();
            if (hud == null) return;
            if (boot.buildUI != null) boot.buildUI.Done();
            if (step <= ShopSteps.HallLevels) { hud.ShowPanel(); hud.ScrollToUpgrade(); return; }
            // The cheapest club that brings the step.
            var sim = boot.Simulation;
            var club = sim.MapClubs.Where(c => !c.Ours && !c.Definition.home && ShopSteps.After(sim, c) >= step).OrderBy(c => c.Price).FirstOrDefault()
                       ?? sim.MapClubs.FirstOrDefault(c => c.Definition.tier == ClubTier.Crown);
            if (hud.region != null) hud.region.Open(club?.Id);
        }

        Transform Window()
        {
            EnsureEventSystem();
            var root = SafeRoot(CreateCanvas("ShopStepCanvas", transform, 46));
            var shade = Img("Shade", root, new Color(0f, 0f, 0f, 0.82f));
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = new Vector2(-400f, -200f); srt.offsetMax = new Vector2(400f, 200f);
            var p = ArcadeKit.Window(Img("Panel", root, Color.white));
            Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 0f));
            VerticalPanel(p, 32, 12);
            return p.transform;
        }

        static void Line(Transform t, string text, int size, Color color, float height)
        {
            var l = SingleLine(Txt("Line", t, size, TextAnchor.MiddleCenter, FontStyle.Bold, color));
            l.text = text;
            l.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        static Transform Buttons(Transform t)
        {
            var row = Row("Buttons", t, 24);
            row.childAlignment = TextAnchor.MiddleCenter;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 100f;
            return row.transform;
        }

        static void Pictures(Transform t, List<ShopEntry> list, int most)
        {
            int shown = list.Count > most ? most - 1 : list.Count; // the last place says how many more
            int cells = list.Count > most ? most : list.Count, rows = (cells + PerRow - 1) / PerRow;
            var grid = NewRect("Pictures", t).gameObject.AddComponent<GridLayoutGroup>();
            float high = rows > 1 && most > PerRow ? 152f : 176f; // under the delivery picture
            grid.cellSize = new Vector2(184f, high);
            grid.spacing = new Vector2(12f, 12f);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = PerRow;
            grid.gameObject.AddComponent<LayoutElement>().preferredHeight = rows * (high + 12f) - 12f;
            for (int i = 0; i < cells; i++)
            {
                var cell = Skin(Img("Cell", grid.transform, Color.white), "card_arcade");
                cell.raycastTarget = false;
                bool more = i >= shown;
                if (!more && list[i].icon != null)
                {
                    var pic = Img("Icon", cell.transform, Color.white);
                    pic.sprite = list[i].icon; pic.preserveAspect = true; pic.raycastTarget = false;
                    var prt = pic.rectTransform;
                    prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(8f, 54f); prt.offsetMax = new Vector2(-8f, -8f);
                }
                var name = Txt("Name", cell.transform, more ? 28 : 18, TextAnchor.MiddleCenter, FontStyle.Bold, more ? Gold : Color.white);
                name.enableAutoSizing = true; name.fontSizeMin = 13f; name.fontSizeMax = more ? 28f : 18f;
                name.text = more ? $"+{list.Count - shown} more" : list[i].name;
                var nrt = name.rectTransform;
                nrt.anchorMin = Vector2.zero; nrt.anchorMax = more ? Vector2.one : new Vector2(1f, 0f);
                nrt.offsetMin = new Vector2(6f, 4f); nrt.offsetMax = new Vector2(-6f, more ? -4f : 52f);
            }
        }

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Close()
        {
            if (_boot != null && _speedBefore >= 0f) _boot.Clock.SetSpeed(_speedBefore);
            ClosedFrame = Time.frameCount;
            _open = null;
            Destroy(gameObject);
        }

        void OnDestroy() { if (_open == this) _open = null; ArcadeKit.Drop(_picture); }
    }
}
