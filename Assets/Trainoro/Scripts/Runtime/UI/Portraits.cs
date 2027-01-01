using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// UI-022 (DR-140): small photos of players, coaches and staff in what they really wear. One picture per body and clothes, not
    /// per person, so a whole club needs few; they are taken one after the other, top left first, and a silhouette shows until then.
    /// </summary>
    public sealed class Portraits : MonoBehaviour
    {
        public const int Width = 208, Height = 232;
        const int Most = 48;

        sealed class Entry { public ClubPicture picture; public PictureActor who; public RivalClub team; public int body; public float used; }

        static Portraits _it;
        readonly Dictionary<string, Entry> _all = new Dictionary<string, Entry>();
        internal static readonly List<PortraitView> Views = new List<PortraitView>(); // those on screen now: only they are photographed
        Entry _now;
        PictureKit _kit; string _kitOf;

        static Portraits It => _it != null ? _it : _it = new GameObject("Portraits").AddComponent<Portraits>();

        /// <summary>A portrait that fills <paramref name="parent"/>'s layout cell or rect. <paramref name="team"/>: whose kit (null: the main squad's).</summary>
        public static RawImage Show(Transform parent, PictureActor who, RivalClub team = null)
        {
            var img = NewRect("Portrait", parent).gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            img.color = new Color(0.14f, 0.26f, 0.56f);
            var d = ClubLifeDirector.Instance;
            var icon = Img("Silhouette", img.transform, new Color(1f, 1f, 1f, 0.35f));
            icon.sprite = Icon("members"); icon.preserveAspect = true; icon.raycastTarget = false;
            var rt = icon.rectTransform; rt.anchorMin = new Vector2(0.28f, 0.28f); rt.anchorMax = new Vector2(0.72f, 0.72f); rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (d == null || !d.CanMakePictures) return img;
            int body = d.PortraitBody(who, team, out string key);
            if (body < 0) return img;
            var v = img.gameObject.AddComponent<PortraitView>();
            v.key = key; v.image = img; v.silhouette = icon.gameObject;
            It.Want(key, who, team, body);
            v.Look();
            return img;
        }

        void Want(string key, PictureActor who, RivalClub team, int body)
        {
            if (_all.TryGetValue(key, out var e)) { e.used = Time.unscaledTime; if (e.picture == null || !e.picture.Lost) return; Destroy(e.picture.gameObject); e.picture = null; }
            else _all[key] = e = new Entry { who = who, team = team, body = body, used = Time.unscaledTime };
        }

        internal static Texture Of(string key) => _it != null && _it._all.TryGetValue(key, out var e) && e.picture != null && e.picture.Ready ? e.picture.Picture : null;

        void Update()
        {
            if (_now != null && _now.picture != null && !_now.picture.Ready && !_now.picture.Lost) return; // one at a time
            _now = null;
            var d = ClubLifeDirector.Instance;
            Entry e = null;
            if (d != null && d.CanMakePictures)
                foreach (var v in Views) if (_all.TryGetValue(v.key, out e) && e.picture == null) break; else e = null;
            if (e == null) { ReleaseKit(); return; }
            PictureKit kit = null;
            if (e.who.Wear == PictureWear.Ours || e.who.Wear == PictureWear.Theirs)
            {
                if (EmblemArt.TryGet(d.PictureLogo(e.team)) == null) return; // the badge is still being drawn
                string of = d.PictureKitKey(e.team);
                if (_kitOf != of) { ReleaseKit(); _kit = d.MakePictureKit(e.team); _kitOf = of; }
                kit = _kit;
            }
            var who = new PictureActor { Id = e.who.Wear == PictureWear.Member ? e.who.Id / 5 % 3 : e.who.Id, Name = e.who.Name, Wear = e.who.Wear, Job = e.who.Job, Coach = e.who.Coach, Pose = PicturePose.Stand, Turn = e.body % 2 == 0 ? 14f : -14f };
            e.picture = ClubPicture.Portrait(who, e.body, kit, transform, Width, Height);
            _now = e;
            if (_all.Count > Most) Forget();
        }

        void ReleaseKit() { _kit?.Release(); _kit = null; _kitOf = null; }

        /// <summary>Old kits and clubs nobody has looked at for the longest time.</summary>
        void Forget()
        {
            string oldest = null; float when = Time.unscaledTime - 60f;
            foreach (var p in _all) if (p.Value != _now && p.Value.picture != null && p.Value.used < when) { when = p.Value.used; oldest = p.Key; }
            if (oldest == null) return;
            if (_all[oldest].picture != null) Destroy(_all[oldest].picture.gameObject);
            _all.Remove(oldest);
        }

        void OnDestroy() => ReleaseKit();
    }

    /// <summary>Shows its portrait as soon as it has been taken.</summary>
    public sealed class PortraitView : MonoBehaviour
    {
        internal string key; internal RawImage image; internal GameObject silhouette;
        void OnEnable() => Portraits.Views.Add(this);
        void OnDisable() => Portraits.Views.Remove(this);
        void Update() => Look();
        internal void Look()
        {
            var t = Portraits.Of(key);
            if (image.texture == t) return;
            image.texture = t; image.color = t != null ? Color.white : new Color(0.14f, 0.26f, 0.56f);
            silhouette.SetActive(t == null);
        }
    }
}
