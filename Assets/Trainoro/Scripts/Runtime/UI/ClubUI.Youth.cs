using System;
using Trainoro.Simulation;
using UnityEngine;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>YOUTH-001: the youth group in CLUB → Squad.</summary>
    public partial class ClubUI
    {
        void BuildYouth()
        {
            var y = _sim.Youth;
            if (!y.Enabled) return;
            Gap(10);
            if (!y.IsOpen)
            {
                Heading("YOUTH GROUP");
                Note($"Children from {9} years learn table tennis in your club, grow up here and can join the squad at {Youth.SquadAge}, without a signing fee and with a low wage. ${Youth.CostPerChild} a day for each child.");
                var open = NewRow(56f);
                SmallButton(open, $"Start a youth group  ${Youth.OpenPrice:N0}", 330, ButtonBlue, _sim.Ledger.CanAfford(Youth.OpenPrice), () =>
                {
                    if (!y.TryOpen()) return;
                    ClubAudio.Ui(Sfx.UiGoal); Celebrate.Win(); Toast("The first two children are here!");
                });
                return;
            }

            Heading($"YOUTH GROUP  ({y.Children.Count}/{Youth.Places})   ·   ${y.DayCost}/day");
            int cup = Math.Max(0, y.NextCupDay - _sim.Day);
            Note($"Youth cup in {cup} day{(cup == 1 ? "" : "s")}: your best three play against seven other clubs."
                 + (y.LastCupPlace > 0 ? $"  Last time: place {y.LastCupPlace}." : "") + (y.CupsWon > 0 ? $"  Won: {y.CupsWon}." : "") + (y.Graduates > 0 ? $"  Grown up into the squad: {y.Graduates}." : ""));

            var mentorRow = NewRow(50f);
            Cell(mentorRow, "Mentor", 90, 17, FontStyle.Bold, Muted);
            SmallButton(mentorRow, y.Mentor != null ? y.Mentor.Name : "Nobody", 230, y.Mentor != null ? ButtonBlue : ButtonDark, C.Players.Count > 0, () => y.SetMentor(NextMentor()));
            Cell(mentorRow, y.Mentor != null ? "The children learn 35 % faster, the mentor trains 15 % slower" : "A squad player can look after the children: tap to choose", 560, 15, FontStyle.Italic, Muted);

            if (y.Children.Count == 0) Note("No children at the moment. New ones come by themselves.");
            foreach (var c in y.Children)
            {
                int id = c.id;
                var row = NewRow();
                Cell(row, c.name, 170, 18, FontStyle.Bold, Color.white);
                Cell(row, $"Age {c.age}", 65, 16, FontStyle.Normal, c.age >= Youth.LeaveAge - 1 ? Warning : Muted);
                SkillBar(row, c.skill, c.potential);
                Cell(row, $"<color=#{Hex(Positive)}>+{y.DailyGain(c):0.00}</color>/day", 95, 16, FontStyle.Normal, Color.white);
                Cell(row, C.TraitsEnabled ? PlayerTraits.Title(c.Trait) : "", 190, 15, FontStyle.Normal, Accent);
                Flex(row);
                int wait = y.LessonWait(c);
                SmallButton(row, wait > 0 ? $"Lesson {wait}d" : "Lesson", 110, ButtonBlue, wait == 0 && c.skill < c.potential, () =>
                {
                    if (y.TryLesson(id)) { ClubAudio.Ui(Sfx.UiConfirm); Toast($"You play with {c.name}: skill {c.skill:0}"); }
                });
                bool can = y.CanMoveUp(c, out string reason);
                SmallButton(row, can ? "To the squad" : reason, 160, Accent, can, () =>
                {
                    var p = y.TryMoveUp(id);
                    if (p == null) return;
                    Celebrate.Win(); Toast($"{p.Name} moves up to the squad!");
                });
            }
        }

        int NextMentor()
        {
            var l = C.Players; int now = -1;
            for (int i = 0; i < l.Count; i++) if (l[i].Id == _sim.Youth.MentorId) now = i;
            return now + 1 < l.Count ? l[now + 1].Id : 0;
        }

        void OnYouth(string text, bool party)
        {
            if (party) Celebrate.Big(); else ClubAudio.Ui(Sfx.UiGoal);
            Toast(text);
        }
    }
}
