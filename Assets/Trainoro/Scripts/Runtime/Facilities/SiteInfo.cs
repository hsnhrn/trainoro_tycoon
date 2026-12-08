using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// LOC-001 phase B: root of a locality site scene (built by the Site builder). Tells <see cref="HallStage"/> where
    /// the hall view is, how far the camera may pan and which light only exists for the bake.
    /// </summary>
    public sealed class SiteInfo : MonoBehaviour
    {
        public string localityId;
        public Simulation.HallSize size;
        public TrainingHallView view;
        [Tooltip("Camera focus limits (world x / z) and the starting focus.")]
        public Vector2 focusBoundsMin = new Vector2(-12f, -8f);
        public Vector2 focusBoundsMax = new Vector2(12f, 8f);
        public Vector3 focusPoint = new Vector3(0f, 0.8f, 0f);
        [Tooltip("West edge of the entrance block (hall-local x): the people's NavMesh volume reaches it.")]
        public float entranceWestX = -17f;
        [Tooltip("Directional light used only for this scene's bake; the main scene's sun lights it at runtime.")]
        public Light bakeSun;
        [Tooltip("Club name on the site's sign (optional).")]
        public TMPro.TMP_Text signName;
        [Tooltip("Hall name under it (optional).")]
        public TMPro.TMP_Text signHall;
    }
}
