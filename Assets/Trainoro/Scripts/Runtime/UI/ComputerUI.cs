using System.Collections.Generic;
using System.Text;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>HR-001: the club computer's screen: today's pending work (<see cref="ClubTasks"/>), each with its button.</summary>
    public sealed class ComputerUI : MonoBehaviour
    {
        static ComputerUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        GameBootstrap _boot;
        Transform _rows;
        TMP_Text _count, _said;
        string _shown, _sure;
        float _next;
        readonly StringBuilder _sb = new StringBuilder();

        static FacilityState Hall => ClubLifeDirector.Instance != null ? ClubLifeDirector.Instance.ShownHall : null;

        public static void Show(GameBootstrap boot)
        {
            if (_open != null || boot == null || boot.Simulation == null || GameBootstrap.Visiting) return;
            _open = new GameObject("ComputerUI").AddComponent<ComputerUI>();
            _open._boot = boot;
            _open.Build();
        }

        public static void Hide() { if (_open != null) _open.Close(); }

        /// <summary>What is said after a task: "… · +0.5 happiness" (public for tests).</summary>
        public static string DoneText(string said, float bonus)
        {
            string mood = bonus > 0.001f ? $"+{bonus:0.#} happiness" : null;
            return said == null ? "Task done." + (mood != null ? " · " + mood : "") : mood != null ? said + " · " + mood : said;
        }

        void Build()
        {
            EnsureEventSystem();
            var root = SafeRoot(CreateCanvas("ComputerCanvas", transform, 44)); // a letter (45) opens over it
            var shade = Img("Shade", root, new Color(0f, 0f, 0f, 0.35f));
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            var img = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 860));
            var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(28, 28, 18, 22); v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var header = Row("Header", img.transform, 16);
            ArcadeKit.HeaderRibbon(header.transform, "CLUB COMPUTER", 520, 84, 28, 18);
            _count = Txt("Count", header.transform, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Gold);
            _count.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Close", header.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 64, 64);
            Separator(img.transform);

            var viewport = NewRect("Viewport", img.transform);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var content = NewRect("Rows", viewport);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = content.offsetMax = Vector2.zero;
            var list = content.gameObject.AddComponent<VerticalLayoutGroup>();
            list.spacing = 10; list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true; list.childForceExpandHeight = false;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            _rows = content;

            Separator(img.transform);
            _said = Txt("Said", img.transform, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Positive);
            _said.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            var rules = Hall?.HappinessRules;
            if (rules != null) Say($"Finished work makes the members happier: up to +{rules.managerDeskMaxPerDay:0.#} a day.", Muted);
            Refresh();
        }

        void Say(string text, Color color) { _said.text = text; _said.color = color; }

        void Refresh()
        {
            _next = Time.unscaledTime + 0.5f;
            var tasks = ClubTasks.List(_boot.Simulation, Hall);
            _sb.Clear().Append(_sure);
            foreach (var t in tasks) _sb.Append(t.Key).Append(t.Id).Append(t.Title).Append(t.Detail).Append(t.Cost).Append(t.Blocked);
            string now = _sb.ToString();
            if (now == _shown) return;
            _shown = now;
            for (int i = _rows.childCount - 1; i >= 0; i--) { _rows.GetChild(i).gameObject.SetActive(false); Destroy(_rows.GetChild(i).gameObject); }
            _count.text = tasks.Count == 0 ? "" : tasks.Count == 1 ? "1 thing to do" : $"{tasks.Count} things to do";
            if (tasks.Count == 0)
            {
                var none = Txt("None", _rows, 34, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
                none.text = "All done for today.";
                none.gameObject.AddComponent<LayoutElement>().preferredHeight = 300;
            }
            foreach (var t in tasks) TaskRow(t);
        }

        static string IconOf(ClubTaskKind k) => k switch
        {
            ClubTaskKind.Hire => "staff", ClubTaskKind.Wish => "shop", ClubTaskKind.Talk => "talk", ClubTaskKind.Sponsor => "sponsor",
            ClubTaskKind.Transfer => "sell", ClubTaskKind.Letter => "info", ClubTaskKind.Room => "rooms", _ => "warning",
        };

        void TaskRow(ClubTask t)
        {
            var back = Img("Task_" + t.Kind, _rows, new Color(0f, 0f, 0f, 0.22f));
            back.gameObject.AddComponent<LayoutElement>().preferredHeight = 104;
            var row = back.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(18, 14, 8, 8); row.spacing = 14;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            IconIn(back.transform, IconOf(t.Kind), 44, t.Urgent ? Orange : Accent);
            var text = NewRect("Text", back.transform);
            text.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var lines = text.gameObject.AddComponent<VerticalLayoutGroup>();
            lines.childControlWidth = lines.childControlHeight = true; lines.childForceExpandHeight = false; lines.spacing = 2;
            Line(text, t.Title, 23, FontStyle.Bold, Color.white);
            if (!string.IsNullOrEmpty(t.Detail)) Line(text, t.Detail, 20, FontStyle.Normal, Muted);
            if (t.Blocked != null) Line(text, t.Blocked, 19, FontStyle.Normal, Warning);

            if (t.Cost > 0)
            {
                var cost = Txt("Cost", back.transform, 24, TextAnchor.MiddleRight, FontStyle.Bold, Gold);
                cost.text = $"${t.Cost:N0}";
                Size(cost.gameObject, 120, 64);
            }
            if (t.Decline != null) Size(Btn("No", back.transform, t.Decline, 22, ButtonDark, () => Tap(t, false), out _, Sfx.UiBack).gameObject, 180, 68);
            bool sure = _sure == t.Key;
            var b = Btn("Yes", back.transform, sure ? "SURE?" : t.Action, 24, sure ? Orange : ButtonBlue, () => Tap(t, true), out _);
            Size(b.gameObject, 170, 68);
            b.interactable = t.Blocked == null;
        }

        static void Line(Transform into, string text, int size, FontStyle style, Color color)
        {
            var l = Txt("Line", into, size, TextAnchor.MiddleLeft, style, color);
            l.text = text;
            l.textWrappingMode = TextWrappingModes.Normal;
        }

        void Tap(ClubTask t, bool yes)
        {
            var sim = _boot.Simulation; var hall = Hall;
            if (hall == null) return;
            if (yes && t.AskTwice && _sure != t.Key) { _sure = t.Key; Refresh(); return; }
            _sure = null;
            if (t.Kind == ClubTaskKind.Letter)
            {
                sim.Club.Desk.Opened(t.Key);
                StoryUI.Show(_boot);
                return;
            }
            if (t.Kind == ClubTaskKind.Room) // KI-218
            {
                var build = FindFirstObjectByType<BuildUI>();
                Close();
                if (build != null) build.OpenRoomsFor(t.Id);
                return;
            }
            if (t.Kind == ClubTaskKind.Wish)
            {
                sim.Club.Desk.Opened(t.Key);
                var shop = FindFirstObjectByType<BuildUI>();
                var room = ClubTasks.RoomFor(hall, t);
                Close();
                if (shop == null) return;
                if (room != null) shop.OpenShopFor(room, t.Item); else shop.OpenShopForRooms();
                return;
            }
            bool ok = ClubTasks.Do(sim, hall, t, yes, out string said, out float bonus);
            ClubAudio.Ui(ok ? Sfx.UiConfirm : Sfx.UiError);
            Say(ok ? DoneText(said, bonus) : said ?? "", ok ? Positive : Warning);
            Refresh();
        }

        void Update()
        {
            if (_boot == null || _boot.Simulation == null || Hall == null) { Close(); return; }
            if (StoryUI.IsOpen || StoryUI.ClosedFrame == Time.frameCount) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (Time.unscaledTime < _next) return;
            var desk = _boot.Simulation.Club.Desk;
            if (desk.Waiting && desk.FinishOpened(_boot.Simulation, Hall, out float bonus)) Say(DoneText(null, bonus), Positive);
            Refresh();
        }

        void Close()
        {
            if (_open == this) _open = null;
            ClosedFrame = Time.frameCount;
            Destroy(gameObject);
        }

        void OnDestroy() { if (_open == this) _open = null; }
    }
}
