using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// CHAR-009: choose your own walk-mode figure. Opens from the LOOK button (or L) while walking; the manager turns
    /// to face the camera, so the figure itself is the preview. Every change applies at once and is saved with the club.
    /// The panel sits on the right with no dimmer, so the hall and the figure stay in view.
    /// </summary>
    public sealed class WardrobeUI : MonoBehaviour
    {
        static WardrobeUI _instance;

        public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;

        GameObject _root;
        TMP_Text _bodyText, _outfitText, _colourTitle, _colourName;
        GameObject _outfitRow, _colourGrid;
        readonly List<Image> _swatches = new List<Image>();
        readonly List<Image> _swatchRings = new List<Image>();

        static readonly string[] OutfitNames = { "Street clothes", "Sport kit 1", "Sport kit 2", "Sport kit 3" };

        public static void Open()
        {
            var walk = WalkModeController.Instance;
            if (walk == null || !walk.CanChangeLook) return;
            if (_instance == null)
            {
                var go = new GameObject("WardrobeUI");
                _instance = go.AddComponent<WardrobeUI>();
                _instance.Build();
                walk.Changed += on => { if (!on) Close(); };
            }
            _instance._root.SetActive(true);
            walk.FaceCamera();
            _instance.Refresh();
        }

        public static void Close()
        {
            if (IsOpen) _instance._root.SetActive(false);
        }

        public static void Toggle() { if (IsOpen) Close(); else Open(); }

        void Build()
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("WardrobeCanvas", transform, 38);
            var safe = SafeRoot(canvas);
            var panel = Panel(Img("Panel", safe, PanelBg));
            _root = panel.gameObject;
            Place(panel.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-120f, 20f), new Vector2(560f, 0f));
            VerticalPanel(panel, 24, 14);

            var head = Row("Head", panel.transform, 10);
            var title = Txt("Title", head.transform, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            title.text = "YOUR LOOK";
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var close = Btn("Close", head.transform, "X", 24, ButtonDark, Close, out _);
            Size(close.gameObject, 56, 56);

            var hint = Txt("Hint", panel.transform, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            hint.text = "Changes show on your figure straight away and are saved.";

            _bodyText = Stepper(panel.transform, "Figure", () => StepBody(-1), () => StepBody(1), out _);
            _outfitText = Stepper(panel.transform, "Clothes", () => StepOutfit(-1), () => StepOutfit(1), out _outfitRow);

            _colourTitle = Txt("ColourTitle", panel.transform, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            var grid = NewRect("Colours", panel.transform);
            _colourGrid = grid.gameObject;
            var g = _colourGrid.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(84f, 56f);
            g.spacing = new Vector2(10f, 10f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 5;
            _colourName = Txt("ColourName", panel.transform, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);

            var done = Btn("Done", panel.transform, "DONE", 24, ButtonBlue, Close, out _, Sfx.UiConfirm);
            Size(done.gameObject, 0, 60);
        }

        /// <summary>A "Label   &lt;  value  &gt;" row; returns the value text.</summary>
        TMP_Text Stepper(Transform parent, string label, System.Action prev, System.Action next, out GameObject row)
        {
            var r = Row(label, parent, 10);
            row = r.gameObject;
            var l = Txt("Label", r.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            l.text = label;
            Size(l.gameObject, 110, 56);
            var a = Btn("Prev", r.transform, "<", 30, ButtonDark, prev, out _);
            Size(a.gameObject, 64, 56);
            var value = SingleLine(Txt("Value", r.transform, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            value.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Size(value.gameObject, 220, 56);
            var b = Btn("Next", r.transform, ">", 30, ButtonDark, next, out _);
            Size(b.gameObject, 64, 56);
            return value;
        }

        // ---------------------------------------------------------------- Changes

        static ClubLifeDirector Director => ClubLifeDirector.Instance;

        int BodyIndex => Director == null ? 0 : ManagerLook.BodyIndex(Director.CurrentLook.Body, Director.ManagerBodyNames);

        void StepBody(int step)
        {
            var d = Director;
            if (d == null || d.ManagerBodyCount == 0) return;
            int i = ManagerLook.Cycle(BodyIndex, step, d.ManagerBodyCount);
            Apply(d.CurrentLook.WithBody(d.ManagerBodyNames[i]));
        }

        void StepOutfit(int step)
        {
            var d = Director;
            if (d == null) return;
            Apply(d.CurrentLook.WithOutfit(ManagerLook.Cycle(d.CurrentLook.Outfit, step, ManagerLook.Outfits)));
        }

        void PickKit(int kit)
        {
            var d = Director;
            if (d == null) return;
            var look = d.CurrentLook.WithKit(kit);
            if (look.Street) look = look.WithOutfit(1); // a colour only shows on a sport kit: put one on
            Apply(look);
        }

        void Apply(ManagerLook look)
        {
            var walk = WalkModeController.Instance;
            if (walk == null || !walk.CanChangeLook) { Close(); return; }
            walk.ApplyLook(look);
            walk.FaceCamera();
            Refresh();
        }

        // ---------------------------------------------------------------- View

        void Refresh()
        {
            var d = Director;
            if (d == null) return;
            int body = BodyIndex, count = d.ManagerBodyCount;
            bool coach = d.ManagerBodyIsCoach(body);
            _bodyText.text = count == 0 ? "Standard" : $"{BodyLabel(d, body)}  ({body + 1}/{count})";
            var look = d.CurrentLook;
            _outfitRow.SetActive(!coach);
            _outfitText.text = OutfitNames[look.Outfit];

            var kits = d.ManagerKits(body);
            bool colours = !coach && kits.Count > 0;
            _colourTitle.gameObject.SetActive(colours);
            _colourGrid.SetActive(colours);
            _colourName.gameObject.SetActive(colours);
            if (!colours) return;
            _colourTitle.text = look.Street ? "Kit colour (tap one to wear a sport kit)" : "Kit colour";
            while (_swatches.Count < kits.Count) AddSwatch(_swatches.Count);
            int chosen = look.Kit % kits.Count;
            for (int i = 0; i < _swatches.Count; i++)
            {
                bool on = i < kits.Count;
                _swatches[i].transform.parent.gameObject.SetActive(on);
                if (!on) continue;
                _swatches[i].color = KitColour(kits[i]);
                _swatchRings[i].color = i == chosen && !look.Street ? Accent : new Color(1f, 1f, 1f, 0.15f);
            }
            _colourName.text = look.Street ? "" : KitName(kits[chosen]);
        }

        void AddSwatch(int index)
        {
            var ring = Skin(Img($"Swatch{index}", _colourGrid.transform, Color.white), "button");
            var btn = ring.gameObject.AddComponent<Button>();
            btn.targetGraphic = ring;
            btn.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); PickKit(index); });
            var fill = Skin(Img("Fill", ring.transform, Color.white), "button");
            fill.raycastTarget = false;
            var rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(5f, 5f); rt.offsetMax = new Vector2(-5f, -5f);
            _swatchRings.Add(ring);
            _swatches.Add(fill);
        }

        static string BodyLabel(ClubLifeDirector d, int i)
        {
            if (d.ManagerBodyIsCoach(i)) return d.ManagerBodyCoachRole(i) == CoachRole.Performance ? "Coach (tracksuit)" : "Coach (polo)";
            int n = 0;
            for (int j = 0; j <= i; j++) if (!d.ManagerBodyIsCoach(j)) n++;
            return $"{(d.ManagerBodyFemale(i) ? "Woman" : "Man")} {n}";
        }

        static Color KitColour(Material m) =>
            m == null ? Color.grey : m.HasProperty("_ClothColor") ? m.GetColor("_ClothColor") : m.color;

        /// <summary>"Member_B_Kit_Navy" → "Navy".</summary>
        static string KitName(Material m)
        {
            if (m == null) return "";
            int k = m.name.LastIndexOf("_Kit_", System.StringComparison.Ordinal);
            return k >= 0 ? m.name.Substring(k + 5) : m.name;
        }

        void Update()
        {
            if (!IsOpen) return;
            var walk = WalkModeController.Instance;
            if (walk == null || !walk.CanChangeLook) { Close(); return; }
            var kb = Keyboard.current;
            if (kb == null || UIKit.IsTyping()) return;
            if (kb.escapeKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame) Close();
            else if (kb.leftArrowKey.wasPressedThisFrame) StepBody(-1);
            else if (kb.rightArrowKey.wasPressedThisFrame) StepBody(1);
            else if (kb.upArrowKey.wasPressedThisFrame) StepOutfit(-1);
            else if (kb.downArrowKey.wasPressedThisFrame) StepOutfit(1);
        }
    }
}
