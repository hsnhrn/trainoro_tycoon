using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Clips and mix settings per sound (M6 step 8 / AUD-001). Trainoro → Update Audio fills
    /// <c>Assets/Trainoro/Resources/SoundBank.asset</c> from the files in <c>Assets/Trainoro/Art/Audio/</c> (names by
    /// <see cref="FileStem"/>); <see cref="ClubAudio"/> loads it. Without the asset it uses <see cref="CreateDefault"/>,
    /// and a sound without clips uses a placeholder.
    /// </summary>
    [CreateAssetMenu(menuName = "Trainoro/Sound Bank")]
    public class SoundBank : ScriptableObject
    {
        /// <summary>Resources path of the game's bank.</summary>
        public const string ResourcePath = "SoundBank";

        /// <summary>
        /// File name (without extension) of a sound in AUD-001, or the prefix of its numbered variants:
        /// "ball_bat_" matches ball_bat_01…06, "locker_open" matches locker_open.wav.
        /// </summary>
        public static string FileStem(Sfx id)
        {
            switch (id)
            {
                case Sfx.BallBat: return "ball_bat_";
                case Sfx.BallTable: return "ball_table_";
                case Sfx.BallFloor: return "ball_floor_";
                case Sfx.Step: return "step_hall_";
                case Sfx.DoorOpen: return "door_glass_open";
                case Sfx.DoorClose: return "door_glass_close";
                case Sfx.LockerOpen: return "locker_open";
                case Sfx.LockerClose: return "locker_close";
                case Sfx.UiClick: return "ui_click";
                case Sfx.UiConfirm: return "ui_confirm";
                case Sfx.UiBack: return "ui_back";
                case Sfx.UiError: return "ui_error";
                case Sfx.UiCash: return "ui_cash";
                case Sfx.UiPlace: return "ui_place";
                case Sfx.UiGoal: return "ui_goal";
                case Sfx.AmbHall: return "amb_hall_loop";
                case Sfx.Tool: return "tool_ratchet_";       // AUD-003
                case Sfx.ToolKnock: return "tool_knock_";
                case Sfx.ToolboxDown: return "toolbox_down";
                case Sfx.ToolboxUp: return "toolbox_up";
                case Sfx.BuildHammer: return "build_hammer_"; // AUD-004
                case Sfx.BuildDrill: return "build_drill_";
                case Sfx.BuildSaw: return "build_saw_";
                case Sfx.BuildTrowel: return "build_trowel_";
                case Sfx.BuildMixer: return "build_mixer_loop";
                case Sfx.BuildDone: return "build_done";
                case Sfx.GymBike: return "gym_bike_loop"; // AUD-005
                case Sfx.GymTreadmill: return "gym_treadmill_loop";
                case Sfx.GymRow: return "gym_row_";
                case Sfx.GymWeight: return "gym_weight_";
                case Sfx.CafeCup: return "cafe_cup_";
                case Sfx.CafeCoffee: return "cafe_coffee_machine";
                case Sfx.Shower: return "shower_loop";
                case Sfx.VendingDrop: return "vending_drop";
                case Sfx.CrowdMurmur: return "crowd_murmur_loop"; // MATCH-001
                case Sfx.CrowdApplause: return "crowd_applause_";
                case Sfx.CrowdCheer: return "crowd_cheer_";
                case Sfx.HitPush: return "hit_push_"; // AUD-006
                case Sfx.HitLoop: return "hit_loop_";
                case Sfx.HitSmash: return "hit_smash_";
                case Sfx.HitBlock: return "hit_block_";
                case Sfx.HitChop: return "hit_chop_";
                case Sfx.BallNet: return "ball_net_";
                case Sfx.BallEdge: return "ball_edge_";
                case Sfx.PlayPerfect: return "play_perfect_"; // AUD-007
                case Sfx.PlayGood: return "play_good_";
                case Sfx.PlayMiss: return "play_miss_";
                case Sfx.PlayPointYou: return "play_point_you";
                case Sfx.PlayPointThem: return "play_point_them";
                case Sfx.PlayRingTick: return "play_ring_tick";
                case Sfx.WatchClap: return "watch_clap_";
                case Sfx.MatchGamePoint: return "match_game_point"; // AUD-008
                case Sfx.MatchGameWon: return "match_game_won";
                case Sfx.MatchGameLost: return "match_game_lost";
                case Sfx.MatchWon: return "match_won";
                case Sfx.MatchLost: return "match_lost";
                case Sfx.MatchCheer: return "match_cheer_";
            }
            return null;
        }

        /// <summary>True if the file <paramref name="fileName"/> (without extension) belongs to <paramref name="id"/>.</summary>
        public static bool Matches(Sfx id, string fileName)
        {
            string stem = FileStem(id);
            if (stem == null || fileName == null) return false;
            if (!stem.EndsWith("_")) return fileName == stem;
            if (!fileName.StartsWith(stem)) return false;
            string rest = fileName.Substring(stem.Length);
            return rest.Length > 0 && int.TryParse(rest, out _); // "ball_bat_01", not "ball_bat_old"
        }
        [System.Serializable]
        public class Entry
        {
            public Sfx id;
            [Tooltip("Off = never played (DR-029: the hall ambience is off by default).")]
            public bool enabled = true;
            public AudioClip[] clips = new AudioClip[0];
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("± random volume per play (0.1 = ±10 %).")]
            [Range(0f, 0.5f)] public float volumeJitter = 0.1f;
            [Tooltip("± random pitch per play (0.05 = ±5 %).")]
            [Range(0f, 0.3f)] public float pitchJitter = 0.04f;
            [Tooltip("Heard in the world (gain and pan from the camera). Off = UI / ambience, always centred.")]
            public bool world = true;
            [Tooltip("Metres from the camera at full volume.")]
            public float refDistance = 10f;
            [Tooltip("How fast it fades beyond that distance: (ref / d)^rolloff.")]
            public float rolloff = 1.3f;
            [Tooltip("Copies at the same time (0 = no limit).")]
            public int maxVoices = 4;
            [Tooltip("Seconds between two starts of this sound.")]
            public float minInterval = 0.03f;
            [Tooltip("Placeholder variants made when there are no clips.")]
            public int placeholderVariants = 3;
        }

        public List<Entry> entries = new List<Entry>();

        [Header("Music (AUD-002, DR-029)")]
        [Tooltip("Calm tracks, played one after another in random order (never the same twice in a row).")]
        public AudioClip[] music = new AudioClip[0];
        [Range(0f, 1f)] public float musicVolume = 0.5f;
        [Tooltip("Fade in / out per track, seconds.")]
        public float musicFade = 2f;

        public Entry Get(Sfx id)
        {
            foreach (var e in entries) if (e.id == id) return e;
            return null;
        }

        /// <summary>The tuned defaults (the asset is regenerated from these, clips kept).</summary>
        public static List<Entry> Defaults()
        {
            Entry E(Sfx id, float vol, bool world, float refD, float roll, int voices, float interval, int variants = 3) => new Entry
            {
                id = id, volume = vol, world = world, refDistance = refD, rolloff = roll, maxVoices = voices,
                minInterval = interval, placeholderVariants = variants,
            };
            var list = new List<Entry>
            {
                // AUD-001 files carry their own relative levels (ball peaks ~−2.5 dBFS, steps ~−11, doors / lockers
                // ~−9, UI −9, ambience −30 LUFS). DR-029: world sounds only come from the tapped person / table, so
                // they are full volume up to 25 m (anywhere on screen) and only pan left / right.
                E(Sfx.BallBat, 0.55f, true, 25f, 1.4f, 6, 0.03f, 6),
                E(Sfx.BallTable, 0.45f, true, 25f, 1.4f, 6, 0.03f, 6),
                E(Sfx.BallFloor, 0.4f, true, 25f, 1.4f, 2, 0.3f),
                E(Sfx.Step, 0.5f, true, 25f, 1.8f, 4, 0.07f, 8),
                E(Sfx.DoorOpen, 0.7f, true, 25f, 1.5f, 1, 1.2f, 1),
                E(Sfx.DoorClose, 0.7f, true, 25f, 1.5f, 1, 1.2f, 1),
                E(Sfx.LockerOpen, 0.6f, true, 25f, 1.6f, 2, 0.4f, 2),
                E(Sfx.LockerClose, 0.6f, true, 25f, 1.6f, 2, 0.4f, 2),
                E(Sfx.UiClick, 0.6f, false, 0f, 0f, 2, 0.04f, 1),
                E(Sfx.UiConfirm, 0.7f, false, 0f, 0f, 1, 0.1f, 1),
                E(Sfx.UiBack, 0.6f, false, 0f, 0f, 1, 0.1f, 1),
                E(Sfx.UiError, 0.7f, false, 0f, 0f, 1, 0.2f, 1),
                E(Sfx.UiCash, 0.7f, false, 0f, 0f, 1, 0.15f, 1),
                E(Sfx.UiPlace, 0.7f, false, 0f, 0f, 1, 0.1f, 1),
                E(Sfx.UiGoal, 0.7f, false, 0f, 0f, 1, 0.5f, 1),
                E(Sfx.AmbHall, 0.6f, false, 0f, 0f, 1, 0f, 1),
                E(Sfx.Tool, 0.45f, true, 25f, 1.6f, 2, 0.3f, 4), // MAINT-002, AUD-003 files ~−5.6 dBFS
                E(Sfx.ToolKnock, 0.45f, true, 25f, 1.6f, 2, 0.2f, 2),
                E(Sfx.ToolboxDown, 0.5f, true, 25f, 1.6f, 1, 0.3f, 1),
                E(Sfx.ToolboxUp, 0.5f, true, 25f, 1.6f, 1, 0.3f, 1),
                // CON-001: quiet and close range, so a site doesn't fill the calm hall (DR-029).
                E(Sfx.BuildHammer, 0.25f, true, 8f, 1.6f, 2, 0.2f, 6),
                E(Sfx.BuildDrill, 0.2f, true, 8f, 1.6f, 1, 1f, 3),
                E(Sfx.BuildSaw, 0.2f, true, 8f, 1.6f, 1, 1f, 2),
                E(Sfx.BuildTrowel, 0.25f, true, 8f, 1.6f, 1, 0.5f, 3),
                E(Sfx.BuildMixer, 0.2f, true, 8f, 1.6f, 1, 0f, 1),
                E(Sfx.BuildDone, 0.6f, true, 25f, 1.4f, 1, 0.5f, 1),
                // AUD-005: from the tapped person only (DR-029). Loops are quiet beds (−24 LUFS files), one-shots ~−8 dBFS.
                E(Sfx.GymBike, 0.6f, true, 25f, 1.6f, 2, 0f, 1),
                E(Sfx.GymTreadmill, 0.6f, true, 25f, 1.6f, 2, 0f, 1),
                E(Sfx.GymRow, 0.5f, true, 25f, 1.6f, 2, 0.8f, 2),
                E(Sfx.GymWeight, 0.45f, true, 25f, 1.6f, 2, 0.4f, 3),
                E(Sfx.CafeCup, 0.8f, true, 25f, 1.6f, 2, 0.3f, 3),
                E(Sfx.CafeCoffee, 0.7f, true, 25f, 1.6f, 1, 3f, 1),
                E(Sfx.Shower, 0.5f, true, 25f, 1.6f, 2, 0f, 1),
                E(Sfx.VendingDrop, 0.55f, true, 25f, 1.6f, 1, 1f, 1),
                // MATCH-001: the audience, heard while a spectator, a match player or the match table is tapped (DR-029).
                E(Sfx.CrowdMurmur, 0.45f, true, 25f, 1.4f, 1, 0f, 1),
                E(Sfx.CrowdApplause, 0.6f, true, 25f, 1.4f, 2, 1.2f, 3),
                E(Sfx.CrowdCheer, 0.65f, true, 25f, 1.4f, 1, 1.5f, 2),
                // AUD-006: the files carry the level differences to ball_bat (push −5 dB … smash +1.5 dB), so the same mix.
                E(Sfx.HitPush, 0.55f, true, 25f, 1.4f, 6, 0.03f, 4),
                E(Sfx.HitLoop, 0.55f, true, 25f, 1.4f, 6, 0.03f, 4),
                E(Sfx.HitSmash, 0.55f, true, 25f, 1.4f, 6, 0.03f, 4),
                E(Sfx.HitBlock, 0.55f, true, 25f, 1.4f, 6, 0.03f, 3),
                E(Sfx.HitChop, 0.55f, true, 25f, 1.4f, 6, 0.03f, 3),
                E(Sfx.BallNet, 0.45f, true, 25f, 1.4f, 2, 0.1f, 3),
                E(Sfx.BallEdge, 0.45f, true, 25f, 1.4f, 2, 0.1f, 2),
                // AUD-007: UI-style (centred); the files carry their levels relative to ui_confirm, so the UI mix.
                E(Sfx.PlayPerfect, 0.7f, false, 0f, 0f, 1, 0.1f, 2),
                E(Sfx.PlayGood, 0.7f, false, 0f, 0f, 1, 0.1f, 2),
                E(Sfx.PlayMiss, 0.7f, false, 0f, 0f, 1, 0.1f, 2),
                E(Sfx.PlayPointYou, 0.7f, false, 0f, 0f, 1, 0.3f, 1),
                E(Sfx.PlayPointThem, 0.7f, false, 0f, 0f, 1, 0.3f, 1),
                E(Sfx.PlayRingTick, 0.7f, false, 0f, 0f, 1, 0.1f, 1),
                E(Sfx.WatchClap, 0.7f, false, 0f, 0f, 1, 1f, 3),
                // AUD-008: UI-style too; levels in the files.
                E(Sfx.MatchGamePoint, 0.7f, false, 0f, 0f, 1, 0.5f, 1),
                E(Sfx.MatchGameWon, 0.7f, false, 0f, 0f, 1, 0.5f, 1),
                E(Sfx.MatchGameLost, 0.7f, false, 0f, 0f, 1, 0.5f, 1),
                E(Sfx.MatchWon, 0.7f, false, 0f, 0f, 1, 1f, 1),
                E(Sfx.MatchLost, 0.7f, false, 0f, 0f, 1, 1f, 1),
                E(Sfx.MatchCheer, 0.7f, false, 0f, 0f, 1, 1f, 2),
            };
            foreach (var e in list) if (!e.world) { e.volumeJitter = 0f; e.pitchJitter = e.id == Sfx.UiClick ? 0.03f : 0f; }
            list.Find(e => e.id == Sfx.AmbHall).enabled = false; // DR-029: calm music instead of a room tone
            return list;
        }

        public static SoundBank CreateDefault()
        {
            var bank = CreateInstance<SoundBank>();
            bank.name = "SoundBank (defaults)";
            bank.entries = Defaults();
            return bank;
        }
    }
}
