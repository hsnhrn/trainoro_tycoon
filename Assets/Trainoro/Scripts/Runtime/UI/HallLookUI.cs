using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>DECOR-001: the hall's look: floor colours to try and pay for, posters, flags, lamps and the fan gallery. The hall stays in view beside it.</summary>
    public sealed class HallLookUI : MonoBehaviour
    {
        static HallLookUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        GameBootstrap _boot;
        FacilityState _hall;
        readonly Button[] _buy = new Button[4];
        readonly TMP_Text[] _buyText = new TMP_Text[4];
        readonly Image[] _swatch = new Image[FacilityState.FloorColours.Length];
        Button _paint;
        TMP_Text _paintText, _floorName;
        int _choice;

        public static void Show(GameBootstrap boot, FacilityState hall)
        {
            if (_open != null || boot == null || hall == null) return;
            _open = new GameObject("HallLookUI").AddComponent<HallLookUI>();
            _open._boot = boot; _open._hall = hall; _open._choice = hall.FloorColour;
            _open.Build();
        }

        void Build()
        {
            EnsureEventSystem();
            var root = SafeRoot(CreateCanvas("HallLookCanvas", transform, 45));
            var p = ArcadeKit.Window(Img("Panel", root, Color.white));
            var box = p.rectTransform;
            Place(box, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(760f, 0f));
            VerticalPanel(p, 28, 12);

            var head = Row("Header", box, 10);
            ArcadeKit.HeaderRibbon(head.transform, "HALL LOOK", 360, 84, 28, 24);
            NewRect("Flex", head.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Close", head.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 58, 58);

            _floorName = Txt("FloorName", box, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            var colours = Row("Colours", box, 10);
            for (int i = 0; i < _swatch.Length; i++)
            {
                int k = i;
                var b = Btn("Colour" + i, colours.transform, i == 0 ? "–" : "", 24, i == 0 ? ButtonDark : FacilityState.FloorColours[i], () => { _choice = k; HallDecor.PreviewFloor = k; Refresh(); }, out _);
                Size(b.gameObject, 78, 70);
                _swatch[i] = Img("Mark", b.transform, Accent);
                var mr = _swatch[i].rectTransform; mr.anchorMin = Vector2.zero; mr.anchorMax = new Vector2(1f, 0f); mr.offsetMin = new Vector2(8f, 4f); mr.offsetMax = new Vector2(-8f, 14f);
                _swatch[i].raycastTarget = false;
            }
            _paint = Btn("Paint", box, "", 24, Accent, Paint, out _paintText, null);
            _paint.gameObject.AddComponent<LayoutElement>().preferredHeight = 66f;

            for (int i = 0; i < 4; i++)
            {
                var e = (HallExtra)i;
                var row = Row("Extra" + i, box, 12);
                var t = Txt("Text", row.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
                t.text = $"{FacilityState.ExtraNames[i]}  <size=19><color=#{Hex(Positive)}>+{_hall.ExtraHappiness(e):0} happiness</color></size>\n<size=18><color=#{Hex(Muted)}>{FacilityState.ExtraTexts[i]}</color></size>";
                var le = t.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1; le.preferredWidth = 400f; le.preferredHeight = 82f;
                _buy[i] = Btn("Buy", row.transform, "", 22, ButtonBlue, () => Buy(e), out _buyText[i], null);
                Size(_buy[i].gameObject, 170, 66);
            }
            var design = Btn("DesignFlag", box, "DESIGN YOUR LOGO AND FLAG  (free)", 22, ButtonBlue, () => EmblemDesignerUI.Show(_boot.Simulation.Club), out _); // CLUB-LOGO
            design.gameObject.AddComponent<LayoutElement>().preferredHeight = 62f;
            _boot.Simulation.Ledger.MoneyChanged += OnMoney;
            Refresh();
        }

        void OnMoney(int a, int b, string c) => Refresh();

        void Refresh()
        {
            var money = _boot.Simulation.Ledger;
            _floorName.text = $"Floor: {FacilityState.FloorNames[_choice]}";
            for (int i = 0; i < _swatch.Length; i++) _swatch[i].enabled = i == _choice;
            bool other = _choice != _hall.FloorColour;
            bool paint = _hall.Unlocked(FacilityState.PaintStep); // SHOP-001
            _paintText.text = other && !paint ? ShopSteps.Need(FacilityState.PaintStep) : other ? $"PAINT THE FLOOR  ${_hall.PaintPrice:N0}" : "This is your floor";
            _paint.interactable = other && paint && money.CanAfford(_hall.PaintPrice);
            for (int i = 0; i < 4; i++)
            {
                bool has = _hall.Has((HallExtra)i);
                int price = _hall.ExtraPrice((HallExtra)i);
                int step = FacilityState.ExtraStep((HallExtra)i); // SHOP-001
                bool open = has || _hall.Unlocked(step);
                _buyText[i].text = has ? "In place" : !open ? $"Level {step}" : $"${price:N0}";
                _buy[i].interactable = !has && open && money.CanAfford(price);
            }
        }

        void Paint()
        {
            if (!_hall.TryPaintFloor(_choice, _boot.Simulation.Ledger)) return;
            ClubAudio.Ui(Sfx.UiConfirm);
            Refresh();
        }

        void Buy(HallExtra e)
        {
            if (!_hall.TryBuyExtra(e, _boot.Simulation.Ledger)) return;
            ClubAudio.Ui(Sfx.UiConfirm);
            Refresh();
        }

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            if (EmblemDesignerUI.IsOpen || EmblemDesignerUI.ClosedFrame == Time.frameCount) return; // its Esc is its own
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
            HallDecor.PreviewFloor = -1; // a colour only looked at goes again
            if (_boot != null && _boot.Simulation != null) _boot.Simulation.Ledger.MoneyChanged -= OnMoney;
            if (_open == this) _open = null;
        }
    }
}
