using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// The score line of a league match, on the screen and on the arena's board: both players with their club's logo, points,
    /// games and who serves. Shared by the coached match (<see cref="LiveMatchUI"/>) and the watched one (<see cref="WatchMatchUI"/>).
    /// </summary>
    public sealed class MatchScoreBar
    {
        public static readonly Color Back = new Color(0.04f, 0.07f, 0.16f, 0.93f);

        readonly TMP_Text _games, _points, _us, _them, _usInfo, _themInfo;
        readonly GameObject _servesUs, _servesThem;

        public MatchScoreBar(Transform root, ClubEmblemDesign us, ClubEmblemDesign them)
        {
            var bar = Img("Score", root, Back);
            Place(bar.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(1240, 112));
            var t = bar.transform;
            _us = Label("Us", t, 34, TextAnchor.MiddleLeft, Accent, 112, -10, 340, 50);
            _usInfo = Label("UsInfo", t, 20, TextAnchor.MiddleLeft, Muted, 112, -62, 340, 34);
            _them = Label("Them", t, 34, TextAnchor.MiddleRight, Color.white, 788, -10, 340, 50);
            _themInfo = Label("ThemInfo", t, 20, TextAnchor.MiddleRight, Muted, 788, -62, 340, 34);
            Place(EmblemArt.Logo(t, "UsLogo", us).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(92, 92)); // CLUB-LOGO
            Place(EmblemArt.Logo(t, "ThemLogo", them).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(1136, -10), new Vector2(92, 92));
            _points = Label("Points", t, 62, TextAnchor.MiddleCenter, Color.white, 480, -2, 280, 72);
            _games = Label("Games", t, 20, TextAnchor.MiddleCenter, Gold, 450, -74, 340, 32);
            _servesUs = Serves(t, 462); _servesThem = Serves(t, 764);
        }

        /// <summary>The orange name is the team you are for.</summary>
        public void Highlight(bool us) { _us.color = us ? Accent : Color.white; _them.color = us ? Color.white : Accent; }

        public void Show(ArenaInfo board, string us, string usInfo, string them, string themInfo, int pointsUs, int pointsThem, int gamesUs, int gamesThem, int need, bool over)
        {
            _us.text = us; _usInfo.text = usInfo;
            _them.text = them; _themInfo.text = themInfo;
            _points.text = $"{pointsUs} : {pointsThem}";
            _games.text = $"Games {gamesUs} : {gamesThem}  ·  first to {need}";
            bool ours = LiveMatch.ServesFirst(pointsUs, pointsThem) == ((gamesUs + gamesThem) % 2 == 0);
            _servesUs.SetActive(ours && !over); _servesThem.SetActive(!ours && !over);
            if (board == null) return;
            if (board.boardNames != null) board.boardNames.text = $"{us}\n{them}";
            if (board.boardPoints != null) board.boardPoints.text = $"{pointsUs}\n{pointsThem}";
            if (board.boardGames != null) board.boardGames.text = $"{gamesUs}\n{gamesThem}";
        }

        static GameObject Serves(Transform parent, float x)
        {
            var ball = Img("Serves", parent, Orange);
            ball.sprite = Circle();
            Place(ball.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(x, -38), new Vector2(20, 20));
            return ball.gameObject;
        }

        static Sprite _circle;
        public static Sprite Circle()
        {
            if (_circle != null) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Circle", hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude)));
            tex.Apply(false, true);
            return _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>A one-line label at a fixed place, from its parent's top left corner.</summary>
        public static TMP_Text Label(string name, Transform parent, int size, TextAnchor anchor, Color color, float x, float y, float w, float h)
        {
            var l = SingleLine(Txt(name, parent, size, anchor, FontStyle.Bold, color));
            Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
            return l;
        }
    }
}
