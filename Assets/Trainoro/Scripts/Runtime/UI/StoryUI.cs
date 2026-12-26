using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>STORY-001: a letter with a choice. The club's clock stands still while it is read; closing it keeps the letter for later.</summary>
    public sealed class StoryUI : MonoBehaviour
    {
        static StoryUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        GameBootstrap _boot;
        float _speedBefore;
        RectTransform _box;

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
            var root = SafeRoot(CreateCanvas("StoryCanvas", transform, 45));
            var shade = Img("Shade", root, new Color(0f, 0f, 0f, 0.6f));
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = new Vector2(-400f, -200f); srt.offsetMax = new Vector2(400f, 200f);
            var p = Panel(Img("Panel", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f)));
            _box = p.rectTransform;
            Place(_box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120f, 0f));
            VerticalPanel(p, 34, 16);

            var s = _boot.Simulation.Stories;
            var head = Row("Header", _box, 10);
            Title(s.OpenKind.Title, head.transform);
            Size(Btn("Close", head.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 60, 60);
            Body(s.TextNow);
            var options = s.OptionsNow;
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                var o = options[i];
                bool can = o.Cost <= 0 || _boot.Simulation.Ledger.CanAfford(o.Cost);
                var b = Btn("Option" + i, _box, "", 26, i == 0 ? ButtonBlue : ButtonDark, () => Choose(k), out var label, Sfx.UiConfirm);
                b.gameObject.AddComponent<LayoutElement>().preferredHeight = 92f;
                label.enableAutoSizing = false; label.fontSize = 26f;
                string cost = o.Cost > 0 ? $"${o.Cost:N0}  ·  " : "";
                label.text = $"{o.Label}\n<size=20><color=#{Hex(can ? Color.white * 0.82f : Negative)}>{(can ? "" : "Not enough money: ")}{cost}{o.Hint}</color></size>";
                b.interactable = can;
            }
        }

        void Title(string text, Transform parent)
        {
            var t = SingleLine(Txt("Title", parent, 34, TextAnchor.MiddleLeft, FontStyle.Bold, Accent));
            t.text = text;
            var le = t.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1; le.preferredHeight = 60f;
        }

        void Body(string text) => Txt("Text", _box, 27, TextAnchor.UpperLeft, FontStyle.Normal, Color.white).text = text;

        void Choose(int i)
        {
            string result = _boot.Simulation.Stories.Answer(i);
            if (result == null) return;
            _boot.Save(); // no second try
            for (int c = _box.childCount - 1; c >= 1; c--) { _box.GetChild(c).gameObject.SetActive(false); Destroy(_box.GetChild(c).gameObject); }
            Body(result);
            var ok = Btn("Done", _box, "CONTINUE", 28, Accent, Close, out _, Sfx.UiConfirm);
            ok.gameObject.AddComponent<LayoutElement>().preferredHeight = 92f;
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

        void OnDestroy() { if (_open == this) _open = null; }
    }
}
