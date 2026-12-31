using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>Everything the build shop sells, in display order. Also resolves saved equipment ids.</summary>
    [CreateAssetMenu(menuName = "Trainoro/Equipment Catalog", fileName = "EquipmentCatalog")]
    public class EquipmentCatalog : ScriptableObject
    {
        public List<EquipmentDefinition> items = new List<EquipmentDefinition>();

        public EquipmentDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var item in items)
                if (item != null && item.id == id) return item;
            foreach (var item in items)
                if (item != null && item.smaller != null && item.smaller.id == id) return item.smaller; // STAFF-008
            return null;
        }
    }
}
