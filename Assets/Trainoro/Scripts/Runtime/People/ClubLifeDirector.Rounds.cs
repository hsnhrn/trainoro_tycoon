using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// STAFF-007: nobody on the payroll just stands about. A coach at a table points, shows, approves and calls out; one
    /// without a table of their own helps at a table that has a coach. Coaches, hall staff and repair workers with nothing
    /// to do make rounds of the hall: they pick up stray balls and talk to the people playing. Picture only, no effect on
    /// the club.
    /// </summary>
    public sealed partial class ClubLifeDirector
    {
        sealed class HallRound
        {
            public Person p;
            public GameObject ball;     // the stray ball they pick up
            public float pickAt = -1f;  // it is in their hand from here on
            public float end;
            public TableSlot table;     // the game they talk about
        }

        readonly List<HallRound> _rounds = new List<HallRound>();
        /// <summary>The longest a round may take, the walk included (s).</summary>
        const float RoundLimit = 45f;
        const float PickSeconds = 2.0f; // the whole clip
        /// <summary>Match_PickUpBall: the hand has the ball this long after the clip starts (s).</summary>
        const float BallInHand = 1f;

        internal bool OnRound(Person p) => RoundOf(p) != null;

        HallRound RoundOf(Person p)
        {
            foreach (var r in _rounds) if (r.p == p) return r;
            return null;
        }

        internal void EndRound(Person p)
        {
            for (int i = _rounds.Count - 1; i >= 0; i--)
            {
                var r = _rounds[i];
                if (r.p != p) continue;
                if (r.ball != null) Destroy(r.ball);
                if (r.table != null && r.table.helper == p) r.table.helper = null;
                _rounds.RemoveAt(i);
            }
        }

        void ResetRounds()
        {
            foreach (var r in _rounds) if (r.ball != null) Destroy(r.ball);
            _rounds.Clear();
        }

        void UpdateRounds()
        {
            for (int i = _rounds.Count - 1; i >= 0; i--)
            {
                var r = _rounds[i];
                if (r.p == null || r.p.Current == Person.State.Pooled || Time.time >= r.end)
                {
                    if (r.ball != null) Destroy(r.ball);
                    if (r.table != null && r.table.helper == r.p) r.table.helper = null;
                    _rounds.RemoveAt(i);
                    continue;
                }
                // Hall staff do it as an errand: the clip starts when they get there.
                if (r.ball != null && r.pickAt < 0f && r.p.CurrentActivity != null && r.p.CurrentActivity.state == CharacterKit.PickUpBall) r.pickAt = Time.time + BallInHand;
                if (r.ball != null && r.pickAt > 0f && Time.time >= r.pickAt) { Destroy(r.ball); r.ball = null; }
            }
        }

        /// <summary>What the next round is: a word with people playing, or a stray ball. False: no room to walk.</summary>
        bool PlanRound(Vector3 from, out TableSlot table, out Vector3 at, out Vector3 look)
        {
            at = look = default;
            table = Random.value < 0.4f ? TableToHelp(out at) : null;
            if (table != null) { look = table.centre; return true; }
            // The nearest of a few places: nobody crosses a big hall for one ball.
            float best = float.MaxValue;
            for (int i = 0; i < 6; i++)
            {
                if (!FloorPoint(out var spot)) continue;
                float d = (spot - from).sqrMagnitude;
                if (d < 2.25f) d += 400f; // not on the spot either
                if (d < best) { best = d; at = spot; }
            }
            if (best == float.MaxValue) return false;
            for (int i = 0; i < 6; i++) // the ball lies on open floor in front of them
            {
                look = at + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
                if (Walkable(at + (look - at) * 0.45f)) return true;
            }
            return false;
        }

        HallRound AddRound(Person p, TableSlot table, Vector3 at, Vector3 look)
        {
            var r = new HallRound { p = p, table = table, end = Time.time + RoundLimit };
            if (table != null) table.helper = p;
            else
            {
                var f = (look - at).normalized;
                r.ball = MakeBall();
                r.ball.name = "StrayBall";
                r.ball.transform.position = at - Vector3.Cross(Vector3.up, f) * 0.10f + f * 0.45f + Vector3.up * 0.035f; // where the clip's hand meets the floor
            }
            _rounds.Add(r);
            return r;
        }

        /// <summary>A coach or repair worker goes on a round (hall staff: <see cref="StaffRound"/>).</summary>
        internal bool StartRound(Person p)
        {
            EndRound(p);
            if (!PlanRound(p.transform.position, out var table, out var at, out var look)) return false;
            var r = AddRound(p, table, at, look);
            p.WalkTo(at, q =>
            {
                if (RoundOf(q) != r) return;
                q.StandFacing(look);
                if (table != null)
                {
                    float talk = Random.Range(5f, 9f);
                    q.TalkTowards(look, talk);
                    r.end = Time.time + talk;
                    return;
                }
                q.Gesture(CharacterKit.PickUpBall, PickSeconds);
                r.pickAt = Time.time + BallInHand;
                r.end = Time.time + PickSeconds + 0.2f;
            });
            return true;
        }

        /// <summary>Hall staff with nobody to serve: the same round; they keep their work place and come back for a customer.</summary>
        bool StaffRound(HallStaffFigure h)
        {
            if (!PlanRound(h.person.transform.position, out var table, out var at, out var look)) return false;
            var fig = h;
            var rot = Quaternion.LookRotation(new Vector3(look.x - at.x, 0f, look.z - at.z), Vector3.up);
            DoAt(h, at, new Person.Activity { state = table != null ? CharacterKit.Talk : CharacterKit.PickUpBall, pos = at, rot = rot }, null,
                 table != null ? Random.Range(5f, 9f) : PickSeconds,
                 () => { EndRound(fig.person); fig.nextIdle = fig.nextJob = Time.time + Random.Range(0.3f, 1.5f); });
            AddRound(h.person, table, at, look); // after DoAt, which ends the one before
            h.nextIdle = h.nextJob = Time.time + RoundLimit;
            return true;
        }

        // ---------------------------------------------------------------- A second pair of eyes at a table

        /// <summary>People are playing here (club members or the squad).</summary>
        static bool GameOn(TableSlot t) =>
            t.pair != null && !t.pair.leaving && !t.pair.robots && !t.pair.robotDrill && t.pair.arrivedA && t.pair.arrivedB && t.pair.playUntil > 0f;

        TableSlot TableToHelp(out Vector3 at)
        {
            TableSlot pick = null; int n = 0;
            at = default;
            foreach (var t in _tables.Values)
                if (t.reachable && t.helper == null && t != _mpTable && GameOn(t) && TableToHelpSpot(t, out var spot) && Random.Range(0, ++n) == 0) { pick = t; at = spot; }
            return pick;
        }

        /// <summary>Across the table from the coach's place; false when a separator or wall is in the way.</summary>
        bool TableToHelpSpot(TableSlot t, out Vector3 at)
        {
            var across = 2f * t.centre - t.coachSpot;
            across.y = t.coachSpot.y;
            at = Snap(across);
            return Person.IsAt(at, across, 0.5f) && Reachable(at);
        }

        // ---------------------------------------------------------------- Coaches at a table

        static readonly (string line, int show)[] CoachCalls =
        {
            ("Good ball!", 0), ("Bend your knees!", 1), ("Nice footwork!", 0), ("Meet the ball in front!", 2),
            ("Back to the middle!", 3), ("Loose wrist!", 4), ("Once more, same ball!", 0),
        };

        static int ShowOf(int show) => show == 1 ? CharacterKit.ShowKnees : show == 2 ? CharacterKit.ShowWaist
                                       : show == 3 ? CharacterKit.ShowReady : show == 4 ? CharacterKit.ShowBlade : 0;

        /// <summary>Between lessons a coach works with their hands and voice instead of standing beside the game.</summary>
        void UpdateCoachCalls()
        {
            foreach (var t in _tables.Values)
            {
                if (t == _mpTable || t.coaching != null || t.paused || !GameOn(t)) continue;
                CoachCall(t.coachAt, ref t.coachCallAt);
                if (t.helper != null && t.helper.Role == MoodRole.ClubCoach) CoachCall(t.helper, ref t.helperCallAt);
            }
        }

        void CoachCall(Person coach, ref float next)
        {
            if (coach == null || coach.Current != Person.State.Playing || coach.OutOfPlace || Time.time < next) return;
            if (next <= 0f) { next = Time.time + Random.Range(1f, 3f); return; }
            next = Time.time + Random.Range(5f, 9f);
            var (line, show) = CoachCalls[Random.Range(0, CoachCalls.Length)];
            if (show == 0) coach.Gesture(CharacterKit.Approve, CharacterKit.ApproveSeconds);
            else coach.Gesture(Random.value < 0.5f ? CharacterKit.PointMid : CharacterKit.PointLow, CharacterKit.PointSeconds, ShowOf(show), CharacterKit.ShowSeconds);
            if (Random.value < 0.35f) Say(coach, line, 2.5f); // now and then: a hall full of yellow words is noise
        }
    }
}
