using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// UI-021: somebody in a club picture. Some poses are a gesture from the game, played again and again a little later than the
    /// others; the others stand still and have their arms placed here (two-bone reach), so the hands meet the cup or the key on every body.
    /// </summary>
    public sealed class PictureFigure : MonoBehaviour
    {
        Animator _anim;
        Person.Grip _grip;
        Transform _pivot, _thing;
        Transform _headBone;
        Quaternion _ahead; // the head bone when the figure looks straight on
        Vector3 _head;
        readonly Arm[] _arms = new Arm[2]; // right, left
        PicturePose _pose;
        int _state;
        float _seconds, _next, _shift;

        /// <summary>Poses with the bat in the right hand.</summary>
        internal static bool HoldsBat(PicturePose p) => p <= PicturePose.Down || p == PicturePose.ShowBat;

        internal void Init(Animator anim, GameObject batModel)
        {
            _anim = anim;
            if (!anim.isHuman) return;
            _headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            if (_headBone != null) _ahead = Quaternion.Inverse(transform.rotation) * _headBone.rotation;
            _arms[0] = Arm.Make(anim, true); _arms[1] = Arm.Make(anim, false);
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null || batModel == null) return;
            _pivot = new GameObject("BatPivot").transform;
            _pivot.SetParent(hand, false);
            _grip = Person.Grip.Make(anim, hand, _pivot);
            var bat = Instantiate(batModel, _pivot, false);
            foreach (var r in bat.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static (int state, float seconds, float best) Clip(PicturePose p) => p switch
        {
            PicturePose.Celebrate => (CharacterKit.WinCelebrate, CharacterKit.MatchEndSeconds, 0.5f),
            PicturePose.Pump => (CharacterKit.FistPump, CharacterKit.FistPumpSeconds, 0.45f),
            PicturePose.Loss => (CharacterKit.LossStand, CharacterKit.MatchEndSeconds, 0.6f),
            PicturePose.Down => (CharacterKit.Frustrated, CharacterKit.FrustratedSeconds, 0.5f),
            _ => (CharacterKit.Listen, CharacterKit.ListenSeconds, 0.3f), // stands at ease
        };

        /// <summary>Starts in the middle of the gesture, so the first picture already shows it. <paramref name="thing"/>: the cup or key
        /// that goes with the hands.</summary>
        internal void Play(PicturePose pose, float shift, Transform thing = null)
        {
            _pose = pose; _shift = shift; _thing = thing;
            float best; (_state, _seconds, best) = Clip(pose);
            if (!_anim.HasState(0, _state)) { _state = CharacterKit.Ready; _seconds = 60f; }
            float at = Mathf.Repeat(best + shift, 0.9f);
            _anim.Play(_state, 0, at);
            _anim.Update(0f);
            _head = _headBone != null ? transform.InverseTransformPoint(_headBone.position) : new Vector3(0f, 1.55f, 0f);
            _next = _seconds > 0f ? Time.unscaledTime + _seconds * (1f - at) + 0.1f : float.MaxValue;
            Hands();
        }

        void LateUpdate()
        {
            if (Time.unscaledTime >= _next)
            {
                _anim.CrossFadeInFixedTime(_state, 0.25f, 0, 0f);
                _next = Time.unscaledTime + _seconds + 0.1f;
            }
            Hands();
        }

        // ---------------------------------------------------------------- Arms

        /// <summary>From the person's left, back and up (as the drawn pictures were posed) to the figure's own axes.</summary>
        static Vector3 V(float left, float back, float up) => new Vector3(-left, up, -back);

        static readonly Vector3 Fist = new Vector3(84f, 98f, 70f), Open = new Vector3(5f, 6f, 5f), Loose = new Vector3(30f, 36f, 22f);

        /// <summary>How high the head is.</summary>
        internal float HeadY => _head.y;

        void Hands()
        {
            if (_pose >= PicturePose.Stand && _pose != PicturePose.Loss && _pose != PicturePose.Down && _headBone != null)
            {
                // To the viewer (4.7 m in front of the stage); turned far away: straight on.
                float turn = Mathf.DeltaAngle(0f, transform.localEulerAngles.y);
                Vector3 to = Mathf.Abs(turn) < 32f ? transform.parent.TransformPoint(new Vector3(0f, _head.y, 4.7f)) - _headBone.position : transform.forward;
                to.y = -0.02f + 0.02f * Mathf.Sin((Time.unscaledTime + _shift * 7f) * 1.3f);
                _headBone.rotation = Quaternion.LookRotation(to) * _ahead;
            }
            if (_pose >= PicturePose.Cup && _arms[0] != null && _arms[1] != null) Place();
            _grip?.Apply();
        }

        void Place()
        {
            float beat = Mathf.Sin((Time.unscaledTime + _shift * 7f) * 5f), slow = Mathf.Sin((Time.unscaledTime + _shift * 7f) * 1.7f);
            switch (_pose)
            {
                case PicturePose.Cup:
                {
                    float lift = 0.27f + 0.012f * beat;
                    Vector3 r = Reach(0, V(-0.115f, -0.07f, lift), V(-1f, 0.1f, -0.2f), V(0.25f, -0.1f, 1f), V(1f, 0f, 0.1f), Loose);
                    Vector3 l = Reach(1, V(0.115f, -0.07f, lift), V(1f, 0.1f, -0.2f), V(-0.25f, -0.1f, 1f), V(-1f, 0f, 0.1f), Loose);
                    if (_thing != null) _thing.SetPositionAndRotation((r + l) * 0.5f + transform.TransformVector(V(0f, -0.03f, 0.03f)), transform.rotation * Quaternion.Euler(4f, 0f, 0f));
                    break;
                }
                case PicturePose.Key:
                {
                    Reach(0, V(-0.27f, -0.20f, 0.02f + 0.01f * slow), V(-1f, 0.1f, -0.8f), V(0.25f, -1f, 0.2f), V(1f, 0.25f, 0f), new Vector3(70f, 85f, 50f));
                    if (_thing != null) _thing.SetPositionAndRotation(_arms[0].Knuckles + transform.TransformVector(V(0.012f, 0f, -0.17f)), transform.rotation * Quaternion.Euler(0f, 0f, -6f));
                    break;
                }
                case PicturePose.Party: Up(0, beat); Up(1, beat); break;
                case PicturePose.Cheer: Up(transform.localPosition.x > 0f ? 1 : 0, beat); break; // the arm on the outside
                case PicturePose.Hips: Hip(0); Hip(1); break;
                case PicturePose.Cross:
                    Reach(0, V(0.075f, -0.20f, -0.36f), V(-1f, -0.1f, -0.9f), V(1f, 0.30f, 0.20f), V(0f, 1f, 0.1f), Loose);
                    Reach(1, V(-0.075f, -0.24f, -0.39f), V(1f, -0.1f, -0.9f), V(-1f, 0.35f, 0.25f), V(0f, 1f, 0.1f), Loose);
                    break;
                case PicturePose.Wrist:
                {
                    Vector3 l = Reach(1, V(0.03f, -0.32f, -0.33f), V(1f, 0.1f, -0.8f), V(-0.55f, -0.25f, 0.85f), V(0f, 0.9f, 0.2f), new Vector3(26f, 30f, 18f));
                    Vector3 along = transform.InverseTransformDirection((l - _arms[1].Elbow).normalized);
                    Reach(0, transform.InverseTransformPoint(l) - _head - along * 0.16f + V(-0.075f, -0.03f, -0.02f), V(-1f, 0.1f, -0.8f), V(1f, -0.2f, 0.1f), V(0.1f, 0.9f, 0.3f), new Vector3(34f, 40f, 24f));
                    break;
                }
                case PicturePose.Wave: Reach(0, V(-0.25f + 0.02f * beat, -0.12f, 0.16f), V(-1f, 0.1f, -0.6f), V(-0.10f - 0.22f * beat, 0f, 1f), V(0f, -1f, 0f), Open); break;
                case PicturePose.ShowBat:
                    if (_pivot != null)
                    {
                        // The red side to the viewer, the blade beside the head.
                        var want = transform.rotation * Quaternion.LookRotation(V(0.14f, -1f, -0.05f), V(-0.30f, 0f, 0.95f));
                        _arms[0].Reach(transform.TransformPoint(_head + V(-0.27f, -0.16f, 0.03f + 0.008f * slow)), transform.TransformDirection(V(-1f, 0.1f, -0.5f)), want * Quaternion.Inverse(_pivot.localRotation), transform);
                    }
                    Hip(1);
                    break;
            }
        }

        void Up(int arm, float beat)
        {
            float s = arm == 0 ? -1f : 1f;
            Reach(arm, V(s * 0.27f, -0.08f, 0.33f + 0.02f * beat), V(s, 0.1f, -0.4f), V(0f, 0f, 1f), V(0f, -1f, 0f), Fist);
        }

        void Hip(int arm)
        {
            float s = arm == 0 ? -1f : 1f;
            Reach(arm, V(s * 0.215f, -0.03f, -0.53f), V(s, 0.45f, 0f), V(-s * 0.55f, -0.55f, -0.6f), V(-s, 0.5f, 0f), new Vector3(22f, 28f, 16f));
        }

        /// <summary>The wrist to a place seen from the head; returns where it got to (world).</summary>
        Vector3 Reach(int arm, Vector3 fromHead, Vector3 elbow, Vector3 fingers, Vector3 palm, Vector3 curl)
        {
            var a = _arms[arm];
            a.Curl(curl);
            return a.Reach(transform.TransformPoint(_head + fromHead), transform.TransformDirection(elbow), a.Hand(transform.TransformDirection(fingers), transform.TransformDirection(palm)), transform);
        }

        /// <summary>Along the left forearm, for the bandage.</summary>
        internal Transform LeftForearm => _arms[1]?.Lower;

        sealed class Arm
        {
            Transform _shoulder, _upper, _hand, _knuckle;
            internal Transform Lower { get; private set; }
            bool _right;
            Quaternion _frame;       // fingers up, palm forward → the hand bone
            Transform[] _bones;
            int[] _joint;            // 0–2: along a finger; 3–5: along the thumb
            Quaternion[] _flat;
            Vector3[] _axis;         // in the bone's own axes
            internal Vector3 Elbow => Lower.position;
            internal Vector3 Knuckles => (_knuckle.position + _knuckle.GetChild(0).position) * 0.5f;

            public static Arm Make(Animator anim, bool right)
            {
                Transform B(HumanBodyBones r, HumanBodyBones l) => anim.GetBoneTransform(right ? r : l);
                var a = new Arm
                {
                    _right = right,
                    _shoulder = B(HumanBodyBones.RightShoulder, HumanBodyBones.LeftShoulder),
                    _upper = B(HumanBodyBones.RightUpperArm, HumanBodyBones.LeftUpperArm),
                    Lower = B(HumanBodyBones.RightLowerArm, HumanBodyBones.LeftLowerArm),
                    _hand = B(HumanBodyBones.RightHand, HumanBodyBones.LeftHand),
                    _knuckle = B(HumanBodyBones.RightMiddleProximal, HumanBodyBones.LeftMiddleProximal),
                };
                var index = B(HumanBodyBones.RightIndexProximal, HumanBodyBones.LeftIndexProximal);
                var little = B(HumanBodyBones.RightLittleProximal, HumanBodyBones.LeftLittleProximal);
                var thumb = B(HumanBodyBones.RightThumbProximal, HumanBodyBones.LeftThumbProximal);
                var thumbTip = B(HumanBodyBones.RightThumbDistal, HumanBodyBones.LeftThumbDistal);
                if (a._upper == null || a.Lower == null || a._hand == null || a._knuckle == null || a._knuckle.childCount == 0 || index == null || little == null || thumb == null || thumbTip == null) return null;
                Vector3 L(Transform t) => a._hand.InverseTransformPoint(t.position);
                Vector3 fingers = L(a._knuckle).normalized;
                Vector3 across = Vector3.ProjectOnPlane(L(index) - L(little), fingers).normalized;
                Vector3 palm = Vector3.Cross(fingers, across).normalized;
                if (Vector3.Dot(palm, L(thumbTip)) < 0f) palm = -palm;
                a._frame = Quaternion.Inverse(Quaternion.LookRotation(palm, fingers));

                var bones = new System.Collections.Generic.List<Transform>(); var joint = new System.Collections.Generic.List<int>(); var axis = new System.Collections.Generic.List<Vector3>();
                Vector3 close = a._hand.TransformDirection(Vector3.Cross(fingers, palm)); // turns the fingers towards the palm
                void Chain(Transform first, int from, Vector3 about)
                {
                    var b = first;
                    for (int k = 0; k < 3 && b != null; k++) { bones.Add(b); joint.Add(from + k); axis.Add(b.InverseTransformDirection(about)); b = b.childCount > 0 ? b.GetChild(0) : null; }
                }
                var ring = B(HumanBodyBones.RightRingProximal, HumanBodyBones.LeftRingProximal);
                var four = new[] { index, a._knuckle, ring, little }; var was = new Quaternion[4];
                for (int j = 0; j < 4; j++) // the fingers side by side (built spread), so that a fist closes
                {
                    var b = four[j];
                    if (b == null || b.childCount == 0) continue;
                    was[j] = b.localRotation;
                    b.rotation = Quaternion.FromToRotation(b.GetChild(0).position - b.position, a._hand.TransformDirection(fingers + across * ((1.5f - j) * 0.03f))) * b.rotation;
                    Chain(b, 0, close);
                }
                Vector3 thumbWay = (thumbTip.position - thumb.position).normalized;
                Chain(thumb, 3, Vector3.Cross(thumbWay, a._hand.TransformDirection((palm * 0.55f - across).normalized)).normalized);
                a._bones = bones.ToArray(); a._joint = joint.ToArray(); a._axis = axis.ToArray();
                a._flat = System.Array.ConvertAll(a._bones, b => b.localRotation);
                for (int j = 0; j < 4; j++) if (four[j] != null && four[j].childCount > 0) four[j].localRotation = was[j]; // the grip starts from the built hand
                return a;
            }

            internal Quaternion Hand(Vector3 fingers, Vector3 palm) => Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers), fingers) * _frame;

            /// <summary>Fingers bent by these angles from the knuckle to the tip; a fist also closes the thumb.</summary>
            internal void Curl(Vector3 deg)
            {
                float fist = Mathf.Clamp01(deg.x / 84f);
                for (int k = 0; k < _bones.Length; k++)
                {
                    float d = _joint[k] < 3 ? deg[_joint[k]] : (_joint[k] == 3 ? 18f : 34f) * fist;
                    _bones[k].localRotation = _flat[k] * Quaternion.AngleAxis(d, _axis[k]);
                }
            }

            internal Vector3 Reach(Vector3 wrist, Vector3 pole, Quaternion hand, Transform body)
            {
                float up = (wrist - _upper.position).normalized.y; // a raised arm lifts the shoulder
                if (_shoulder != null && up > 0.2f) _shoulder.rotation = Quaternion.AngleAxis((_right ? 24f : -24f) * up, body.forward) * _shoulder.rotation;
                Vector3 s = _upper.position, n = wrist - s;
                float a = (Lower.position - s).magnitude, b = (_hand.position - Lower.position).magnitude, d = Mathf.Min(n.magnitude, (a + b) * 0.985f);
                n.Normalize();
                wrist = s + n * d;
                float q = (a * a - b * b + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, a * a - q * q));
                Vector3 elbow = s + n * q + Vector3.ProjectOnPlane(pole, n).normalized * h;
                _upper.rotation = Quaternion.FromToRotation(Lower.position - s, elbow - s) * _upper.rotation;
                Lower.rotation = Quaternion.FromToRotation(_hand.position - Lower.position, wrist - Lower.position) * Lower.rotation;
                _hand.rotation = hand;
                return _hand.position;
            }
        }
    }
}
