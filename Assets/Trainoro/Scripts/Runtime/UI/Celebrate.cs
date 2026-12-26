using UnityEngine;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>FX-001: a short buzz of the phone (SETTINGS → Vibration). Nothing on a PC.</summary>
    public static class Haptics
    {
        const string Pref = "trainoro.vibration";
        public static bool On { get => PlayerPrefs.GetInt(Pref, 1) == 1; set => PlayerPrefs.SetInt(Pref, value ? 1 : 0); }

        public static void Buzz(int milliseconds)
        {
            if (!On) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null || !vibrator.Call<bool>("hasVibrator")) return;
                using var effects = new AndroidJavaClass("android.os.VibrationEffect"); // Android 8 and later
                using var effect = effects.CallStatic<AndroidJavaObject>("createOneShot", (long)milliseconds, -1);
                vibrator.Call("vibrate", effect);
            }
            catch (AndroidJavaException)
            {
                Handheld.Vibrate(); // older phones; naming it here also makes Unity add the VIBRATE permission
            }
#endif
        }
    }

    /// <summary>FX-001: confetti over the whole screen, with a cheer and a buzz: a few for a win, many for a title.</summary>
    public sealed class Celebrate : MonoBehaviour
    {
        static readonly Color[] Colours = { Accent, Gold, Positive, new Color(0.35f, 0.65f, 1f), new Color(1f, 0.45f, 0.6f), Color.white };
        static Celebrate _running;

        struct Piece { public RectTransform rt; public Vector2 at, speed; public float spin, turn, sway; }
        Piece[] _pieces;
        float _time, _length;

        /// <summary>A match won.</summary>
        public static void Win() { Party(45, 2.6f); Haptics.Buzz(60); ClubAudio.Ui(Sfx.MatchCheer); }
        /// <summary>A trophy, a promotion, a large goal.</summary>
        public static void Big() { Party(130, 4.5f); Haptics.Buzz(220); ClubAudio.Ui(Sfx.MatchWon); ClubAudio.Ui(Sfx.MatchCheer); }

        static void Party(int count, float seconds)
        {
            if (_running != null) { if (_running._pieces.Length >= count) return; Destroy(_running.gameObject); }
            _running = new GameObject("Celebrate").AddComponent<Celebrate>();
            _running.Build(count, seconds);
        }

        void Build(int count, float seconds)
        {
            _length = seconds;
            var canvas = CreateCanvas("ConfettiCanvas", transform, 60);
            Destroy(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>()); // never in the way of a finger
            _pieces = new Piece[count];
            for (int i = 0; i < count; i++)
            {
                var img = Img("Piece", canvas.transform, Colours[i % Colours.Length]);
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(Random.Range(12f, 20f), Random.Range(18f, 30f));
                _pieces[i] = new Piece
                {
                    rt = rt, at = new Vector2(Random.Range(-1250f, 1250f), Random.Range(20f, 520f)), speed = new Vector2(Random.Range(-60f, 60f), Random.Range(-620f, -380f)),
                    spin = Random.Range(-400f, 400f), turn = Random.Range(4f, 9f), sway = Random.Range(0f, 6f),
                };
                rt.anchoredPosition = _pieces[i].at;
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _time += dt;
            if (_time > _length) { Destroy(gameObject); return; }
            float alpha = Mathf.Clamp01((_length - _time) / 0.6f);
            for (int i = 0; i < _pieces.Length; i++)
            {
                ref var p = ref _pieces[i];
                p.at += new Vector2(p.speed.x + 70f * Mathf.Sin(_time * 3f + p.sway), p.speed.y) * dt;
                p.rt.anchoredPosition = p.at;
                p.rt.localRotation = Quaternion.Euler(0f, 0f, p.spin * _time);
                p.rt.localScale = new Vector3(Mathf.Cos(_time * p.turn + p.sway), 1f, 1f); // flutters
                if (alpha < 1f) p.rt.GetComponent<CanvasRenderer>().SetAlpha(alpha);
            }
        }

        void OnDestroy() { if (_running == this) _running = null; }
    }
}
