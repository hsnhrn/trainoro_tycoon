using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// PERF-002: people and furniture are drawn first, then the building, then the ground outside, so that the phone doesn't paint
    /// surfaces that are covered again a moment later. Without this Unity orders things that are equally near by their number in
    /// the build: adding any picture to the game changed the graphics time in Crown Bay between 15 and 21 ms (measured, SM-A376B).
    /// </summary>
    public static class DrawOrder
    {
        public const int Building = 1, Outside = 2;

        /// <summary>Sets the order for a hall view and what lies around it (the site's other parts, or the view's own children).</summary>
        public static void Apply(Transform view)
        {
            if (view == null) return;
            var site = view.parent != null ? view.parent : view;
            Set(view.Find("Shell"), Building);
            Set(view.Find("Shell/Ground"), Outside);
            Set(view.Find("Surroundings"), Outside);
            Set(site.Find("Landscape"), Outside);
        }

        static void Set(Transform root, int order)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterial;
                if (m != null && m.renderQueue <= (int)RenderQueue.GeometryLast) r.sortingOrder = order; // glass and signs' letters keep theirs
            }
        }
    }
}
