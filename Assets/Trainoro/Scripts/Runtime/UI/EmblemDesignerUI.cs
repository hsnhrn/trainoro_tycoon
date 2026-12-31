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
    /// CLUB-LOGO: the club logo and flag designer (CLUB → DESIGN LOGO, HALL LOOK → DESIGN FLAG). Free. The preview changes at
    /// once; the club gets the design with SAVE.
    /// </summary>
    public sealed class EmblemDesignerUI : MonoBehaviour
    {
        static EmblemDesignerUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        ClubEmblem _emblem;
        ClubEmblemDesign _d;
        Texture2D _preview;
        TMP_Text _shape, _symbol, _pattern;
        TMP_InputField _letters;
        readonly Image[][] _rings = new Image[3][];
        readonly TMP_Text[] _names = new TMP_Text[3];
        static readonly string[] ColourTitles = { "Main colour", "Second colour", "Symbol and letters" };
        SimRandom _rng;
        System.Action _saved;

        public static void Show(Club club, System.Action saved = null)
        {
            if (_open != null || club == null) return;
            _open = new GameObject("EmblemDesignerUI").AddComponent<EmblemDesignerUI>();
            _open._emblem = club.Emblem; _open._d = club.Emblem.Design; _open._saved = saved;
            _open._rng = new SimRandom(SimRandom.SeedFromTime());
            _open.Build();
        }

        void Build()
        {
            EnsureEventSystem();
            var safe = SafeRoot(CreateCanvas("EmblemDesignerCanvas", transform, 50)); // over HALL LOOK (45)
            var dim = Img("Dim", safe, new Color(0f, 0f, 0f, 0.6f));
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            var panel = ArcadeKit.Window(Img("Panel", dim.transform, Color.white));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 900f));
            var h = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(28, 28, 20, 24); h.spacing = 30;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;

            _preview = EmblemArt.New(512);
            var left = Column("Left", panel.transform, 14);
            Size(left.gameObject, 420, 0);
            Picture(left, "Logo", EmblemArt.LogoUV, 340, 340);
            Picture(left, "Flag", EmblemArt.PoleUV, 390, 259);
            NewRect("Flex", left).gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var again = Btn("Surprise", left, "SURPRISE ME", 22, Accent, Surprise, out _);
            again.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

            var right = Column("Right", panel.transform, 9);
            right.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var head = Row("Head", right, 10);
            ArcadeKit.HeaderRibbon(head.transform, "LOGO AND FLAG", 420, 84, 0, 20);
            NewRect("Flex", head.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Close", head.transform, "X", 24, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 56, 56);

            _shape = Stepper(right, "Shape", s => Change(_d.WithShape(ManagerLook.Cycle(_d.Shape, s, ClubEmblemDesign.ShapeNames.Length))));
            _symbol = Stepper(right, "Symbol", s => Change(_d.WithSymbol(NextSymbol(s))));
            _pattern = Stepper(right, "Flag", s => Change(_d.WithPattern(ManagerLook.Cycle(_d.Pattern, s, ClubEmblemDesign.PatternNames.Length))));
            var row = Row("Letters", right, 10);
            var label = Txt("Label", row.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            label.text = "Letters"; Size(label.gameObject, 170, 56);
            _letters = InputField("LettersField", row.transform, 170, 56, 28, "", ClubEmblemDesign.MaxLetters);
            _letters.onValueChanged.AddListener(OnLetters);
            var hint = Txt("Hint", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            hint.text = "Up to three letters or digits";
            hint.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            for (int k = 0; k < 3; k++) Swatches(right, k);

            NewRect("Flex", right).gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var buttons = Row("Buttons", right, 16);
            var note = Txt("Note", buttons.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            note.text = "Free. Change it as often as you like.";
            note.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Size(Btn("Cancel", buttons.transform, "Cancel", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 180, 62);
            Size(Btn("Save", buttons.transform, "SAVE", 24, ButtonBlue, Save, out _, Sfx.UiConfirm).gameObject, 220, 62);
            Refresh();
        }

        static RectTransform Column(string name, Transform parent, float gap)
        {
            var r = NewRect(name, parent);
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = gap; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return r;
        }

        void Picture(Transform parent, string name, Rect uv, float w, float h)
        {
            var row = Row(name + "Row", parent, 0);
            row.childAlignment = TextAnchor.MiddleCenter;
            NewRect("L", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var p = NewRect(name, row.transform).gameObject.AddComponent<RawImage>();
            p.texture = _preview; p.uvRect = uv; p.raycastTarget = false;
            Size(p.gameObject, w, h);
            NewRect("R", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        TMP_Text Stepper(Transform parent, string label, System.Action<int> step)
        {
            var r = Row(label, parent, 10);
            var l = Txt("Label", r.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            l.text = label; Size(l.gameObject, 170, 56);
            Size(Btn("Prev", r.transform, "<", 30, ButtonDark, () => step(-1), out _).gameObject, 72, 56);
            var value = SingleLine(Txt("Value", r.transform, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            Size(value.gameObject, 200, 56);
            value.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Size(Btn("Next", r.transform, ">", 30, ButtonDark, () => step(1), out _).gameObject, 72, 56);
            return value;
        }

        void Swatches(Transform parent, int which)
        {
            _names[which] = Txt("Title" + which, parent, 19, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            var grid = NewRect("Colours" + which, parent);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(100f, 46f); g.spacing = new Vector2(8f, 6f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 8;
            _rings[which] = new Image[KitPalette.Count];
            for (int i = 0; i < KitPalette.Count; i++)
            {
                int index = i;
                var ring = Skin(Img($"Swatch{i}", grid, Color.white), "button");
                var b = ring.gameObject.AddComponent<Button>();
                b.targetGraphic = ring;
                b.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); Change(which == 0 ? _d.WithMain(index) : which == 1 ? _d.WithSecond(index) : _d.WithInk(index)); });
                var fill = Skin(Img("Fill", ring.transform, ClubLifeDirector.KitColour(i)), "button");
                fill.raycastTarget = false;
                var rt = fill.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(5f, 5f); rt.offsetMax = new Vector2(-5f, -5f);
                _rings[which][i] = ring;
            }
        }

        // ---------------------------------------------------------------- Changes

        /// <summary>"No symbol" only exists while there are letters.</summary>
        int NextSymbol(int step)
        {
            int n = ManagerLook.Cycle(_d.Symbol, step, ClubEmblemDesign.SymbolNames.Length);
            return n == 0 && _d.Letters.Length == 0 ? ManagerLook.Cycle(n, step, ClubEmblemDesign.SymbolNames.Length) : n;
        }

        void OnLetters(string raw)
        {
            string clean = ClubEmblemDesign.CleanLetters(raw);
            if (clean != raw) _letters.SetTextWithoutNotify(clean);
            Change(_d.WithLetters(clean));
        }

        void Surprise() => Change(ClubEmblemDesign.Random(_rng, _d.Letters));

        void Change(ClubEmblemDesign d)
        {
            if (d.Equals(_d)) return;
            _d = d;
            Refresh();
        }

        void Refresh()
        {
            EmblemArt.Draw(_d, _preview);
            _shape.text = ClubEmblemDesign.ShapeNames[_d.Shape];
            _symbol.text = ClubEmblemDesign.SymbolNames[_d.Symbol];
            _pattern.text = ClubEmblemDesign.PatternNames[_d.Pattern];
            if (_letters.text != _d.Letters) _letters.SetTextWithoutNotify(_d.Letters);
            for (int k = 0; k < 3; k++)
            {
                int chosen = k == 0 ? _d.Main : k == 1 ? _d.Second : _d.Ink;
                _names[k].text = $"{ColourTitles[k]}  ·  <color=#FFFFFF>{KitPalette.Name(chosen)}</color>";
                for (int i = 0; i < _rings[k].Length; i++) _rings[k][i].color = i == chosen ? Accent : new Color(1f, 1f, 1f, 0.12f);
            }
        }

        void Save()
        {
            _emblem.Set(_d);
            var saved = _saved;
            Close();
            saved?.Invoke();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Close()
        {
            ClosedFrame = Time.frameCount;
            _open = null;
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_preview != null) Destroy(_preview);
            if (_open == this) _open = null;
        }
    }
}
