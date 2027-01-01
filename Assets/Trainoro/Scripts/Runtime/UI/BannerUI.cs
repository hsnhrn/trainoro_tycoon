using UnityEngine;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-018: a normal league win: a strip with the team's picture for about three seconds. The game goes on and taps go through.</summary>
    public sealed class BannerUI : MonoBehaviour
    {
        const float Seconds = 3.2f, Fade = 0.35f, Width = 980f, Height = 172f;
        static BannerUI _open;
        public static bool IsOpen => _open != null;
        Sprite _picture;
        CanvasGroup _group;
        float _time;

        public static void Show(string picture, string title, string line, Simulation.PictureCast cast = null)
        {
            if (_open != null) Destroy(_open.gameObject);
            _open = new GameObject("BannerUI").AddComponent<BannerUI>();
            _open.Build(picture, title, line, cast);
        }

        void Build(string picture, string title, string line, Simulation.PictureCast cast)
        {
            var canvas = CreateCanvas("BannerCanvas", transform, 19); // under the club window
            Destroy(canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>());
            _group = canvas.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            var p = ArcadeKit.Window(Img("Banner", SafeRoot(canvas), Color.white));
            // Below the place of the messages, so that a derby's message stays readable.
            Place(p.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, ClubUI.MessageY(-240f, ClubUI.BarsBottom) - 84f), new Vector2(Width, Height));
            const float photoW = 330f, edge = 14f;
            var club = ClubPicture.Photo(cast, transform, photoW / (Height - 2f * edge), 240, true); // UI-021
            var photo = club != null ? ArcadeKit.Photo(p.transform, club.Picture) : ArcadeKit.Crop(p.transform, _picture = ArcadeKit.Scene(picture), photoW, Height - 2f * edge);
            Place(photo.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(edge, 0f), new Vector2(photoW, Height - 2f * edge));
            if (club == null) photo.uvRect = new Rect(photo.uvRect.x, Mathf.Min(1f - photo.uvRect.height, 0.42f), photo.uvRect.width, photo.uvRect.height); // the faces
            var t = Title3D.Create(p.transform, title, 54, TitleLook.Gold);
            Place((RectTransform)t.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(photoW + 30f, -20f), new Vector2(Width - photoW - 56f, 72f));
            var l = SingleLine(Txt("Line", p.transform, 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white), 0.6f);
            l.text = line;
            Place(l.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(photoW + 30f, 24f), new Vector2(Width - photoW - 56f, 44f));
        }

        void Update()
        {
            _time += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _group.alpha = Mathf.Clamp01((Seconds - _time) / Fade);
            if (_time >= Seconds || SceneUI.IsOpen || NewspaperUI.IsOpen) Destroy(gameObject);
        }

        void OnDestroy() { if (_open == this) _open = null; if (_open == null) ArcadeKit.Drop(_picture); }
    }
}
