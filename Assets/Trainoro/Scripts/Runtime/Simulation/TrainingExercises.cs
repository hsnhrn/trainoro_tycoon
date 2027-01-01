using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>TRAIN-001: one exercise a coach can give: what it trains, how hard it is, and the catalog's drill behind it.</summary>
    public sealed class TrainingExercise
    {
        public readonly string Id, Name, Drill;
        public readonly PlayerAttribute Attribute;
        /// <summary>1 easy, 2 medium, 3 hard; and the days a lesson takes.</summary>
        public readonly int Difficulty, Days;
        public bool Easy => Difficulty == 1;
        public TrainingExercise(string id, PlayerAttribute a, string name, int difficulty, int days, string drill) { Id = id; Attribute = a; Name = name; Difficulty = difficulty; Days = days; Drill = drill; }
    }

    public static class TrainingExercises
    {
        public static readonly string[] DifficultyNames = { "", "Easy", "Medium", "Hard" };

        public static readonly TrainingExercise[] All =
        {
            new TrainingExercise("fh_drive", PlayerAttribute.Forehand, "Forehand drive", 1, 1, "tt_b01_fh_drive_basics"),
            new TrainingExercise("fh_rapid", PlayerAttribute.Forehand, "Rapid-fire forehand", 2, 2, "tt_i10_rapid_fire_fh"),
            new TrainingExercise("fh_pivot", PlayerAttribute.Forehand, "Pivot and attack", 2, 2, "tt_i08_pivot_fh_attack"),
            new TrainingExercise("fh_smash", PlayerAttribute.Forehand, "Smash the high ball", 3, 3, "tt_b17_smash_high_ball"),

            new TrainingExercise("bh_counter", PlayerAttribute.Backhand, "Backhand counterhit", 1, 1, "tt_b02_bh_drive_basics"),
            new TrainingExercise("bh_topspin", PlayerAttribute.Backhand, "Backhand topspin", 2, 2, "tt_i02_bh_loop_vs_backspin"),
            new TrainingExercise("bh_block", PlayerAttribute.Backhand, "Backhand block", 2, 2, "tt_b09_bh_down_the_line"),
            new TrainingExercise("bh_flick", PlayerAttribute.Backhand, "Backhand flick", 3, 3, "tt_a04_bh_banana_flick"),

            new TrainingExercise("ts_basic", PlayerAttribute.Topspin, "Topspin in a diagonal rally", 1, 1, "tt_i06_fh_loop_rally"),
            new TrainingExercise("ts_backspin", PlayerAttribute.Topspin, "Topspin against backspin", 2, 2, "tt_i01_fh_loop_vs_backspin"),
            new TrainingExercise("ts_heavy", PlayerAttribute.Topspin, "Open up against heavy backspin", 3, 2, "tt_a01_open_up_heavy_backspin"),
            new TrainingExercise("ts_counter", PlayerAttribute.Topspin, "Topspin against topspin", 3, 3, "tt_a06_counter_loop_rally"),

            new TrainingExercise("sv_length", PlayerAttribute.Serve, "Short and long serves", 1, 1, "tt_b16_serve_length_ladder"),
            new TrainingExercise("sv_topspin", PlayerAttribute.Serve, "Topspin serve", 1, 2, "tt_b05_topspin_serve_intro"),
            new TrainingExercise("sv_sidespin", PlayerAttribute.Serve, "Sidespin serve with placement", 2, 2, "tt_a02_sidespin_serve_placement"),
            new TrainingExercise("sv_disguise", PlayerAttribute.Serve, "Disguised serves", 3, 3, "tt_a17_serve_disguise_pairs"),

            new TrainingExercise("rt_push", PlayerAttribute.Return, "Push the serve back", 1, 1, "tt_b06_push_serve_return"),
            new TrainingExercise("rt_short", PlayerAttribute.Return, "Push or flick short serves", 2, 2, "tt_i07_receive_push_flick"),
            new TrainingExercise("rt_long", PlayerAttribute.Return, "Attack the long serve", 2, 2, "tt_i18_attack_long_serve"),
            new TrainingExercise("rt_half", PlayerAttribute.Return, "Half-long serves: attack or push", 3, 3, "tt_a15_half_long_decision"),

            new TrainingExercise("bl_diagonal", PlayerAttribute.Blocking, "Block in the diagonal", 1, 1, "tt_i05_crosscourt_fh_bh_rally"),
            new TrainingExercise("bl_counter", PlayerAttribute.Blocking, "Block and counter", 2, 2, "tt_i09_block_counter_rally"),
            new TrainingExercise("bl_push", PlayerAttribute.Blocking, "Soft hands at the net", 2, 2, "tt_a09_short_game_touch"),
            new TrainingExercise("bl_lob", PlayerAttribute.Blocking, "Block, lob and come back", 3, 3, "tt_a16_lob_and_counter"),

            new TrainingExercise("fw_shadow", PlayerAttribute.Footwork, "Steps without a ball", 1, 1, "tt_b08_shadow_footwork"),
            new TrainingExercise("fw_21", PlayerAttribute.Footwork, "Two forehands, one backhand", 2, 2, "tt_i03_2_1_footwork"),
            new TrainingExercise("fw_falkenberg", PlayerAttribute.Footwork, "Falkenberg footwork", 2, 2, "tt_i14_falkenberg"),
            new TrainingExercise("fw_wide", PlayerAttribute.Footwork, "Wide balls over the whole table", 3, 3, "tt_a03_wide_angle_footwork"),

            new TrainingExercise("sp_switch", PlayerAttribute.Speed, "Quick change of sides", 1, 1, "tt_b04_fh_bh_transition"),
            new TrainingExercise("sp_inout", PlayerAttribute.Speed, "In and out", 2, 2, "tt_i16_in_out_footwork"),
            new TrainingExercise("sp_multiball", PlayerAttribute.Speed, "Fast multiball", 2, 2, "tt_i10_rapid_fire_fh"),
            new TrainingExercise("sp_wide", PlayerAttribute.Speed, "Sprints to the corners", 3, 3, "tt_a03_wide_angle_footwork"),

            new TrainingExercise("rx_control", PlayerAttribute.Reflexes, "Ball control", 1, 1, "tt_b10_ball_control_bounce"),
            new TrainingExercise("rx_middle", PlayerAttribute.Reflexes, "Decide on the middle ball", 2, 2, "tt_i15_middle_ball_decision"),
            new TrainingExercise("rx_random", PlayerAttribute.Reflexes, "One or two backhands, then forehand", 2, 2, "tt_i17_semi_random_bh_fh"),
            new TrainingExercise("rx_chaos", PlayerAttribute.Reflexes, "Balls to random places", 3, 3, "tt_a08_multiball_chaos"),

            new TrainingExercise("cs_push", PlayerAttribute.Consistency, "Long push rally", 1, 1, "tt_b03_push_rally"),
            new TrainingExercise("cs_wall", PlayerAttribute.Consistency, "Rally without a mistake", 1, 2, "tt_b15_wall_rally_solo"),
            new TrainingExercise("cs_multiball", PlayerAttribute.Consistency, "100 forehands", 2, 2, "tt_b07_multiball_fh_consistency"),
            new TrainingExercise("cs_cross", PlayerAttribute.Consistency, "Steady in both diagonals", 2, 3, "tt_i05_crosscourt_fh_bh_rally"),

            new TrainingExercise("tc_notes", PlayerAttribute.Tactics, "Talk through the last match", 1, 1, "tt_b13_match_notes_session"),
            new TrainingExercise("tc_third", PlayerAttribute.Tactics, "Short serve, then attack", 2, 2, "tt_i04_short_serve_3rd_ball"),
            new TrainingExercise("tc_patterns", PlayerAttribute.Tactics, "Find the opponent's pattern", 2, 2, "tt_i12_tactical_pattern_review"),
            new TrainingExercise("tc_fifth", PlayerAttribute.Tactics, "Plan the third and fifth ball", 3, 3, "tt_a05_3rd_5th_ball_sequence"),

            new TrainingExercise("st_rallies", PlayerAttribute.Stamina, "Long rallies", 1, 1, "tt_i06_fh_loop_rally"),
            new TrainingExercise("st_blocks", PlayerAttribute.Stamina, "Training in blocks", 1, 2, "tt_i13_goal_block_training"),
            new TrainingExercise("st_match", PlayerAttribute.Stamina, "Match simulation", 2, 2, "tt_a10_match_simulation"),
            new TrainingExercise("st_fatigue", PlayerAttribute.Stamina, "Play on when tired", 3, 3, "tt_a11_concentration_fatigue"),

            new TrainingExercise("mt_routine", PlayerAttribute.Mental, "A routine between points", 1, 1, "tt_b11_point_reset_routine"),
            new TrainingExercise("mt_deuce", PlayerAttribute.Mental, "Games from deuce", 1, 2, "tt_b12_deuce_practice_game"),
            new TrainingExercise("mt_pressure", PlayerAttribute.Mental, "Pressure points", 2, 2, "tt_i11_pressure_points_game"),
            new TrainingExercise("mt_emotion", PlayerAttribute.Mental, "Stay calm after mistakes", 3, 3, "tt_a12_emotion_control_training"),
        };

        static Dictionary<string, TrainingExercise> _byId;
        /// <summary>The exercise with this id, or null.</summary>
        public static TrainingExercise Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_byId == null) { var d = new Dictionary<string, TrainingExercise>(); foreach (var e in All) d[e.Id] = e; _byId = d; }
            return _byId.TryGetValue(id, out var x) ? x : null;
        }

        public static List<TrainingExercise> For(PlayerAttribute a)
        {
            var l = new List<TrainingExercise>();
            foreach (var e in All) if (e.Attribute == a) l.Add(e);
            return l;
        }
    }

    /// <summary>TRAIN-001: what a performance coach is especially good at.</summary>
    public enum CoachField { Attack, Backhand, Serves, Control, Legs, Mind }

    public static class CoachFields
    {
        public static readonly string[] Names = { "Attack", "Backhand", "Serve and return", "Block and control", "Legs and reflexes", "Head and stamina" };
        public const int SecondFromStars = 4;

        public static CoachField Of(PlayerAttribute a)
        {
            switch (a)
            {
                case PlayerAttribute.Forehand: case PlayerAttribute.Topspin: return CoachField.Attack;
                case PlayerAttribute.Backhand: return CoachField.Backhand;
                case PlayerAttribute.Serve: case PlayerAttribute.Return: return CoachField.Serves;
                case PlayerAttribute.Blocking: case PlayerAttribute.Consistency: return CoachField.Control;
                case PlayerAttribute.Footwork: case PlayerAttribute.Speed: case PlayerAttribute.Reflexes: return CoachField.Legs;
                default: return CoachField.Mind;
            }
        }

        /// <summary>A performance coach's field (two from <see cref="SecondFromStars"/> stars), for good from the id; club coaches have none.</summary>
        public static List<CoachField> Of(Coach c)
        {
            var l = new List<CoachField>();
            if (c == null || c.Role != CoachRole.Performance) return l;
            uint h = (uint)c.Id * 2246822519u; h ^= h >> 15; h *= 3266489917u; h ^= h >> 13;
            int first = (int)(h % 6u);
            l.Add((CoachField)first);
            if (c.Stars >= SecondFromStars) l.Add((CoachField)((first + 1 + (int)((h >> 8) % 5u)) % 6));
            return l;
        }

        public static bool Knows(Coach c, PlayerAttribute a) => Of(c).Contains(Of(a));
    }
}
