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
        Club _club;
        TMP_Text _text;
        string _shown, _visited;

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
            // Long names shrink instead of running off the 3.4 m text area.
            _text.fontSizeMax = _text.fontSize;
            _text.fontSizeMin = _text.fontSize * 0.4f;
            _text.enableAutoSizing = true;
            _text.fontStyle |= FontStyles.UpperCase;
            _club.Changed += Refresh;
            Refresh();
        }

        void OnDestroy()
        {
            if (_club != null) _club.Changed -= Refresh;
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
            string name = _visited ?? _club.Name;
            if (name == _shown) return;
            _shown = name;
            _text.text = _shown;
        }
    }
}
