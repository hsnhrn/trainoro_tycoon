using System;
using Trainoro.Simulation;
using UnityEngine;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>YOUTH-001: the youth group in CLUB → TEAM → Youth.</summary>
    public partial class ClubUI
    {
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
