using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>GOAL-002: CLUB → FAME (goals, trophies, achievements) and the small box with the three goals in the hall view.</summary>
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
            if (on) { H.AmbitionDone += OnAmbition; H.Achieved += OnAchieved; H.TrophyWon += OnTrophy; H.Changed += MarkDirty; _sim.ShopStepReached += OnShopStep; _sim.Restored += ForgetNews; _sim.SeasonBook.Ready += OnReview; _sim.Stories.Changed += MarkDirty; _sim.Stories.News += Toast; _sim.Stories.Arrived += OnLetter; _sim.League.PassArrived += OnPass; _sim.Youth.News += OnYouth; _sim.Club.Training.Ended += OnLessonEnd; _sim.Youth.Changed += MarkDirty; }
            else { H.AmbitionDone -= OnAmbition; H.Achieved -= OnAchieved; H.TrophyWon -= OnTrophy; H.Changed -= MarkDirty; _sim.ShopStepReached -= OnShopStep; _sim.Restored -= ForgetNews; _sim.SeasonBook.Ready -= OnReview; _sim.Stories.Changed -= MarkDirty; _sim.Stories.News -= Toast; _sim.Stories.Arrived -= OnLetter; _sim.League.PassArrived -= OnPass; _sim.Youth.News -= OnYouth; _sim.Club.Training.Ended -= OnLessonEnd; _sim.Youth.Changed -= MarkDirty; }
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

        /// <summary>Nothing may open over a window, the shop, EDIT HALL, a visit, the tutorial, a loading hall, or a match, training or lesson in the hall.</summary>
        bool NewsMayOpen => (_hud == null || (!_hud.OtherWindowOpen && !_hud.WindowOver() && !_hud.SettingsOpen && (_hud.build == null || !_hud.build.IsActive)))
            && !IsOpen && !TutorialUI.Active && !GameBootstrap.Visiting && !LifeBusy && !_goingToTrain && !HallLoading;

        /// <summary>You play, are on the way to a table, or watch a lesson: news would call it off (TRAIN-001).</summary>
        static bool LifeBusy { get { var d = ClubLifeDirector.Instance; return d != null && (d.ManagerPlaying || d.MpInvitePending || d.LessonShowing); } }

        /// <summary>The dark screen while another hall loads would hide the page.</summary>
        bool HallLoading { get { if (_stage == null) _stage = FindAnyObjectByType<HallStage>(); return _stage != null && _stage.Busy; } }
        HallStage _stage;

        void ShowNews()
        {
            if (Desk.Waiting == 0 || !NewsMayOpen) return;
            var news = Desk.Next();
            if (news.still == null || news.still()) NewsDesk.Show(FindAnyObjectByType<GameBootstrap>(), news);
        }

        /// <summary>The three rows under the goal box; the whole box opens the Goals page.</summary>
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
            b.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); Open(ClubPage.Goals); });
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

    }
}
