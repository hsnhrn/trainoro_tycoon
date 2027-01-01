using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// STORY-001 / UI-018: a letter with a choice: a sheet of paper on a desk with a stamp and a picture of its topic, the choices
    /// below it. The club's clock stands still while it is read; closing it keeps the letter for later.
    /// </summary>
    public sealed class StoryUI : MonoBehaviour
    {
        const float Width = 1290f, SheetHeight = 540f, ButtonHeight = 100f, Gap = 12f;
        static StoryUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        GameBootstrap _boot;
        float _speedBefore;
        RectTransform _box;
        Image _sheet;
        TMP_Text _body;
        Sprite _desk, _photo;

        /// <summary>The picture of a letter's topic (Resources/UI/Scenes).</summary>
        public static string Picture(string id) => id switch
        {
            "school" or "birthday" or "charity" => "letter_people",
            "fee" or "roof" or "wallet" or "early" => "letter_things",
            "wrist" => "letter_injury",
            "advert" or "press" or "film" => "letter_press",
            "tempt" or "mock" => "letter_rivals",
            "quarrel" => "letter_quarrel",
            _ => null,
        };

        public static void Show(GameBootstrap boot)
        {
            if (_open != null || boot == null || boot.Simulation?.Stories.Open == null) return;
            _open = new GameObject("StoryUI").AddComponent<StoryUI>();
            _open._boot = boot;
            _open._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            _open.Build();
        }

        void Build()
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("StoryCanvas", transform, 45);
            var back = Img("Back", canvas.transform, Color.black).rectTransform;
            back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one; back.offsetMin = back.offsetMax = Vector2.zero;
            ArcadeKit.Cover(back, _desk = ArcadeKit.Scene("desk"));

            var s = _boot.Simulation.Stories;
            var options = s.OptionsNow;
            _box = NewRect("Letter", SafeRoot(canvas));
            Place(_box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, SheetHeight + 3 * (ButtonHeight + Gap)));

            _sheet = Skin(Img("Paper", _box, Color.white), "paper");
            Place(_sheet.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(Width, SheetHeight));
            _sheet.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            var t = _sheet.transform;
            const float L = 54f, photoW = 500f, photoH = 340f, top = 142f;
            var title = Letter("Title", s.OpenKind.Title, 46, L, 40f, Width - 2f * L - 210f, 80f);
            title.enableAutoSizing = true; title.fontSizeMin = 26f; title.fontSizeMax = 46f;
            title.alignment = TextAlignmentOptions.Left; title.textWrappingMode = TextWrappingModes.NoWrap;
            if (NewspaperUI.Serif() != null) title.font = NewspaperUI.Serif();

            var frame = Img("Photo", t, new Color(1f, 1f, 1f, 1f)); // a photo with a white edge, held by the paper
            At(frame.rectTransform, L, top, photoW, photoH);
            frame.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 2.2f);
            var club = ClubPicture.Photo(PictureCast.Letter(_boot.Simulation, s.Open), transform, (photoW - 20f) / (photoH - 20f), 480); // UI-021
            var photo = club != null ? ArcadeKit.Photo(frame.transform, club.Picture) : ArcadeKit.Crop(frame.transform, _photo = ArcadeKit.Scene(Picture(s.Open.Id)), photoW - 20f, photoH - 20f);
            photo.rectTransform.anchorMin = Vector2.zero; photo.rectTransform.anchorMax = Vector2.one;
            photo.rectTransform.offsetMin = new Vector2(10f, 10f); photo.rectTransform.offsetMax = new Vector2(-10f, -10f);

            var stamp = Img("Stamp", t, Color.white);
            stamp.sprite = Frame("stamp"); stamp.raycastTarget = false;
            Place(stamp.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-126f, -32f), new Vector2(92f, 108f));
            stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);

            float x = L + photoW + 40f;
            _body = Letter("Text", s.TextNow, 36, x, top + 4f, Width - x - L, photoH);
            _body.enableAutoSizing = true; _body.fontSizeMin = 20f; _body.fontSizeMax = 36f; _body.lineSpacing = 8f;
            _body.alignment = TextAlignmentOptions.TopLeft;

            var close = ArcadeKit.RoundClose(_box, Close);
            Place((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(14f, 6f), new Vector2(76f, 76f));

            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                var o = options[i];
                bool can = o.Cost <= 0 || _boot.Simulation.Ledger.CanAfford(o.Cost);
                var b = Btn("Option" + i, _box, "", 27, i == 0 ? ButtonBlue : ButtonDark, () => Choose(k), out var label, Sfx.UiConfirm);
                PlaceButton(b, i, Width - 100f);
                label.enableAutoSizing = false; label.fontSize = 27f;
                string cost = o.Cost > 0 ? $"${o.Cost:N0}  ·  " : "";
                label.text = $"{o.Label}\n<size=20><color=#{Hex(can ? Color.white * 0.9f : Negative)}>{(can ? "" : "Not enough money: ")}{cost}{o.Hint}</color></size>";
                b.interactable = can;
            }
            Pop.In(_sheet, 0.3f, -14f);
        }

        void PlaceButton(Button b, int row, float width) =>
            Place((RectTransform)b.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -SheetHeight - Gap - row * (ButtonHeight + Gap)), new Vector2(width, ButtonHeight));

        TMP_Text Letter(string name, string text, int size, float x, float y, float w, float h)
        {
            var l = Txt(name, _sheet.transform, size, TextAnchor.UpperLeft, FontStyle.Normal, ArcadeKit.Ink);
            l.text = text;
            At(l.rectTransform, x, y, w, h);
            return l;
        }

        static void At(RectTransform rt, float x, float y, float w, float h) => Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));

        void Choose(int i)
        {
            string result = _boot.Simulation.Stories.Answer(i);
            if (result == null) return;
            _boot.Save(); // no second try
            foreach (var b in _box.GetComponentsInChildren<Button>()) { b.gameObject.SetActive(false); Destroy(b.gameObject); }
            _body.text = result;
            Pop.In(_sheet, 0.3f, 8f);
            PlaceButton(Btn("Done", _box, "CONTINUE", 32, Accent, Close, out _, Sfx.UiConfirm), 0, 420f);
        }

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Close()
        {
            if (_boot != null) _boot.Clock.SetSpeed(_speedBefore);
            ClosedFrame = Time.frameCount;
            _open = null;
            Destroy(gameObject);
        }

        void OnDestroy() { if (_open == this) _open = null; ArcadeKit.Drop(_desk); ArcadeKit.Drop(_photo); }
    }
}
