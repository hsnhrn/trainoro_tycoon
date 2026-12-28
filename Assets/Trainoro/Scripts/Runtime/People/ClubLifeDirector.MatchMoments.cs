using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// TECH-013b: the match moments that take the players away from their spot (ANIM-008):
    /// - after a point, a ball lying on the floor beyond an end of the table is picked up by the player at that end; if the
    ///   other player serves next, it is thrown over to them;
    /// - every 6 points, and at the end of a game, both players go to the towel box beside their end and wipe off;
    /// - after the match (and the celebration), both walk to the side of the table by the net and shake hands.
    /// Your own figure is walked too; the next serve (and REMATCH) waits until both are back.
    /// </summary>
    public partial class ClubLifeDirector
    {
        bool _mpPickPending, _mpTowelPending, _mpShakePending, _mpShaking;
        /// <summary>Match polish: change ends after this point (after each game, and at 5 in the deciding game).</summary>
        bool _mpEndsPending, _mpDeciderSwapped, _mpChangingEnds;
        Person _mpPicker;
        float _mpThrowFrom = -1f;
        Vector3 _mpThrowStart;
        Person _mpThrowTo;
        readonly List<Vector3> _mpPath = new List<Vector3>(3);

        /// <summary>A towel box beside one end of your table, its folded towel, and the towel in the player's hand.</summary>
        class TowelSpot { public GameObject box, folded, held; public Person who; public Vector3 stand, facing; }
        TowelSpot _mpTowelA, _mpTowelB;
        Material _towelMat, _towelBoxMat;
        GameObject _towelPrefab, _towelBoxPrefab;

        const float ThrowSeconds = 0.6f, PickGrab = 0.85f, TowelTake = 0.6f, TowelPut = 2.4f;
        const float TowelWipeSeconds = 3.0f, PickSeconds = 2.0f, ShakeSeconds = 1.8f;

        Person MpOther => _mpPair == null ? null : _mpIsA ? _mpPair.b : _mpPair.a;
        bool MpAway => (_mpManager != null && _mpManager.IsAway) || (MpOther != null && MpOther.IsAway);

        /// <summary>Someone is fetching the ball, at the towel, shaking hands, or the ball is in the air to the server.</summary>
        bool MomentsBusy => _mpPickPending || _mpTowelPending || _mpEndsPending || _mpShakePending || _mpThrowFrom > 0f || MpAway;

        /// <summary>Called with each point (after <see cref="MatchPoint"/>): what happens before the next serve.</summary>
        void QueueMoments(bool towel, bool matchOver, bool changeEnds = false)
        {
            // PLAY-001: nobody fetches the ball between points (a short game).
            if (towel && _mpMatch != null) _mpTowelPending = true;
            if (changeEnds && _mpMatch != null && !matchOver) _mpEndsPending = true;
            if (matchOver) _mpShakePending = true;
        }

        /// <summary>The rule: ends change after each game, and in the deciding game when someone first reaches 5.</summary>
        bool EndsChangeNow(TableMatch.Result r)
        {
            var m = _mpMatch;
            if (m == null || m.Over) return false;
            if (r == TableMatch.Result.GameWon || r == TableMatch.Result.GameLost) return true;
            if (r == TableMatch.Result.Point && m.Deciding && !_mpDeciderSwapped && Mathf.Max(m.You, m.Them) == 5)
            { _mpDeciderSwapped = true; return true; }
            return false;
        }

        void UpdateMoments(TableSlot t)
        {
            CarryProps(t);
            if (_mpReactAt > 0f || Time.time < _mpCalmUntil || MpAway || _mpThrowFrom > 0f) return;
            if (_mpShaking) { _mpShaking = false; RestAfterMatch(); }
            if (_mpChangingEnds) // both are at their new end: the camera looks down the table again
            {
                _mpChangingEnds = false;
                var walk = WalkModeController.Instance;
                if (walk != null) walk.TurnCameraTowards(t.centre);
                _mpManager?.BeginReady(); MpOther?.BeginReady();
            }
            if (_mpPicker != null) { var p = _mpPicker; _mpPicker = null; ThrowToServer(t, p); if (_mpThrowFrom > 0f) return; }
            if (t.phase != RallyPhase.None && !_mpShakePending) return; // the missed ball is still rolling
            if (_mpPickPending) { _mpPickPending = false; if (StartPickup(t)) return; }
            if (_mpTowelPending) { _mpTowelPending = false; if (StartTowel(t)) return; }
            if (_mpEndsPending) { _mpEndsPending = false; if (StartChangeEnds(t)) return; }
            if (_mpShakePending) { _mpShakePending = false; StartHandshake(t); }
        }

        // ---------------------------------------------------------------- Picking the ball up

        bool StartPickup(TableSlot t)
        {
            if (t.ball == null) return false;
            var ball = t.ball.transform.position;
            if (ball.y > t.spotA.y + 0.25f) return false; // not lying on the floor
            var axis = t.spotA - t.centre; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) return false;
            axis.Normalize();
            var rel = ball - t.centre; rel.y = 0f;
            float u = Vector3.Dot(rel, axis);
            if (Mathf.Abs(u) < 1.45f) return false; // under or beside the table: left where it is
            var who = u > 0f ? _mpPair.a : _mpPair.b;
            if (who == null || !who.CanPlay(CharacterKit.PickUpBall)) return false;
            var from = who.transform.position;
            var to = ball - from; to.y = 0f;
            if (to.magnitude > 4f) return false;
            var f = to.sqrMagnitude > 0.01f ? to.normalized : (u > 0f ? axis : -axis);
            var r = Vector3.Cross(Vector3.up, f);
            var stand = ball + r * 0.10f - f * 0.45f; // the clip's hand meets the floor here (player space -0.10, 0, 0.45)
            stand.y = from.y;
            if (!Walkable(stand)) return false;
            // KI-117: walk round separators and furniture (the walking map), never through them; a ball nobody can reach
            // stays where it is (the server takes another).
            if (!PathTo(from, stand, _mpPath)) return false;
            who.GoAway(_mpPath, stand + f, CharacterKit.PickUpBall, PickSeconds, t.centre);
            _mpPicker = who;
            return true;
        }

        /// <summary>The picker throws the ball over to the server in a soft arc (nothing to do when they serve next).</summary>
        void ThrowToServer(TableSlot t, Person picker)
        {
            var server = t.aServed ? _mpPair.a : _mpPair.b;
            if (server == null || server == picker || t.ball == null) return;
            _mpThrowFrom = Time.time;
            _mpThrowStart = t.ball.transform.position;
            _mpThrowTo = server;
        }

        // ---------------------------------------------------------------- Towel break

        bool StartTowel(TableSlot t)
        {
            if (!EnsureTowels(t)) return false;
            bool any = false;
            foreach (var s in new[] { _mpTowelA, _mpTowelB })
            {
                if (s == null || s.who == null || !s.who.CanPlay(CharacterKit.TowelWipe)) continue;
                _mpPath.Clear(); _mpPath.Add(s.stand);
                s.who.GoAway(_mpPath, s.stand + s.facing, CharacterKit.TowelWipe, TowelWipeSeconds, t.centre);
                any = true;
            }
            return any;
        }

        /// <summary>Puts a towel box beside each end of your table, on the side with room (made once per game with you).</summary>
        bool EnsureTowels(TableSlot t)
        {
            if (_mpTowelA != null || _mpTowelB != null)
            {
                if (_mpTowelA != null) _mpTowelA.who = _mpPair.a;
                if (_mpTowelB != null) _mpTowelB.who = _mpPair.b;
                return true;
            }
            if (_towelPrefab == null) _towelPrefab = Resources.Load<GameObject>("Equipment/Towel");
            if (_towelBoxPrefab == null) _towelBoxPrefab = Resources.Load<GameObject>("Equipment/TowelBox");
            if (_towelPrefab == null || _towelBoxPrefab == null) return false;
            _mpTowelA = MakeTowelSpot(t, t.spotA, _mpPair.a);
            _mpTowelB = MakeTowelSpot(t, t.spotB, _mpPair.b);
            return _mpTowelA != null || _mpTowelB != null;
        }

        TowelSpot MakeTowelSpot(TableSlot t, Vector3 spot, Person who)
        {
            var f = t.centre - spot; f.y = 0f;
            if (f.sqrMagnitude < 0.01f) return null;
            f.Normalize();
            var r = Vector3.Cross(Vector3.up, f);
            // The box goes to the player's left (as in the clip: box top at player space (-0.40, 0.75, 0.15)), beside the
            // end of the table; if that side has no room, to the right, and the player wipes facing away from the table.
            for (int side = 0; side < 2; side++)
            {
                var face = side == 0 ? f : -f;
                var right = Vector3.Cross(Vector3.up, face);
                var box = spot + (side == 0 ? -r : r) * 1.30f - f * 0.30f;
                box.y = spot.y;
                var stand = box + right * 0.40f - face * 0.15f;
                stand.y = spot.y;
                if (!Walkable(box) || !Walkable(stand)) continue;
                if (_towelMat == null) _towelMat = LitMaterial(new Color(0.93f, 0.93f, 0.9f), "Towel");
                if (_towelBoxMat == null) _towelBoxMat = LitMaterial(new Color(0.16f, 0.19f, 0.24f), "TowelBox");
                var s = new TowelSpot { who = who, stand = stand, facing = face };
                s.box = new GameObject("TowelBox"); // a holder: the model keeps its own upright rotation
                s.box.transform.SetParent(_peopleRoot, false);
                s.box.transform.SetPositionAndRotation(box, Quaternion.LookRotation(f, Vector3.up));
                Instantiate(_towelBoxPrefab, s.box.transform, false);
                Paint(s.box, _towelBoxMat);
                s.folded = TowelPart(_towelPrefab, "Towel_Folded");
                s.folded.transform.SetPositionAndRotation(box + Vector3.up * 0.77f, Quaternion.LookRotation(f, Vector3.up));
                s.held = TowelPart(_towelPrefab, "Towel_Held");
                s.held.SetActive(false);
                return s;
            }
            return null;
        }

        GameObject TowelPart(GameObject prefab, string part)
        {
            var go = Instantiate(prefab, _peopleRoot, false);
            go.name = part;
            foreach (Transform c in go.transform) c.gameObject.SetActive(c.name.StartsWith(part));
            Paint(go, _towelMat);
            return go;
        }

        static void Paint(GameObject go, Material m)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Material LitMaterial(Color c, string name)
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return null;
            var m = new Material(lit) { name = name, color = c };
            m.SetFloat("_Smoothness", 0.1f);
            return m;
        }

        void ClearTowels()
        {
            foreach (var s in new[] { _mpTowelA, _mpTowelB })
            {
                if (s == null) continue;
                if (s.box != null) Destroy(s.box);
                if (s.folded != null) Destroy(s.folded);
                if (s.held != null) Destroy(s.held);
            }
            _mpTowelA = _mpTowelB = null;
        }

        // ---------------------------------------------------------------- Changing ends

        /// <summary>Both walk round the table (each on its own side if there is room) to the other end; the sides swap at once,
        /// so the serve and the next point wait until both are there.</summary>
        bool StartChangeEnds(TableSlot t)
        {
            var a = _mpPair.a; var b = _mpPair.b;
            if (a == null || b == null) return false;
            var axis = t.spotA - t.centre; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) return false;
            axis.Normalize();
            var side = Vector3.Cross(Vector3.up, axis);
            var pa = t.spotA; var pb = t.spotB;
            // Way points: out to the corner, along the side, to the other end. A on one side, B on the other; if only one
            // side has room, both use it, B a little further out so they pass.
            bool Route(Vector3 from, Vector3 to, Vector3 outDir, float off, List<Vector3> path)
            {
                path.Clear();
                var c1 = from + outDir * off; var c2 = to + outDir * off;
                c1.y = c2.y = from.y;
                if (!Walkable(c1) || !Walkable(c2) || !Walkable(to)) return false;
                path.Add(c1); path.Add(c2); path.Add(to);
                return true;
            }
            var pathA = new List<Vector3>(3); var pathB = new List<Vector3>(3);
            bool ok = Route(pa, pb, side, 1.3f, pathA) && Route(pb, pa, -side, 1.3f, pathB)
                || Route(pa, pb, -side, 1.3f, pathA) && Route(pb, pa, side, 1.3f, pathB)
                || Route(pa, pb, side, 1.3f, pathA) && Route(pb, pa, side, 1.9f, pathB)
                || Route(pa, pb, -side, 1.3f, pathA) && Route(pb, pa, -side, 1.9f, pathB);
            if (!ok) return false; // no room round the table: they stay at their ends
            a.GoAway(pathA, t.centre, 0, 0f, t.centre, oneWay: true);
            b.GoAway(pathB, t.centre, 0, 0f, t.centre, oneWay: true);
            // The sides swap now: you play from the other end.
            _mpPair.a = b; _mpPair.b = a;
            _mpIsA = !_mpIsA;
            if (t.planner != null) { var pA = t.planner.A; t.planner.A = t.planner.B; t.planner.B = pA; }
            t.plannedA = _mpPair.a; t.plannedB = _mpPair.b;
            t.aServed = _mpMatch.YouServe == _mpIsA;
            Banner("Change ends", true, 2.5f);
            _mpChangingEnds = true;
            var w = WalkModeController.Instance; // the camera starts turning as you walk round
            if (w != null) w.TurnCameraAlong(t.centre - (_mpIsA ? t.spotA : t.spotB)); // from your new end down the table
            return true;
        }

        // ---------------------------------------------------------------- Handshake

        void StartHandshake(TableSlot t)
        {
            var a = _mpPair.a; var b = _mpPair.b;
            if (a == null || b == null || !a.CanPlay(CharacterKit.Handshake) || !b.CanPlay(CharacterKit.Handshake)) { RestAfterMatch(); return; }
            var axis = t.spotA - t.centre; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) { RestAfterMatch(); return; }
            axis.Normalize();
            var side = Vector3.Cross(Vector3.up, axis);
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
                _mpShaking = true;
                return;
            }
            RestAfterMatch(); // no room beside the table
        }

        /// <summary>After the match: both stand at their end, listening, until REMATCH or STOP.</summary>
        void RestAfterMatch()
        {
            if (_mpMatch == null || !_mpMatch.Over) return;
            _mpManager?.Gesture(CharacterKit.Listen, 600f);
            MpOther?.Gesture(CharacterKit.Listen, 600f);
        }

        // ---------------------------------------------------------------- Props

        /// <summary>The ball in the picker's hand or in the air to the server; the towels in the hand during a wipe.</summary>
        void CarryProps(TableSlot t)
        {
            if (t.ball != null)
            {
                if (_mpPicker != null && _mpPicker.AwayClipTime >= PickGrab) t.ball.transform.position = _mpPicker.LeftFist;
                else if (_mpPicker != null && !_mpPicker.IsAway) t.ball.transform.position = _mpPicker.LeftFist;
                if (_mpThrowFrom > 0f && _mpThrowTo != null)
                {
                    float k = Mathf.Clamp01((Time.time - _mpThrowFrom) / ThrowSeconds);
                    var end = _mpThrowTo.LeftFist;
                    var pos = Vector3.Lerp(_mpThrowStart, end, k);
                    pos.y += Mathf.Sin(k * Mathf.PI) * 0.6f;
                    t.ball.transform.position = pos;
                    if (k >= 1f) { _mpThrowFrom = -1f; _mpThrowTo = null; }
                }
            }
            foreach (var s in new[] { _mpTowelA, _mpTowelB })
            {
                if (s == null || s.held == null) continue;
                // Only in the towel wipe (the ball pick-up runs the same away clock: the towel showed then too, phone test).
                float c = s.who != null && s.who.AwayState == CharacterKit.TowelWipe ? s.who.AwayClipTime : -1f;
                bool inHand = c >= TowelTake && c < TowelPut;
                if (s.held.activeSelf != inHand) s.held.SetActive(inHand);
                if (s.folded != null && s.folded.activeSelf == inHand) s.folded.SetActive(!inHand);
                if (inHand) s.held.transform.SetPositionAndRotation(s.who.LeftFist, Quaternion.LookRotation(s.who.transform.forward, Vector3.up));
            }
        }

        /// <summary>Stops every moment (a new match, or you stop playing); figures walk home from where they are.</summary>
        void ResetAwayMoments(bool removeTowels)
        {
            _mpPickPending = _mpTowelPending = _mpShakePending = _mpShaking = _mpEndsPending = false;
            _mpDeciderSwapped = false; _mpChangingEnds = false;
            _mpPicker = null; _mpThrowFrom = -1f; _mpThrowTo = null;
            _mpManager?.CancelAway();
            MpOther?.CancelAway();
            foreach (var s in new[] { _mpTowelA, _mpTowelB })
            {
                if (s == null) continue;
                if (s.held != null) s.held.SetActive(false);
                if (s.folded != null) s.folded.SetActive(true);
            }
            if (removeTowels) ClearTowels();
        }

        static NavMeshPath _pickPath; // made on first use (Unity refuses it in a field initializer)

        /// <summary>KI-117: the corners of a complete NavMesh path (start excluded), no longer than 2.5× the straight line.</summary>
        static bool PathTo(Vector3 from, Vector3 to, List<Vector3> corners)
        {
            corners.Clear();
            if (!NavMesh.SamplePosition(from, out var start, 0.6f, NavMesh.AllAreas)) return false;
            if (_pickPath == null) _pickPath = new NavMeshPath();
            if (!NavMesh.CalculatePath(start.position, to, NavMesh.AllAreas, _pickPath) || _pickPath.status != NavMeshPathStatus.PathComplete) return false;
            var c = _pickPath.corners;
            float length = 0f;
            for (int i = 1; i < c.Length; i++) length += Vector3.Distance(c[i - 1], c[i]);
            if (length > 2.5f * Vector3.Distance(start.position, to) + 0.5f) return false; // a long way round: leave it
            for (int i = 1; i < c.Length; i++) { var q = c[i]; q.y = from.y; corners.Add(q); }
            if (corners.Count == 0) corners.Add(to);
            return true;
        }

        static bool Walkable(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 0.3f, NavMesh.AllAreas)
            && (new Vector2(hit.position.x - p.x, hit.position.z - p.z)).sqrMagnitude < 0.04f;
    }
}
