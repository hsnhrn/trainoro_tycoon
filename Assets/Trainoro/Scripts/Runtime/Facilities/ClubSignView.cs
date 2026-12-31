using Trainoro.Simulation;
using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// SITE-001: the club's own name (<see cref="Club.Name"/>) on the sign by the car park, in capitals, shrunk to fit the
    /// board. Follows renames through <see cref="Club.Changed"/>; no allocations unless the name changes.
    /// </summary>
    public sealed class ClubSignView : MonoBehaviour
    {
        const float TextWidth = 2.95f;
        Club _club;
        TMP_Text _text;
        string _shown, _visited;
        ClubFlags _flag; // CLUB-LOGO: the club's flag on a pole beside the sign
        ClubEmblemDesign _emblem;

        /// <summary>Adds the view to the sign built by the Surroundings builder, if the scene has one.</summary>
        public static void Attach(Club club)
        {
            var hall = FindFirstObjectByType<TrainingHallView>();
            var name = hall != null ? hall.transform.Find("Surroundings/Site/Sign/Name") : null;
            if (name == null || club == null || name.GetComponent<ClubSignView>() != null) return;
            name.gameObject.AddComponent<ClubSignView>().Init(club);
        }

        /// <summary>LOC-001 phase B: the club's name on a locality site's sign.</summary>
        public static void AttachTo(TMP_Text text, Club club)
        {
            if (text == null || club == null || text.GetComponent<ClubSignView>() != null) return;
            text.gameObject.AddComponent<ClubSignView>().Init(club);
        }

        void Init(Club club)
        {
            _club = club;
            _text = GetComponent<TMP_Text>();
            if (_text == null) { Destroy(this); return; }
            foreach (var line in transform.parent.GetComponentsInChildren<TMP_Text>(true))
            {
                UseBoldFont(line);
                // Long names shrink instead of running over the board's round corners.
                line.rectTransform.sizeDelta = new Vector2(TextWidth, line.rectTransform.sizeDelta.y);
                line.fontSizeMax = line.fontSize;
                line.fontSizeMin = line.fontSize * 0.25f;
                line.enableAutoSizing = true;
            }
            _text.fontStyle |= FontStyles.UpperCase;
            _club.Changed += Refresh; _club.Emblem.Changed += Refresh; _club.Kits.Changed += Refresh;
            Refresh();
        }

        /// <summary>
        /// KI-220: the bold font itself instead of the bold style. A bold style is drawn by a helper object that TextMeshPro
        /// switches off together with its (empty) parent, which left the whole sign blank.
        /// </summary>
        static void UseBoldFont(TMP_Text text)
        {
            if ((text.fontStyle & FontStyles.Bold) == 0 || text.font == null) return;
            var weights = text.font.fontWeightTable;
            var bold = weights != null && weights.Length > 7 ? weights[7].regularTypeface : null; // 7 = weight 700
            if (bold == null) return;
            text.font = bold;
            text.fontStyle &= ~FontStyles.Bold;
        }

        void OnDestroy()
        {
            if (_club != null) { _club.Changed -= Refresh; _club.Emblem.Changed -= Refresh; _club.Kits.Changed -= Refresh; }
        }

        /// <summary>REGION-001: while another club is visited its own name is on the sign (null: ours).</summary>
        public static void SetVisited(TMP_Text text, string name)
        {
            var v = text != null ? text.GetComponent<ClubSignView>() : null;
            if (v == null || v._club == null) return;
            v._visited = name;
            v.Refresh();
        }

        void Refresh()
        {
            var emblem = _visited != null ? GameBootstrap.EmblemHere : _club.Emblem.Design;
            if (_flag == null) _flag = ClubFlags.Pole(transform.parent, new Vector3(1.1f, 0f, 0.75f), emblem);
            else if (!emblem.Equals(_emblem)) _flag.Show(emblem);
            _emblem = emblem;
            string name = _visited ?? _club.Name;
            if (name == _shown) return;
            _shown = name;
            _text.text = _shown;
        }
    }
}
