using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>Every sound the club makes (AUD-001). The names match Codex's files: Sfx.BallBat → ball_bat_01…</summary>
    public enum Sfx
    {
        BallBat, BallTable, BallFloor, Step, DoorOpen, DoorClose, LockerOpen, LockerClose,
        UiClick, UiConfirm, UiBack, UiError, UiCash, UiPlace, UiGoal, AmbHall,
        /// <summary>MAINT-002 / AUD-003: a maintenance worker's ratchet spanner at work.</summary>
        Tool,
        /// <summary>AUD-003: a knock on a table leg or frame while repairing; the toolbox put down / picked up.</summary>
        ToolKnock, ToolboxDown, ToolboxUp,
        /// <summary>CON-001 / AUD-004: building work (appended: the bank stores these by number).</summary>
        BuildHammer, BuildDrill, BuildSaw, BuildTrowel, BuildMixer, BuildDone,
        /// <summary>ANIM-003 / AUD-005: people using the rooms (loops: bike, treadmill, shower).</summary>
        GymBike, GymTreadmill, GymRow, GymWeight, CafeCup, CafeCoffee, Shower, VendingDrop,
        /// <summary>MATCH-001 / AUD-005: the tournament hall audience (murmur loop, applause after a point, cheer after a game).</summary>
        CrowdMurmur, CrowdApplause, CrowdCheer,
        /// <summary>AUD-006: the bat's contact by stroke (push, loop, smash, block, chop); the ball into the net; an edge ball.</summary>
        HitPush, HitLoop, HitSmash, HitBlock, HitChop, BallNet, BallEdge,
        /// <summary>AUD-007: your own game: the stroke's result, the point, the timing ring's tick, members clapping.</summary>
        PlayPerfect, PlayGood, PlayMiss, PlayPointYou, PlayPointThem, PlayRingTick, WatchClap,
        /// <summary>AUD-008 / TECH-012: your match: game or match point, a game won / lost, the match won / lost, watchers cheering.</summary>
        MatchGamePoint, MatchGameWon, MatchGameLost, MatchWon, MatchLost, MatchCheer,
    }

    /// <summary>
    /// Plain rules for how loud a sound is and where it sits left/right, as heard from the camera (M6 step 8). No scene
    /// access, so it can be tested. The camera looks down from 8–25 m: Unity's 3D roll-off would make the whole hall
    /// equally quiet, so the game mixes the sounds itself (2D sources, own gain and pan).
    /// </summary>
    public static class AudioModel
    {
        /// <summary>Below this the sound isn't played at all (saves voices).</summary>
        public const float Audible = 0.04f;

        /// <summary>Gain 0–1 at <paramref name="distance"/> m: full up to <paramref name="refDistance"/>, then (ref / d)^rolloff.</summary>
        public static float Gain(float distance, float refDistance, float rolloff)
        {
            if (refDistance <= 0f) return 1f;
            if (distance <= refDistance) return 1f;
            return Mathf.Clamp01(Mathf.Pow(refDistance / distance, Mathf.Max(0f, rolloff)));
        }

        /// <summary>
        /// Stereo pan −1…1 from the sound's offset along the camera's right axis, relative to its distance, kept to
        /// ±<paramref name="width"/> so nothing sits hard in one ear on a phone speaker.
        /// </summary>
        public static float Pan(float rightOffset, float distance, float width = 0.6f)
        {
            if (distance < 0.01f) return 0f;
            return Mathf.Clamp(rightOffset / distance, -1f, 1f) * Mathf.Clamp01(width);
        }

        /// <summary>SOUND and MUSIC setting steps in SETTINGS: off, low, medium, high.</summary>
        public static readonly float[] Levels = { 0f, 0.35f, 0.7f, 1f };
        public const int DefaultLevel = 3;
        public const int DefaultMusicLevel = 2;

        public static float LevelVolume(int level) => Levels[Mathf.Clamp(level, 0, Levels.Length - 1)];

        /// <summary>
        /// DR-029: the hall is quiet except for what the player tapped. A person's sounds are heard when they are the
        /// tapped person, or when they belong to the table in focus (the tapped table, or the tapped person's table).
        /// </summary>
        public static bool Heard(bool personFocused, int personTable, int focusTable)
            => personFocused || (focusTable >= 0 && personTable == focusTable);

        /// <summary>Music fade 0–1: rises over <paramref name="fade"/> s after the start, falls over the last <paramref name="fade"/> s.</summary>
        public static float MusicFade(float sinceStart, float timeLeft, float fade)
        {
            fade = Mathf.Max(0.01f, fade);
            return Mathf.Min(Mathf.Clamp01(sinceStart / fade), Mathf.Clamp01(timeLeft / fade));
        }

        /// <summary>Next music track of <paramref name="count"/>: random, never the same one twice in a row; −1 if none.</summary>
        public static int NextTrack(int count, int last, System.Random rnd)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;
            if (last < 0 || last >= count) return rnd.Next(count);
            int next = rnd.Next(count - 1);
            return next >= last ? next + 1 : next;
        }
    }

    /// <summary>
    /// Caps how often and how many copies of one sound play: at 4× speed six tables rally four times as fast, and the same
    /// click stacked many times sounds like a machine.
    /// </summary>
    public sealed class SoundLimiter
    {
        readonly Dictionary<int, float> _last = new Dictionary<int, float>();
        readonly Dictionary<int, int> _playing = new Dictionary<int, int>();

        /// <summary>True if a new copy of <paramref name="id"/> may start at <paramref name="now"/>; records it when so.</summary>
        public bool TryStart(int id, float now, float minInterval, int maxVoices)
        {
            if (_last.TryGetValue(id, out var last) && now - last < minInterval) return false;
            _playing.TryGetValue(id, out var n);
            if (maxVoices > 0 && n >= maxVoices) return false;
            _last[id] = now;
            _playing[id] = n + 1;
            return true;
        }

        /// <summary>A copy of <paramref name="id"/> finished (its voice is free again).</summary>
        public void Stopped(int id)
        {
            if (_playing.TryGetValue(id, out var n) && n > 0) _playing[id] = n - 1;
        }

        public int Playing(int id) => _playing.TryGetValue(id, out var n) ? n : 0;
    }
}
