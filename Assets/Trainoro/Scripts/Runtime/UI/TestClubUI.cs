#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// TEST-001 (DR-132): the TEST button of the test club and its window. Development builds and the editor only.
    /// The test club is a copy in its own save (slot "test"): nothing here can reach the player's own club.
    /// </summary>
    public class TestClubUI : MonoBehaviour
    {
        GameBootstrap _boot;
        TrainingHallUI _hud;
        GameObject _button, _window;
        TMP_Text _info;
        float _speedBefore = 1f;

        ClubSimulation Sim => _boot.Simulation;

        public void Bind(GameBootstrap boot, TrainingHallUI hud)
        {
            _boot = boot; _hud = hud;
            var b = Btn("Test", SafeRoot(CreateCanvas("TestCanvas", transform, 13)), "TEST", 24, ArcadeKit.CloseRed * 0.9f, Open, out _);
            _button = b.gameObject;
            Place((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -182f), new Vector2(150f, 60f)); // under SHOP
            BuildWindow(SafeRoot(CreateCanvas("TestWindowCanvas", transform, 47)));
        }

        void Update()
        {
            bool show = !LiveMatchUI.IsOpen && !(StartScreenUI.Instance != null && StartScreenUI.Instance.IsOpen);
            if (_button.activeSelf != show) _button.SetActive(show);
        }

        void BuildWindow(Transform root)
        {
            var shade = Img("TestWindow", root, new Color(0f, 0f, 0f, 0.6f));
            _window = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            var panel = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1120, 0));
            VerticalPanel(panel, 26, 10);

            var header = Row("Header", panel.transform, 10);
            ArcadeKit.HeaderRibbon(header.transform, "TEST CLUB", 300, 78, 26, 22);
            NewRect("Flex", header.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Close", header.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 56, 56);
            _info = Txt("Info", panel.transform, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);

            var row = Section(panel.transform, "MONEY AND SHOP");
            Tool(row, "Money1", "+$100,000", () => { TestTools.Money(Sim, 100000); return "Money added"; });
            Tool(row, "Money2", "+$5,000,000", () => { TestTools.Money(Sim, 5000000); return "Money added"; });
            Tool(row, "Unlock", "Unlock everything", () => { TestTools.UnlockAll(Sim); return "Everything unlocked, halls at full level, reputation 100"; });
            Tool(row, "Crown", "Get Crown Bay", GetCrownBay);

            row = Section(panel.transform, "COACH A MATCH NOW");
            string[] leagues = { "Local", "Regional", "National", "International" };
            for (int i = 0; i < leagues.Length; i++) { int d = i; Tool(row, "Match" + d, leagues[d], () => Match(d), 202f); }
            Tool(row, "MatchTeam", "My second team", TeamMatch, 202f);

            row = Section(panel.transform, "TEAM AND TIME");
            Tool(row, "Team", "Players +15 skill", () => { TestTools.BetterTeam(Sim); return "Every player is 15 points better"; });
            Tool(row, "Week", "+7 days", () => { TestTools.Days(Sim, 7); return null; });
            Tool(row, "Month", "+30 days", () => { TestTools.Days(Sim, 30); return null; });
            Tool(row, "Tournament", "Before the tournament", () => { TestTools.ToTournament(Sim); return "The next tournament is tomorrow"; });

            row = Section(panel.transform, "THIS TEST CLUB");
            Tool(row, "Pass", "Free pass now", () => TestTools.FreePass(Sim) ? "A free pass is here: see the bar at the top" : "No match to watch now");
            Tool(row, "Fresh", "New copy of my club", () => { _boot.OpenTestClub(true); return null; });
            Tool(row, "Back", "Back to my own club", () => { _boot.LeaveTestClub(); return null; });
            _window.SetActive(false);
        }

        static Transform Section(Transform panel, string title)
        {
            Separator(panel);
            Txt("Title", panel, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Accent).text = title;
            return Row(title, panel, 12).transform;
        }

        void Tool(Transform row, string name, string label, Func<string> run, float width = 256f) =>
            Size(Btn(name, row, label, 20, ButtonBlue, () =>
            {
                string said = run();
                if (_window == null) return;
                Refresh();
                if (said != null && _hud != null) _hud.Toast(said);
            }, out _).gameObject, width, 64);

        string GetCrownBay()
        {
            if (!TestTools.GetCrownBay(Sim, out var hall, out string reason))
            {
                foreach (var f in Sim.Facilities) if (f.IsCrown) hall = f; // already ours: just go there
                if (hall == null) return reason;
            }
            Close();
            _boot.ShowHall(hall);
            return "Crown Bay is yours";
        }

        string Match(int division)
        {
            if (Sim.Club.Players.Count == 0) return "You need a player first (CLUB → TEAM → Transfers)";
            if (!TestTools.MatchIn(Sim, division)) return "No match can be played now";
            Close();
            LiveMatchUI.Show(_boot, _hud);
            return null;
        }

        string TeamMatch()
        {
            int team = TestTools.TeamMatch(Sim);
            if (team == 0) return "You need a second club with a team (Get Crown Bay)";
            Close();
            LiveMatchUI.Show(_boot, _hud, team);
            return null;
        }

        void Refresh()
        {
            var lg = Sim.League;
            _info.text = $"A copy of your club: your own club is not touched.\nDay {Sim.Day:N0}  ·  ${Sim.Ledger.Money:N0}" + (lg.Started ? $"  ·  {lg.Current.title}" : "");
        }

        void Open()
        {
            _speedBefore = _boot.Clock.Speed;
            _boot.Clock.SetSpeed(0f);
            Refresh();
            _window.SetActive(true);
        }

        void Close()
        {
            if (!_window.activeSelf) return;
            _window.SetActive(false);
            _boot.Clock.SetSpeed(_speedBefore);
        }
    }
}
#endif
