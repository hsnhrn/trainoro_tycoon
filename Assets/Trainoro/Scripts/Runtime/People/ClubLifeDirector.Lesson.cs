using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TRAIN-001: the start of a lesson, live in the hall: coach and player stand at a table, the coach explains, then they
    /// play the exercise's strokes. The lesson counts without it; it never takes a table from others.
    /// </summary>
    public partial class ClubLifeDirector
    {
        const float LessonExplain = 3.6f, LessonPlay = 9f, LessonPraise = 2.2f, LessonStays = 20f;

        sealed class LessonView
        {
            public Pair pair; public TableSlot table; public Person player, coach;
            public int step; public float until;
        }
        LessonView _lesson;

        /// <summary>The lesson scene is running (the camera looks at it).</summary>
        public bool LessonShowing => _lesson != null;
        /// <summary>Where the lesson is, and the line from player to coach.</summary>
        public Vector3 LessonAt => _lesson != null ? _lesson.table.centre : Vector3.zero;
        public Vector3 LessonAlong => _lesson != null ? _lesson.table.spotB - _lesson.table.spotA : Vector3.forward;

        /// <summary>Brings both to a table and starts. False: not now (no free table, one of them is busy): nothing is changed.</summary>
        public bool ShowLesson(ClubPlayer p, Coach c, TrainingExercise e)
        {
            if (_lesson != null || p == null || c == null || e == null || TechCat == null || _sim == null || _guests != null || _arena != null || _hall == null
                || _hall.State != _sim.MainFacility || ManagerPlaying || MpInvitePending || _trPlayer != null) return false;
            var player = FigureOf(p, null);
            Person coach = null;
            foreach (var q in _pool) if (q.Current != Person.State.Pooled && q.Coach == c) coach = q;
            CoachWalker walker = null;
            foreach (var w in _walkers) if (!w.leaving && w.p == coach && coach != null) walker = w;
            // Who is changing, in a room or on the way home isn't called away.
            var with = player != null ? player.Owner as Pair : null;
            if (player != null && (with == null || with.leaving || with.outside || player.OnErrand || with.table == null)) return false;
            var coachPair = coach != null ? coach.Owner as Pair : null;
            if (coach != null && walker == null && (coachPair == null || coachPair.leaving || coachPair.outside || coach.OnErrand)) return false;
            if (with?.table?.coaching != null || coachPair?.table?.coaching != null || walker?.at?.coaching != null) return false;

            var table = with != null && !with.table.robot && !with.table.outOfOrder ? with.table : LessonTable();
            if (table == null) return false;
            if (player == null) { player = FreePerson(female: NameGenerator.IsFemale(p.Name)); if (player == null) return false; player.Spawn(table.spotA, false, _squadShirt); }
            if (coach == null)
            {
                coach = FreePerson(true, c.Role, NameGenerator.IsFemale(c.Name));
                if (coach == null) { if (with == null) player.Despawn(); return false; }
                coach.Spawn(table.spotB, false, _coachShirt);
            }

            var pair = new Pair { a = player, b = coach, since = Time.time, squad = true, lesson = true };
            // Out of what they were doing; whoever is left over there goes home.
            player.Owner = coach.Owner = pair;
            if (walker != null) { LeaveTable(walker); EndIdle(walker); _walkers.Remove(walker); }
            if (coachPair != null)
            {
                if (coachPair.coach == coach) coachPair.coach = null;
                if (coachPair.table != null && coachPair.table.coachAt == coach) coachPair.table.coachAt = null;
                if (coachPair != with && (coachPair.a == coach || coachPair.b == coach)) SendHome(coachPair);
            }
            if (with != null) SendHome(with);
            if (table.pair != null) { player.Owner = coach.Owner = null; return false; } // (can't happen: it was theirs, or free)

            player.Role = MoodRole.Squad; player.Be(new Trainee(p));
            coach.Role = c.Role == CoachRole.Club ? MoodRole.ClubCoach : MoodRole.PerformanceCoach; coach.Coach = c; coach.DisplayName = c.Name;
            _pairs.Add(pair);
            pair.table = table; table.pair = pair;
            table.rallyT = 0f; table.towardsB = true; table.phase = RallyPhase.None;
            player.StandUp(); coach.StandUp();
            player.ArriveAt(table.spotA); coach.ArriveAt(table.spotB);
            coach.SetBatVisible(true); player.SetBatVisible(true);
            pair.arrivedA = pair.arrivedB = true;
            pair.playUntil = Time.time + LessonExplain + LessonPlay + LessonPraise + LessonStays;
            StartRallyWhenBoth(pair, table);

            if (EnsureSession(table))
            {
                table.plan = new List<SessionBlock> { LessonBlock(e) };
                table.block = -1;
                UpdateBlock(table);
                table.planner.Flawless = coach.Technique;
            }
            Pause(table);
            _lesson = new LessonView { pair = pair, table = table, player = player, coach = coach, until = Time.time + LessonExplain };
            coach.StandFacing(player.transform.position); player.StandFacing(coach.transform.position);
            coach.TalkTowards(player.transform.position, LessonExplain);
            coach.Gesture(CharacterKit.PointFor(AreaFor(e.Attribute)), CharacterKit.PointSeconds);
            player.Gesture(CharacterKit.Listen, LessonExplain);
            Say(coach, LessonWords(e.Attribute), LessonExplain + 1f);
            return true;
        }

        /// <summary>A free table without a ball robot.</summary>
        TableSlot LessonTable()
        {
            foreach (var t in _tables.Values)
                if (t.pair == null && t != _mpTable && t != _matchSlot && t.reachable && !t.outOfOrder && !t.robot && !Reserved(t)) return t;
            return null;
        }

        /// <summary>The exercise at the table: the catalog's drill where two can play it, serves, or a game.</summary>
        SessionBlock LessonBlock(TrainingExercise e)
        {
            var d = TechCat.Drill(e.Drill);
            if (e.Attribute == PlayerAttribute.Serve) return new SessionBlock { kind = BlockKind.ServeReceive, share = 1f };
            if (d != null && d.strokes.Length > 1 && d.setup != "solo") return new SessionBlock { kind = BlockKind.Drill, drill = d, share = 1f, activeIsA = true };
            string other = e.Attribute == PlayerAttribute.Footwork || e.Attribute == PlayerAttribute.Speed ? "tt_i03_2_1_footwork"
                : e.Attribute == PlayerAttribute.Reflexes ? "tt_i15_middle_ball_decision" : e.Attribute == PlayerAttribute.Consistency ? "tt_b03_push_rally"
                : e.Attribute == PlayerAttribute.Blocking ? "tt_i09_block_counter_rally" : e.Attribute == PlayerAttribute.Forehand ? "tt_i08_pivot_fh_attack" : null;
            d = other != null ? TechCat.Drill(other) : null;
            return d != null ? new SessionBlock { kind = BlockKind.Drill, drill = d, share = 1f, activeIsA = true } : new SessionBlock { kind = BlockKind.Game, share = 1f };
        }

        static FaultArea AreaFor(PlayerAttribute a) =>
            a == PlayerAttribute.Footwork || a == PlayerAttribute.Speed || a == PlayerAttribute.Stamina ? FaultArea.LegsFeet
            : a == PlayerAttribute.Forehand || a == PlayerAttribute.Topspin ? FaultArea.UpperBody : FaultArea.Racket;

        /// <summary>What the coach says at the start of a lesson.</summary>
        public static string LessonWords(PlayerAttribute a)
        {
            switch (CoachFields.Of(a))
            {
                case CoachField.Attack: return "Turn from the hips, then let it go!";
                case CoachField.Backhand: return "Elbow in front, short and quick.";
                case CoachField.Serves: return "Watch the racket, then decide.";
                case CoachField.Control: return "Soft hand. Let the ball come to you.";
                case CoachField.Legs: return "Small steps. Feet first, then the stroke.";
                default: return "Breathe. One point after the other.";
            }
        }

        /// <summary>Squad players who can't be in a session of the squad's own because they have a lesson at a table.</summary>
        int LearnersOut { get { int n = 0; foreach (var pr in _pairs) if (pr.lesson && !pr.leaving) n++; return n; } }

        void UpdateLesson()
        {
            var l = _lesson;
            if (l == null) return;
            if (l.pair.leaving || l.table.pair != l.pair || Gone(l.player, l.pair) || Gone(l.coach, l.pair)) { _lesson = null; return; }
            if (Time.time < l.until) return;
            switch (l.step++)
            {
                case 0:
                    l.player.PlayFacing(l.table.centre); l.coach.PlayFacing(l.table.centre);
                    l.table.paused = false;
                    l.until = Time.time + LessonPlay;
                    return;
                case 1:
                    if (l.table.phase != RallyPhase.Serve && Time.time < l.until + 2.5f) { l.step--; return; } // finish the point
                    Pause(l.table);
                    l.coach.StandFacing(l.player.transform.position); l.player.StandFacing(l.coach.transform.position);
                    l.coach.Gesture(CharacterKit.Approve, CharacterKit.ApproveSeconds);
                    l.player.ShowMood(SpriteFor(Mood.Happy), 3f);
                    Say(l.coach, "Good. Again, until it sits!", LessonPraise);
                    l.until = Time.time + LessonPraise;
                    return;
                default: EndLessonView(); return;
            }
        }

        /// <summary>The scene is over (or skipped): the two play on by themselves for a while.</summary>
        public void EndLessonView()
        {
            var l = _lesson;
            _lesson = null;
            if (l == null || l.pair.leaving || l.table.pair != l.pair) return;
            l.table.paused = false;
            l.player.PlayFacing(l.table.centre); l.coach.PlayFacing(l.table.centre);
        }
    }
}
