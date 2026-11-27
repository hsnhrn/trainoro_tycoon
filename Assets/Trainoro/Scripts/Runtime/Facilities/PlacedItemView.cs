using UnityEngine;

namespace Trainoro
{
    /// <summary>Links a spawned equipment GameObject back to its placed item (for pointer selection).</summary>
    [DisallowMultipleComponent]
    public class PlacedItemView : MonoBehaviour
    {
        public int ItemId { get; internal set; }
        public TrainingHallView Hall { get; internal set; }
    }
}
