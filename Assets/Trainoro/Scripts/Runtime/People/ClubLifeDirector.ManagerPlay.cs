using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-006: the manager plays (walk mode, PLAY): joining a game, inviting a member, waiting for a table, handing the bat
    /// back. You take the nearer player's place at a table; they step aside and watch. The game itself (swipe, ball, points)
    /// is in ClubLifeDirector.SwipePlay.cs (PLAY-001).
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
        // "Show by playing".
        TechniqueParticipant _mpDemoFor;
        Person _mpDemoPerson;
        FaultId _mpDemoFault;
        bool _mpDemo;
        int _mpDemoShots, _mpDemoGood;
        float _mpStopAt = -1f;

        static readonly List<SessionBlock> GameOnly = new List<SessionBlock> { new SessionBlock { kind = BlockKind.Game, share = 1f } };

        /// <summary>The manager is playing at a table.</summary>
        public bool ManagerPlaying => _mpTable != null;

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
            && (MpInvitePending || ChallengerNear(from) != null || WaitingNear(from) != null
                || NearestPlayableTable(from, range) != null || NearestFreeTable(from, range) != null || MachineNear(from, range) != null);

        /// <summary>The waiting member PLAY would invite from here (null: PLAY joins a game or uses a free table).</summary>
        public Person PlayInviteeNear(Vector3 from) => MpInvitePending ? null : ChallengerNear(from) ?? WaitingNear(from);

        /// <summary>
        /// PLAY: takes the nearer player's place at the nearest table (or <paramref name="replace"/>'s). Null when it
        /// started, else why not.
        /// </summary>
        public string StartManagerPlay(Person manager, Vector3 from, float range, Person replace = null)
        {
            if (ManagerPlaying) return "You're already playing.";
            if (manager == null || !manager.PlayerDriven || !manager.HasStrokes) return "You can't play here.";
            if (replace == null && !MpInvitePending)
            {
                var asked = ChallengerNear(from); // TECH-014: they asked you: PLAY says yes
                if (asked != null)
                {
                    string said = AcceptChallenge(manager, asked);
                    return _mpInvite != null || ManagerPlaying ? null : said ?? "They can't play just now.";
                }
                var w = WaitingNear(from); // TECH-011b: standing next to a waiting member
                if (w != null) return InviteWaiting(manager, w);
            }
            if (MpInvitePending) return "You already invited someone.";
            TableSlot t = replace == null ? MachineNear(from, range) : null;
            if (t != null) { StartMachine(manager, t); return null; } // PLAY-003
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
            _mpPart.serves.Add(MpServeClip);
            manager.Technique = _mpPart;
            manager.ShowFault(FaultLook.None, 0f);
            _mpManagerOwner = manager.Owner;
            manager.Owner = pair; // one of the pair now (a pair whose member isn't theirs is sent home, KI-052)
            if (_mpIsA) pair.a = manager; else pair.b = manager;
            if (pair.playUntil > 0f && pair.playUntil < Time.time + 10f) pair.playUntil = Time.time + 10f;
            JoinGame(t, pair, manager);
            Feedback($"You took {_mpReplaced.DisplayName}'s place. You serve first.", true);
            return null;
        }

        /// <summary>
        /// TECH-011: PLAY at an empty table. A member comes over from the hall door for a game with you; you wait at the
        /// nearer end, and the first point starts once they are in place. STOP ends the game and they go home.
        /// </summary>
        string InviteToPlay(Person manager, Vector3 from, float range)
        {
            var t = NearestFreeTable(from, range);
            if (t == null) return NoTableReason() ?? "No game or free table near you.";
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
            _mpPart.serves.Add(MpServeClip);
            manager.Technique = _mpPart; // the session's participant for you
            manager.ShowFault(FaultLook.None, 0f);
            if (!EnsureSession(t)) { StopManagerPlay(); return "You can't play here."; }
            bool mIsA = !_mpIsA;
            if (theyAreThere)
            {
                JoinGame(t, pair, manager);
                StartRallyWhenBoth(pair, t);
                Feedback($"{m.DisplayName} is ready. You serve first.", true);
                return null;
            }
            m.WalkTo(theirs, _ =>
            {
                if (mIsA) pair.arrivedA = true; else pair.arrivedB = true;
                StartRallyWhenBoth(pair, t);
                if (pair == _mpPair) t.aServed = _mpMatch != null ? _mpMatch.YouServe == _mpIsA : _mpIsA; // the waiting table reset the serve
                if (pair == _mpPair) Feedback($"{m.DisplayName} is ready. You serve first.", true);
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
        const float InviteReach = 2.2f, InviteMeet = 3.5f, InviteGiveUp = 240f, InviteNoTable = 75f;

        /// <summary>Short text for the PLAY button while the invite waits (the full status goes in the message).</summary>
        public string MpInviteButton => _trJoin != null ? "GO TO THE TABLE" : _mpInvite == null ? null
            : _mpInvite.table != null ? "GO TO THE TABLE" : _mpNextTable != null ? "WAIT AT NEXT TABLE" : "WAITING FOR A TABLE";
        public bool MpInviteHasNext => _mpInvite != null && _mpInvite.table == null && _mpNextTable != null;

        /// <summary>You invited a waiting member and the game hasn't started yet.</summary>
        public bool MpInvitePending => _mpInvite != null || _trJoin != null;
        /// <summary>The invite has a table: meet them there.</summary>
        public bool MpInviteHasTable => _mpInvite != null && _mpInvite.table != null || _trJoin != null;
        public Person MpInvitee => _trJoin != null ? _trFigure : _mpInvitee;
        /// <summary>PLAY-002: where you go with the one you play (your end of the table, or beside the NEXT one), and what
        /// you look at there. False: no table yet.</summary>
        public bool MpWalkGoal(out Vector3 at, out Vector3 look)
        {
            at = look = Vector3.zero;
            if (_trJoin != null && _trJoin.table != null) return JoinGoal(out at, out look);
            if (_mpInvite == null) return false;
            var t = _mpInvite.table;
            if (t != null) { at = _mpInviteMIsA ? t.spotB : t.spotA; look = t.centre; return true; }
            if (_mpNextTable == null) return false;
            at = _mpWaitBeside; look = _mpNextTable.centre;
            return true;
        }
        Vector3 _mpWaitBeside;
        /// <summary>"Noah waits with you for the next free table" / "Meet Noah at the free table".</summary>
        public string MpInviteStatus => _trJoin != null ? $"Go to {_trFigure.DisplayName}'s table: you take the partner's place"
            : _mpInvite == null ? null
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
            var none = NoTableReason(); // KI-208
            if (none != null) return none;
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

        /// <summary>KI-208: why no table can come free for a game with you (null: one can).</summary>
        string NoTableReason()
        {
            var f = _hall != null ? _hall.State : null;
            if (f == null) return null;
            foreach (var t in _tables.Values)
                if (t.reachable && !t.robot && f.TablePlayable(t.item) && !MatchTableBusy(t.item)) return null;
            return NoTableText(f.Tables, f.BrokenTables, f.OutOfBalls);
        }

        /// <summary>What you are told when no table can come free (public for tests).</summary>
        public static string NoTableText(int tables, int closed, bool noBalls) =>
            noBalls ? "Nobody can play: there are no balls left. Buy a box in the hall panel."
            : closed > 0 ? $"No table for a game: {closed} of {tables} are out of use. Fix (free) or replace them first."
            : "No table for a game right now.";

        /// <summary>KI-208: the game can't happen: they go, and you are told why.</summary>
        void EndInvite(string why)
        {
            var m = _mpInvitee;
            if (m != null && m.Current != Person.State.Pooled) Say(m, "No table? Another time, then.", 3f);
            CancelInvite();
            Toast(why);
        }

        /// <summary>PLAY again (or walking off) before the game starts: they go home.</summary>
        public void CancelInvite()
        {
            var inv = _mpInvite; var m = _mpInvitee;
            _mpInvite = null; _mpInvitee = null; _mpInviter = null;
            _mpChallenger = null; // TECH-014
            ResetTraining(); // PLAY-002
            ClearNextTable();
            if (inv == null) return;
            ReleaseSeats(inv); ReleaseStanding(inv);
            if (inv.table != null && inv.table.pair == inv) inv.table.pair = null;
            inv.table = null; inv.leaving = true;
            if (m == null || Gone(m, inv)) return;
            m.StandUp();
            TryChangingStop(m, arriving: false);
            GoHome(m);
        }

        /// <summary>A window lies over the hall (CLUB, shop, news): a game must not start under it.</summary>
        bool WindowOverHall
        {
            get
            {
                if (_hallUi == null) _hallUi = FindFirstObjectByType<TrainingHallUI>();
                return _hallUi != null && _hallUi.WindowToRead;
            }
        }

        /// <summary>Each frame while an invite is pending: find them a table, then start once you are at it.</summary>
        void UpdateInvite()
        {
            var inv = _mpInvite;
            if (inv == null) return;
            var m = _mpInvitee; var man = _mpInviter;
            var walk = WalkModeController.Instance;
            if (Gone(m, inv) || man == null || !man.PlayerDriven || walk == null || !walk.Active || ManagerPlaying)
            { CancelInvite(); return; }
            if (Time.time - _mpInviteSince > InviteGiveUp) { EndInvite("You waited too long: the game is off."); return; }
            var t = inv.table;
            if (t == null)
            {
                // The marked table first when it comes free (another free one is fine too).
                t = _mpNextTable != null && FreeForYou(_mpNextTable) ? _mpNextTable : NearestFreeTable(man.transform.position, 1000f);
                if (t == null)
                {
                    var none = NoTableReason();
                    if (none != null) { EndInvite(none); return; }
                    WaitAtNextTable(inv, m, man.transform.position);
                    if (_mpNextTable == null && Time.time - _mpInviteSince > InviteNoTable) EndInvite("No table came free: the game is off. Ask again later.");
                    return;
                } // FreeTable() gives nobody else a table meanwhile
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
            if (t.pair == inv && t.outOfOrder) // KI-208: closed under you: another table, or none at all
            {
                t.pair = null; inv.table = null; inv.arrivedA = inv.arrivedB = false;
                return;
            }
            if (t.pair != inv) { CancelInvite(); return; }
            bool there = _mpInviteMIsA ? inv.arrivedA : inv.arrivedB;
            var d = t.centre - man.transform.position; d.y = 0f;
            if (!there || (walk.WalkingAlong ? !walk.AtGoal : d.sqrMagnitude > InviteMeet * InviteMeet)) return;
            if (WindowOverHall) return; // it waits until you can see the table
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
            if (PlayInvited(t, inv, m, man, true) != null) return;
            if (_trPlayer != null) BeginTraining(); // PLAY-002
            walk.PlayStarted();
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
                // You stand next to them, along the table.
                var along = next.spotB - next.spotA; along.y = 0f; along = along.normalized * 0.9f;
                _mpWaitBeside = spot;
                foreach (var s in new[] { spot + along, spot - along })
                    if (UnityEngine.AI.NavMesh.SamplePosition(s, out var hit, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) { _mpWaitBeside = hit.position; break; }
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

        /// <summary>Your game at the table: a short match (PLAY-001), you serve first.</summary>
        void JoinGame(TableSlot t, Pair pair, Person manager)
        {
            if (_mpIsA) t.planner.A = _mpPart; else t.planner.B = _mpPart;
            t.plannedA = pair.a; t.plannedB = pair.b;
            _mpOldPlan = t.plan;
            t.plan = GameOnly; t.block = -1;
            t.phase = RallyPhase.None; t.paused = false;
            t.aServed = _mpIsA;
            manager.BeginReady();
            (_mpIsA ? pair.b : pair.a).BeginReady();
            _mpStopAt = -1f;
            _mpDemo = false;
            BeginGame(true);
        }

        /// <summary>"Show by playing": you take <paramref name="p"/>'s place; 3 good shots of 5 lower their fault.</summary>
        public string StartDemoPlay(Person manager, Person p, FaultId fault)
        {
            var why = StartManagerPlay(manager, manager != null ? manager.transform.position : Vector3.zero, 99f, p);
            if (why != null) return why;
            _mpMatch = null; // TECH-012: a demonstration is no match
            _mpRally = new SwipeRally(Play, TechRng.NextUInt()); // easy balls, no flames
            _mpDemo = true;
            _mpDemoFor = p.Technique;
            _mpDemoPerson = p;
            _mpDemoFault = fault;
            _mpDemoShots = _mpDemoGood = 0;
            Say(p, "Show me, then.", 3f);
            Feedback($"Show {p.DisplayName}: play {SwipeRally.DemoGood} good shots of {SwipeRally.DemoShots}.", true);
            return null;
        }

        /// <summary>STOP: you hand the bat back; the player returns to their place.</summary>
        public void StopManagerPlay()
        {
            if (_bmOn) { StopMachine(); return; } // PLAY-003
            var t = _mpTable;
            var pair = _mpPair;
            var manager = _mpManager;
            var replaced = _mpReplaced;
            ResetMoments(); // TECH-013
            _mpChallenger = null; // TECH-014
            _mpTable = null; _mpPair = null; _mpManager = null; _mpReplaced = null;
            _mpDemo = false; _mpStopAt = -1f;
            ResetTraining(); // PLAY-002
            EndGame(t);
            if (t == null) return;
            if (pair != null && replaced == null)
            {
                // TECH-011: your invited game ends; they go home (you are not one of the pair any more).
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
                    // KI-194: make room for them: a step back, to the side they don't come from (not through a separator).
                    var ahead = centre - spot; ahead.y = 0f; ahead.Normalize();
                    var back = Reach(spot, spot - ahead * 1.3f);
                    _mpClear = Reach(back, back - Vector3.Cross(Vector3.up, ahead) * 0.6f);
                    _mpClearAt = Time.unscaledTime;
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

        static Vector3 Reach(Vector3 from, Vector3 to) =>
            UnityEngine.AI.NavMesh.Raycast(from, to, out var edge, UnityEngine.AI.NavMesh.AllAreas) ? edge.hit ? edge.position : from : to;

        Vector3 _mpClear;
        float _mpClearAt = -9f;
        /// <summary>KI-194: once after a game in someone's place: where the manager makes room for them.</summary>
        public bool TakeMpClear(out Vector3 at)
        {
            at = _mpClear;
            bool now = Time.unscaledTime - _mpClearAt < 0.5f;
            _mpClearAt = -9f;
            return now;
        }

        /// <summary>The pair leaves or moves: you step out first, so nobody is left holding your place.</summary>
        void EndManagerPlay(Pair pair)
        {
            if (pair != null && pair == _mpPair) StopManagerPlay();
        }
    }
}
