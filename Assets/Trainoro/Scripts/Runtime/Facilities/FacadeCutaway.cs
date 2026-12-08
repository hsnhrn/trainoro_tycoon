using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// SITE-001 rules for the sports-centre façade (plain logic, tested). A wing is <b>open</b> while the camera's focus is
    /// inside it: its roof hides and every outer wall that faces the camera drops to a low stub, so the player looks in;
    /// the far walls show only the cap between the inner wall and the façade. A <b>closed</b> wing shows one combined mesh
    /// of its full walls (with parapets) and its roof (fewer draw calls than one renderer per wall).
    /// </summary>
    public static class FacadeCutawayModel
    {
        /// <summary>The outer face of a wall points towards the camera.</summary>
        public static bool Faces(Vector3 normal, Vector3 centre, Vector3 camera) => Vector3.Dot(normal, camera - centre) > 0f;

        /// <summary>The focus (hall-local) is inside the wing's area (x, z).</summary>
        public static bool Open(Rect area, Vector3 focus) => area.Contains(new Vector2(focus.x, focus.z));

        /// <summary>
        /// Which per-wall part shows. Closed wing: neither (the wing's combined full walls show instead). Open wing: the
        /// stub on a near wall (the camera sees its outer face), the wall-top cap on a far wall (its inner face is the hall's
        /// own wall). A near wall's cap would float at full height over the cut wall, so it never shows.
        /// </summary>
        public static void PanelState(bool faces, bool open, out bool stub, out bool cap)
        {
            stub = open && faces;
            cap = open && !faces;
        }
    }

    /// <summary>
    /// SITE-001: switches the façade walls, stubs and roofs of each wing from the camera position and the orbit focus.
    /// Built by the Surroundings builder; checks only when the camera or the focus moved (no allocations).
    /// </summary>
    public class FacadeCutaway : MonoBehaviour
    {
        [System.Serializable]
        public class Panel
        {
            public Renderer stub, cap;
            public Vector3 normal, centre; // local to this transform
        }

        [System.Serializable]
        public class Wing
        {
            public string name;
            public Rect openArea;               // local x / z
            public List<Renderer> roofs = new List<Renderer>();
            [Tooltip("The wing's full walls (with parapets) combined: shown while the wing is closed.")]
            public List<Renderer> closedWalls = new List<Renderer>();
            [Tooltip("Renderers inside the wing, drawn only while it is open (hidden under the roof otherwise).")]
            public List<Renderer> interior = new List<Renderer>();
            public List<Panel> panels = new List<Panel>();
            [System.NonSerialized] public bool isOpen, known;
            // ROOM-001: parts built at runtime (the rooms beside the hall), replaced on every rebuild.
            [System.NonSerialized] public List<Panel> runtimePanels;
            [System.NonSerialized] public List<Renderer> runtimeClosed, runtimeRoofs;
            [System.NonSerialized] public Rect? runtimeArea;
        }

        public List<Wing> wings = new List<Wing>();

        Camera _cam;
        OrbitCameraController _orbit;
        Vector3 _lastCam = new Vector3(float.NaN, 0, 0), _lastFocus;

        /// <summary>Whether a wing (by name) is open right now (people inside are only worth showing then).</summary>
        public bool IsOpen(string wing)
        {
            foreach (var w in wings) if (w.name == wing) return w.isOpen;
            return false;
        }

        /// <summary>
        /// ROOM-001: replaces a wing's runtime parts (room outer walls, roofs) and widens where it opens by
        /// <paramref name="extraOpenArea"/> (local x / z). Applied at once.
        /// </summary>
        public void SetRuntimeParts(string wing, List<Panel> panels, List<Renderer> closed, List<Renderer> roofs, Rect? extraOpenArea)
        {
            foreach (var w in wings)
            {
                if (w.name != wing) continue;
                w.runtimePanels = panels;
                w.runtimeClosed = closed;
                w.runtimeRoofs = roofs;
                w.runtimeArea = extraOpenArea;
            }
            _lastCam = new Vector3(float.NaN, 0f, 0f); // re-apply next frame
            if (_cam != null) LateUpdate();
        }

        void LateUpdate()
        {
            if (_cam == null)
            {
                _cam = Camera.main;
                if (_cam == null) return;
                _orbit = _cam.GetComponent<OrbitCameraController>();
            }
            var cam = transform.InverseTransformPoint(_cam.transform.position);
            var focus = transform.InverseTransformPoint(_orbit != null ? _orbit.focusPoint : _cam.transform.position + _cam.transform.forward * 15f);
            if ((cam - _lastCam).sqrMagnitude < 0.0025f && (focus - _lastFocus).sqrMagnitude < 0.0025f) return;
            _lastCam = cam;
            _lastFocus = focus;
            Apply(cam, focus);
        }

        /// <summary>Applies the rules for a camera and focus position (local). Public for checks.</summary>
        public void Apply(Vector3 cam, Vector3 focus)
        {
            foreach (var w in wings)
            {
                bool open = FacadeCutawayModel.Open(w.openArea, focus) || (w.runtimeArea.HasValue && FacadeCutawayModel.Open(w.runtimeArea.Value, focus));
                w.isOpen = open;
                w.known = true;
                foreach (var r in w.roofs) if (r != null) r.enabled = !open;
                foreach (var r in w.closedWalls) if (r != null) r.enabled = !open;
                foreach (var r in w.interior) if (r != null) r.enabled = open;
                ApplyPanels(w.panels, open, cam);
                if (w.runtimeRoofs != null) foreach (var r in w.runtimeRoofs) if (r != null) r.enabled = !open;
                if (w.runtimeClosed != null) foreach (var r in w.runtimeClosed) if (r != null) r.enabled = !open;
                if (w.runtimePanels != null) ApplyPanels(w.runtimePanels, open, cam);
            }
        }

        static void ApplyPanels(List<Panel> panels, bool open, Vector3 cam)
        {
            foreach (var p in panels)
            {
                bool faces = FacadeCutawayModel.Faces(p.normal, p.centre, cam);
                FacadeCutawayModel.PanelState(faces, open, out bool stub, out bool cap);
                if (p.stub != null) p.stub.enabled = stub;
                if (p.cap != null) p.cap.enabled = cap;
            }
        }
    }
}
