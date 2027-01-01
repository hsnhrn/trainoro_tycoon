using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>GOAL-002: CLUB → Honours (goals, trophies, achievements) and the small box with the three goals in the hall view.</summary>
    public partial class ClubUI
    {
        static readonly string[] SizeNames = { "Small", "Medium", "Large" };
        static readonly Color[] SizeColors = { new Color(0.45f, 0.8f, 0.95f), Gold, Accent };

        readonly TMP_Text[] _ambitionTitles = new TMP_Text[3], _ambitionStatus = new TMP_Text[3];
        readonly GameObject[] _ambitionRows = new GameObject[3];
        GameObject _goalHead;

        Honours H => _sim.Honours;
        bool AnyAmbition { get { foreach (var a in H.Ambitions) if (a != null) return true; return false; } }

        void SubscribeHonours(bool on)
        {
            if (on) { H.AmbitionDone += OnAmbition; H.Achieved += OnAchieved; H.TrophyWon += OnTrophy; H.Changed += MarkDirty; _sim.ShopStepReached += OnShopStep; _sim.Restored += ForgetNews; _sim.SeasonBook.Ready += OnReview; _sim.Stories.Changed += MarkDirty; _sim.Stories.News += Toast; _sim.Stories.Arrived += OnLetter; _sim.League.PassArrived += OnPass; _sim.Youth.News += OnYouth; _sim.Youth.Changed += MarkDirty; }
            else { H.AmbitionDone -= OnAmbition; H.Achieved -= OnAchieved; H.TrophyWon -= OnTrophy; H.Changed -= MarkDirty; _sim.ShopStepReached -= OnShopStep; _sim.Restored -= ForgetNews; _sim.SeasonBook.Ready -= OnReview; _sim.Stories.Changed -= MarkDirty; _sim.Stories.News -= Toast; _sim.Stories.Arrived -= OnLetter; _sim.League.PassArrived -= OnPass; _sim.Youth.News -= OnYouth; _sim.Youth.Changed -= MarkDirty; }
        }

        void OnLetter(StoryCase c) => ClubAudio.Ui(Sfx.UiConfirm);
        void OnPass(FreePass p) // MATCH-008
        {
            ClubAudio.Ui(Sfx.UiConfirm);
            Toast(p.Squad ? "Somebody sends you free passes for a big match: for you and your team!" : "Somebody sends you a free pass for a big match!");
            MarkDirty();
        }
        void OnAmbition(Ambition a) { if (a.Size == AmbitionSize.Large) Celebrate.Big(); else ClubAudio.Ui(Sfx.UiGoal); Toast($"Goal reached: {a.Title}   +${a.Reward:N0}"); }
        void OnAchieved(Achievement a) { ClubAudio.Ui(Sfx.UiGoal); Toast($"Achievement: {a.Title}  ·  {a.Text}"); }
        void OnTrophy(Trophy t) => Toast($"New trophy on the shelf: {t.Text}");

        /// <summary>UI-018: big news waits here until nothing else is open.</summary>
        public readonly NewsDesk Desk = new NewsDesk();
        void OnReview(SeasonReview r) => Desk.Post(NewsDesk.SeasonOver(_sim, r)); // REVIEW-001
        void OnShopStep(int from, int to) => Desk.Post(new NewsItem { form = NewsForm.ShopStep, from = from, to = to }); // SHOP-001
        void ForgetNews() => Desk.Clear();

        /// <summary>Nothing may open over a window, the shop, EDIT HALL, a visit, the tutorial, a loading hall or a match the player plays in the hall.</summary>
        bool NewsMayOpen => (_hud == null || (!_hud.OtherWindowOpen && !_hud.WindowOver() && !_hud.SettingsOpen && (_hud.build == null || !_hud.build.IsActive)))
            && !IsOpen && !TutorialUI.Active && !GameBootstrap.Visiting && (ClubLifeDirector.Instance == null || !ClubLifeDirector.Instance.ManagerPlaying)
            && !HallLoading;

        /// <summary>The dark screen while another hall loads would hide the page.</summary>
        bool HallLoading { get { if (_stage == null) _stage = FindAnyObjectByType<HallStage>(); return _stage != null && _stage.Busy; } }
        HallStage _stage;

        void ShowNews()
        {
            if (Desk.Waiting == 0 || !NewsMayOpen) return;
            var news = Desk.Next();
            if (news.still == null || news.still()) NewsDesk.Show(FindAnyObjectByType<GameBootstrap>(), news);
        }

        /// <summary>The three rows under the goal box; the whole box opens the Honours tab.</summary>
        void BuildAmbitionRows(RectTransform box, GameObject head)
        {
            _goalHead = head;
            for (int i = 0; i < 3; i++)
            {
                var row = Row("Ambition" + i, box, 10);
                _ambitionRows[i] = row.gameObject;
                _ambitionTitles[i] = SingleLine(Txt("Title", row.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white));
                var le = _ambitionTitles[i].gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1; le.preferredHeight = 26;
                _ambitionStatus[i] = SingleLine(Txt("Status", row.transform, 18, TextAnchor.MiddleRight, FontStyle.Bold, Gold));
                Size(_ambitionStatus[i].gameObject, 190, 26);
            }
            var b = box.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); Open(Tab.Honours); });
        }

        readonly System.Collections.Generic.List<Goal> _openGoals = new System.Collections.Generic.List<Goal>();

        /// <summary>PACE-002: under the current goal the three running goals; before they start, up to two open first goals.</summary>
        void RefreshAmbitionBox(bool firstGoals)
        {
            bool running = AnyAmbition;
            _sim.OpenGoals(_openGoals);
            if (_goalHead.activeSelf != firstGoals)
            {
                _goalHead.SetActive(firstGoals);
                _goalFill.parent.gameObject.SetActive(firstGoals);
            }
            bool hint = firstGoals && !running;
            if (_goalHint.gameObject.activeSelf != hint) _goalHint.gameObject.SetActive(hint);
            for (int i = 0; i < 3; i++)
            {
                var a = H.Ambitions[i];
                var g = !running && i < 2 && i < _openGoals.Count ? _openGoals[i] : null;
                bool any = a != null || g != null;
                if (_ambitionRows[i].activeSelf != any) _ambitionRows[i].SetActive(any);
                if (!any) continue;
                if (a == null)
                {
                    _ambitionTitles[i].text = $"<color=#{Hex(Accent)}>■</color>  {g.Title}";
                    _ambitionStatus[i].text = g.Status(_sim);
                    continue;
                }
                _ambitionTitles[i].text = $"<color=#{Hex(SizeColors[i])}>■</color>  {a.Title}";
                _ambitionStatus[i].text = a.Status;
            }
        }

        void BuildHonours()
        {
            Heading("GOALS");
            var current = _sim.CurrentGoal;
            if (current != null) // PACE-002: the current first goal and the open ones beside it
            {
                Note($"{C.GoalsDone} of {Goals.All.Count} first goals done.");
                _sim.OpenGoals(_openGoals);
                _openGoals.Insert(0, current);
                foreach (var g in _openGoals)
                {
                    var row = NewRow(52f);
                    Cell(row, "Goal", 80, 17, FontStyle.Bold, Accent);
                    Cell(row, $"{g.Title}\n<size=16><color=#{Hex(Muted)}>{g.Hint}</color></size>", 800, 18, FontStyle.Bold, Color.white);
                    Cell(row, g.Status(_sim), 110, 17, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
                    Cell(row, $"+${g.Reward:N0}", 120, 17, FontStyle.Bold, Positive, TextAnchor.MiddleRight);
                }
                Gap(6);
            }
            if (!AnyAmbition) Note(_sim.RunningGoalsStarted ? "New goals come with the next day." : "From the third hall level on, three goals of your own run beside them.");
            else
                for (int i = 0; i < 3; i++)
                {
                    var a = H.Ambitions[i];
                    if (a == null) continue;
                    var row = NewRow(52f);
                    var size = (AmbitionSize)i;
                    Cell(row, SizeNames[i], 80, 17, FontStyle.Bold, SizeColors[i]);
                    Cell(row, $"{a.Title}\n<size=16><color=#{Hex(Muted)}>{a.Hint}</color></size>", 560, 18, FontStyle.Bold, Color.white);
                    Cell(row, a.Status, 230, 17, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
                    Cell(row, $"+${a.Reward:N0}", 120, 17, FontStyle.Bold, Positive, TextAnchor.MiddleRight);
                    SmallButton(row, "Another", 120, ButtonDark, H.CanSwap, () => { H.Swap(size); _dirty = true; });
                }

            Gap(6);
            Heading($"TROPHIES  ·  {H.Trophies.Count}");
            if (H.Trophies.Count == 0) Note("Win a tournament or finish a season in the top 3: the trophy goes on the shelf in your hall.");
            else
            {
                Note($"League titles {H.Titles}  ·  tournaments {H.TournamentsWon}  ·  top 3 seasons {H.TopThree}  ·  best winning run {H.BestStreak} matches");
                var best = TrophyShelf.Best(H.Trophies, 6);
                foreach (var t in best)
                {
                    var row = NewRow(28f);
                    Cell(row, $"<color=#{Hex(t.Kind == TrophyKind.League2 ? Muted : t.Kind == TrophyKind.League3 ? Orange : Gold)}>●</color>  {t.Text}", 900, 17, FontStyle.Normal, Color.white);
                    Cell(row, $"day {t.Day:N0}", 160, 17, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
                }
            }

            Gap(6);
            Heading("CLUB RECORDS");
            var book = _sim.SeasonBook;
            if (book.Last == null) Note("The first finished season sets the records.");
            else
            {
                var values = new string[SeasonBook.RecordNames.Length];
                for (int i = 0; i < values.Length; i++) values[i] = $"{SeasonBook.RecordNames[i]}: <b>{(i == 4 ? TrainingHallUI.MoneyText(book.Record(i)) : book.Record(i).ToString("N0"))}</b>";
                Note(string.Join("  ·  ", values));
                var row = NewRow(48f);
                Cell(row, "Season reviews", 170, 17, FontStyle.Bold, Muted);
                for (int i = book.Reviews.Count - 1; i >= Math.Max(0, book.Reviews.Count - 6); i--)
                {
                    var r = book.Reviews[i];
                    SmallButton(row, $"Season {r.season}", 140, ButtonDark, true, () => { Close(); NewspaperUI.Show(FindAnyObjectByType<GameBootstrap>(), NewsDesk.SeasonPage(_sim, r)); });
                }
            }

            Gap(6);
            Heading($"ACHIEVEMENTS  ·  {H.AchievementsDone} of {Honours.Achievements.Length}");
            HorizontalLayoutGroup line = null;
            for (int i = 0; i < Honours.Achievements.Length; i++)
            {
                var a = Honours.Achievements[i];
                if (i % 3 == 0) line = NewRow(50f);
                bool done = H.Has(a.Id);
                int now = done ? a.Target : Math.Max(0, a.Value(_sim));
                Cell(line, $"<b>{a.Title}</b>\n<size=16>{a.Text}{(done || a.Target <= 1 ? "" : $"  ({now:N0} / {a.Target:N0})")}</size>", 366, 17, FontStyle.Normal, done ? Gold : Muted);
            }
        }
    }
}
