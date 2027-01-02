using System;
using Trainoro.Simulation;
using UnityEngine;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>ECO-010: "what your money can do": the message in the hall and the cards on CLUB → MONEY.</summary>
    public partial class ClubUI
    {
        MoneyNews _alertMoney;

        /// <summary>A stage or upgrade of a hall can be paid; a tap opens that hall's panel.</summary>
        bool MoneyAlert()
        {
            var news = _sim.MoneyAdvice.Open(out var hall);
            if (news == null) return false;
            var use = _sim.MoneyAdvice.Stage(hall);
            if (use == null) return false;
            _alertMoney = news;
            _alertWanted = true;
            _alertBg.color = AlertLetter;
            string where = _sim.Facilities.Count > 1 ? $"{hall.DisplayName}: " : "";
            _alertText.text = $"<b>{where}You can pay for {use.Title}</b> (${use.Cost:N0}): {use.Effect}. Tap to see.";
            _alertAction = () =>
            {
                _sim.MoneyAdvice.Tapped(news);
                _goalDirty = true;
                StartCoroutine(AtHall(hall, () => { if (_hud != null) _hud.ShowUpgrade(); }));
            };
            return true;
        }

        /// <summary>Shows the hall first if another one is on screen.</summary>
        System.Collections.IEnumerator AtHall(FacilityState hall, Action then)
        {
            var stage = FindAnyObjectByType<HallStage>();
            if (stage != null && stage.Hall != hall)
            {
                if (_hud != null) _hud.ShowHall(hall);
                float until = Time.unscaledTime + 20f;
                yield return null;
                while ((stage.Busy || stage.Hall != hall) && Time.unscaledTime < until) yield return null;
                yield return null;
                if (stage.Hall != hall) yield break;
            }
            then();
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        static string UseIcon(MoneyUseKind k) =>
            k == MoneyUseKind.Stage ? "upgrade" : k == MoneyUseKind.Player ? "transfer" : k == MoneyUseKind.Lesson ? "play_tt" : k == MoneyUseKind.Club ? "club" : "shop";

        void MoneyUses()
        {
            var uses = _sim.MoneyAdvice.List(_hall);
            if (uses.Count == 0)
            {
                var next = _sim.MoneyAdvice.Silent ? null : _sim.MoneyAdvice.Stage(_hall);
                if (next != null) Note($"Worth saving for: {next.Title}, ${next.Cost:N0}. Five days of costs should stay in the bank.");
                return;
            }
            Heading("WHAT YOUR MONEY CAN DO");
            const float h = 196f; float w = Mathf.Floor((PageWidth(false) - 24f) / 3f);
            var b = Board(h);
            for (int i = 0; i < uses.Count; i++)
            {
                var u = uses[i];
                var c = CardAt(b, "Use", (w + 12f) * i, w, h);
                IconAt(c, UseIcon(u.Kind), Gold, 20f, 20f, 50f);
                Label(c, u.Title, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 84f, 12f, w - 104f, 32f);
                Lines(c, Capital(Loc.T(u.Effect)), 19, ArcadeKit.OnBlue, 84f, 46f, w - 104f, 56f);
                float half = w * 0.5f;
                Label(c, $"${u.Cost:N0}", 28, TextAnchor.MiddleLeft, FontStyle.Bold, Gold, 20f, 116f, half - 28f, 34f);
                if (u.PayDays > 0) Label(c, u.PayDays == 1 ? "pays off in a day" : $"pays off in {u.PayDays} days", 17, TextAnchor.MiddleLeft, FontStyle.Normal, Positive, 20f, 150f, half - 28f, 26f);
                CardButton(c, "Show me", null, Accent, true, () => ShowUse(u), half, half - 20f, 20f);
            }
            Gap(4);
        }

        /// <summary>To the place where it is bought; the player decides there.</summary>
        void ShowUse(MoneyUse u)
        {
            var hall = _hall;
            switch (u.Kind)
            {
                case MoneyUseKind.Stage: Close(); StartCoroutine(AtHall(hall, () => { if (_hud != null) _hud.ShowUpgrade(); })); break;
                case MoneyUseKind.Tables: Close(); StartCoroutine(AtHall(hall, () => { if (buildUI != null) buildUI.StartEdit(); })); break;
                case MoneyUseKind.Table: Close(); StartCoroutine(AtHall(hall, () => { if (buildUI != null) buildUI.SetShopOpen(true); })); break;
                case MoneyUseKind.Club: Close(); if (region != null) region.Open(u.Id); break;
                case MoneyUseKind.Player: Go(ClubPage.Squad); _dirty = true; break;
                case MoneyUseKind.Lesson:
                    ClubPlayer p = null;
                    foreach (var x in C.Players) if (x.Id == u.PlayerId) p = x;
                    var e = TrainingExercises.Get(u.Id);
                    Go(ClubPage.Squad);
                    if (p != null && e != null) { OpenSkills(new SkillsOf { squad = p }); _skillsTab = 1; _trainWhat = e.Attribute; _trainHow = e.Id; _trainCoach = u.CoachId; }
                    _dirty = true;
                    break;
            }
        }
    }
}
