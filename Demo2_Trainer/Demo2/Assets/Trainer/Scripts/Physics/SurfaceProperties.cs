using UnityEngine;

namespace BattingTrainer
{
    public enum SurfaceKind { Grass, Dirt, WarningTrack, Fence, Net, Other }

    /// <summary>
    /// Ground/wall surface. Normal restitution and sliding friction are handled by PhysX through the
    /// collider's PhysicsMaterial (see FieldBuilder for the values). This component adds what PhysX
    /// does not model: rolling resistance (the grass blades and soil deform under a rolling ball),
    /// and tells audio and the session what the ball hit.
    /// </summary>
    public class SurfaceProperties : MonoBehaviour
    {
        public SurfaceKind Kind = SurfaceKind.Grass;
        [Tooltip("Rolling-resistance coefficient: decelerating force = C_rr m g.")]
        public float RollingResistance = 0.30f;
        [Tooltip("Height of the grass blades (m). While the bottom of the ball is inside this layer it is dragged by the blades.")]
        public float BladeHeight = 0f;
        [Tooltip("Speed-proportional blade drag (1/s): deceleration = BladeDrag * v.")]
        public float BladeDrag = 0f;

        public string DisplayName => Kind switch
        {
            SurfaceKind.Grass => "grass",
            SurfaceKind.Dirt => "infield clay",
            SurfaceKind.WarningTrack => "warning track",
            SurfaceKind.Fence => "fence",
            SurfaceKind.Net => "net",
            _ => "ground"
        };
    }
}
