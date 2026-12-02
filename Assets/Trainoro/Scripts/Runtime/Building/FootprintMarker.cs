using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Glowing frame around an item's footprint + a bobbing pointer above it. Used for the selected item in build mode
    /// and for the table the player is listening to (DR-029). Built lazily from 5 cubes, no colliders, no shadows.
    /// </summary>
    public sealed class FootprintMarker
    {
        readonly Material _mat;
        readonly string _name;
        GameObject _root, _pin;
        readonly Transform[] _bars = new Transform[4];

        public FootprintMarker(Material material, string name = "SelectionMarker")
        {
            _mat = material;
            _name = name;
        }

        public bool Visible => _root != null && _root.activeSelf;

        /// <summary>Show the marker around <paramref name="r"/> in <paramref name="hall"/>; call every frame (the pointer bobs).</summary>
        public void Show(TrainingHallView hall, GridRect r)
        {
            Ensure();
            if (!_root.activeSelf) _root.SetActive(true);
            float w = r.w * HallLayout.CellSize + 0.4f, d = r.h * HallLayout.CellSize + 0.4f;
            const float bar = 0.18f, height = 0.12f;
            _root.transform.SetPositionAndRotation(hall.RectToWorld(r) + hall.transform.up * 0.04f, hall.transform.rotation);
            _bars[0].localPosition = new Vector3(0, 0, d * 0.5f);  _bars[0].localScale = new Vector3(w + bar, height, bar);
            _bars[1].localPosition = new Vector3(0, 0, -d * 0.5f); _bars[1].localScale = new Vector3(w + bar, height, bar);
            _bars[2].localPosition = new Vector3(w * 0.5f, 0, 0);  _bars[2].localScale = new Vector3(bar, height, d + bar);
            _bars[3].localPosition = new Vector3(-w * 0.5f, 0, 0); _bars[3].localScale = new Vector3(bar, height, d + bar);
            float t = Time.unscaledTime;
            _pin.transform.localPosition = new Vector3(0, 1.7f + Mathf.Sin(t * 3f) * 0.15f, 0);
            _pin.transform.localRotation = Quaternion.Euler(45f, t * 90f, 45f);
        }

        public void Hide()
        {
            if (_root != null && _root.activeSelf) _root.SetActive(false);
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _root = null;
        }

        void Ensure()
        {
            if (_root != null) return;
            _root = new GameObject(_name);
            for (int i = 0; i < 4; i++)
            {
                var b = Plate($"Bar{i}");
                b.transform.SetParent(_root.transform, false);
                _bars[i] = b.transform;
            }
            _pin = Plate("Pointer");
            _pin.transform.SetParent(_root.transform, false);
            _pin.transform.localScale = Vector3.one * 0.42f;
        }

        GameObject Plate(string name)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.name = name;
            Object.Destroy(p.GetComponent<Collider>());
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = _mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }
    }
}
