using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Draws the flat ground like layers of paint, so nothing lying on it can z-fight.
    /// The grass, the clay/warning track on top of it, and markers on the ground (landing discs) are
    /// all at (almost) the same height. Far away the depth buffer cannot tell such surfaces apart and
    /// they flicker. Instead these layers are drawn in a fixed order (grass, then clay/track, then
    /// markers) without writing depth.
    /// They are drawn after the solid objects and the sky (render queue 2900+, just before transparent
    /// objects at 3000), still depth-tested, so anything standing on the field still hides the ground
    /// behind it.
    /// </summary>
    public class GroundLayers : MonoBehaviour
    {
        public const int GrassQueue = 2900;
        public const int SurfaceQueue = 2905;
        public const int DecalQueue = 2910;

        public Renderer Grass;
        public Renderer[] Surfaces;            // infield clay, warning track

        void Awake()
        {
            DrawAsGroundLayer(Grass.material, GrassQueue);
            foreach (var r in Surfaces) DrawAsGroundLayer(r.material, SurfaceQueue);
        }

        /// <summary>Sets a material instance to draw at the given queue without writing depth.</summary>
        public static void DrawAsGroundLayer(Material m, int queue)
        {
            m.SetFloat("_ZWrite", 0f);
            m.SetShaderPassEnabled("DepthOnly", false);   // never put the ground into a depth prepass either
            m.renderQueue = queue;
        }
    }
}
