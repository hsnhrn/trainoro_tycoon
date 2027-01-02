using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Trainoro
{
    /// <summary>
    /// UI-021 (DR-139): a picture of a big club moment with the real players, kit, logo and club colours: a small stage far below
    /// the hall with its own camera. Destroy it with the window that shows it.
    /// </summary>
    public sealed class ClubPicture : MonoBehaviour
    {
        static readonly Vector3 StageAt = new Vector3(0f, -700f, 0f);
        const float Distance = 4.7f, BackZ = -2.2f;
        static int _count;
        RenderTexture _rt, _photo; // the camera's picture; of a photo, what is left of it (without the edge smoothing's memory)
        PictureKit _kit, _other;
        PictureProps _props;
        int _poster = -1; // SMASH, TEAM (−1: no poster)
        int _frames; // a photo: this many until the stage goes (0: a live picture)
        Texture2D _rays;
        Material _back;
        public Texture Picture => _photo != null ? _photo : _rt;

        /// <summary>A live picture over the whole screen. Null without character figures: then the caller shows its drawn picture.</summary>
        public static ClubPicture Make(PictureCast cast, Transform owner, int width, int height) => Has(cast, PicturePose.Cup)
            ? Make(cast, owner, width, height, 1.56f, 1.90f, false) : Make(cast, owner, width, height, 1.44f, 1.53f, false);
        static bool Has(PictureCast cast, PicturePose pose) => cast != null && cast.Actors.Exists(a => a.Pose == pose);

        /// <summary>A photo of this shape, <paramref name="height"/> pixels high: taken once, then only the picture is left.</summary>
        public static ClubPicture Photo(PictureCast cast, Transform owner, float shape, int height, bool close = false)
        {
            if (cast == null) return null;
            bool cup = Has(cast, PicturePose.Cup), arms = Has(cast, PicturePose.Party);
            return Make(cast, owner, Mathf.RoundToInt(height * shape), height, cup ? 1.60f : close ? 1.56f : arms ? 1.52f : 1.46f, cup ? 1.50f : close || shape > 4f ? 1.0f : arms ? 1.36f : 1.20f, true);
        }

        /// <summary>A wall poster with the club's players on its colours: SMASH (one player) or TEAM (two).</summary>
        public static ClubPicture Poster(ClubSimulation sim, RivalClub club, bool team, Transform owner) =>
            Make(PictureCast.Poster(sim, club, team), owner, PosterMask.Width, PosterMask.Height, team ? 1.475f : 1.53f, 1.35f, true, team ? 1 : 0);

        /// <summary>UI-022: head and shoulders of one person on a plain blue ground (<paramref name="kit"/>: shared, the caller releases it).</summary>
        public static ClubPicture Portrait(PictureActor who, int body, PictureKit kit, Transform owner, int width, int height)
        {
            var d = ClubLifeDirector.Instance;
            if (d == null || !d.CanMakePictures || body < 0) return null;
            var cast = new PictureCast { Mood = PictureMood.Calm };
            cast.Actors.Add(who);
            var p = New(owner);
            p._frames = 3; p._alone = body; p._kit = kit;
            p.Build(d, cast, width, height, 1.56f, 0.60f);
            return p;
        }
        int _alone = -1; // a portrait: the person's body

        static ClubPicture New(Transform owner)
        {
            var p = new GameObject("ClubPicture").AddComponent<ClubPicture>();
            p.transform.SetParent(owner, false);
            p.transform.SetPositionAndRotation(StageAt + Vector3.right * (40f * (_count++ % 8)), Quaternion.identity); // one may still be closing while the next opens
            return p;
        }

        static ClubPicture Make(PictureCast cast, Transform owner, int width, int height, float eye, float high, bool photo, int poster = -1)
        {
            var d = ClubLifeDirector.Instance;
            if (cast == null || cast.Actors.Count == 0 || d == null || !d.CanMakePictures) return null;
            var p = New(owner);
            p._frames = photo ? 3 : 0; p._poster = poster;
            p.Build(d, cast, width, height, eye, high);
            return p;
        }

        void Build(ClubLifeDirector d, PictureCast cast, int width, int height, float eye, float high)
        {
            float aspect = (float)width / height, widest = 0f;
            foreach (var a in cast.Actors) widest = Mathf.Max(widest, Mathf.Abs(a.X) + 0.36f);
            float need = 2f * widest / aspect; // everybody is in the picture
            bool alone = _alone >= 0;
            if (!alone && need > high && cast.Thing != PictureThing.Barrier && _poster < 0) { eye -= (need - high) * 0.35f; high = need; }
            float fov = 2f * Mathf.Atan(high * 0.5f / Distance) * Mathf.Rad2Deg;

            if (!alone) _kit = d.MakePictureKit(cast.Team);
            if (cast.Other != null) _other = d.MakePictureKit(cast.Other);
            _props = new PictureProps(transform);
            var bodies = alone ? new[] { _alone } : cast.Bodies(d.PictureBodies(), d.PictureManagerBody(), d.FaceBody);
            float tallest = 0f;
            for (int i = 0; i < bodies.Length; i++)
            {
                var a = cast.Actors[i];
                var f = d.BuildPictureFigure(a, bodies[i], a.Wear == PictureWear.Theirs && _other != null ? _other : _kit, transform, alone);
                f.transform.localPosition = new Vector3(-a.X, 0f, a.Z); // the camera looks along -z: its right is -x
                f.transform.localRotation = Quaternion.Euler(0f, a.Turn, 0f);
                f.Play(a.Pose, i * 0.13f, a.Pose == PicturePose.Cup ? _props.Cup() : a.Pose == PicturePose.Key ? _props.Key() : null);
                tallest = Mathf.Max(tallest, f.HeadY);
                if (a.Pose == PicturePose.Wrist) _props.Bandage(f.LeftForearm);
            }
            if (alone) eye = tallest + 0.005f; // the head bone: a little above the middle of the picture
            else if (_frames > 0 && _poster < 0) eye += Mathf.Clamp(tallest - 1.62f, -0.25f, 0.1f); // small people are not at the foot of a photo
            if (_poster >= 0) Sheet(eye, high); else if (alone) Plain(aspect, eye, high); else Backdrop(aspect, cast.Mood, eye, high);
            float edge = (Distance + 1f) / Distance * high * 0.5f * aspect; // half the picture's width, a metre behind the people
            if (!alone) _props.Around(cast.Thing, edge, _kit.Logo);
            if (!alone && _poster < 0 && edge > 0.75f)
            {
                float beside = Mathf.Min(cast.Thing == PictureThing.Boxes ? 2.6f : 1.80f, edge - 0.38f), top = eye + high * 0.24f;
                foreach (float side in cast.Thing == PictureThing.Barrier ? new[] { -1f } : new[] { -1f, 1f }) // ours on the left; the other club's on the right
                {
                    var flag = ClubFlags.Hanging(transform, new Vector3(side * beside, top, -1f), 0.56f, side < 0f && _other != null ? _other.Logo : _kit.Logo);
                    flag.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                }
            }
            float face = cast.Mood == PictureMood.Sad ? 5f : 8.5f; // warm from the front (the hall's own light is cool), two edges from behind
            Lamp(new Vector3(1.3f, 2.3f, 3.4f), new Color(1f, 0.82f, 0.64f), face, 9f);
            Lamp(new Vector3(-1.6f, 1.7f, 3.4f), new Color(1f, 0.84f, 0.68f), face * 0.4f, 9f);
            Lamp(new Vector3(-2.2f, 2.4f, -1.4f), new Color(1f, 0.72f, 0.40f), 5f, 5f);
            Lamp(new Vector3(2.2f, 2.4f, -1.4f), new Color(1f, 0.85f, 0.65f), 5f, 5f);

            _rt = new RenderTexture(width, height, 24) { name = "ClubPicture", antiAliasing = 4 };
            if (_frames > 0)
            {
                _photo = new RenderTexture(width, height, 0) { name = "ClubPicture", useMipMap = _poster >= 0, autoGenerateMips = _poster >= 0, anisoLevel = _poster >= 0 ? 4 : 0 }; // a poster is seen from far away
                var was = RenderTexture.active;
                RenderTexture.active = _photo; GL.Clear(false, true, ArcadeKit.Navy); RenderTexture.active = was;
            }
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.localPosition = new Vector3(0f, eye, Distance);
            cam.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            cam.fieldOfView = fov; cam.nearClipPlane = 1f; cam.farClipPlane = 12f; // the hall, 700 m up, never shows
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = ArcadeKit.Navy;
            cam.targetTexture = _rt; cam.aspect = aspect;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; data.renderShadows = false;
        }

        void Lamp(Vector3 at, Color colour, float strength, float range)
        {
            var l = new GameObject("Lamp").AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.localPosition = at;
            l.type = LightType.Point; l.color = colour; l.intensity = strength; l.range = range; l.shadows = LightShadows.None;
        }

        // ---------------------------------------------------------------- Light rays in the club's colours

        void Backdrop(float aspect, PictureMood mood, float eye, float high)
        {
            var (deep, ray) = Colours(ClubLifeDirector.KitColour(_kit.Logo.Main), ClubLifeDirector.KitColour(_kit.Logo.Second), mood);
            Ground(Rays(deep, ray), aspect, eye, high);
        }

        static readonly Color PortraitBlue = new Color(0.10f, 0.22f, 0.52f);
        void Plain(float aspect, float eye, float high)
        {
            const int n = 64; var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float x = (i % n + 0.5f) / n - 0.5f, y = (i / n + 0.5f) / n - 0.55f;
                px[i] = Color.Lerp(new Color(0.36f, 0.58f, 0.95f), PortraitBlue, Mathf.Clamp01((x * x + y * y) * 4.5f));
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "PictureRays", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(false, true);
            Ground(t, aspect, eye, high);
        }

        void Ground(Texture2D picture, float aspect, float eye, float high)
        {
            _rays = picture;
            _back = SponsorVisibility.NewUnlit("PictureRays");
            if (_back == null) return;
            _back.SetTexture("_BaseMap", _rays);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(transform, false);
            float h = (Distance - BackZ) / Distance * high * 1.02f;
            q.transform.localPosition = new Vector3(0f, eye, BackZ);
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            q.transform.localScale = new Vector3(h * (_alone >= 0 ? aspect : Mathf.Max(aspect, 2f)), h, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = _back; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- Wall posters

        /// <summary>The coloured poster behind the players, and its lower plate and white edge once more in front of them.</summary>
        void Sheet(float eye, float high)
        {
            _rays = PosterMask.Colour(_poster, ClubLifeDirector.KitColour(_kit.Logo.Main), ClubLifeDirector.KitColour(_kit.Logo.Second));
            _back = SponsorVisibility.NewUnlit("PosterSheet");
            if (_back == null) return;
            _back.SetTexture("_BaseMap", _rays);
            void Piece(float z, params Vector2[] uv) // a convex outline, clockwise
            {
                float h = (Distance - z) / Distance * high, w = h * PosterMask.Width / PosterMask.Height;
                var v = new Vector3[uv.Length]; var t = new int[(uv.Length - 2) * 3];
                for (int i = 0; i < uv.Length; i++) v[i] = new Vector3((0.5f - uv[i].x) * w, eye + (uv[i].y - 0.5f) * h, z);
                for (int i = 0; i + 2 < uv.Length; i++) { t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i + 2; }
                _piece.Add(new Mesh { name = "PosterPiece", vertices = v, uv = uv, triangles = t });
                var go = new GameObject("PosterPiece");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _piece[_piece.Count - 1];
                go.AddComponent<MeshRenderer>().sharedMaterial = _back;
            }
            Vector2 P(float x, float y) => new Vector2(x, y);
            Piece(BackZ, P(0f, 0f), P(0f, 1f), P(1f, 1f), P(1f, 0f));
            float left = _poster == 0 ? 0.116f : 0.141f, right = _poster == 0 ? 0.180f : 0.219f; const float edge = 0.013f;
            Piece(1f, P(0f, 0f), P(0f, left), P(1f, right), P(1f, 0f));
            Piece(1f, P(0f, 0f), P(0f, 1f), P(edge, 1f), P(edge, 0f)); Piece(1f, P(1f - edge, 0f), P(1f - edge, 1f), P(1f, 1f), P(1f, 0f));
        }
        readonly System.Collections.Generic.List<Mesh> _piece = new System.Collections.Generic.List<Mesh>();

        static float Light(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

        /// <summary>The ground and the rays: always dark enough for the lettering, and never two that look alike.</summary>
        public static (Color deep, Color ray) Colours(Color main, Color second, PictureMood mood)
        {
            if (mood == PictureMood.Up) { main = new Color(0.05f, 0.35f, 0.20f); second = new Color(0.45f, 0.85f, 0.30f); }
            if (mood == PictureMood.Down) { main = new Color(0.35f, 0.06f, 0.12f); second = new Color(0.78f, 0.26f, 0.30f); }
            if (Light(main) > Light(second)) (main, second) = (second, main); // the darker one is the ground
            float l = Light(main);
            var deep = l < 0.10f ? Color.Lerp(main, new Color(0.20f, 0.22f, 0.30f), 0.6f) : main * Mathf.Min(1f, 0.26f / l);
            var ray = Light(second) > 0.72f ? second * (0.72f / Light(second)) : second;
            if (Light(ray) - Light(deep) < 0.22f) ray = Color.Lerp(ray, Color.white, 0.38f);
            if (mood == PictureMood.Sad) { deep *= 0.6f; ray = Color.Lerp(ray, deep, 0.55f); }
            deep.a = ray.a = 1f;
            return (deep, ray);
        }

        static Texture2D Rays(Color deep, Color ray)
        {
            const int w = 640, h = 320; const float cx = w * 0.5f, cy = h * 0.56f;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy, r = Mathf.Sqrt(dx * dx + dy * dy) / w;
                    float edge = Mathf.Max(1.5f, r * w / 14f * 0.9f); // about one pixel soft, whatever the distance
                    float s = Mathf.Clamp(Mathf.Sin(Mathf.Atan2(dy, dx) * 14f) * edge, -1f, 1f) * 0.5f + 0.5f;
                    float glow = Mathf.Exp(-(r / 0.26f) * (r / 0.26f));
                    float k = s * Mathf.Clamp01(1.12f - r * 1.1f) + glow * 0.25f * (1f - s);
                    var c = Color.Lerp(deep * (1f - 0.35f * Mathf.Clamp01(r * 1.6f)), ray, Mathf.Clamp01(k));
                    c += Color.white * (glow * glow * 0.16f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "PictureRays", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        void LateUpdate()
        {
            if (_frames > 0 && --_frames == 0) Strike();
        }

        /// <summary>False until the photo is taken, and when the phone has thrown the picture away (after the app was in the background).</summary>
        public bool Ready => _rt == null && _photo != null && _photo.IsCreated();
        public bool Lost => _rt == null && _photo != null && !_photo.IsCreated();

        /// <summary>People, props and camera go, the finished picture stays.</summary>
        void Strike()
        {
            Graphics.Blit(_rt, _photo);
            foreach (Transform t in transform) Destroy(t.gameObject);
            if (_alone < 0) _kit?.Release();
            _other?.Release(); _props?.Release();
            _kit = _other = null; _props = null;
            _rt.Release(); Destroy(_rt); _rt = null;
            if (_rays != null) Destroy(_rays);
            if (_back != null) Destroy(_back);
            foreach (var m in _piece) Destroy(m);
            _piece.Clear();
        }

        void OnDestroy()
        {
            if (_alone < 0) _kit?.Release();
            _other?.Release(); _props?.Release();
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_photo != null) { _photo.Release(); Destroy(_photo); }
            if (_rays != null) Destroy(_rays);
            if (_back != null) Destroy(_back);
            foreach (var m in _piece) Destroy(m);
            _piece.Clear();
        }
    }
}
