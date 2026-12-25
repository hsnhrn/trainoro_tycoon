using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// KI-127: the hall floor's tables, baskets, ball machines, benches and club items drawn as two merged meshes (with and
    /// without shadow) instead of one draw, and one shadow draw, per item and material. Crown Bay: about 370 draws less.
    /// Separators have their own (<see cref="SeparatorJoints"/>). Rebuilt at the end of a frame in which an item changed.
    /// </summary>
    public sealed class FloorItemMesh : MonoBehaviour
    {
        TrainingHallView _hall;
        MergedMesh _casting, _plain;
        bool _dirty = true;
        readonly List<MeshRenderer> _found = new List<MeshRenderer>();

        public static FloorItemMesh For(TrainingHallView hall)
        {
            var j = hall.GetComponent<FloorItemMesh>();
            if (j == null) { j = hall.gameObject.AddComponent<FloorItemMesh>(); j._hall = hall; }
            return j;
        }

        public void MarkDirty() => _dirty = true;

        /// <summary>The materials drawn (tests, checks).</summary>
        public int Draws => (_casting?.Draws ?? 0) + (_plain?.Draws ?? 0);

        void LateUpdate()
        {
            if (!_dirty || _hall == null || _hall.State == null) return;
            _dirty = false;
            Rebuild();
        }

        public void Rebuild()
        {
            if (_casting == null)
            {
                _casting = new MergedMesh("FloorItemsMerged", transform, true);
                _plain = new MergedMesh("FloorItemsMergedNoShadow", transform, false);
            }
            _casting.Begin(); _plain.Begin();
            foreach (var item in _hall.State.Layout.Items)
            {
                if (item.Definition.category == EquipmentCategory.Separator) continue;
                var view = _hall.GetItemView(item.Id);
                if (view == null || !view.activeInHierarchy) continue; // being moved
                bool popping = view.TryGetComponent<PlacePop>(out _); // still growing: draws itself, merged when done
                view.GetComponentsInChildren(false, _found);
                foreach (var r in _found)
                    if (popping) r.forceRenderingOff = false;
                    else (r.shadowCastingMode == ShadowCastingMode.Off ? _plain : _casting).Add(r);
            }
            _casting.Apply(); _plain.Apply();
        }

        public void Clear() { _casting?.Clear(); _plain?.Clear(); _dirty = true; }

        void OnDestroy() => Clear();
    }
}
