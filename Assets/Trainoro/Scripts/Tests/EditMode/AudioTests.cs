using System;
using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>M6 step 8 / AUD-001: how loud, where, how often, and that every sound has something to play.</summary>
    public class AudioTests
    {
        [Test]
        public void Gain_FullUpToReference_ThenFades()
        {
            Assert.AreEqual(1f, AudioModel.Gain(5f, 10f, 1.4f));
            Assert.AreEqual(1f, AudioModel.Gain(10f, 10f, 1.4f));
            float g20 = AudioModel.Gain(20f, 10f, 1.4f), g30 = AudioModel.Gain(30f, 10f, 1.4f);
            Assert.That(g20, Is.LessThan(1f).And.GreaterThan(g30));
            Assert.AreEqual(Mathf.Pow(0.5f, 1.4f), g20, 1e-4f);
            Assert.Less(AudioModel.Gain(25f, 7f, 2.2f), 0.1f, "steps are only heard close to the camera");
            Assert.AreEqual(1f, AudioModel.Gain(50f, 0f, 1f), "no reference distance: not attenuated");
        }

        [Test]
        public void Pan_FollowsSide_WithinWidth()
        {
            Assert.AreEqual(0f, AudioModel.Pan(0f, 10f));
            Assert.Greater(AudioModel.Pan(3f, 10f), 0f);
            Assert.Less(AudioModel.Pan(-3f, 10f), 0f);
            Assert.AreEqual(0.6f, AudioModel.Pan(50f, 10f), 1e-5f, "never hard left/right");
            Assert.AreEqual(0f, AudioModel.Pan(1f, 0f));
        }

        [Test]
        public void Limiter_CapsRateAndVoices()
        {
            var l = new SoundLimiter();
            Assert.IsTrue(l.TryStart(1, 0f, 0.05f, 2));
            Assert.IsFalse(l.TryStart(1, 0.01f, 0.05f, 2), "too soon");
            Assert.IsTrue(l.TryStart(1, 0.1f, 0.05f, 2));
            Assert.IsFalse(l.TryStart(1, 0.2f, 0.05f, 2), "two voices busy");
            Assert.IsTrue(l.TryStart(2, 0.2f, 0.05f, 2), "other sounds are independent");
            l.Stopped(1);
            Assert.IsTrue(l.TryStart(1, 0.3f, 0.05f, 2));
            Assert.AreEqual(2, l.Playing(1));
            l.Stopped(5); // unknown id: harmless
        }

        [Test]
        public void SoundLevels_OffToHigh()
        {
            Assert.AreEqual(0f, AudioModel.LevelVolume(0));
            Assert.AreEqual(1f, AudioModel.LevelVolume(3));
            Assert.AreEqual(1f, AudioModel.LevelVolume(99));
            Assert.AreEqual(0f, AudioModel.LevelVolume(-1));
        }

        [Test]
        public void Defaults_CoverEverySound_WorldSoundsFade_UiCentred()
        {
            var bank = SoundBank.CreateDefault();
            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
            {
                var e = bank.Get(id);
                Assert.IsNotNull(e, id.ToString());
                Assert.That(e.volume, Is.InRange(0.05f, 1f), id.ToString());
                // AUD-007: the feedback of your own game is centred too, like the UI.
                bool ui = id.ToString().StartsWith("Ui") || id == Sfx.AmbHall || id.ToString().StartsWith("Play") || id == Sfx.WatchClap || id.ToString().StartsWith("Match");
                Assert.AreEqual(!ui, e.world, id.ToString());
            }
            // The AUD-001 UI files peak ~6 dB (×0.5) below the ball files; with that, a click is quieter than a near hit.
            Assert.Less(bank.Get(Sfx.UiClick).volume * 0.5f, bank.Get(Sfx.BallBat).volume, "UI quieter than the ball");
            UnityEngine.Object.DestroyImmediate(bank);
        }

        [Test]
        public void Defaults_OnlyTheAmbienceIsOff()
        {
            var bank = SoundBank.CreateDefault();
            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
                Assert.AreEqual(id != Sfx.AmbHall, bank.Get(id).enabled, id.ToString());
            Assert.GreaterOrEqual(bank.Get(Sfx.BallBat).refDistance, 25f, "a focused table is heard anywhere on screen");
            Assert.AreEqual(1f, AudioModel.Gain(24f, bank.Get(Sfx.Step).refDistance, bank.Get(Sfx.Step).rolloff));
            UnityEngine.Object.DestroyImmediate(bank);
        }

        [Test]
        public void Focus_OnlyTheTappedPersonOrTableIsHeard()
        {
            Assert.IsTrue(AudioModel.Heard(true, -1, -1), "tapped person, not at a table");
            Assert.IsTrue(AudioModel.Heard(true, 3, 3), "tapped person at table 3");
            Assert.IsTrue(AudioModel.Heard(false, 3, 3), "their partner at table 3");
            Assert.IsFalse(AudioModel.Heard(false, 4, 3), "someone at another table");
            Assert.IsFalse(AudioModel.Heard(false, -1, 3), "someone walking around");
            Assert.IsFalse(AudioModel.Heard(false, -1, -1), "nothing tapped: quiet hall");
            Assert.IsFalse(AudioModel.Heard(false, 2, -1), "nothing tapped: no rallies");
        }

        [Test]
        public void Music_FadesInAndOut()
        {
            Assert.AreEqual(0f, AudioModel.MusicFade(0f, 100f, 2f), 1e-5f, "silent at the start");
            Assert.AreEqual(0.5f, AudioModel.MusicFade(1f, 100f, 2f), 1e-5f, "half way in");
            Assert.AreEqual(1f, AudioModel.MusicFade(30f, 60f, 2f), 1e-5f, "full in the middle");
            Assert.AreEqual(0.85f, AudioModel.MusicFade(96.3f, 1.7f, 2f), 1e-4f, "fading out near the end");
            Assert.AreEqual(0f, AudioModel.MusicFade(98f, 0f, 2f), 1e-5f, "silent at the end");
        }

        [Test]
        public void Music_NextTrack_NeverRepeats()
        {
            var rnd = new System.Random(5);
            Assert.AreEqual(-1, AudioModel.NextTrack(0, -1, rnd));
            Assert.AreEqual(0, AudioModel.NextTrack(1, -1, rnd));
            Assert.AreEqual(0, AudioModel.NextTrack(1, 0, rnd), "one track: it repeats");
            var seen = new System.Collections.Generic.HashSet<int>();
            int last = -1;
            for (int i = 0; i < 200; i++)
            {
                int next = AudioModel.NextTrack(3, last, rnd);
                Assert.That(next, Is.InRange(0, 2));
                Assert.AreNotEqual(last, next);
                seen.Add(next);
                last = next;
            }
            Assert.AreEqual(3, seen.Count, "every track gets played");
        }

        [Test]
        public void Placeholders_ExistForEverySound_AndDontClip()
        {
            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
                for (int v = 0; v < 2; v++)
                {
                    var s = PlaceholderSounds.Samples(id, v);
                    Assert.Greater(s.Length, 100, id.ToString());
                    float peak = 0f;
                    foreach (var x in s) { Assert.IsFalse(float.IsNaN(x), id.ToString()); peak = Mathf.Max(peak, Mathf.Abs(x)); }
                    Assert.That(peak, Is.InRange(0.1f, 0.91f), id.ToString());
                }
        }

        [Test]
        public void FileNames_MapToSounds()
        {
            Assert.IsTrue(SoundBank.Matches(Sfx.BallBat, "ball_bat_01"));
            Assert.IsTrue(SoundBank.Matches(Sfx.Step, "step_hall_08"));
            Assert.IsFalse(SoundBank.Matches(Sfx.BallBat, "ball_table_01"));
            Assert.IsFalse(SoundBank.Matches(Sfx.BallBat, "ball_bat_old"), "only numbered variants");
            Assert.IsTrue(SoundBank.Matches(Sfx.DoorOpen, "door_glass_open"));
            Assert.IsFalse(SoundBank.Matches(Sfx.DoorOpen, "door_glass_close"));
            Assert.IsTrue(SoundBank.Matches(Sfx.AmbHall, "amb_hall_loop"));

            // Every AUD-001 file belongs to exactly one sound, and every sound has at least one file.
            var dir = System.IO.Path.Combine(Application.dataPath, "Trainoro/Art/Audio");
            Assume.That(System.IO.Directory.Exists(dir), "AUD-001 clips not imported");
            var counts = new System.Collections.Generic.Dictionary<Sfx, int>();
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.wav"))
            {
                string n = System.IO.Path.GetFileNameWithoutExtension(f);
                int owners = 0;
                foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
                    if (SoundBank.Matches(id, n)) { owners++; counts[id] = counts.TryGetValue(id, out var c) ? c + 1 : 1; }
                Assert.AreEqual(1, owners, n);
            }
            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
                Assert.IsTrue(counts.ContainsKey(id), id.ToString());
            Assert.AreEqual(6, counts[Sfx.Tool], "AUD-003 ratchets");
            Assert.AreEqual(4, counts[Sfx.ToolKnock]);
            Assert.AreEqual(6, counts[Sfx.BuildHammer], "AUD-004");
            Assert.AreEqual(6, counts[Sfx.BallBat]);
            Assert.AreEqual(8, counts[Sfx.Step]);
        }

        [Test]
        public void AmbiencePlaceholder_LoopsWithoutAJump()
        {
            var s = PlaceholderSounds.Samples(Sfx.AmbHall, 0);
            Assert.Less(Mathf.Abs(s[s.Length - 1] - s[0]), 0.02f, "seam");
        }
    }
}
