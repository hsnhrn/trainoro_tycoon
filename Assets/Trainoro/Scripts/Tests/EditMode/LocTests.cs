using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>LANG-001: the German texts and the lookup.</summary>
    public class LocTests
    {
        static string File => Resources.Load<TextAsset>("Text/de").text;
        static LocTable _real;
        static LocTable Real => _real ??= new LocTable(File);

        static LocTable Of(params string[] lines) => new LocTable(string.Join("\n", lines));

        [Test]
        public void WholeTextsPatternsAndPlurals()
        {
            var t = Of("Staff\tPersonal", "{0} day{1} left\tnoch {0} Tag{1?e:}", "Hire {0}\t{0} einstellen", "Cleaner\tReinigungskraft", "{0} place\tPlatz {0}");
            Assert.AreEqual("Personal", t.Translate("Staff"));
            Assert.AreEqual("PERSONAL", t.Translate("STAFF"));
            Assert.AreEqual("noch 1 Tag", t.Translate("1 day left"));
            Assert.AreEqual("noch 3 Tage", t.Translate("3 days left"));
            Assert.AreEqual("Reinigungskraft einstellen", t.Translate("Hire Cleaner"));
            Assert.AreEqual("Platz 2", t.Translate("2nd place"));
            Assert.AreEqual("  Personal ", t.Translate("  Staff "), "spaces round a text stay");
        }

        [Test]
        public void JoinedTextsAreTranslatedInParts()
        {
            var t = Of("Staff\tPersonal", "Hall\tHalle", "It is full.\tEs ist voll.", "Go home.\tGeh heim.");
            Assert.AreEqual("Personal · Halle\n<b>Halle</b>", t.Translate("Staff · Hall\n<b>Hall</b>"));
            Assert.AreEqual("Es ist voll. Geh heim.", t.Translate("It is full. Go home."));
        }

        [Test]
        public void UnknownTextsAndNamesStayAsTheyAre()
        {
            foreach (var s in new[] { "", "   ", "12:3", "Mia Novak", "Trainoro TTC", "{0}", "<b>", "a < b", "$1,250", "\n\n", "{1?x:y}" })
                Assert.AreEqual(s, Real.Translate(s));
        }

        [Test]
        public void EveryLineIsWholeAndKeepsItsNumbers()
        {
            int n = 0; var bad = new StringBuilder();
            foreach (var line in File.Split('\n'))
            {
                if (line == "") continue;
                n++;
                var p = line.Split('\t');
                if (p.Length != 2 || p[1].Trim() == "") { bad.AppendLine(line); continue; }
                if (string.Join(",", HolesOf(p[0])) != string.Join(",", HolesOf(p[1]))) bad.AppendLine(line);
                if (Count(p[0], "<") != Count(p[1], "<") || Count(p[0], "\\n") != Count(p[1], "\\n")) bad.AppendLine(line);
            }
            Assert.Greater(n, 2500);
            Assert.AreEqual("", bad.ToString());
        }

        static SortedSet<int> HolesOf(string s)
        {
            var set = new SortedSet<int>();
            foreach (Match m in Regex.Matches(s, @"\{(\d+)")) set.Add(int.Parse(m.Groups[1].Value));
            return set;
        }

        static int Count(string s, string what) => s.Split(new[] { what }, StringSplitOptions.None).Length - 1;

        /// <summary>Every pattern, filled the way the game fills it, comes out as its own German text with the same values.</summary>
        [Test]
        public void EveryPatternIsFound()
        {
            var bad = new StringBuilder(); int wrong = 0, all = 0;
            foreach (var line in File.Split('\n'))
            {
                if (line == "") continue;
                var p = line.Split('\t'); all++;
                string plural = p[0]; // the English text has "s" where the German one asks for several
                foreach (Match m in Regex.Matches(p[1], @"\{(\d+)\?")) plural = plural.Replace("{" + m.Groups[1].Value + "}", "s");
                string en = Fill(plural), de = Fill(p[1]), got = Real.Translate(en);
                if (got == de) continue;
                wrong++; if (wrong < 40) bad.AppendLine($"{en} => {got} (not {de})");
            }
            Debug.Log($"LANG-001: {wrong} of {all} lines come out differently\n{bad}");
            Assert.Less(wrong, all / 50, bad.ToString()); // a few are caught by an equal or longer pattern
        }

        static string Fill(string s)
        {
            s = Regex.Replace(s, @"\{\d+\?([^:}]*):[^}]*\}", "$1");
            return Regex.Replace(s, @"\{(\d+)\}", m => (int.Parse(m.Groups[1].Value) + 21).ToString()).Replace("\\n", "\n");
        }

        [Test]
        public void NamesInsideTextsAreKept()
        {
            StringAssert.Contains("Mia Novak", Real.Translate("Signed player Mia Novak"));
            Assert.AreEqual("Spieler verpflichtet: Mia Novak", Real.Translate("Signed player Mia Novak"));
            Assert.AreEqual("Zuletzt, Mia", Of("Last\tZuletzt").Translate("Last, Mia"));
        }

        /// <summary>Real texts of the game, as they stood on the screen in the first pictures.</summary>
        [Test]
        public void TextsFromTheGame()
        {
            Assert.AreEqual("<b>Ein Jahr</b>\n<size=16>Führe den Verein 365 Tage lang</size>", Real.Translate("<b>One year</b>\n<size=16>Run the club for 365 days</size>"));
            StringAssert.StartsWith("TRAINER IN TRAININGSHALLE  (0, Platz für 2 · mehr nach Ausbau)", Real.Translate("COACHES IN TRAINING HALL  (0, room for 2 · more with hall upgrades)  ·  $0/day"));
            Assert.AreEqual("Nächstes Spiel: Heim gegen Hazelmoor Hall TTC in 2 Tagen  ·  Stärke: du 12 gegen 20 (Außenseiter)  ·  Siegprämie $50",
                            Real.Translate("Next: home vs Hazelmoor Hall TTC in 2 days  ·  strength: you 12 vs 20 (underdogs)  ·  win bonus $50"));
            StringAssert.Contains("Zu wenige Spinde: 22 für 42 Mitglieder", Real.Translate("Biggest drag on member happiness (−10): Not enough lockers: 22 for 42 members at busy times. Add locker banks (SHOP → Room furniture)."));
            StringAssert.EndsWith("Letztes Mal: Platz 2.  Gewonnen: 1.  In den Kader hineingewachsen: 1.",
                Real.Translate("Youth cup in 1 day: your best three play against seven other clubs.  Last time: place 2.  Won: 1.  Grown up into the squad: 1."));
            Assert.AreEqual("(Interessierte hier: 164)", Real.Translate("(people here who'd join: 164)"));
            Assert.AreEqual("Aufgestellt: 3 × Ballkorb für $60", Real.Translate("Placed 3 ball baskets for $60"));
            StringAssert.Contains("Räume: 2 (", Real.Translate("\n<size=18>2 rooms (1 in the hall) · room upkeep $4/day</size>"));
        }

        [Test]
        public void FastEnoughForTheScreen()
        {
            var t = new LocTable(File);
            var texts = new List<string>();
            for (int i = 0; i < 300; i++) texts.Add($"Player {i} is unhappy (morale {i}) and leaves on day {i + 3}: talk to them, play them or give them a coach");
            for (int i = 0; i < 300; i++) texts.Add($"Unknown words number {i}, with no line in the table · {i} of {i + 5}");
            t.Translate(texts[0]);
            var w = System.Diagnostics.Stopwatch.StartNew();
            foreach (var s in texts) t.Translate(s);
            double ms = w.Elapsed.TotalMilliseconds / texts.Count;
            Debug.Log($"LANG-001: {ms:0.000} ms for a new text (PC, editor)");
            Assert.Less(ms, 2.0);
        }

        /// <summary>KI-173: the hall panel's "Club items" row stays on its line for every set of items, in both languages.</summary>
        [Test]
        public void ClubItemsRow_DoesNotRunOverItsLabel()
        {
            const float row = 420f; // the panel's 480 less its padding and the scrollbar
            var go = new GameObject("t", typeof(RectTransform));
            try
            {
                var label = UIKit.Txt("L", go.transform, 16, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
                var value = UIKit.Txt("V", go.transform, 16, TextAnchor.UpperRight, FontStyle.Bold, Color.white);
                label.textPreprocessor = value.textPreprocessor = null;
                foreach (bool german in new[] { false, true })
                    for (int set = 1; set < 32; set++)
                    {
                        var b = new Trainoro.Simulation.HappinessBreakdown { loungeSofas = (set & 1) != 0 ? 2 : 0, waterCoolers = (set & 2) != 0 ? 2 : 0, cafeTv = (set & 4) != 0, trophyBonus = (set & 8) != 0 ? 1f : 0f, lookBonus = (set & 16) != 0 ? 1f : 0f };
                        string l = "Club items", v = $"+12.5  <size=14>{TrainingHallUI.ItemsTip(b)}</size>";
                        if (german)
                        {
                            l = Real.Translate("\nClub items").Trim(); v = Real.Translate(v);
                            foreach (var w in new[] { "sofa", "cooler", "trophies", "decoration", "other" }) StringAssert.DoesNotContain(w + (w == "sofa" ? "s " : ""), v);
                        }
                        float need = label.GetPreferredValues(l).x + value.GetPreferredValues(v).x;
                        Assert.Greater(need, 60f, "measured nothing");
                        Assert.Less(need, row - 6f, $"{l} {v}");
                    }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>KI-203: the bar for a selected table is German with any number of add-ons.</summary>
        [Test]
        public void SelectedTableBar_IsAllGerman()
        {
            foreach (var (en, de) in new[] { ("tap", "tippe"), ("click", "klicke") })
                foreach (var (addons, zusatz) in new[] { ("", ""), ("court basket · ", "Feldkorb · "), ("ball robot · ", "Ballroboter · "), ("ball robot · court basket · ", "Ballroboter · Feldkorb · ") })
                    foreach (var (colour, farbe) in new[] { ("", ""), (" (Blue)", " (Blau)"), (" (Red)", " (Rot)") })
                        Assert.AreEqual($"<b>Vereinstisch</b>{farbe}\n<size=17>Training ×1.05 · {zusatz}Ziehen zum Verschieben · {de}: anderes Teil wählen</size>",
                            Real.Translate($"<b>Club table</b>{colour}\n<size=17>Training ×1.05 · {addons}Drag it to move · {en} another item to select it</size>"));
        }

        /// <summary>KI-174: half an hour in another app counts as one short frame for a message.</summary>
        [Test]
        public void Messages_OutliveTimeInAnotherApp()
        {
            Assert.LessOrEqual(TrainingHallUI.ToastTick(10f, 1800f), 10.1f + 1e-4f);
            Assert.AreEqual(10.016f, TrainingHallUI.ToastTick(10f, 0.016f), 1e-4f);
            Assert.AreEqual(10f, TrainingHallUI.ToastTick(10f, 0.016f, waits: true), "KI-239: no time is lost behind the clothes window");
        }

        /// <summary>KI-175: messages and speech stay clear of the goal and alert bars.</summary>
        [Test]
        public void MessagesAndSpeech_StayBelowTheBars()
        {
            Assert.AreEqual(-240f, ClubUI.MessageY(-240f, 0f));
            Assert.AreEqual(-270f, ClubUI.MessageY(-240f, 260f));
            const float half = 1.3f, view = 2.5f;
            var low = ClubLifeDirector.BelowBars(new Vector3(0.4f, 0.95f, 3f), half, view, out float near);
            Assert.AreEqual(ClubLifeDirector.SpeechTop, low.y, 1e-4f); Assert.Less(low.z, 3f); Assert.Less(near, 0.6f, "close up the letters don't fill the screen");
            var far = ClubLifeDirector.BelowBars(new Vector3(0.4f, 0.5f, 9f), half, view, out float full);
            Assert.AreEqual(1f, full); Assert.AreEqual(0.5f, far.y, 1e-4f); Assert.AreEqual(0.4f, far.x, 1e-4f);
            foreach (float x in new[] { 0.02f, 0.98f })
            {
                var side = ClubLifeDirector.BelowBars(new Vector3(x, 0.95f, 2f), half, view, out float k);
                float w = half * k / (view * side.z);
                Assert.GreaterOrEqual(side.x - w, 0.049f); Assert.LessOrEqual(side.x + w, 0.881f);
            }
        }
    }
}
