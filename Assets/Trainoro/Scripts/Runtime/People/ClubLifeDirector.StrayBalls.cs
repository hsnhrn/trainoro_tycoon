using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// LIFE-002: the balls on the hall floor are the ones the players lost. A missed ball that rolled away sometimes stays
    /// where it stopped (the server takes the next one from the pocket). Coaches, cleaners and repair workers collect them
    /// on their rounds, and players pick up the ones round their table when their game is over. Picture only.
    /// </summary>
    public sealed partial class ClubLifeDirector
    {
        sealed class StrayBall
        {
            public GameObject go;
            public TableSlot from;
            public float since;
            /// <summary>On the way to it (null: nobody).</summary>
            public Person taker;
        }

        readonly List<StrayBall> _strays = new List<StrayBall>();
        /// <summary>Most balls on the floor of the hall and round one table: from there on the players fetch each ball at once.</summary>
        public const int MaxStrays = 10, MaxStraysPerTable = 3;
        const float StrayChance = 0.85f, TidyLimit = 12f;
        /// <summary>A ball lies this long before staff come for it (s): it is seen, and the players may be first.</summary>
        const float LiesFor = 12f;

        /// <summary>Whether a lost ball stays on the floor (public for tests).</summary>
        public static bool StaysOnFloor(int inHall, int atTable, float roll) =>
            inHall < MaxStrays && atTable < MaxStraysPerTable && roll < StrayChance;

        /// <summary>Where to stand and look to pick up a ball lying at <paramref name="ball"/>, coming from the direction
        /// <paramref name="turn"/> (degrees): the clip's hand meets the floor in front and a little to the left (public for tests).</summary>
        public static void PickUpPose(Vector3 ball, float turn, out Vector3 at, out Vector3 forward)
        {
            forward = Quaternion.Euler(0f, turn, 0f) * Vector3.forward;
            at = ball - forward * 0.45f + Vector3.Cross(Vector3.up, forward) * 0.10f;
        }

        /// <summary>The rally is over and the ball has stopped: now and then it stays there.</summary>
        void LeaveBall(TableSlot t)
        {
            if (t.ball == null || t.pair == null || t.pair.robotDrill || t == _matchSlot) return;
            int mine = 0;
            foreach (var s in _strays) if (s.from == t) mine++;
            if (!StaysOnFloor(_strays.Count, mine, Random.value)) return;
            var at = t.ball.transform.position;
            float floor = t.centre.y;
            if (at.y > floor + 0.12f) return; // in the net or on the table
            at.y = floor;
            if (!Walkable(at) || !PickUpPlace(at, at, false, out _, out _)) return; // under something: the players get it out
            var go = MakeBall();
            go.name = "StrayBall";
            go.transform.position = at + Vector3.up * 0.035f;
            _strays.Add(new StrayBall { go = go, from = t, since = Time.time });
        }

        /// <summary>The nearest place to pick the ball up from; <paramref name="clear"/>: not where one would disturb a game.</summary>
        bool PickUpPlace(Vector3 ball, Vector3 from, bool clear, out Vector3 at, out Vector3 look)
        {
            float best = float.MaxValue;
            at = look = default;
            for (int i = 0; i < 8; i++)
            {
                PickUpPose(ball, i * 45f, out var p, out var f);
                float d = (p - from).sqrMagnitude;
                if (d >= best || !Walkable(p) || clear && OnPlayLine(p) || !Reachable(p)) continue;
                best = d; at = p; look = p + f;
            }
            return best < float.MaxValue;
        }

        /// <summary>The nearest lost ball nobody is after yet.</summary>
        StrayBall StrayFor(Vector3 from, TableSlot only, out Vector3 at, out Vector3 look)
        {
            at = look = default;
            StrayBall best = null;
            float bestD = float.MaxValue;
            foreach (var s in _strays)
            {
                if (s.taker != null || (only != null ? s.from != only : Time.time - s.since < LiesFor)) continue;
                var ball = s.go.transform.position; ball.y = s.from.centre.y;
                float d = (ball - from).sqrMagnitude;
                if (d >= bestD || !PickUpPlace(ball, from, only == null, out var p, out var l)) continue;
                best = s; bestD = d; at = p; look = l;
            }
            return best;
        }

        void PickedUp(StrayBall s)
        {
            if (s.go != null) Destroy(s.go);
            _strays.Remove(s);
        }

        /// <summary>The table is gone or moved (null: another hall): its balls go with it.</summary>
        void ClearStrays(TableSlot of = null)
        {
            for (int i = _strays.Count - 1; i >= 0; i--)
                if (of == null || _strays[i].from == of) PickedUp(_strays[i]);
        }

        // ---------------------------------------------------------------- Players, after their game

        /// <summary>Their time is up: the players first pick up the balls round their table. True while they are at it.</summary>
        bool TidyUp(Pair pair)
        {
            var t = pair.table;
            if (pair.tidying != null)
            {
                if ((OnRound(pair.a) || OnRound(pair.b)) && Time.time < pair.tidyUntil) return true;
                EndTidy(pair);
                return false;
            }
            if (t == null || pair == _mpPair || pair.robotDrill || pair.robots || t.paused || t.coaching != null || t == _checkTable || t == _matchSlot) return false;
            bool any = false;
            foreach (var p in new[] { pair.a, pair.b })
            {
                if (!p.HasStrokes || p.OnErrand) continue;
                var s = StrayFor(p.transform.position, t, out var at, out var look);
                if (s == null) continue;
                any = true;
                p.StandUp();
                Fetch(p, s, at, look);
            }
            if (!any) return false;
            pair.tidying = t;
            pair.tidyUntil = Time.time + TidyLimit;
            t.paused = true; // no rally meanwhile
            return true;
        }

        void EndTidy(Pair pair)
        {
            if (pair.tidying == null) return;
            pair.tidying.paused = false;
            pair.tidying = null;
            EndRound(pair.a); EndRound(pair.b);
        }
    }
}
