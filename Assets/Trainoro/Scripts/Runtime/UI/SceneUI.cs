using System;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-018: a big moment as a full picture with lettering and one button. The clock stands still.</summary>
    public sealed class SceneUI : MonoBehaviour
    {
        static SceneUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;
        GameBootstrap _boot;
        float _speedBefore;
        Sprite _picture;
        Action _then;

        public static void Show(GameBootstrap boot, string picture, string title, string line, string button, Action then = null, TitleLook look = TitleLook.Gold, PictureCast cast = null)
        {
            if (_open != null || boot == null || boot.Simulation == null) return;
            _open = new GameObject("SceneUI").AddComponent<SceneUI>();
            _open._boot = boot;
            _open._then = then;
            _open._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            _open.Build(picture, title, line, button, look, cast);
        }

        void Build(string picture, string title, string line, string button, TitleLook look, PictureCast cast)
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("SceneCanvas", transform, 50);
            var back = Img("Back", canvas.transform, ArcadeKit.Navy).rectTransform; // the whole screen, also beside the camera hole
            back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one; back.offsetMin = back.offsetMax = Vector2.zero;
            var (w, h) = ArcadeKit.ScreenPicture();
            var live = ClubPicture.Make(cast, transform, w, h); // UI-021: the real team
            if (live != null) ArcadeKit.Live(back, live.Picture);
            else ArcadeKit.Cover(back, _picture = ArcadeKit.Scene(picture));
            canvas.gameObject.AddComponent<HallHidden>();
            var root = SafeRoot(canvas);

            var t = Title3D.Create(root, title, 118, look);
            Place((RectTransform)t.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 186f), new Vector2(1500f, 140f));
            Pop.In(t, 0.35f);
            var s = Title3D.Create(root, line, 44, TitleLook.White);
            Place((RectTransform)s.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 126f), new Vector2(1500f, 60f));
            var b = ArcadeKit.Gloss(Btn("Continue", root, button, 34, Accent, Close, out _, Sfx.UiConfirm), Accent);
            Place((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(440f, 92f));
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
            _then?.Invoke();
        }

        void OnDestroy() { if (_open == this) _open = null; ArcadeKit.Drop(_picture); }
    }
}
