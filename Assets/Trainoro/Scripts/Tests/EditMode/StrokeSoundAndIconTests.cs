using System;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>AUD-006 stroke sounds and ART-017 fault icons.</summary>
    public class StrokeSoundAndIconTests
    {
        [Test]
        public void Contact_EachStrokeFamilyHasItsOwnSound_DrivesKeepTheBat()
        {
            Assert.AreEqual(Sfx.HitPush, StrokeSounds.Contact(StrokeKind.FhPush));
            Assert.AreEqual(Sfx.HitPush, StrokeSounds.Contact(StrokeKind.BhPush));
            Assert.AreEqual(Sfx.HitLoop, StrokeSounds.Contact(StrokeKind.FhTopspin));
            Assert.AreEqual(Sfx.HitLoop, StrokeSounds.Contact(StrokeKind.BhTopspin));
            Assert.AreEqual(Sfx.HitSmash, StrokeSounds.Contact(StrokeKind.FhSmash));
            Assert.AreEqual(Sfx.HitBlock, StrokeSounds.Contact(StrokeKind.BhBlock));
            Assert.AreEqual(Sfx.HitChop, StrokeSounds.Contact(StrokeKind.FhChop));
            foreach (var k in new[] { StrokeKind.FhDrive, StrokeKind.BhDrive, StrokeKind.FhFlick, StrokeKind.BhCounter, StrokeKind.Serve })
                Assert.AreEqual(Sfx.BallBat, StrokeSounds.Contact(k), k.ToString());
        }

        [Test]
        public void Bounce_IsAnEdgeBallOnlyRightAtTheEdge()
        {
            Assert.AreEqual(Sfx.BallTable, StrokeSounds.Bounce(0f, 2.2f));
            Assert.AreEqual(Sfx.BallTable, StrokeSounds.Bounce(0.70f, 2.60f));
            Assert.AreEqual(Sfx.BallEdge, StrokeSounds.Bounce(0.75f, 2.2f));
            Assert.AreEqual(Sfx.BallEdge, StrokeSounds.Bounce(-0.75f, 2.2f));
            Assert.AreEqual(Sfx.BallEdge, StrokeSounds.Bounce(0f, 2.725f));
        }

        [Test]
        public void EveryNewSound_HasAFileStemAndAMixEntry()
        {
            var defaults = SoundBank.Defaults();
            foreach (var id in new[] { Sfx.HitPush, Sfx.HitLoop, Sfx.HitSmash, Sfx.HitBlock, Sfx.HitChop, Sfx.BallNet, Sfx.BallEdge })
            {
                Assert.IsNotNull(SoundBank.FileStem(id), id.ToString());
                Assert.IsNotNull(defaults.Find(e => e.id == id), id.ToString());
            }
        }

        [Test]
        public void EveryFault_HasAnIconInResources()
        {
            foreach (FaultId id in Enum.GetValues(typeof(FaultId)))
            {
                var tex = Resources.Load<Texture2D>(TechniqueFaults.IconPath(id));
                Assert.IsNotNull(tex, id.ToString());
                Assert.AreEqual(256, tex.width, id.ToString());
            }
        }

        [Test]
        public void FaultWhat_EveryOptionNamesItsFault_TheRightOneIsThePlayers()
        {
            for (uint seed = 1; seed < 40; seed++)
                foreach (FaultId f in Enum.GetValues(typeof(FaultId)))
                {
                    var q = CoachQuestions.FaultWhat(f, "Ravi", new SimRandom(seed * 2654435761u));
                    foreach (var o in q.options)
                    {
                        Assert.IsTrue(o.fault.HasValue);
                        Assert.AreEqual(o.text, TechniqueFaults.Get(o.fault.Value).problem);
                    }
                    Assert.AreEqual(f, q.options[q.Right].fault.Value);
                }
        }

        [Test]
        public void CheckHints_LeadToTheAnswer()
        {
            foreach (FaultId f in Enum.GetValues(typeof(FaultId)))
            {
                var what = CoachQuestions.FaultWhat(f, "Ravi", new SimRandom(7u), "BH push 3/9 in (6 net)");
                StringAssert.Contains("You saw: BH push 3/9 in (6 net).", what.hint);
                StringAssert.Contains("Look at ", what.hint);
                Assert.IsNull(what.hintFault);

                var fix = CoachQuestions.FaultFix(f, "Ravi", new SimRandom(7u));
                Assert.AreEqual(f, fix.hintFault.Value);
                StringAssert.Contains(TechniqueFaults.Get(f).problem, fix.hint);
                // Exactly one option shows the hint's picture: the right fix.
                int same = 0;
                foreach (var o in fix.options) if (o.fault.HasValue && o.fault.Value == f) same++;
                Assert.AreEqual(1, same);
                Assert.AreEqual(f, fix.options[fix.Right].fault.Value);
            }
        }
    }
}
