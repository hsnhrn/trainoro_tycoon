using Trainoro.Simulation;
using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// SPON-001 (Q3): the main sponsor's name (highest pay) on the hall's club banner, in white over the red cloth.
    /// Placeholder look: TextMeshPro 3D text just in front of the banner quad, so it shows wherever the banner does
    /// (the banner itself unlocks with the hall level). No sponsor: no text.
    /// </summary>
    public sealed class SponsorBannerView : MonoBehaviour
    {
        Club _club;
        TextMeshPro _text;
        string _shown;

        /// <summary>Adds the view to the hall's banner, if the scene has one.</summary>
        public static void Attach(Club club)
        {
            var hall = FindFirstObjectByType<TrainingHallView>();
            var banner = hall != null ? hall.transform.Find("Furniture/ClubBanner/Banner") : null;
            if (banner == null || club == null) return;
            if (banner.parent.GetComponent<SponsorBannerView>() != null) return; // already attached
            banner.parent.gameObject.AddComponent<SponsorBannerView>().Init(club, banner);
        }

        void Init(Club club, Transform banner)
        {
            _club = club;
            var go = new GameObject("SponsorName");
            go.transform.SetParent(transform, false);
            // Same facing as the quad (its visible side looks into the hall), 2 cm in front, centred above the stripe.
            go.transform.rotation = banner.rotation;
            go.transform.position = banner.position - banner.forward * 0.02f + Vector3.up * 0.15f;
            _text = go.AddComponent<TextMeshPro>();
            _text.rectTransform.sizeDelta = new Vector2(banner.lossyScale.x * 0.9f, banner.lossyScale.y * 0.6f);
            _text.alignment = TextAlignmentOptions.Center;
            _text.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            _text.color = Color.white;
            _text.enableAutoSizing = true;
            _text.fontSizeMin = 2f;
            _text.fontSizeMax = 9f;
            _text.textWrappingMode = TextWrappingModes.NoWrap;
            _text.raycastTarget = false;
            var r = _text.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _club.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (_club != null) _club.Changed -= Refresh;
        }

        void Refresh()
        {
            Sponsor main = null;
            // DR-035: the Title sponsor owns the main banner (else the best payer until a Title sponsor signs).
            foreach (var s in _club.Sponsors.Active)
                if (main == null || s.Category > main.Category || (s.Category == main.Category && s.Pay > main.Pay)) main = s;
            string name = main != null ? main.Name : "";
            if (name == _shown) return;
            _shown = name;
            _text.text = name;
            _text.gameObject.SetActive(main != null);
        }
    }
}
