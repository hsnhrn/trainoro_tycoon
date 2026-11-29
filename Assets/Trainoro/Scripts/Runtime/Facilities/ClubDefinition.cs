using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>Tunable staff, squad and reputation rules (M4). Optional: without an asset the defaults in <see cref="ClubSettings"/> apply.</summary>
    [CreateAssetMenu(menuName = "Trainoro/Club Definition", fileName = "ClubDefinition")]
    public class ClubDefinition : ScriptableObject
    {
        public ClubSettings settings = new ClubSettings();

        void Reset() => settings = new ClubSettings();
    }
}
