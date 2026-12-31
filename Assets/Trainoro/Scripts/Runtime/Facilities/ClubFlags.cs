using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>CLUB-LOGO: a club's flag outside the hall: on a pole beside the club sign, or hanging on an arena's score wall.</summary>
    public sealed class ClubFlags : MonoBehaviour
    {
        Material _cloth, _metal;
        readonly List<Mesh> _meshes = new List<Mesh>();

        /// <summary>A 7 m pole with a flag of 2.4 × 1.6 m that can be read from both sides.</summary>
        public static ClubFlags Pole(Transform parent, Vector3 at, ClubEmblemDesign design)
        {
            var f = Create("ClubFlagpole", parent, at, design);
            f._metal = new Material(Resources.Load<Material>("TrophyCup")) { name = "Flagpole", color = new Color(0.78f, 0.80f, 0.84f) };
            f._metal.SetFloat("_Metallic", 0.3f); f._metal.SetFloat("_Smoothness", 0.5f);
            var v = new List<Vector3>(); var t = new List<int>();
            const int sides = 8; const float height = 7f;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * 0.07f); v.Add(d * 0.045f + Vector3.up * height); v.Add(d * 0.10f + Vector3.up * height); v.Add(Vector3.up * (height + 0.16f));
                if (i == 0) continue;
                int b = i * 4, p = b - 4;
                t.AddRange(new[] { p, p + 1, b + 1, p, b + 1, b, p + 2, p + 3, b + 2, p + 1, p + 2, b + 2, p + 1, b + 2, b + 1 });
            }
            f.Part("Pole", v, null, t, f._metal);

            v = new List<Vector3>(); t = new List<int>(); var uv = new List<Vector2>();
            const int steps = 10; const float w = 2.4f, h = 1.6f, top = height - 0.15f;
            var r = Inset(EmblemArt.PoleUV);
            for (int face = 0; face < 2; face++)
                for (int i = 0; i <= steps; i++)
                {
                    float k = i / (float)steps, wave = Mathf.Sin(k * 7.5f) * 0.13f * k, sag = 0.10f * k * k; // held by the pole, free at the end
                    float u = face == 0 ? k : 1f - k;
                    v.Add(new Vector3(0.06f + k * w, top - h - sag, wave)); v.Add(new Vector3(0.06f + k * w, top - sag, wave + 0.03f));
                    uv.Add(new Vector2(r.x + u * r.width, r.yMin)); uv.Add(new Vector2(r.x + u * r.width, r.yMax));
                    if (i == 0) continue;
                    int b = v.Count - 4;
                    t.AddRange(face == 0 ? new[] { b, b + 1, b + 3, b, b + 3, b + 2 } : new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
                }
            f.Part("Flag", v, uv, t, f._cloth);
            return f;
        }

        /// <summary>A hanging flag (2:3), its middle at <paramref name="at"/>, seen along the parent's +z.</summary>
        public static ClubFlags Hanging(Transform parent, Vector3 at, float width, ClubEmblemDesign design)
        {
            var f = Create("ClubFlag", parent, at, design);
            float x = width / 2f, y = width * 0.75f;
            var r = Inset(EmblemArt.HangingUV);
            f.Part("Flag", new List<Vector3> { new Vector3(-x, -y), new Vector3(-x, y), new Vector3(x, y), new Vector3(x, -y) },
                new List<Vector2> { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) },
                new List<int> { 0, 1, 2, 0, 2, 3 }, f._cloth);
            return f;
        }

        public void Show(ClubEmblemDesign design) => _cloth.SetTexture("_BaseMap", EmblemArt.Get(design));

        static Rect Inset(Rect r) => new Rect(r.x + 0.004f, r.y + 0.004f, r.width - 0.008f, r.height - 0.008f);

        static ClubFlags Create(string name, Transform parent, Vector3 at, ClubEmblemDesign design)
        {
            var go = new GameObject(name) { layer = parent.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var f = go.AddComponent<ClubFlags>();
            f._cloth = new Material(Resources.Load<Material>("SponsorUnlit")) { name = "ClubFlag" };
            f._cloth.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
            f.Show(design);
            return f;
        }

        void Part(string name, List<Vector3> v, List<Vector2> uv, List<int> t, Material mat)
        {
            var go = new GameObject(name) { layer = gameObject.layer };
            go.transform.SetParent(transform, false);
            var m = new Mesh { name = name };
            m.SetVertices(v); if (uv != null) m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            _meshes.Add(m);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            foreach (var m in _meshes) Destroy(m);
            if (_cloth != null) Destroy(_cloth);
            if (_metal != null) Destroy(_metal);
        }
    }
}
