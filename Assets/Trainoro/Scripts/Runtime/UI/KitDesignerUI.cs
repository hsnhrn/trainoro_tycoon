using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// CHAR-010: the club kit designer (CLUB → Squad / Staff → DESIGN KITS). Pick whose clothes (squad, coaches, each
    /// staff job, maintenance), the squad's cut, a main and a second colour; a figure on the left wears it (its own small
    /// camera into a render texture, only while open; drag to turn it). Changes apply at once to everyone in the hall
    /// and are saved with the club. Free and cosmetic (user, 2026-12-21).
    /// </summary>
    public sealed class KitDesignerUI : MonoBehaviour
    {
        static KitDesignerUI _instance;

        public static bool IsOpen => _instance != null && _instance._root != null && _instance._root.activeSelf;
        /// <summary>The frame it last closed (its Esc must not also close the club window).</summary>
        public static int ClosedFrame { get; private set; } = -1;

        /// <summary>ART-022 pattern masks are in the build: the pattern row shows.</summary>
        public static bool PatternsReady => _patternsReady ??= ClubLifeDirector.PatternMasksAvailable;
        static bool? _patternsReady;
        /// <summary>ART-023: coach clothes have trim areas (their mask's G channel), so the second colour shows. Off until integrated.</summary>
        public static bool CoachTrimsReady = true; // integrated 2026-12-21

        GameObject _root;
        TMP_Text _roleText, _cutText, _patternText, _figureText, _mainName, _secondName;
        GameObject _cutRow, _patternRow, _secondBlock;
        readonly List<Image> _mainSwatches = new List<Image>(), _secondSwatches = new List<Image>();
        RawImage _preview;
        KitRole _role;
        int _variant;

        // Preview stage (far below the hall; the camera's far clip keeps the hall out).
        static readonly Vector3 StageAt = new Vector3(0f, -400f, 0f);
        Transform _stage, _turntable;
        Camera _camera;
        RenderTexture _rt;
        GameObject _figure;
        float _yaw = 20f; // the camera looks at the front, turned a little

        public static void Open(KitRole role)
        {
            if (_instance == null)
            {
                var go = new GameObject("KitDesignerUI");
                _instance = go.AddComponent<KitDesignerUI>();
                _instance.Build();
            }
            _instance._role = role;
            _instance._variant = 0;
            _instance._root.SetActive(true);
            _instance.ShowStage(true);
            _instance.RebuildFigure();
            _instance.Refresh();
        }

        public static void Close()
        {
            if (!IsOpen) return;
            ClosedFrame = Time.frameCount;
            _instance._root.SetActive(false);
            _instance.ShowStage(false);
            var club = FindFirstObjectByType<ClubUI>();
            if (club != null) club.Refresh();
        }

        static ClubKits Kits
        {
            get
            {
                var boot = FindFirstObjectByType<GameBootstrap>();
                return boot != null && boot.Simulation != null ? boot.Simulation.Club.Kits : null;
            }
        }

        // ---------------------------------------------------------------- Layout

        void Build()
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("KitDesignerCanvas", transform, 30); // over the club window (20)
            var safe = SafeRoot(canvas);
            var dim = Img("Dim", safe, new Color(0f, 0f, 0f, 0.55f));
            dim.rectTransform.anchorMin = Vector2.zero; dim.rectTransform.anchorMax = Vector2.one;
            dim.rectTransform.offsetMin = dim.rectTransform.offsetMax = Vector2.zero;
            _root = dim.gameObject;

            var panel = Panel(Img("Panel", dim.transform, PanelBg));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1320f, 860f));
            var h = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 24, 20, 24);
            h.spacing = 28;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;

            // Left: the preview figure and which body wears it.
            var left = NewRect("Left", panel.transform);
            var lv = left.gameObject.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 10; lv.childControlWidth = lv.childControlHeight = true; lv.childForceExpandWidth = true; lv.childForceExpandHeight = false;
            Size(left.gameObject, 420, 0);
            _preview = NewRect("Preview", left).gameObject.AddComponent<RawImage>();
            _preview.color = Color.white;
            Size(_preview.gameObject, 420, 660);
            _preview.gameObject.AddComponent<TurnOnDrag>().owner = this;
            var hint = Txt("DragHint", left, 16, TextAnchor.MiddleCenter, FontStyle.Italic, Muted);
            hint.text = "Drag to turn";
            _figureText = Stepper(left, null, () => StepFigure(-1), () => StepFigure(1), out _);

            // Right: whose kit, the cut, colours.
            var right = NewRect("Right", panel.transform);
            var rv = right.gameObject.AddComponent<VerticalLayoutGroup>();
            rv.spacing = 12; rv.childControlWidth = rv.childControlHeight = true; rv.childForceExpandWidth = true; rv.childForceExpandHeight = false;
            right.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var head = Row("Head", right, 10);
            var title = Txt("Title", head.transform, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            title.text = "CLUB KITS";
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var close = Btn("Close", head.transform, "X", 24, ButtonDark, Close, out _, Sfx.UiBack);
            Size(close.gameObject, 56, 56);
            var sub = Txt("Sub", right, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            sub.text = "Free. Everyone in the hall wears the new kit straight away.";

            _roleText = Stepper(right, "Kit for", () => StepRole(-1), () => StepRole(1), out _);
            _cutText = Stepper(right, "Cut", () => StepCut(-1), () => StepCut(1), out _cutRow);
            _patternText = Stepper(right, "Pattern", () => StepPattern(-1), () => StepPattern(1), out _patternRow);

            _mainName = Txt("MainTitle", right, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            Swatches(right, "Main", _mainSwatches, i => Change(k => k.WithMain(i)));
            var second = NewRect("SecondBlock", right);
            var sv = second.gameObject.AddComponent<VerticalLayoutGroup>();
            sv.spacing = 12; sv.childControlWidth = sv.childControlHeight = true; sv.childForceExpandWidth = true; sv.childForceExpandHeight = false;
            _secondBlock = second.gameObject;
            _secondName = Txt("SecondTitle", second, 20, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
            Swatches(second, "Second", _secondSwatches, i => Change(k => k.WithSecond(i)));

            var flex = NewRect("Flex", right);
            flex.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var buttons = Row("Buttons", right, 16);
            var reset = Btn("Reset", buttons.transform, "DEFAULT COLOURS", 20, ButtonDark, ResetRole, out _);
            Size(reset.gameObject, 260, 60);
            var spacer = NewRect("Space", buttons.transform);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var done = Btn("Done", buttons.transform, "DONE", 24, ButtonBlue, Close, out _, Sfx.UiConfirm);
            Size(done.gameObject, 220, 60);
            _root.SetActive(false);
        }

        TMP_Text Stepper(Transform parent, string label, System.Action prev, System.Action next, out GameObject row)
        {
            var r = Row(label ?? "Figure", parent, 10);
            row = r.gameObject;
            if (label != null)
            {
                var l = Txt("Label", r.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Muted);
                l.text = label;
                Size(l.gameObject, 110, 56);
            }
            var a = Btn("Prev", r.transform, "<", 30, ButtonDark, prev, out _);
            Size(a.gameObject, 64, 56);
            var value = SingleLine(Txt("Value", r.transform, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            value.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Size(value.gameObject, 200, 56);
            var b = Btn("Next", r.transform, ">", 30, ButtonDark, next, out _);
            Size(b.gameObject, 64, 56);
            return value;
        }

        void Swatches(Transform parent, string name, List<Image> into, System.Action<int> pick)
        {
            var grid = NewRect(name + "Colours", parent);
            var g = grid.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(88f, 58f);
            g.spacing = new Vector2(10f, 10f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 8;
            for (int i = 0; i < KitPalette.Count; i++)
            {
                int index = i;
                var ring = Skin(Img($"Swatch{i}", grid, Color.white), "button");
                var btn = ring.gameObject.AddComponent<Button>();
                btn.targetGraphic = ring;
                btn.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); pick(index); });
                var fill = Skin(Img("Fill", ring.transform, ClubLifeDirector.KitColour(i)), "button");
                fill.raycastTarget = false;
                var rt = fill.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(5f, 5f); rt.offsetMax = new Vector2(-5f, -5f);
                into.Add(ring);
            }
        }

        // ---------------------------------------------------------------- Changes

        static bool HasCut(KitRole r) => r == KitRole.Squad;

        void StepRole(int step)
        {
            _role = (KitRole)ManagerLook.Cycle((int)_role, step, ClubKits.Roles);
            _variant = 0;
            RebuildFigure();
            Refresh();
        }

        void StepFigure(int step)
        {
            var d = ClubLifeDirector.Instance;
            int n = d != null ? d.KitBodyCount(_role) : 0;
            if (n <= 1) return;
            _variant = ManagerLook.Cycle(_variant, step, n);
            RebuildFigure();
            Refresh();
        }

        void StepCut(int step) => Change(k => k.WithDesign(ManagerLook.Cycle(k.Design - 1, step, KitDesign.Designs) + 1));
        void StepPattern(int step) => Change(k => k.WithPattern(ManagerLook.Cycle(k.Pattern, step, KitDesign.Patterns)));

        void Change(System.Func<KitDesign, KitDesign> edit)
        {
            var kits = Kits;
            if (kits == null) return;
            var before = kits[_role];
            var after = edit(before);
            kits.Set(_role, after);
            if (after.Design != before.Design && ClubLifeDirector.Instance != null)
                ClubLifeDirector.Instance.SetKitFigureDesign(_figure, after.Design);
            Refresh();
        }

        void ResetRole()
        {
            var kits = Kits;
            if (kits == null) return;
            bool cut = kits[_role].Design != ClubKits.DefaultFor(_role).Design;
            kits.Set(_role, ClubKits.DefaultFor(_role));
            if (cut && ClubLifeDirector.Instance != null) ClubLifeDirector.Instance.SetKitFigureDesign(_figure, kits[_role].Design);
            Refresh();
        }

        // ---------------------------------------------------------------- View

        void Refresh()
        {
            var kits = Kits;
            if (kits == null) return;
            var k = kits[_role];
            _roleText.text = ClubKits.RoleNames[(int)_role];
            _cutRow.SetActive(HasCut(_role));
            _cutText.text = $"Sport kit {k.Design}";
            _patternRow.SetActive(HasCut(_role) && PatternsReady);
            // Squad kits and (ART-023) coach clothes have a trim area (mask G); staff work tops have one colour area.
            _secondBlock.SetActive(_role == KitRole.Squad || (_role == KitRole.Coach && CoachTrimsReady));
            _patternText.text = ClubKits.PatternNames[k.Pattern];
            _mainName.text = $"Main colour  ·  <color=#FFFFFF>{KitPalette.Name(k.Main)}</color>";
            _secondName.text = $"Second colour (trims)  ·  <color=#FFFFFF>{KitPalette.Name(k.Second)}</color>";
            for (int i = 0; i < _mainSwatches.Count; i++) _mainSwatches[i].color = i == k.Main ? Accent : new Color(1f, 1f, 1f, 0.12f);
            for (int i = 0; i < _secondSwatches.Count; i++) _secondSwatches[i].color = i == k.Second ? Accent : new Color(1f, 1f, 1f, 0.12f);
            var d = ClubLifeDirector.Instance;
            int n = d != null ? d.KitBodyCount(_role) : 0;
            _figureText.text = n > 1 ? $"Figure {_variant + 1} of {n}" : "Figure";
        }

        // ---------------------------------------------------------------- Preview

        void ShowStage(bool on)
        {
            if (on && _stage == null)
            {
                _stage = new GameObject("KitPreviewStage").transform;
                _stage.SetParent(transform, false);
                _stage.position = StageAt;
                _turntable = new GameObject("Turntable").transform;
                _turntable.SetParent(_stage, false);
                var camGo = new GameObject("KitPreviewCamera");
                camGo.transform.SetParent(_stage, false);
                camGo.transform.localPosition = new Vector3(0f, 1.0f, 3.6f);
                camGo.transform.localRotation = Quaternion.Euler(4f, 180f, 0f);
                _camera = camGo.AddComponent<Camera>();
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = new Color(0.13f, 0.16f, 0.22f, 1f);
                _camera.fieldOfView = 32f;
                _camera.nearClipPlane = 0.3f;
                _camera.farClipPlane = 8f; // the hall, 400 m up, never shows
                _rt = new RenderTexture(420, 660, 24) { name = "KitPreview" };
                _camera.targetTexture = _rt;
                _preview.texture = _rt;
            }
            if (_camera != null) _camera.enabled = on; // no extra rendering while closed
            if (!on && _figure != null) { Destroy(_figure); _figure = null; }
        }

        void RebuildFigure()
        {
            if (_figure != null) Destroy(_figure);
            _figure = null;
            var d = ClubLifeDirector.Instance;
            if (d == null || _turntable == null) return;
            _figure = d.BuildKitFigure(_role, _variant, _turntable);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (_turntable != null) _turntable.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            var kb = Keyboard.current;
            if (kb != null && !UIKit.IsTyping() && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_instance == this) _instance = null;
        }

        sealed class TurnOnDrag : MonoBehaviour, IDragHandler
        {
            public KitDesignerUI owner;
            public void OnDrag(PointerEventData e) { if (owner != null) owner._yaw -= e.delta.x * 0.4f; }
        }
    }
}
