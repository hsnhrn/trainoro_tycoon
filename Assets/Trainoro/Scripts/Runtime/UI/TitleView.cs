using UnityEngine;
using UnityEngine.UI;

namespace Trainoro
{
    /// <summary>
    /// ART-030: the game's 3D title on the start screen. "TABLE TENNIS" pops in, the letters of TYCOON drop in and bounce,
    /// then "powered by Trainoro" opens under
    /// them (BRAND-001). A small wave runs through the letters now and then. One texture (Resources/UI/TitleParts), made by
    /// ArtSource/AppIcon/scripts (build_title.py parts, pack_title_parts.py), which also prints the table below.
    /// Runs on unscaled time: the game clock is stopped on the start screen.
    /// </summary>
    public class TitleView : MonoBehaviour
    {
        /// <summary>Place in the texture (pixels) and centre in the title (title units, from its middle).</summary>
        readonly struct Part
        {
            public readonly Rect Pixels; public readonly Vector2 Centre; public readonly float PixelsPerUnit;
            public Part(int x, int y, int w, int h, float cx, float cy, float pixelsPerUnit = 1020f / 108f) { Pixels = new Rect(x, y, w, h); Centre = new Vector2(cx, cy); PixelsPerUnit = pixelsPerUnit; }
        }

        static readonly Part[] Parts =
        {
            new Part(4, 170, 182, 82, -11.86f, 6.88f), // table
            new Part(190, 170, 208, 82, 10.59f, 6.99f), // tennis
            new Part(402, 135, 93, 117, -20.49f, -4.82f), // big0
            new Part(499, 136, 114, 116, -13.13f, -3.60f), // big1
            new Part(617, 142, 90, 110, -4.87f, -3.18f), // big2
            new Part(711, 142, 103, 110, 2.70f, -3.18f), // big3
            new Part(818, 142, 102, 110, 11.22f, -3.71f), // big4
            new Part(4, 9, 113, 122, 19.43f, -4.87f), // big5
            new Part(130, 18, 560, 93, 0f, -12.1f, 24.35f), // BRAND-001: powered by Trainoro (sharper than the rest: it is small)
        };

        const int Words = 2;                 // the first two parts are TABLE and TENNIS, the next six are the letters of TYCOON, the last is the small line
        const int Line = Words + 6;
        static readonly Vector2 Units = new Vector2(50.82f, 25.42f);
        /// <summary>The line hangs below the letters, so everything moves up to stay in the middle.</summary>
        const float Up = 1.38f;
        const float WaveEvery = 4.5f;
        const float DropHeight = 70f; // from outside the screen

        /// <summary>When the last letter has landed and lies still (seconds).</summary>
        public const float IntroSeconds = 1.8f;

        RectTransform[] _parts;
        float _scale, _time;

        /// <summary>Adds the title to a layout panel, this many UI units high.</summary>
        public static TitleView Create(Transform parent, float height)
        {
            var rt = UIKit.NewRect("Title", parent);
            var view = rt.gameObject.AddComponent<TitleView>();
            view._scale = height / Units.y;
            UIKit.Size(rt.gameObject, Units.x * view._scale, height);
            var tex = Resources.Load<Texture2D>("UI/TitleParts");
            view._parts = new RectTransform[Parts.Length];
            for (int i = 0; i < Parts.Length; i++)
            {
                var p = Parts[i];
                var img = UIKit.NewRect("Part" + i, rt).gameObject.AddComponent<RawImage>();
                img.texture = tex;
                img.raycastTarget = false;
                img.uvRect = new Rect(p.Pixels.x / tex.width, p.Pixels.y / tex.height, p.Pixels.width / tex.width, p.Pixels.height / tex.height);
                var r = view._parts[i] = img.rectTransform;
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
                r.sizeDelta = p.Pixels.size / p.PixelsPerUnit * view._scale;
            }
            view.Show();
            return view;
        }

        void Update()
        {
            _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f); // a loading hitch must not skip the entrance
            Show();
        }

        void Show()
        {
            for (int i = 0; i < _parts.Length; i++)
            {
                var pose = Pose(i, _time);
                _parts[i].anchoredPosition = (Parts[i].Centre + new Vector2(0f, pose.x + Up)) * _scale;
                _parts[i].localScale = new Vector3(pose.y, pose.z, 1f);
            }
        }

        // Each key: seconds, height above the resting place, width, height
        static readonly Vector4[] Pop = { new(0f, 0f, 0f, 0f), new(0.17f, 0f, 1.25f, 1.25f), new(0.3f, 0f, 1f, 1f) };
        static readonly Vector4[] Open = { new(0f, 0f, 0f, 0f), new(0.2f, 0f, 1.06f, 1.06f), new(0.32f, 0f, 1f, 1f) };
        static readonly Vector4[] Drop =
        {
            new(0f, DropHeight, 0.9f, 1.15f), new(0.25f, -1.2f, 1.18f, 0.78f), new(0.375f, 3.2f, 0.94f, 1.08f),
            new(0.5f, 0f, 1.05f, 0.95f), new(0.58f, 0f, 1f, 1f),
        };
        static readonly Vector4[] Wave = { new(0f, 0f, 1f, 1f), new(0.125f, 2.4f, 1.03f, 1.05f), new(0.25f, 0f, 1f, 1f) };

        /// <summary>Height above the resting place (title units) and the two scales of a part at a time.</summary>
        public static Vector3 Pose(int part, float time)
        {
            if (part < Words) return At(Pop, time - 0.1f - part * 0.15f);
            if (part == Line) return At(Open, time - 1.45f);
            int letter = part - Words;
            if (time < IntroSeconds) return At(Drop, time - 0.45f - letter * 0.125f);
            return At(Wave, Mathf.Repeat(time - IntroSeconds, WaveEvery) - letter * 0.083f);
        }

        public static int PartCount => Parts.Length;

        static Vector3 At(Vector4[] keys, float t)
        {
            if (t <= keys[0].x) return new Vector3(keys[0].y, keys[0].z, keys[0].w);
            for (int i = 1; i < keys.Length; i++)
                if (t < keys[i].x)
                {
                    var k = Vector4.Lerp(keys[i - 1], keys[i], Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(keys[i - 1].x, keys[i].x, t)));
                    return new Vector3(k.y, k.z, k.w);
                }
            var last = keys[^1];
            return new Vector3(last.y, last.z, last.w);
        }
    }
}
