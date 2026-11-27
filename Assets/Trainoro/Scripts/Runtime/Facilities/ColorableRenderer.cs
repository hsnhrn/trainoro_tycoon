using UnityEngine;

namespace Trainoro
{
    /// <summary>Marks a renderer whose material follows the placed item's chosen colour (e.g. a table top).</summary>
    [RequireComponent(typeof(Renderer))]
    public class ColorableRenderer : MonoBehaviour
    {
        public void Apply(Material material)
        {
            if (material != null) GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
