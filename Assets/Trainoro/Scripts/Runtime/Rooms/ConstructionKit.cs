using UnityEngine;

namespace Trainoro
{
    /// <summary>CON-001: the models and clips of a building site (ART-013). Made by Trainoro → Rooms → Build Construction Kit.</summary>
    public sealed class ConstructionKit : ScriptableObject
    {
        public const string ResourcePath = "ConstructionKit";
        public GameObject scaffold, barrier, pallet, mixer, wheelbarrow, sign, hardHat, hammer;
        public GameObject[] builders = new GameObject[0];
        public AnimationClip hammerClip, plasterClip;
        public Mesh chipMesh;
        public Material chipMaterial;
    }
}
