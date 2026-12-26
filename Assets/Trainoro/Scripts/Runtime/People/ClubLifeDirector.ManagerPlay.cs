using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-006: the manager plays (walk mode, PLAY). You take the nearer player's place at a table; they step aside and
    /// watch. Each ball coming to you is read ("short · backspin · to your backhand"), you choose a stroke, and the press
    /// is also the timing tap against a closing ring; <see cref="ManagerRally"/> judges it. You serve by picking one of
    /// four serves and hitting the toss on time. "Show by playing" (from a CHECK's fix question) is the same game: 3 good
    /// shots of 5 lower the player's fault as a coach's demonstration does.
    /// </summary>
    public partial class ClubLifeDirector
    {
        TableSlot _mpTable;
        Pair _mpPair;
        Person _mpManager, _mpReplaced;
        bool _mpIsA;
        TechniqueParticipant _mpPart, _mpReplacedPart;
        List<SessionBlock> _mpOldPlan;
        object _mpManagerOwner;
        // The ball coming to you.
        bool _mpIncoming;
        Shot _mpIncomingShot;
        float _mpRingFrom, _mpRingAt;
        PlayChoice? _mpChoice;
        float? _mpPressAt;
        // Your serve.
        bool _mpServeReady, _mpServing;
        // "Show by playing".
        TechniqueParticipant _mpDemoFor;
        Person _mpDemoPerson;
        FaultId _mpDemoFault;
        bool _mpDemo;
        int _mpDemoShots, _mpDemoGood;
        float _mpStopAt = -1f;
        bool _mpTicked; // AUD-007: the ring's tick played for this ball

        static readonly List<SessionBlock> GameOnly = new List<SessionBlock> { new SessionBlock { kind = BlockKind.Game, share = 1f } };

        /// <summary>The manager is playing at a table.</summary>
        public bool ManagerPlaying => _mpTable != null;
        public int MpYou { get; private set; }
        public int MpThem { get; private set; }

        // TECH-012: your game is a real match (to 11, best of 3, 2 serves each); null while showing a fault by playing.
        TableMatch _mpMatch;
        float _mpBreakUntil = -1f, _mpBannerUntil = -1f, _mpMatchSfxAt = -1f;
        Sfx _mpMatchSfx;
        bool _mpCheer;
        string _mpBanner;
        // TECH-013 (ANIM-008): match moments: both players react after a point, they bounce the ball before serving.
        float _mpReactAt = -1f, _mpCalmUntil = -1f, _mpBounceFrom = -1f;
        bool _mpReactYou, _mpBounced, _mpBounceHit1, _mpBounceHit2;
        /// <summary>The match being played (null: a demonstration, no match).</summary>
        public TableMatch MpMatch => _mpMatch;
        /// <summary>Between games or after the match: nobody serves.</summary>
        public bool MpPaused => _mpMatch != null && (_mpMatch.Over || Time.time < _mpBreakUntil);
        public bool MpMatchOver => _mpMatch != null && _mpMatch.Over;
        /// <summary>"GAME POINT", "Game 1 to you 11-7", "You won the match 2-1!" (null when nothing to announce).</summary>
        public string MpBanner => _mpBanner != null && (Time.time < _mpBannerUntil || MpMatchOver) ? _mpBanner : null;
        /// <summary>The banner is good news for you.</summary>
        public bool MpBannerGood { get; private set; }
        /// <summary>The last stroke's verdict (with the coach's why when it went wrong).</summary>
        public string MpFeedback { get; private set; }
        public bool MpFeedbackGood { get; private set; }
        /// <summary>Choose a stroke now (a ball is coming to you and you haven't pressed yet).</summary>
        public bool MpChoosing => _mpIncoming && !_mpPressAt.HasValue;
        /// <summary>What you read off the coming ball.</summary>
        public string MpRead => _mpIncoming ? ManagerRally.Read(_mpIncomingShot, TechCat) : null;
        /// <summary>Your serve: pick one (the game waits).</summary>
        public bool MpChooseServe => _mpTable != null && _mpStopAt < 0f && !_mpServeReady && !_mpServing && _mpTable.phase == RallyPhase.None && _mpTable.aServed == _mpIsA
            && _mpPair.arrivedA && _mpPair.arrivedB && !MpPaused && !MpReacting && !MomentsBusy; // TECH-011: not while your invited partner walks over
        /// <summary>The toss is up: hit it on time.</summary>
        public bool MpServing => _mpServing && !_mpPressAt.HasValue;
        /// <summary>KI-104: your serve is on, from picking it until the bat meets the ball (the HIT button stays up).</summary>
        public bool MpServeTurn => _mpServeReady || _mpServing;
        /// <summary>KI-104: players at your table show no mood icon while you play (seen close, it covered the game).</summary>
        public bool MpAtTable(Person p) => _mpPair != null && p != null && (p == _mpPair.a || p == _mpPair.b || p == _mpManager);
        /// <summary>The timing ring: 1 when the ball was hit, 0 when the press is perfect (below 0: late).</summary>
        public float MpRing01 => (_mpIncoming || _mpServing) && _mpRingAt > _mpRingFrom ? (_mpRingAt - Time.time) / (_mpRingAt - _mpRingFrom) : -1f;
        /// <summary>Where your bat meets the ball (world), for the ring.</summary>
        public Vector3 MpContact => _mpManager == null ? Vector3.zero : _mpServing ? _mpManager.ServeContact : _mpManager.NextContact;
        public string MpOpponent => _mpTable == null ? null : (_mpIsA ? _mpPair.b : _mpPair.a).DisplayName;
        /// <summary>"Showing Ravi: 2 of 3 good (4 shots left)"; null when not a demonstration.</summary>
        public string MpDemoText => !_mpDemo ? null
            : $"Showing {_mpDemoPerson.DisplayName}: {_mpDemoGood} of {ManagerRally.DemoGood} good shots ({ManagerRally.DemoShots - _mpDemoShots} left)";

        bool Playable(TableSlot t) =>
            t.pair != null && !t.pair.leaving && !t.pair.robotDrill && t.pair.playUntil > 0f && t.pair.arrivedA && t.pair.arrivedB
            && t.coaching == null && t != _matchSlot && !t.outOfOrder && t != _checkTable && !t.paused
            && t.pair.a.HasStrokes && t.pair.b.HasStrokes && !t.pair.a.PlayerDriven && !t.pair.b.PlayerDriven;

        /// <summary>The nearest table within <paramref name="range"/> where the manager could play (null: none).</summary>
        TableSlot NearestPlayableTable(Vector3 from, float range)
        {
            TableSlot best = null;
            float bestD = range * range;
            foreach (var t in _tables.Values)
            {
                if (!Playable(t)) continue;
                var d = t.centre - from; d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = t; }
            }
            return best;
        }

        /// <summary>TECH-011: an empty table where a member could come over to play you.</summary>
        bool FreeForYou(TableSlot t) =>
            t.pair == null && t.reachable && !t.outOfOrder && !t.robot && t != _matchSlot && t != _checkTable && t.coaching == null
            && !Reserved(t) && !MatchTableBusy(t.item);

        TableSlot NearestFreeTable(Vector3 from, float range)
        {
            TableSlot best = null;
            float bestD = range * range;
            foreach (var t in _tables.Values)
            {
                if (!FreeForYou(t)) continue;
                var d = t.centre - from; d.y = 0f;
                if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = t; }
            }
            return best;
        }

        /// <summary>A table the manager could play at nearby (for the PLAY button): a game to join, or (TECH-011) a free
        /// table to invite a member to.</summary>
        public bool CanPlayNear(Vector3 from, float range) => !ManagerPlaying && TechCat != null
            && (_mpInvite != null || ChallengerNear(from) != null || NearestWaiting(from, InviteReach) != null
                || NearestPlayableTable(from, range) != null || NearestFreeTable(from, range) != null);

        /// <summary>The waiting member PLAY would invite from here (null: PLAY joins a game or uses a free table).</summary>
        public Person PlayInviteeNear(Vector3 from) => _mpInvite != null ? null : ChallengerNear(from) ?? NearestWaiting(from, InviteReach);

        /// <summary>
        /// PLAY: takes the nearer player's place at the nearest table (or <paramref name="replace"/>'s). Null when it
        /// started, else why not.
        /// </summary>
        public string StartManagerPlay(Person manager, Vector3 from, float range, Person replace = null)
        {
            if (ManagerPlaying) return "You're already playing.";
            if (manager == null || !manager.PlayerDriven || !manager.HasStrokes) return "You can't play here.";
            if (replace == null && _mpInvite == null)
            {
                var asked = ChallengerNear(from); // TECH-014: they asked you: PLAY says yes
                if (asked != null)
                {
                    string said = AcceptChallenge(manager, asked);
                    return _mpInvite != null || ManagerPlaying ? null : said ?? "They can't play just now.";
                }
                var w = NearestWaiting(from, InviteReach); // TECH-011b: standing next to a waiting member
                if (w != null) return InviteWaiting(manager, w);
            }
            if (_mpInvite != null) return "You already invited someone.";
            TableSlot t = null;
            if (replace != null) { foreach (var s in _tables.Values) if (s.pair != null && (s.pair.a == replace || s.pair.b == replace)) t = s; }
            else t = NearestPlayableTable(from, range);
            if (t == null && replace == null) return InviteToPlay(manager, from, range);
            if (t == null || !Playable(t)) return "No game near you to join.";
            if (!EnsureSession(t)) return "No game near you to join.";
            var pair = t.pair;
            _mpIsA = replace != null ? pair.a == replace
                : (pair.a.transform.position - from).sqrMagnitude <= (pair.b.transform.position - from).sqrMagnitude;
            _mpTable = t; _mpPair = pair; _mpManager = manager;
            _mpReplaced = _mpIsA ? pair.a : pair.b;
            _mpReplacedPart = Participant(_mpReplaced, pair);
            var spot = _mpIsA ? t.spotA : t.spotB;
            // They step aside and watch (where a coach's player waits during a demonstration).
            var along = _mpIsA ? t.spotB - t.spotA : t.spotA - t.spotB; along.y = 0f; along.Normalize();
            var aside = spot + Vector3.Cross(Vector3.up, along) * 1.1f - along * 0.4f;
            var centre = t.centre;
            _mpReplaced.BeginReady();
            _mpReplaced.WalkTo(aside, q => q.StandFacing(centre));
            // You take the bat and their place.
            manager.ArriveAt(spot);
            manager.SetBatVisible(true);
            manager.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
            manager.PlayFacing(centre);
            _mpPart = new TechniqueParticipant { name = "You", level = SkillLevel.Advanced };
            _mpPart.serves.AddRange(ManagerRally.Serves);
            manager.Technique = _mpPart;
            manager.ShowFault(FaultLook.None, 0f);
            _mpManagerOwner = manager.Owner;
            manager.Owner = pair; // one of the pair now (a pair whose member isn't theirs is sent home, KI-052)
            if (_mpIsA) pair.a = manager; else pair.b = manager;
            if (pair.playUntil > 0f && pair.playUntil < Time.time + 10f) pair.playUntil = Time.time + 10f;
            JoinGame(t, pair, manager);
            Feedback($"You took {_mpReplaced.DisplayName}'s place. {MpOpponent} serves first: read the ball, pick a stroke on time.", true);
            return null;
        }

        /// <summary>
        /// TECH-011: PLAY at an empty table. A member comes over from the hall door for a game with you; you wait at the
        /// nearer end, and the first point starts once they are in place. STOP ends the game and they go home.
        /// </summary>
        string InviteToPlay(Person manager, Vector3 from, float range)
        {
            var t = NearestFreeTable(from, range);
            if (t == null) return "No game or free table near you.";
            var m = FreePerson();
            if (m == null) return "Nobody is free for a game right now.";
            m.Spawn(_insideDoor, false, memberShirt);
            Name(m);
            _mpIsA = (t.spotA - from).sqrMagnitude <= (t.spotB - from).sqrMagnitude;
            var pair = _mpIsA ? new Pair { a = manager, b = m, since = Time.time } : new Pair { a = m, b = manager, since = Time.time };
            m.Owner = pair;
            _mpManagerOwner = manager.Owner;
            manager.Owner = pair;
            _pairs.Add(pair);
            pair.table = t;
            t.pair = pair;
            pair.robotDrill = false;
            t.rallyT = 0f; t.towardsB = true;
            pair.arrivedA = _mpIsA; pair.arrivedB = !_mpIsA; // you are there; they walk over
            return PlayInvited(t, pair, m, manager, false);
        }

        /// <summary>
        /// TECH-011: your game with an invited member at <paramref name="t"/> (you are already one of the pair and in it
        /// on your side). You take your end; they walk to theirs unless <paramref name="theyAreThere"/>.
        /// </summary>
        string PlayInvited(TableSlot t, Pair pair, Person m, Person manager, bool theyAreThere)
        {
            _mpTable = t; _mpPair = pair; _mpManager = manager;
            _mpReplaced = null; _mpReplacedPart = null;
            var spot = _mpIsA ? t.spotA : t.spotB;
            var theirs = _mpIsA ? t.spotB : t.spotA;
            var along = theirs - spot; along.y = 0f; along.Normalize();
            manager.ArriveAt(spot);
            manager.SetBatVisible(true);
            manager.transform.rotation = Quaternion.LookRotation(along, Vector3.up);
            manager.PlayFacing(t.centre);
            _mpPart = new TechniqueParticipant { name = "You", level = SkillLevel.Advanced };
            _mpPart.serves.AddRange(ManagerRally.Serves);
            manager.Technique = _mpPart; // the session's participant for you
            manager.ShowFault(FaultLook.None, 0f);
            if (!EnsureSession(t)) { StopManagerPlay(); return "You can't play here."; }
            bool mIsA = !_mpIsA;
            if (theyAreThere)
            {
                JoinGame(t, pair, manager);
                StartRallyWhenBoth(pair, t);
                Feedback($"{m.DisplayName} is ready. They serve first: read the ball, pick a stroke on time.", true);
                return null;
            }
            m.WalkTo(theirs, _ =>
            {
                if (mIsA) pair.arrivedA = true; else pair.arrivedB = true;
                StartRallyWhenBoth(pair, t);
                if (pair == _mpPair) t.aServed = _mpMatch != null ? _mpMatch.YouServe == _mpIsA : !_mpIsA; // the waiting table reset the serve
                if (pair == _mpPair) Feedback($"{m.DisplayName} is ready. They serve first: read the ball, pick a stroke on time.", true);
            });
            JoinGame(t, pair, manager);
            Feedback($"{m.DisplayName} comes over for a game with you. Wait at the table.", true);
            return null;
        }

        // ---------------------------------------------------------------- Inviting a waiting member (TECH-011b)

        Pair _mpInvite;          // you + them, before the game: no table yet, or they are walking to it
        Person _mpInvitee, _mpInviter;
        bool _mpInviteMIsA;
        float _mpInviteSince;
        const float InviteReach = 2.2f, InviteMeet = 3.5f, InviteGiveUp = 240f;

        /// <summary>Short text for the PLAY button while the invite waits (the full status goes in the message).</summary>
        public string MpInviteButton => _mpInvite == null ? null
            : _mpInvite.table != null ? "GO TO THE TABLE" : _mpNextTable != null ? "WAIT AT NEXT TABLE" : "WAITING FOR A TABLE";
        public bool MpInviteHasNext => _mpInvite != null && _mpInvite.table == null && _mpNextTable != null;

        /// <summary>You invited a waiting member and the game hasn't started yet.</summary>
        public bool MpInvitePending => _mpInvite != null;
        /// <summary>The invite has a table: meet them there.</summary>
        public bool MpInviteHasTable => _mpInvite != null && _mpInvite.table != null;
        public Person MpInvitee => _mpInvitee;
        /// <summary>"Noah waits with you for the next free table" / "Meet Noah at the free table".</summary>
        public string MpInviteStatus => _mpInvite == null ? null
            : _mpInvite.table == null && _mpNextTable != null ? $"Wait with {_mpInvitee.DisplayName} by the NEXT table: your turn when it's free"
            : _mpInvite.table == null ? $"{_mpInvitee.DisplayName} waits with you for the next free table"
            : $"Meet {_mpInvitee.DisplayName} at the free table";

        /// <summary>A pair on a bench / standing spot waiting for a table, or one of them standing at their table while
        /// the partner is still on the way (changing).</summary>
        bool WaitingForTable(Pair pr) =>
            !pr.leaving && !pr.squad && !pr.turnedAway && pr.coach == null && !pr.coachDue && pr != _mpInvite
            && (pr.table == null ? pr.seats.Count > 0 || pr.standing.Count > 0
                : pr.table != _matchSlot && !pr.robotDrill && pr.playUntil < 0f && pr.arrivedA != pr.arrivedB);

        bool Invitable(Person p) => p != null && p.Current != Person.State.Pooled && p.HasStrokes && !p.OnErrand && !p.PlayerDriven;

        /// <summary>The nearest member within <paramref name="range"/> who is sitting or standing, waiting for a table.</summary>
        Person NearestWaiting(Vector3 from, float range)
        {
            Person best = null;
            float bestD = range * range;
            foreach (var pr in _pairs)
            {
                if (!WaitingForTable(pr)) continue;
                for (int i = 0; i < 2; i++)
                {
                    var p = i == 0 ? pr.a : pr.b;
                    if (!Invitable(p) || pr.table != null && !(i == 0 ? pr.arrivedA : pr.arrivedB)) continue; // at a table: the one there
                    var d = p.transform.position - from; d.y = 0f;
                    if (d.sqrMagnitude < bestD) { bestD = d.sqrMagnitude; best = p; }
                }
            }
            return best;
        }

        /// <summary>
        /// PLAY next to a waiting member: they play you at the next free table (before the other waiting pairs; their
        /// partner goes home, which frees their table if they were waiting at one). They keep their place until a table is free, then go to its far end; the game starts when
        /// you come to the table.
        /// </summary>
        string InviteWaiting(Person manager, Person m)
        {
            Pair old = null;
            foreach (var pr in _pairs) if (WaitingForTable(pr) && (pr.a == m || pr.b == m)) old = pr;
            if (old == null) return "They are not waiting any more.";
            var inv = new Pair { a = m, b = manager, since = Time.time };
            int i = old.a == m ? 0 : 1;
            if (old.seats.Count > i) { var s = old.seats[i]; old.seats.RemoveAt(i); s.taken = inv; inv.seats.Add(s); }
            else if (old.standing.Count > i) { var s = old.standing[i]; old.standing.RemoveAt(i); s.taken = inv; inv.standing.Add(s); }
            m.Owner = inv; // out of their pair: the partner goes home (KI-052 rule), they stay where they are
            SendHome(old);
            _mpInvite = inv; _mpInvitee = m; _mpInviter = manager; _mpInviteSince = Time.time;
            bool asked = m == _challenger;
            ChallengeAccepted(m); // TECH-014
            Say(m, asked ? "Great, let's play!" : "A game with you? Sure!", 3f);
            UpdateInvite();
            return null;
        }

        /// <summary>PLAY again (or walking off) before the game starts: they go home.</summary>
        public void CancelInvite()
        {
            var inv = _mpInvite; var m = _mpInvitee;
            _mpInvite = null; _mpInvitee = null; _mpInviter = null;
            _mpChallenger = null; // TECH-014
            ClearNextTable();
            if (inv == null) return;
            ReleaseSeats(inv); ReleaseStanding(inv);
            if (inv.table != null && inv.table.pair == inv) inv.table.pair = null;
            inv.table = null; inv.leaving = true;
            if (m == null || Gone(m, inv)) return;
            m.StandUp();
            TryChangingStop(m, arriving: false);
            m.WalkTo(_entrance, q => q.Despawn(), leaving: true);
        }

        /// <summary>Each frame while an invite is pending: find them a table, then start once you are at it.</summary>
        void UpdateInvite()
        {
            var inv = _mpInvite;
            if (inv == null) return;
            var m = _mpInvitee; var man = _mpInviter;
            var walk = WalkModeController.Instance;
            if (Gone(m, inv) || man == null || !man.PlayerDriven || walk == null || !walk.Active || ManagerPlaying
                || Time.time - _mpInviteSince > InviteGiveUp)
            { CancelInvite(); return; }
            var t = inv.table;
            if (t == null)
            {
                // The marked table first when it comes free (another free one is fine too).
                t = _mpNextTable != null && FreeForYou(_mpNextTable) ? _mpNextTable : NearestFreeTable(man.transform.position, 1000f);
                if (t == null) { WaitAtNextTable(inv, m, man.transform.position); return; } // FreeTable() gives nobody else a table meanwhile
                ClearNextTable();
                ReleaseSeats(inv); ReleaseStanding(inv);
                inv.table = t; t.pair = inv;
                inv.robotDrill = false; inv.arrivedA = inv.arrivedB = false; inv.playUntil = -1f;
                t.rallyT = 0f; t.towardsB = true;
                // They take the end away from you.
                bool mIsA = (t.spotA - man.transform.position).sqrMagnitude > (t.spotB - man.transform.position).sqrMagnitude;
                _mpInviteMIsA = mIsA;
                var centre = t.centre;
                m.StandUp();
                m.WalkTo(mIsA ? t.spotA : t.spotB, q => { if (mIsA) inv.arrivedA = true; else inv.arrivedB = true; q.StandFacing(centre); });
                Say(m, "A table is free: come on!", 3f);
                return;
            }
            if (t.pair != inv || t.outOfOrder) { CancelInvite(); return; }
            bool there = _mpInviteMIsA ? inv.arrivedA : inv.arrivedB;
            var d = t.centre - man.transform.position; d.y = 0f;
            if (!there || d.sqrMagnitude > InviteMeet * InviteMeet) return;
            // You are both at the table: the game starts.
            bool theirA = _mpInviteMIsA;
            _mpInvite = null; _mpInvitee = null; _mpInviter = null;
            if (theirA) { inv.a = m; inv.b = man; } else { inv.a = man; inv.b = m; }
            _mpIsA = !theirA;
            _mpManagerOwner = man.Owner;
            man.Owner = inv;
            inv.since = Time.time;
            if (_mpIsA) inv.arrivedA = true; else inv.arrivedB = true;
            _pairs.Add(inv);
            if (PlayInvited(t, inv, m, man, true) == null) walk.PlayStarted();
        }

        // ---------------------------------------------------------------- Waiting at the next free table (phone test)

        /// <summary>All tables busy: the table whose game ends first, where the one you invited and you wait (marked NEXT).</summary>
        TableSlot _mpNextTable;
        TMPro.TextMeshPro _nextMark;

        void WaitAtNextTable(Pair inv, Person m, Vector3 manager)
        {
            if (_mpNextTable != null && !StillNext(_mpNextTable, inv)) ClearNextTable();
            if (_mpNextTable == null)
            {
                var next = SoonestFreeTable(manager);
                if (next == null) return;
                _mpNextTable = next;
                ReleaseSeats(inv); ReleaseStanding(inv);
                var spot = WaitSpotBy(next, m.transform.position);
                var centre = next.centre;
                m.StandUp();
                m.WalkTo(spot, q => q.StandFacing(centre));
                Say(m, "That table is free next: let's wait there.", 3f);
            }
            ShowNextMark(_mpNextTable);
        }

        /// <summary>Still a table you could have once its players are done.</summary>
        bool StillNext(TableSlot t, Pair inv) =>
            t.reachable && !t.outOfOrder && !t.robot && t != _matchSlot && t.pair != null && t.pair != inv && !MatchTableBusy(t.item);

        /// <summary>The busy table that should be free first (time left of its game, then how far it is from you).</summary>
        TableSlot SoonestFreeTable(Vector3 from)
        {
            TableSlot best = null;
            float bestScore = float.MaxValue;
            foreach (var t in _tables.Values)
            {
                if (!StillNext(t, _mpInvite) || t.pair.squad) continue; // the squad's table is theirs
                float left = t.pair.playUntil > 0f ? Mathf.Max(0f, t.pair.playUntil - Time.time) : 60f; // not started yet: a while
                var d = t.centre - from; d.y = 0f;
                float score = left + 0.3f * d.magnitude;
                if (score < bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        /// <summary>Beside the table (off its long side, out of the rally), on the side nearer <paramref name="near"/>.</summary>
        Vector3 WaitSpotBy(TableSlot t, Vector3 near)
        {
            var axis = t.spotB - t.spotA; axis.y = 0f;
            if (axis.sqrMagnitude < 1e-4f) return t.coachSpot;
            var side = Vector3.Cross(Vector3.up, axis.normalized);
            if (Vector3.Dot(near - t.centre, side) < 0f) side = -side;
            foreach (var s in new[] { side, -side })
                if (UnityEngine.AI.NavMesh.SamplePosition(t.centre + s * 1.5f, out var hit, 0.5f, UnityEngine.AI.NavMesh.AllAreas)) return hit.position;
            return t.coachSpot;
        }

        void ShowNextMark(TableSlot t)
        {
            if (_nextMark == null)
            {
                var go = new GameObject("NextTableMark");
                go.transform.SetParent(_peopleRoot, false);
                _nextMark = go.AddComponent<TMPro.TextMeshPro>();
                _nextMark.rectTransform.sizeDelta = new Vector2(1.2f, 0.6f);
                _nextMark.alignment = TMPro.TextAlignmentOptions.Bottom;
                _nextMark.fontSize = 4f;
                _nextMark.fontStyle = TMPro.FontStyles.Bold;
                _nextMark.outlineWidth = 0.25f;
                _nextMark.outlineColor = new Color32(20, 24, 32, 255);
                _nextMark.color = new Color(0.45f, 0.9f, 0.5f);
                _nextMark.text = "NEXT";
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            if (!_nextMark.gameObject.activeSelf) _nextMark.gameObject.SetActive(true);
            _nextMark.transform.position = t.centre + Vector3.up * (1.9f + 0.05f * Mathf.Sin(Time.time * 4f));
            var cam = Camera.main;
            if (cam != null) _nextMark.transform.rotation = cam.transform.rotation;
        }

        void ClearNextTable()
        {
            _mpNextTable = null;
            if (_nextMark != null && _nextMark.gameObject.activeSelf) _nextMark.gameObject.SetActive(false);
        }

        /// <summary>Your game at the table: a match only, your choice and timing decide, they serve first.</summary>
        void JoinGame(TableSlot t, Pair pair, Person manager)
        {
            if (_mpIsA) t.planner.A = _mpPart; else t.planner.B = _mpPart;
            t.planner.Flawless = _mpPart; // no random misses of yours: your choice and timing decide (MpHit)
            t.plannedA = pair.a; t.plannedB = pair.b;
            _mpOldPlan = t.plan;
            t.plan = GameOnly; t.block = -1;
            t.phase = RallyPhase.None; t.paused = false;
            t.aServed = !_mpIsA; // they serve first: read it
            manager.BeginReady();
            (_mpIsA ? pair.b : pair.a).BeginReady();
            MpYou = MpThem = 0;
            _mpMatch = new TableMatch(false); // TECH-012: they serve first
            _mpBreakUntil = _mpBannerUntil = _mpMatchSfxAt = -1f; _mpBanner = null; _mpCheer = false;
            _mpReactAt = _mpCalmUntil = _mpBounceFrom = -1f; _mpBounced = false; // TECH-013
            _mpIncoming = _mpServeReady = _mpServing = false;
            _mpChoice = null; _mpPressAt = null; _mpStopAt = -1f;
            _mpDemo = false;
        }

        /// <summary>"Show by playing": you take <paramref name="p"/>'s place; 3 good shots of 5 lower their fault.</summary>
        public string StartDemoPlay(Person manager, Person p, FaultId fault)
        {
            var why = StartManagerPlay(manager, manager != null ? manager.transform.position : Vector3.zero, 99f, p);
            if (why != null) return why;
            _mpMatch = null; // TECH-012: a demonstration is no match
            _mpDemo = true;
            _mpDemoFor = p.Technique;
            _mpDemoPerson = p;
            _mpDemoFault = fault;
            _mpDemoShots = _mpDemoGood = 0;
            Say(p, "Show me, then.", 3f);
            Feedback($"Show {p.DisplayName}: play {ManagerRally.DemoGood} good shots of {ManagerRally.DemoShots}.", true);
            return null;
        }

        /// <summary>STOP: you hand the bat back; the player returns to their place.</summary>
        public void StopManagerPlay()
        {
            var t = _mpTable;
            var pair = _mpPair;
            var manager = _mpManager;
            var replaced = _mpReplaced;
            ResetMoments(); // TECH-013
            ClearTowels();
            _mpChallenger = null; // TECH-014
            _mpTable = null; _mpPair = null; _mpManager = null; _mpReplaced = null;
            _mpIncoming = _mpServeReady = _mpServing = false; _mpDemo = false; _mpStopAt = -1f;
            _mpMatch = null; _mpBreakUntil = _mpBannerUntil = _mpMatchSfxAt = -1f; _mpBanner = null; // TECH-012
            Time.timeScale = 1f;
            if (t == null) return;
            if (pair != null && replaced == null)
            {
                // TECH-011: your invited game ends; they go home (you are not one of the pair any more).
                if (t.planner != null) t.planner.Flawless = null;
                if (t.plan == GameOnly) { t.plan = _mpOldPlan; t.block = -1; }
                t.phase = RallyPhase.None;
                if (manager != null && manager.Owner == pair) manager.Owner = _mpManagerOwner;
                if (!pair.leaving) SendHome(pair);
            }
            else if (pair != null)
            {
                bool wasA = pair.a == manager;
                if (pair.a == manager) pair.a = replaced;
                if (pair.b == manager) pair.b = replaced;
                if (t.planner != null)
                {
                    if (t.planner.A == _mpPart) t.planner.A = _mpReplacedPart;
                    if (t.planner.B == _mpPart) t.planner.B = _mpReplacedPart;
                    t.planner.Flawless = null;
                }
                t.plannedA = pair.a; t.plannedB = pair.b;
                if (t.plan == GameOnly) { t.plan = _mpOldPlan; t.block = -1; }
                t.phase = RallyPhase.None;
                if (t.pair == pair && !pair.leaving && replaced != null && !Gone(replaced, pair))
                {
                    // Back to their place; play starts again once they are there.
                    if (wasA) pair.arrivedA = false; else pair.arrivedB = false;
                    var spot = wasA ? t.spotA : t.spotB;
                    var centre = t.centre;
                    replaced.WalkTo(spot, q =>
                    {
                        q.PlayFacing(centre);
                        if (wasA) pair.arrivedA = true; else pair.arrivedB = true;
                        if (q.HasStrokes) q.BeginReady();
                    });
                }
                else if (t.pair == pair && !pair.leaving) SendHome(pair); // they went (cannot happen often): the game ends
            }
            if (manager != null && manager.Owner == pair) manager.Owner = _mpManagerOwner;
            if (manager != null && manager.Current != Person.State.Pooled)
            {
                manager.ResumeDriven();
                manager.Technique = null;
            }
        }

        /// <summary>The pair leaves or moves: you step out first, so nobody is left holding your place.</summary>
        void EndManagerPlay(Pair pair)
        {
            if (pair != null && pair == _mpPair) StopManagerPlay();
        }

        void Feedback(string text, bool good)
        {
            MpFeedback = text;
            MpFeedbackGood = good;
        }

        // ---------------------------------------------------------------- Frame

        void UpdateManagerPlay()
        {
            UpdateInvite(); // TECH-011b
            if (_mpTable == null) return;
            var walk = WalkModeController.Instance;
            var t = _mpTable;
            if (_mpPair == null || t.pair != _mpPair || _mpPair.leaving || _mpManager == null || !_mpManager.PlayerDriven
                || _mpManager.Current == Person.State.Pooled || walk == null || !walk.Active)
            { StopManagerPlay(); return; }
            if (_mpPair.playUntil > 0f && _mpPair.playUntil < Time.time + 10f) _mpPair.playUntil = Time.time + 10f; // they play on with you
            if (_mpStopAt > 0f && Time.time >= _mpStopAt) { StopManagerPlay(); return; }
            // Your serve: the toss is up once the serve has started.
            if (_mpServeReady && t.phase == RallyPhase.Serve && (t.towardsB == _mpIsA))
            {
                _mpServeReady = false;
                _mpServing = true;
                _mpPressAt = null;
                _mpTicked = false;
                _mpRingFrom = Time.time;
                _mpRingAt = Time.time + Mathf.Max(0.1f, RallyModel.ServeHitAt - t.phaseT) - ManagerRally.RingLead;
            }
            // AUD-007: a soft tick when the ring closes (the perfect moment), and the watchers' clap after your jingle.
            if ((_mpIncoming || _mpServing) && !_mpTicked && _mpRingAt > _mpRingFrom && Time.time >= _mpRingAt)
            { _mpTicked = true; ClubAudio.Ui(Sfx.PlayRingTick); }
            if (_mpClapAt > 0f && Time.time >= _mpClapAt) { _mpClapAt = -1f; ClubAudio.Ui(Sfx.WatchClap); }
            if (_mpThemSfxAt > 0f && Time.time >= _mpThemSfxAt) { _mpThemSfxAt = -1f; ClubAudio.Ui(Sfx.PlayPointThem); }
            if (_mpMatchSfxAt > 0f && Time.time >= _mpMatchSfxAt) // TECH-012: after the point's own jingle
            {
                _mpMatchSfxAt = -1f;
                ClubAudio.Ui(_mpMatchSfx);
                if (_mpCheer) { _mpCheer = false; WatchersClap(); _mpClapAt = -1f; ClubAudio.Ui(Sfx.MatchCheer); }
            }
            if (_mpBreakUntil > 0f && Time.time >= _mpBreakUntil && _mpMatch != null && !_mpMatch.Over)
            {
                _mpBreakUntil = -1f;
                Banner($"Game {_mpMatch.Game + 1}" + (_mpMatch.Deciding ? ": the decider" : ""), true, 2.5f);
                t.aServed = _mpMatch.YouServe == _mpIsA;
            }
            if (_mpReactAt > 0f && Time.time >= _mpReactAt) React(); // TECH-013
            AnimateBounce();
            UpdateMoments(t); // TECH-013b
            float want = _mpIncoming || _mpServing ? ManagerRally.SlowMotion : 1f;
            if (!Mathf.Approximately(Time.timeScale, want)) Time.timeScale = want;
        }

        /// <summary>The game waits at "None" until you have picked your serve (their serve goes ahead).</summary>
        bool MpReadyToServe(bool aServes) => _mpStopAt < 0f && !MpPaused && !MpReacting && !MomentsBusy && (aServes != _mpIsA || _mpServeReady) && Bounced(aServes);

        /// <summary>TECH-013: the players are still reacting to the last point.</summary>
        bool MpReacting => _mpReactAt > 0f || Time.time < _mpCalmUntil;

        /// <summary>TECH-013: before their serve, your opponent bounces the ball on the table twice (ANIM-008). Your own
        /// serve goes straight on, so the HIT ring keeps its timing.</summary>
        bool Bounced(bool aServes)
        {
            if (aServes == _mpIsA || _mpBounced) return true;
            var server = aServes ? _mpPair.a : _mpPair.b;
            if (_mpBounceFrom < 0f)
            {
                if (server == null || !server.CanPlay(CharacterKit.BounceBall)) { _mpBounced = true; return true; }
                server.Gesture(CharacterKit.BounceBall, CharacterKit.BounceSeconds);
                _mpBounceFrom = Time.time;
                _mpBounceHit1 = _mpBounceHit2 = false;
                return false;
            }
            if (Time.time - _mpBounceFrom < CharacterKit.BounceSeconds) return false;
            _mpBounceFrom = -1f;
            _mpBounced = true;
            return true;
        }

        /// <summary>TECH-013: the ball goes from the server's left hand to the table and back, in step with the clip.</summary>
        void AnimateBounce()
        {
            var t = _mpTable;
            if (_mpBounceFrom < 0f || t == null || t.ball == null) return;
            var server = t.aServed ? _mpPair.a : _mpPair.b;
            if (server == null) return;
            float tau = Time.time - _mpBounceFrom;
            var hand = server.LeftFist;
            var table = server.transform.TransformPoint(CharacterKit.BouncePoint);
            table.y = server.transform.position.y + 0.76f + 0.02f; // the ball's centre on the table top
            Vector3 pos = hand;
            for (int i = 0; i < 2; i++)
            {
                float release = 0.25f + 0.6f * i, u = tau - release;
                if (u < 0f || u > 0.30f) continue;
                if (u < 0.15f) { float k = u / 0.15f; pos = Vector3.Lerp(hand, table, k * k); } // falls
                else
                {
                    float k = (u - 0.15f) / 0.15f; pos = Vector3.Lerp(table, hand, 1f - (1f - k) * (1f - k)); // comes back up
                    if (i == 0 && !_mpBounceHit1) { _mpBounceHit1 = true; ClubAudio.Play(Sfx.BallTable, table); }
                    if (i == 1 && !_mpBounceHit2) { _mpBounceHit2 = true; ClubAudio.Play(Sfx.BallTable, table); }
                }
            }
            if (!t.ball.activeSelf) t.ball.SetActive(true);
            t.ball.transform.position = pos;
        }

        /// <summary>TECH-013: after a point the winner pumps a fist and the loser drops their head; when the match ends,
        /// the winner celebrates and the loser stands, hands on hips.</summary>
        void React()
        {
            _mpReactAt = -1f;
            if (_mpPair == null || _mpManager == null) return;
            var them = _mpIsA ? _mpPair.b : _mpPair.a;
            var winner = _mpReactYou ? _mpManager : them;
            var loser = _mpReactYou ? them : _mpManager;
            bool end = _mpMatch != null && _mpMatch.Over;
            if (end)
            {
                winner?.Gesture(CharacterKit.WinCelebrate, CharacterKit.MatchEndSeconds, CharacterKit.Listen, 60f);
                loser?.Gesture(CharacterKit.LossStand, CharacterKit.MatchEndSeconds, CharacterKit.Listen, 60f);
                _mpCalmUntil = Time.time + CharacterKit.MatchEndSeconds + 0.2f; // then the handshake
                return;
            }
            winner?.Gesture(CharacterKit.FistPump, CharacterKit.FistPumpSeconds);
            loser?.Gesture(CharacterKit.Frustrated, CharacterKit.FrustratedSeconds);
            _mpCalmUntil = Time.time + CharacterKit.FrustratedSeconds;
        }

        /// <summary>TECH-013: stops the match moments (a new match, or you stop playing).</summary>
        void ResetMoments()
        {
            _mpReactAt = _mpCalmUntil = _mpBounceFrom = -1f;
            _mpBounced = false;
            ResetAwayMoments(false); // TECH-013b
            _mpManager?.Gesture(0, 0f);
            var them = _mpPair == null ? null : _mpIsA ? _mpPair.b : _mpPair.a;
            them?.Gesture(0, 0f);
        }

        /// <summary>Serve button: that serve is played next.</summary>
        public void MpPickServe(int i)
        {
            if (!MpChooseServe || i < 0 || i >= ManagerRally.Serves.Length) return;
            _mpPart.serves.Clear();
            _mpPart.serves.Add(ManagerRally.Serves[i]);
            _mpServeReady = true;
            var def = TechCat?.Serve(ManagerRally.Serves[i]);
            Feedback($"{(def != null ? def.name : "Serve")}: hit the ball as the ring closes.", true);
        }

        /// <summary>A stroke button (or, while serving, HIT): the choice and the timing tap at once.</summary>
        public void MpPress(PlayChoice? choice)
        {
            if (_mpServing && !_mpPressAt.HasValue) { _mpPressAt = Time.time; return; }
            if (!MpChoosing || !choice.HasValue) return;
            _mpChoice = choice;
            _mpPressAt = Time.time;
            _mpManager.QueueStroke(ManagerRally.Kind(choice.Value, ManagerRally.Forehand(_mpIncomingShot)));
        }

        /// <summary>The ball is on its way to you: the read, the buttons and the ring open.</summary>
        void MpIncoming(TableSlot t)
        {
            _mpIncoming = true;
            _mpIncomingShot = t.shot;
            _mpChoice = null; _mpPressAt = null;
            _mpTicked = false;
            _mpRingFrom = Time.time;
            _mpRingAt = Time.time + Mathf.Max(0.1f, 1f - t.rallyT) * rallyHalfSeconds - ManagerRally.RingLead;
        }

        /// <summary>At the serve's contact: your serve's timing is judged; their good serve comes to you.</summary>
        void MpServeHit(TableSlot t, Person server)
        {
            if (server == _mpManager)
            {
                float? error = _mpPressAt.HasValue ? _mpPressAt.Value - _mpRingAt : (float?)null;
                var o = ManagerRally.JudgeServe(error, out var timing, out var why);
                _mpServing = false; _mpPressAt = null;
                if (o != ShotOutcome.In) { t.shot.outcome = o; Feedback("Fault serve. " + why, false); }
                else Feedback(timing == HitTiming.Perfect ? "Perfect serve!" : "Good serve.", true);
                ClubAudio.Ui(o != ShotOutcome.In ? Sfx.PlayMiss : timing == HitTiming.Perfect ? Sfx.PlayPerfect : Sfx.PlayGood); // AUD-007
                return;
            }
            if (t.shot.outcome == ShotOutcome.In) MpIncoming(t);
        }

        /// <summary>Your stroke at the contact: judged by <see cref="ManagerRally"/>; where it lands.</summary>
        Shot MpHit(TableSlot t)
        {
            var inc = _mpIncomingShot;
            float? error = _mpPressAt.HasValue ? _mpPressAt.Value - _mpRingAt : (float?)null;
            var outcome = ManagerRally.Judge(_mpChoice, error, inc, out var timing, out var why);
            var c = _mpChoice ?? PlayChoice.Drive;
            var rng = TechRng;
            var s = new Shot { byA = _mpIsA, kind = ManagerRally.Kind(c, ManagerRally.Forehand(inc)), outcome = outcome };
            s.spin = TechniqueCatalog.SpinOf(s.kind);
            s.shortBall = c == PlayChoice.Push && inc.shortBall && rng.NextFloat() < 0.6f;
            s.landX = rng.Range(22f, 130f);
            s.landY = s.shortBall ? rng.Range(170f, 205f) : rng.Range(222f, 262f);
            if (outcome != ShotOutcome.In) RallyPlanner.MissLanding(ref s);
            t.planner.SetLast(s);
            _mpPart.report.Record(s.kind, outcome, _mpPart.faults, null);
            string stroke = (TechniqueCatalog.IsBackhand(s.kind) ? "Backhand " : "Forehand ") + ManagerRally.Label(c).ToLowerInvariant();
            if (outcome == ShotOutcome.In) Feedback((timing == HitTiming.Perfect ? "Perfect! " : "Good. ") + stroke + ".", true);
            else Feedback(why, false);
            ClubAudio.Ui(outcome != ShotOutcome.In ? Sfx.PlayMiss : timing == HitTiming.Perfect ? Sfx.PlayPerfect : Sfx.PlayGood); // AUD-007
            _mpIncoming = false; _mpChoice = null; _mpPressAt = null;
            if (_mpDemo) MpDemoShot(outcome == ShotOutcome.In);
            return s;
        }

        void MpDemoShot(bool good)
        {
            _mpDemoShots++;
            if (good) _mpDemoGood++;
            bool done = _mpDemoGood >= ManagerRally.DemoGood || _mpDemoShots - _mpDemoGood > ManagerRally.DemoShots - ManagerRally.DemoGood;
            if (!done) return;
            var p = _mpDemoPerson;
            var part = _mpDemoFor;
            var def = TechniqueFaults.Get(_mpDemoFault);
            var hall = _hall != null ? _hall.State : null;
            bool here = p != null && part != null && p.Technique == part && p.Current != Person.State.Pooled;
            if (_mpDemoGood >= ManagerRally.DemoGood && here)
            {
                float before = part.faults.Strength(_mpDemoFault);
                float now = WorkOnFault(part, _mpDemoFault, Tech.fixedReduce);
                hall?.AddManagerBoost(Tech.rightAnswerHappiness);
                p.ShowMood(SpriteFor(Mood.Happy), 4f);
                Say(p, "Ah, now I see it!", 4f);
                Coached(part, _mpDemoFault, $"{def.title}: {Mathf.RoundToInt(before * 100f)} % → {Mathf.RoundToInt(now * 100f)} % (shown by you)");
                Feedback($"You showed {p.DisplayName} how: {def.title.ToLowerInvariant()} {Mathf.RoundToInt(before * 100f)} % → {Mathf.RoundToInt(now * 100f)} %.", true);
            }
            else if (here)
            {
                Say(p, "Hm, I didn't quite see it.", 4f);
                Feedback($"Only {_mpDemoGood} good of {_mpDemoShots}: {p.DisplayName} didn't see the fix this time.", false);
            }
            _mpDemo = false;
            _mpStopAt = Time.time + 1.5f; // let the ball land, then hand the bat back
        }

        /// <summary>Someone walked into your game: no point to anyone, the same server serves again (your picked serve
        /// stays picked), and the slow motion, ring and buttons go away.</summary>
        void MpLet()
        {
            bool yourServe = _mpServing || _mpServeReady;
            _mpIncoming = false; _mpServing = false; _mpPressAt = null; _mpChoice = null;
            _mpServeReady = yourServe && _mpPart != null && _mpPart.serves.Count > 0;
            _mpBounced = false; _mpBounceFrom = -1f; // their serve starts again with the bounces
            Time.timeScale = 1f;
            Feedback("Let: someone walked through. The point is played again.", false);
        }

        /// <summary>A ball went wrong: the point goes to the other side.</summary>
        void MpPoint(in Shot s)
        {
            _mpIncoming = false; _mpServing = false; _mpPressAt = null;
            bool you = s.byA != _mpIsA;
            _mpReactYou = you; _mpReactAt = Time.time + 0.7f; _mpBounced = false; // TECH-013: once the ball has gone
            if (!you) { MpThem++; _mpThemSfxAt = Time.time + 0.35f; } // after your miss sound, not on top of it
            else
            {
                MpYou++;
                Feedback($"{MpOpponent} missed: your point.", true);
                ClubAudio.Ui(Sfx.PlayPointYou); // AUD-007
            }
            if (_mpMatch == null) { QueueMoments(false, false); if (you && (MpYou % 3 == 0 || TechRng.NextFloat() < 0.2f)) WatchersClap(); return; }
            var r = MatchPoint(you);
            int played = _mpMatch.You + _mpMatch.Them;
            QueueMoments(r == TableMatch.Result.GameWon || r == TableMatch.Result.GameLost || (r == TableMatch.Result.Point && played > 0 && played % 6 == 0),
                _mpMatch.Over, EndsChangeNow(r)); // TECH-013b + match polish: change ends
        }

        /// <summary>TECH-012: the point counts in the match: game / match point, a game or the match ends.</summary>
        TableMatch.Result MatchPoint(bool you)
        {
            var m = _mpMatch;
            var r = m.Point(you);
            MpYou = m.You; MpThem = m.Them;
            float after = you ? 0.6f : 0.95f; // after the point's own jingle
            var them = _mpIsA ? _mpPair.b : _mpPair.a;
            switch (r)
            {
                case TableMatch.Result.Point:
                    if (m.GamePoint != 0)
                    {
                        bool mine = m.GamePoint > 0;
                        Banner((m.MatchPoint ? "MATCH POINT" : "GAME POINT") + (mine ? "" : $" {MpOpponent}"), mine, 2.5f);
                        MatchSfx(Sfx.MatchGamePoint, after);
                    }
                    else if (m.Deuce) Banner("Deuce: 2 clear points to win", true, 2.5f);
                    else if (you && (MpYou % 3 == 0 || TechRng.NextFloat() < 0.2f)) WatchersClap();
                    break;
                case TableMatch.Result.GameWon:
                case TableMatch.Result.GameLost:
                    {
                        bool won = r == TableMatch.Result.GameWon;
                        Banner($"Game {m.Game} to {(won ? "you" : MpOpponent)}  {LastGame(m)}   ·   games {m.GamesYou}-{m.GamesThem}", won, 4f);
                        MatchSfx(won ? Sfx.MatchGameWon : Sfx.MatchGameLost, after);
                        _mpBreakUntil = Time.time + 4f;
                        MpYou = MpThem = 0;
                        if (them != null) Say(them, won ? "Good game. Next one's mine!" : "Yes! One more?", 3f);
                        if (won) WatchersClap();
                        break;
                    }
                default:
                    {
                        bool won = r == TableMatch.Result.MatchWon;
                        Banner(won ? $"You won the match {m.GamesYou}-{m.GamesThem}!" : $"{MpOpponent} won the match {m.GamesThem}-{m.GamesYou}", won, 0f);
                        string record = MatchRecorded(won, them); // TECH-014
                        Feedback($"Games: {m.History}.  {(record != null ? record + "  " : "")}REMATCH or STOP PLAYING.", won);
                        MatchSfx(won ? Sfx.MatchWon : Sfx.MatchLost, after);
                        _mpCheer = won;
                        if (won) Celebrate.Win(); // FX-001
                        _hall?.State?.AddManagerBoost(Tech.matchHappiness); // a full match with the boss: the hall talks about it
                        if (them != null)
                        {
                            them.ShowMood(SpriteFor(won ? Mood.Neutral : Mood.Happy), 5f);
                            Say(them, won ? "Well played! Rematch sometime?" : "I beat the boss!", 4f);
                        }
                        break;
                    }
            }
            return r;
        }

        static string LastGame(TableMatch m)
        {
            string h = m.History;
            int i = h.LastIndexOf(", ");
            return i < 0 ? h : h.Substring(i + 2);
        }

        void Banner(string text, bool good, float seconds)
        {
            _mpBanner = text;
            MpBannerGood = good;
            _mpBannerUntil = Time.time + seconds;
        }

        void MatchSfx(Sfx id, float delay)
        {
            _mpMatchSfx = id;
            _mpMatchSfxAt = Time.time + delay;
        }

        /// <summary>TECH-012: after the match, play another one at the same table (the other player serves first).</summary>
        public void MpRematch()
        {
            if (!MpMatchOver || _mpTable == null) return;
            if (MomentsBusy) { Feedback("Shake hands first.", true); return; } // TECH-013b
            _mpMatch = new TableMatch(!_mpMatch.FirstServerYou);
            MpYou = MpThem = 0;
            _mpBanner = null; _mpBreakUntil = -1f;
            ResetMoments(); // TECH-013: out of the celebration, back to ready
            _mpManager?.BeginReady(); (_mpIsA ? _mpPair.b : _mpPair.a)?.BeginReady();
            _mpTable.aServed = _mpMatch.YouServe == _mpIsA;
            Banner("Rematch: game 1", true, 2.5f);
            Feedback(_mpMatch.YouServe ? "Your serve first." : $"{MpOpponent} serves first.", true);
            var them = _mpIsA ? _mpPair.b : _mpPair.a;
            if (them != null) Say(them, "You're on!", 3f);
        }

        /// <summary>The next point's server: the match decides at your table, otherwise they take turns.</summary>
        void NextServe(TableSlot t)
        {
            if (t == _mpTable && _mpMatch != null) t.aServed = _mpMatch.YouServe == _mpIsA;
            else t.aServed = !t.aServed;
        }

        const float WatchRange = 7f;
        float _mpClapAt = -1f, _mpThemSfxAt = -1f;

        /// <summary>AUD-007: members standing near your table clap your point (seen and heard, after the jingle).</summary>
        void WatchersClap()
        {
            if (_mpTable == null) return;
            var centre = _mpTable.centre;
            int n = 0;
            foreach (var p in _pool)
            {
                if (p.Current != Person.State.Waiting || p.PlayerDriven || p == _mpPair.a || p == _mpPair.b) continue;
                var d = p.transform.position - centre; d.y = 0f;
                if (d.sqrMagnitude > WatchRange * WatchRange) continue;
                p.Gesture(CharacterKit.Clap, 1.6f);
                n++;
            }
            if (n > 0) _mpClapAt = Time.time + 0.45f;
        }
    }
}
