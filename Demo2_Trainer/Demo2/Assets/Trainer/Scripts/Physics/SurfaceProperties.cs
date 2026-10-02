using UnityEngine;

namespace BattingTrainer
{
    public enum SurfaceKind { Grass, Dirt, WarningTrack, Fence, Net, Other }

    /// <summary>
    /// A ground or wall surface. Bounciness (restitution) and friction live in the collider's
    /// PhysicsMaterial; this adds how quickly a ball rolling or skipping along it slows down,
    /// and tells the audio and the session what the ball hit.
    /// </summary>
    public class SurfaceProperties : MonoBehaviour
    {
        public SurfaceKind Kind = SurfaceKind.Grass;

        [Tooltip("Rolling resistance: constant deceleration = RollingResistance * g.")]
        public float RollingResistance = 0.2f;

        [Tooltip("Extra speed-proportional drag (1/s) from grass blades: deceleration = GrassDrag * speed.")]
        public float GrassDrag = 0f;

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
