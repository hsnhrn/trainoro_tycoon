using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// KI-009: the start screen (Continue / New game) and the New-game confirmation, also reachable from SETTINGS.
    /// The game clock is paused while the start screen is up. Code-built like the other HUDs.
    /// </summary>
    public class StartScreenUI : MonoBehaviour
    {
        GameBootstrap _boot;
        GameObject _start, _confirm, _over;
        TMP_Text _confirmBody;
        TMP_InputField _nameInput; // new club only: the player names the club before START
        TMP_Text _nameError;
        float _speedBefore = 1f;
        Transform _root;

        public static StartScreenUI Instance { get; private set; }

        public bool IsOpen => _over != null || (_start != null && _start.activeSelf) || (_confirm != null && _confirm.activeSelf);

        public void Bind(GameBootstrap boot, bool showStart)
        {
            _boot = boot;
            Instance = this;
            EnsureEventSystem();
            var canvas = CreateCanvas("StartCanvas", transform, 60);
            var root = SafeRoot(canvas);
            _root = root;
            BuildStart(root);
            BuildConfirm(root);
            _confirm.SetActive(false);
            _start.SetActive(showStart);
            if (showStart) Pause();
            if (showStart && _nameInput != null) _nameInput.ActivateInputField(); // opens the phone keyboard
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Pause()
        {
            _speedBefore = _boot.Clock.IsPaused ? 1f : _boot.Clock.Speed;
            _boot.Clock.SetSpeed(0f);
        }

        void Resume() => _boot.Clock.SetSpeed(_speedBefore);

        // ---------------------------------------------------------------- Start screen

        void BuildStart(Transform root)
        {
            var shade = Img("StartScreen", root, new Color(0.03f, 0.04f, 0.07f, 0.86f));
            _start = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero; // blocks the hall behind it

            var panel = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            bool fresh = !_boot.LoadedSave;
            if (fresh) // top of the screen: the phone keyboard covers the lower half while the name is typed
                Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(760, 0));
            else
                Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 0));
            VerticalPanel(panel, 36, 16);

            var lang = LanguageButton(shade.transform, 20); // LANG-001
            Place((RectTransform)lang.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -84f), new Vector2(150f, 56f));

            var titleRow = Row("TitleRow", panel.transform, 0);
            titleRow.childAlignment = TextAnchor.MiddleCenter;
            TitleView.Create(titleRow.transform, fresh ? 150f : 240f); // ART-030; smaller when the keyboard needs the room
            Separator(panel.transform);

            var sim = _boot.Simulation;
            var info = Txt("Club", panel.transform, 22, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white);
            var old = _boot.Carried;
            info.text = fresh && old != null ? $"A fresh start after {old.clubName}. You {(old.bankrupt ? "start with" : "keep")} <color=#{Hex(Gold)}><b>${sim.Ledger.Money:N0}</b></color>: use it for a better hall, players, or buy a club on the region map.\n<b>Name your new club:</b>"
                      : fresh ? "Welcome! Build your own table tennis club, from one table to an academy.\n<b>First, name your club:</b>"
                              : ClubSummary(sim);
            if (_boot.AwayPaid > 0) // AWAY-001
                info.text += $"\n<color=#{Hex(Positive)}><b>While you were away: +${_boot.AwayPaid:N0}</b></color>  <size=19><color=#{Hex(Muted)}>{_boot.AwayHours:0.#} hours, at most {AwayIncome.MaxHours:0} count</color></size>";
            if (_boot.LoadNotice != null) info.text = $"<color=#{Hex(Warning)}>{_boot.LoadNotice}</color>\n{info.text}"; // KI-166
            if (fresh)
            {
                _nameInput = InputField("ClubName", panel.transform, 680, 68, 28, "Your club's name", ClubNames.MaxLength);
                _nameInput.onSubmit.AddListener(_ => StartNamedClub());
                _nameError = Txt("NameError", panel.transform, 18, TextAnchor.MiddleCenter, FontStyle.Normal, Negative);
                _nameError.text = "";
            }

            var row = Row("Buttons", panel.transform, 20);
            row.childAlignment = TextAnchor.MiddleCenter;
            if (_boot.LoadedSave)
            {
                var cont = Btn("Continue", row.transform, "CONTINUE", 28, Accent, Continue, out _, Sfx.UiConfirm);
                Size(cont.gameObject, 300, 80);
                var newGame = Btn("NewGame", row.transform, "NEW GAME", 24, ButtonDark, ShowConfirm, out _);
                Size(newGame.gameObject, 240, 80);
            }
            else
            {
                var go = Btn("Start", row.transform, "START", 28, Accent, StartNamedClub, out _, null);
                Size(go.gameObject, 300, 80);
            }
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (!GameBootstrap.InTestClub && _boot.LoadedSave) // TEST-001
            {
                var testRow = Row("Test", panel.transform, 16);
                testRow.childAlignment = TextAnchor.MiddleCenter;
                Size(Btn("TestClub", testRow.transform, "TEST CLUB", 20, ArcadeKit.CloseRed * 0.9f, () => _boot.OpenTestClub(), out _, Sfx.UiConfirm).gameObject, 200, 56);
                Size(SingleLine(Txt("TestHint", testRow.transform, 18, TextAnchor.MiddleLeft, FontStyle.Italic, Muted)).gameObject, 440, 56);
                testRow.transform.Find("TestHint").GetComponent<TMP_Text>().text = "A copy to try everything. Your club stays as it is.";
            }
#endif
        }

        /// <summary>"Harbour Spin Club: day 2624 · $1,675,984 · Reputation 76 (International) · 16 members".</summary>
        public static string ClubSummary(ClubSimulation sim)
        {
            int members = 0;
            foreach (var f in sim.Facilities) members += f.Members;
            return $"<b>{sim.Club.Name}</b>: day {sim.Day:N0}  ·  <color=#{Hex(Gold)}>{TrainingHallUI.MoneyText(sim.Ledger.Money)}</color>\n" + // two lines: it used to break inside "24 members"
                   $"reputation {sim.Club.Reputation:0} ({Club.ReputationTitle(sim.Club.Reputation)})  ·  {members} member{(members == 1 ? "" : "s")}";
        }

        /// <summary>New club: START only once the name is valid; the name is saved at once.</summary>
        void StartNamedClub()
        {
            if (!_start.activeSelf) return;
            if (!_boot.Simulation.Club.Rename(_nameInput.text))
            {
                ClubAudio.Ui(Sfx.UiError);
                _nameError.text = $"Enter a club name ({ClubNames.MinLength}–{ClubNames.MaxLength} characters).";
                _nameInput.ActivateInputField();
                return;
            }
            ClubAudio.Ui(Sfx.UiConfirm);
            _boot.Save();
            Continue();
        }

        void Continue()
        {
            _start.SetActive(false);
            Resume();
        }

        // ---------------------------------------------------------------- Game over (REGION-001)

        /// <summary>The last club was sold (by the player or, ECO-004, by the bank): its record, and a new start with the money.</summary>
        public void ShowGameOver(CarryData r)
        {
            if (_over != null) return;
            _confirm.SetActive(false);
            var shade = Img("GameOver", _root, new Color(0.03f, 0.04f, 0.07f, 0.92f));
            _over = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            var panel = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820, 0));
            VerticalPanel(panel, 36, 14);
            Size(Title3D.Create(panel.transform, "GAME OVER", 72, TitleLook.Gold).gameObject, 740, 92);
            Txt("Sub", panel.transform, 22, TextAnchor.MiddleCenter, FontStyle.Italic, Muted).text = r.bankrupt ? $"{r.clubName} is bankrupt: the bank sold your last club." : $"{r.clubName} has no club left to run.";
            Separator(panel.transform);
            var divs = _boot.Simulation.League.Settings.divisions;
            Txt("Record", panel.transform, 22, TextAnchor.MiddleCenter, FontStyle.Normal, Color.white).text =
                $"{r.day:N0} days  ·  {r.seasons} season{(r.seasons == 1 ? "" : "s")}  ·  {r.wins:N0} league win{(r.wins == 1 ? "" : "s")}\n" +
                $"Best division: {divs[Mathf.Clamp(r.bestDivision, 0, divs.Length - 1)].title}  ·  reputation {r.reputation:0}  ·  {r.members:N0} members";
            int start = Mathf.Max(r.money, _boot.StartingMoney);
            Txt("Money", panel.transform, 26, TextAnchor.MiddleCenter, FontStyle.Bold, Gold).text = r.money > 0 ? $"Your money is safe: ${start:N0} for your next club" : $"The debt is gone. You start your next club with ${start:N0}";
            var row = Row("Buttons", panel.transform, 20);
            row.childAlignment = TextAnchor.MiddleCenter;
            Size(Btn("NewClub", row.transform, "START A NEW CLUB", 26, Accent, () => _boot.StartAfterGameOver(), out _, Sfx.UiConfirm).gameObject, 360, 80);
        }

        // ---------------------------------------------------------------- New game confirmation

        void BuildConfirm(Transform root)
        {
            var shade = Img("NewGameConfirm", root, new Color(0f, 0f, 0f, 0.6f));
            _confirm = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;

            var panel = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 0));
            VerticalPanel(panel, 30, 14);
            ArcadeKit.HeaderRibbon(Row("Header", panel.transform, 0).transform, "START A NEW CLUB?", 480, 80, 30, 26);
            _confirmBody = Txt("Body", panel.transform, 20, TextAnchor.UpperLeft, FontStyle.Normal, Muted);

            var row = Row("Buttons", panel.transform, 16);
            row.childAlignment = TextAnchor.MiddleRight;
            NewRect("Spacer", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var cancel = Btn("Cancel", row.transform, "Cancel", 22, ButtonDark, HideConfirm, out _, Sfx.UiBack);
            Size(cancel.gameObject, 180, 64);
            var ok = Btn("ConfirmNewGame", row.transform, "New game", 22, ArcadeKit.CloseRed * 0.9f, () => _boot.StartNewGame(), out _, Sfx.UiConfirm);
            Size(ok.gameObject, 200, 64);
        }

        /// <summary>Asks before replacing the club (from the start screen or SETTINGS).</summary>
        public void ShowConfirm()
        {
            var sim = _boot.Simulation;
            _confirmBody.text = $"Your current club is replaced by a new one with ${_boot.StartingMoney:N0} and one table.\n{ClubSummary(sim)}\n" +
                                "<i>A copy of the current club is kept as a backup (save_main_previous.json).</i>";
            _confirm.SetActive(true);
            _confirm.transform.SetAsLastSibling();
        }

        void HideConfirm() => _confirm.SetActive(false);
    }
}
