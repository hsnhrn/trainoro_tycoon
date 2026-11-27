using UnityEngine;

namespace Trainoro
{
    /// <summary>Marks a GameObject that only appears once its facility reaches <see cref="minLevel"/>.</summary>
    [DisallowMultipleComponent]
    public class UpgradeLevelVisual : MonoBehaviour
    {
        [Min(1)] public int minLevel = 1;
    }
}
