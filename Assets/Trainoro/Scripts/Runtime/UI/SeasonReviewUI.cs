using System;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>REVIEW-001: the season in numbers: place, best player, best match, members, money and new records. The clock stands still.</summary>
    public sealed class SeasonReviewUI : MonoBehaviour
    {
        static SeasonReviewUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;
        GameBootstrap _boot;
        float _speedBefore;

        public static void Show(GameBootstrap boot, SeasonReview r)
        {
            if (_open != null || boot == null || boot.Simulation == null || r == null) return;
            _open = new GameObject("SeasonReviewUI").AddComponent<SeasonReviewUI>();
            _open._boot = boot;
            _open._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            _open.Build(r);
        }

        void Build(SeasonReview r)
        {
            EnsureEventSystem();
            var root = SafeRoot(CreateCanvas("SeasonReviewCanvas", transform, 45));
            var shade = Img("Shade", root, new Color(0f, 0f, 0f, 0.7f));
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = new Vector2(-400f, -200f); srt.offsetMax = new Vector2(400f, 200f);
            var p = Panel(Img("Panel", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f)));
            Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 0f));
            VerticalPanel(p, 32, 10);
            var t = p.transform;
            var divs = _boot.Simulation.League.Settings.divisions;
            string league = divs[Mathf.Clamp(r.division, 0, divs.Length - 1)].title;

            Line(t, $"SEASON {r.season}  ·  {league.ToUpperInvariant()} LEAGUE", 24, Muted, 34f);
            Line(t, $"{League.Ordinal(r.position)} PLACE", 60, r.position <= 3 ? Gold : Color.white, 76f);
            if (r.change != 0) Line(t, r.change > 0 ? "Promoted!" : "Relegated. Next season you come back.", 28, r.change > 0 ? Positive : Negative, 40f);
            Separator(t);
            Pair(t, "Matches", $"{r.won} won, {r.lost} lost  ·  games {r.gamesFor}–{r.gamesAgainst}");
            if (r.bestPlayer.Length > 0) Pair(t, "Best player", $"{r.bestPlayer}  ·  {r.bestWon} games won, {r.bestLost} lost");
            if (r.matchOpponent.Length > 0) Pair(t, "Best match", $"{r.matchUs}–{r.matchThem} against {r.matchOpponent}" + (r.matchGap > 2f ? "  ·  they were the favourites" : ""));
            if (r.improved.Length > 0) Pair(t, "Most improved", $"{r.improved}  ·  skill +{r.improvedBy:0.0}");
            Pair(t, "Members", $"{r.membersFrom:N0} → {r.membersTo:N0}");
            Pair(t, "Money", $"{TrainingHallUI.MoneyText(r.moneyFrom)} → {TrainingHallUI.MoneyText(r.moneyTo)}");
            if (r.trophies > 0) Pair(t, "Tournaments won", $"{r.trophies}");
            foreach (int i in r.records) Line(t, $"NEW CLUB RECORD: {SeasonBook.RecordNames[i]}", 24, Accent, 34f);
            var gap = NewRect("Gap", t).gameObject.AddComponent<LayoutElement>(); gap.preferredHeight = 6f;
            var ok = Btn("Done", t, "NEXT SEASON", 30, Accent, Close, out _, Sfx.UiConfirm);
            ok.gameObject.AddComponent<LayoutElement>().preferredHeight = 92f;
        }

        static void Line(Transform t, string text, int size, Color color, float height)
        {
            var l = SingleLine(Txt("Line", t, size, TextAnchor.MiddleCenter, FontStyle.Bold, color));
            l.text = text;
            l.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        static void Pair(Transform t, string what, string value)
        {
            var row = Row("Pair", t, 20);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;
            var a = SingleLine(Txt("What", row.transform, 25, TextAnchor.MiddleRight, FontStyle.Normal, Muted)); a.text = what; Size(a.gameObject, 300, 40);
            var b = SingleLine(Txt("Value", row.transform, 25, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white)); b.text = value;
            var le = b.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1; le.preferredHeight = 40;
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
