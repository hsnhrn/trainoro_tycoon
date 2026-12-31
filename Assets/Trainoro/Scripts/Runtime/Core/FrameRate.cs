using UnityEngine;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// PERF-004 (DR-130): how many pictures a second the game draws. The player chooses 30 or 60 (Settings); with 60 the game
    /// goes down to <see cref="Calm"/> by itself while nothing on the screen needs to be smooth, and back up with the first touch.
    /// Plain rules, so that they can be tested; <see cref="BatterySaver"/> feeds them every frame.
    /// </summary>
    public static class FrameRate
    {
        public const int Calm = 30;
        /// <summary>Seconds without a touch before the rate goes down: lists have stopped scrolling and the camera has come to rest.</summary>
        public const float Wait = 4f;

        static float _still;

        /// <summary>The player's own setting.</summary>
        public static int Chosen { get; private set; } = Calm;
        /// <summary>The game draws less than the player chose, because nothing moves that matters.</summary>
        public static bool Saving { get; private set; }
        /// <summary>Off for measurements.</summary>
        public static bool Allowed { get; set; } = true;

        public static int Target => Saving ? Mathf.Min(Calm, Chosen) : Chosen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget() { _still = 0f; Saving = false; Allowed = true; }

        public static void Choose(int fps) { Chosen = fps; Wake(); }

        static void Wake() { _still = 0f; Saving = false; Apply(); }

        /// <summary>One frame. <paramref name="calm"/>: a pause or a window to read; <paramref name="touched"/>: the player is doing something.</summary>
        public static void Frame(float seconds, bool calm, bool touched)
        {
            if (!Allowed || !calm || touched || Chosen <= Calm) { _still = 0f; if (Saving) Wake(); return; }
            _still += Mathf.Min(seconds, 0.25f); // loading, or back from another app: not time the player spent reading
            if (Saving || _still < Wait) return;
            Saving = true;
            Apply();
        }

        /// <summary>
        /// Is the screen calm? Games, trophy pictures and flying banners always run smoothly; so does walking about, unless a
        /// window lies over it.
        /// </summary>
        public static bool IsCalm(bool paused, bool walking, bool window, bool show) => !show && (window || paused && !walking);

        static void Apply() => Application.targetFrameRate = Target; // honoured on mobile; desktop editors follow vsync
    }

    /// <summary>Tells <see cref="FrameRate"/> every frame what is on the screen. Sits beside the main UI; works on phones only.</summary>
    public sealed class BatterySaver : MonoBehaviour
    {
        TrainingHallUI _ui;
        WalkModeController _walk;

        public void Bind(TrainingHallUI ui, WalkModeController walk) { _ui = ui; _walk = walk; }

        void OnApplicationPause(bool paused) => FrameRate.Choose(FrameRate.Chosen);

        void Update()
        {
            if (_ui == null || !PointerInput.TouchMode) return;
            var start = StartScreenUI.Instance;
            bool title = start != null && start.IsOpen;
            bool show = LiveMatchUI.IsOpen || CoachingUI.IsOpen || SceneUI.IsOpen || BannerUI.IsOpen;
            bool calm = FrameRate.IsCalm(_ui.Paused, _walk != null && _walk.Active, title || _ui.WindowToRead, show);
            FrameRate.Frame(Time.unscaledDeltaTime, calm, Touched());
        }

        static bool Touched()
        {
            var p = PointerInput.Current;
            if (p.touchCount > 0 || p.isDown || p.pressedThisFrame || p.releasedThisFrame) return true;
            var k = Keyboard.current;
            return k != null && k.anyKey.isPressed || UnityEngine.TouchScreenKeyboard.visible;
        }
    }
}
