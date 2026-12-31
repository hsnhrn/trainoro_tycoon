using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-014: members ask you for a game. While you walk the hall, now and then a member waiting for a table asks
    /// ("Game?" over their head; they hold their bat out when you come near). TALK to them (or PLAY next to them)
    /// accepts: they play you at the next free table (the TECH-011b invite). Leaving them waiting costs a little
    /// happiness; a finished match pleases the hall, and more so when they beat you. Your record is saved.
    /// </summary>
    public partial class ClubLifeDirector
    {
        Person _challenger;
        Pair _challengerPair;
        float _challengeSince, _nextChallengeAt = -1f;
        bool _challengeWaved;
        /// <summary>The one who asks came in from the door to find you (not from a bench): their own pair, not in _pairs.</summary>
        bool _challengeWalkUp;
        /// <summary>The member you are playing because they asked you (null: you asked them, or a demonstration).</summary>
        Person _mpChallenger;

        const float ChallengeWaveRange = 7f, ChallengeFindRange = 30f;
        /// <summary>PLAY says yes to the one who asked from this close, whichever way you face (phone test: TALK needed
        /// you to face them from 2 m and its label didn't say it starts a game).</summary>
        const float ChallengeReach = 4f;

        /// <summary>The member who asked you for a game, if they are near enough for PLAY to say yes.</summary>
        Person ChallengerNear(Vector3 from)
        {
            if (_challenger == null || MpInvitePending || ManagerPlaying) return null;
            var d = _challenger.transform.position - from; d.y = 0f;
            return d.sqrMagnitude <= ChallengeReach * ChallengeReach ? _challenger : null;
        }

        /// <summary>This person asked you for a game and waits for your answer.</summary>
        public bool HasChallenge(Person p) => p != null && p == _challenger;
        public Person Challenger => _challenger;

        void UpdateChallenges()
        {
            var walk = WalkModeController.Instance;
            var man = walk != null && walk.Active && !GameBootstrap.Visiting ? walk.Manager : null;
            if (man == null)
            {
                if (_challenger != null) ClearChallenge(); // out of walk mode: nobody asks
                _nextChallengeAt = -1f;
                return;
            }
            float now = Time.unscaledTime;
            if (_challenger != null)
            {
                if (Gone(_challenger, _challengerPair) || !_challengeWalkUp && !WaitingForTable(_challengerPair))
                {
                    ClearChallenge(); // they got a table (or went home): no harm done, someone else may ask soon
                    _nextChallengeAt = Mathf.Min(_nextChallengeAt, now + 20f);
                    return;
                }
                if (ManagerPlaying || MpInvitePending) return; // busy with a game: they wait
                if (!_challengeWaved && (_challenger.transform.position - man.transform.position).sqrMagnitude < ChallengeWaveRange * ChallengeWaveRange)
                {
                    _challengeWaved = true;
                    if (_challenger.Current != Person.State.Sitting)
                    {
                        _challenger.TurnToFace(man.transform.position);
                        _challenger.Gesture(CharacterKit.OfferRacket, 2.6f);
                    }
                    Say(_challenger, "Fancy a game?", 3f);
                }
                if (now - _challengeSince > Tech.challengeWaitSeconds) IgnoredChallenge();
                return;
            }
            if (_nextChallengeAt < 0f) _nextChallengeAt = now + Tech.challengeFirstSeconds;
            if (now < _nextChallengeAt || ManagerPlaying || MpInvitePending || CoachingUI.IsOpen || TechCat == null) return;
            _nextChallengeAt = now + 5f; // nobody waiting yet: look again soon
            if (NoTableReason() != null) return; // KI-208: nobody asks for a game that can't be played
            PickChallenger(man.transform.position);
        }

        void PickChallenger(Vector3 from)
        {
            Person pick = null; Pair pickPair = null;
            int seen = 0;
            foreach (var pr in _pairs)
            {
                if (pr.table != null || !WaitingForTable(pr)) continue; // on a bench / standing spot (at a table their game starts soon)
                for (int i = 0; i < 2; i++)
                {
                    var p = i == 0 ? pr.a : pr.b;
                    if (!Invitable(p) || p == _asker || p.Owner != pr) continue;
                    if (p.Role != MoodRole.Member && p.Role != MoodRole.Visitor) continue;
                    var d = p.transform.position - from; d.y = 0f;
                    if (d.sqrMagnitude > ChallengeFindRange * ChallengeFindRange) continue;
                    seen++;
                    if (TechRng.Range(0, seen) == 0) { pick = p; pickPair = pr; }
                }
            }
            if (pick == null) { WalkUpChallenger(from); return; }
            _challenger = pick; _challengerPair = pickPair; _challengeWalkUp = false;
            _challengeSince = Time.unscaledTime; _challengeWaved = false;
            _nextChallengeAt = Time.unscaledTime + Tech.challengeEverySeconds;
            Toast($"{pick.DisplayName} would like a game with you (\"Game?\"): walk over and press PLAY.");
        }

        /// <summary>Nobody waiting on a bench: a member comes in and walks up to you to ask.</summary>
        void WalkUpChallenger(Vector3 from)
        {
            // No free table needed: if all are busy, they wait with you for the next one (the invite's own rule).
            var m = FreePerson();
            if (m == null) return;
            m.Spawn(_insideDoor, false, memberShirt);
            Name(m);
            m.Role = MoodRole.Member;
            if (_hall != null && _hall.State != null) { m.Membership = _hall.State.PickMembership(Random.value); m.HasMembership = true; } // SYS-001
            var own = new Pair { a = m, since = Time.time };
            m.Owner = own;
            _challenger = m; _challengerPair = own; _challengeWalkUp = true;
            _challengeSince = Time.unscaledTime; _challengeWaved = false;
            _nextChallengeAt = Time.unscaledTime + Tech.challengeEverySeconds;
            ComeTo(m, from);
            Toast($"{m.DisplayName} is coming over for a game with you: press PLAY to say yes.");
        }

        /// <summary>Walks up to you and stands there.</summary>
        void ComeTo(Person m, Vector3 from)
        {
            var to = from;
            var d = m.transform.position - from; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) to = from + d.normalized * 1.6f; // just short of you, on their way in
            if (UnityEngine.AI.NavMesh.SamplePosition(to, out var hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) to = hit.position;
            m.WalkTo(to, q =>
            {
                var walk = WalkModeController.Instance;
                if (walk != null && walk.Manager != null) q.StandFacing(walk.Manager.transform.position);
            });
        }

        void ClearChallenge()
        {
            var p = _challenger; var own = _challengerPair; bool walkUp = _challengeWalkUp;
            _challenger = null; _challengerPair = null; _challengeWaved = false; _challengeWalkUp = false;
            if (walkUp && p != null && !Gone(p, own)) GoHome(p); // they came only for you
        }

        /// <summary>TECH-015: NOT NOW: a clear no costs nothing (leaving them waiting does). What to say, null: nobody asked.</summary>
        public string DeclineChallenge()
        {
            var p = _challenger;
            if (p == null) return null;
            ClearChallenge();
            _nextChallengeAt = Time.unscaledTime + Tech.challengeEverySeconds * 1.5f;
            Say(p, "No problem, another time!", 3f);
            return $"You told {p.DisplayName}: not now.";
        }

        /// <summary>You left them waiting: a little disappointment.</summary>
        void IgnoredChallenge()
        {
            var p = _challenger;
            ClearChallenge();
            _hall?.State?.LowerManagerBoost(-Tech.challengeIgnoredHappiness);
            p.ShowMood(SpriteFor(Mood.Neutral), 4f);
            Say(p, "Never mind, maybe next time.", 3f);
            Toast($"{p.DisplayName} gave up waiting for a game with you.");
        }

        /// <summary>TALK to the member who asked: you say yes and they play you at the next free table.
        /// Returns what the toast says (null: nothing to say).</summary>
        public string AcceptChallenge(Person manager, Person p)
        {
            if (!HasChallenge(p) || manager == null) return null;
            if (ManagerPlaying) return "Finish your game first.";
            if (MpInvitePending) return "You already invited someone.";
            var none = NoTableReason(); // KI-208
            if (none != null) { DeclineChallenge(); return none; }
            if (_challengeWalkUp)
            {
                // They came in for you: they play you at the next free table (TECH-011b invite, no bench to leave).
                var inv = new Pair { a = p, b = manager, since = Time.time };
                ClearChallengeKeep();
                p.Owner = inv;
                _mpInvite = inv; _mpInvitee = p; _mpInviter = manager; _mpInviteSince = Time.time;
                ChallengeAcceptedBy(p);
                Say(p, "Great, let's play!", 3f);
                UpdateInvite();
                return MpInvitePending ? MpInviteStatus + "." : null;
            }
            var why = InviteWaiting(manager, p); // ChallengeAccepted runs from there
            return why ?? (MpInvitePending ? MpInviteStatus + "." : null);
        }

        /// <summary>From InviteWaiting: the one you invite had asked you (TALK or PLAY next to them).</summary>
        void ChallengeAccepted(Person m)
        {
            if (m != _challenger) { _mpChallenger = null; return; }
            ClearChallengeKeep();
            ChallengeAcceptedBy(m);
        }

        /// <summary>The ask is answered: forget it without sending them home.</summary>
        void ClearChallengeKeep() { _challenger = null; _challengerPair = null; _challengeWaved = false; _challengeWalkUp = false; }

        void ChallengeAcceptedBy(Person m)
        {
            _mpChallenger = m;
            _hall?.State?.AddManagerBoost(Tech.challengeAcceptHappiness);
            m.ShowMood(SpriteFor(Mood.Happy), 3f);
        }

        /// <summary>The match is over: your record, and the one who asked you is pleased (more so if they won).</summary>
        string MatchRecorded(bool won, Person them)
        {
            var club = _sim != null ? _sim.Club : null;
            if (club != null) { club.RecordManagerMatch(won); _sim.CheckGoals(); }
            if (them != null && them == _mpChallenger && !won) _hall?.State?.AddManagerBoost(Tech.challengeBeatYouHappiness);
            return club == null ? null : $"Your record: {club.ManagerWins} won, {club.ManagerLosses} lost.";
        }
    }
}
