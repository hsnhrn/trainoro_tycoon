using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// TECH-013b: after your match (and the celebration) both players walk to the side of the table by the net and shake hands
    /// (ANIM-008). Your own figure is walked too; REMATCH waits until both are back. PLAY-001 took out the rest (fetching the
    /// ball, the towel, changing ends): a game to 5 has no room for it.
    /// </summary>
    public partial class ClubLifeDirector
    {
        bool _mpShakePending, _mpShaking;
        readonly List<Vector3> _mpPath = new List<Vector3>(3);
        const float ShakeSeconds = 1.8f;

        Person MpOther => _mpPair == null ? null : _mpIsA ? _mpPair.b : _mpPair.a;
        bool MpAway => (_mpManager != null && _mpManager.IsAway) || (MpOther != null && MpOther.IsAway);

        /// <summary>The players are about to shake hands, or on the way there or back.</summary>
        bool MomentsBusy => _mpShakePending || MpAway;

        void UpdateMoments(TableSlot t)
        {
            if (_mpReactAt > 0f || Time.time < _mpCalmUntil || MpAway) return;
            if (_mpShaking) { _mpShaking = false; RestAfterMatch(); }
            if (_mpShakePending) { _mpShakePending = false; StartHandshake(t); }
        }

        void StartHandshake(TableSlot t)
        {
            _mpShaking = ShakeHands(_mpPair.a, _mpPair.b, t);
            if (!_mpShaking) RestAfterMatch(); // no room beside the table
        }

        /// <summary>Both walk to the side of the table by the net and shake hands, on the side of <paramref name="near"/> if there is room;
        /// false when they can't.</summary>
        bool ShakeHands(Person a, Person b, TableSlot t, Vector3? near = null)
        {
            if (a == null || b == null || !a.CanPlay(CharacterKit.Handshake) || !b.CanPlay(CharacterKit.Handshake)) return false;
            var axis = t.spotA - t.centre; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) return false;
            axis.Normalize();
            var side = Vector3.Cross(Vector3.up, axis);
            if (near.HasValue && Vector3.Dot(near.Value - t.centre, side) < 0f) side = -side;
            for (int s = 0; s < 2; s++)
            {
                var out1 = s == 0 ? side : -side;
                var meet = t.centre + out1 * (0.7625f + 0.55f); // beside the net, clear of the table's edge
                meet.y = t.spotA.y;
                var pa = meet + axis * 0.55f; var pb = meet - axis * 0.55f; // 1.1 m apart, as in the clip
                var ca = a.transform.position + out1 * 1.3f; var cb = b.transform.position + out1 * 1.3f; // round the corner
                ca.y = cb.y = meet.y;
                if (!Walkable(pa) || !Walkable(pb) || !Walkable(ca) || !Walkable(cb)) continue;
                _mpPath.Clear(); _mpPath.Add(ca); _mpPath.Add(pa);
                a.GoAway(_mpPath, pb, CharacterKit.Handshake, ShakeSeconds, t.centre);
                _mpPath.Clear(); _mpPath.Add(cb); _mpPath.Add(pb);
                b.GoAway(_mpPath, pa, CharacterKit.Handshake, ShakeSeconds, t.centre);
                return true;
            }
            return false;
        }

        /// <summary>After the match: both stand at their end, listening, until REMATCH or STOP.</summary>
        void RestAfterMatch()
        {
            if (_mpMatch == null || !_mpMatch.Over) return;
            _mpManager?.Gesture(CharacterKit.Listen, 600f);
            MpOther?.Gesture(CharacterKit.Listen, 600f);
        }

        /// <summary>Stops the handshake (a new match, or you stop playing); figures walk home from where they are.</summary>
        void ResetAwayMoments()
        {
            _mpShakePending = _mpShaking = false;
            _mpManager?.CancelAway();
            MpOther?.CancelAway();
        }

        static bool Walkable(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 0.3f, NavMesh.AllAreas)
            && (new Vector2(hit.position.x - p.x, hit.position.z - p.z)).sqrMagnitude < 0.04f;
    }
}
