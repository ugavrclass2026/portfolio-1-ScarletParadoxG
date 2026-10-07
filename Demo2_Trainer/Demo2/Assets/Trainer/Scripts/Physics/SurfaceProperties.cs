using UnityEngine;

namespace BattingTrainer
{
    // Order matters: the fence and net components store this as a number in the scene.
    public enum SurfaceKind { Grass, Clay, WarningTrack, Fence, Net }

    /// <summary>
    /// Tags a wall collider (outfield fence, backstop net) with what it is, so the audio and the
    /// session know what the ball hit. PhysX bounces the ball off walls using the collider's PhysicsMaterial.
    /// </summary>
    public class SurfaceProperties : MonoBehaviour
    {
        public SurfaceKind Kind = SurfaceKind.Fence;
    }

    /// <summary>
    /// How the ground surfaces treat the ball. The ground is one flat collider; which of these
    /// applies at a point comes from FieldGeometry.GroundAt.
    ///  * Bounciness (e) and Friction (mu) are used by BallFlight's ground bounce.
    ///  * RollingResistance and GrassDrag slow a ball rolling or skipping along the surface:
    ///    deceleration = RollingResistance * g + GrassDrag * speed.
    /// </summary>
    public readonly struct GroundSurface
    {
        public readonly SurfaceKind Kind;
        public readonly float Bounciness, Friction, RollingResistance, GrassDrag;

        GroundSurface(SurfaceKind kind, float bounciness, float friction, float rollingResistance, float grassDrag)
        {
            Kind = kind; Bounciness = bounciness; Friction = friction;
            RollingResistance = rollingResistance; GrassDrag = grassDrag;
        }

        public static readonly GroundSurface Grass = new GroundSurface(SurfaceKind.Grass, 0.45f, 0.40f, 0.18f, 0.25f);
        public static readonly GroundSurface Clay = new GroundSurface(SurfaceKind.Clay, 0.50f, 0.55f, 0.15f, 0f);
        public static readonly GroundSurface WarningTrack = new GroundSurface(SurfaceKind.WarningTrack, 0.45f, 0.60f, 0.20f, 0f);

        public static GroundSurface At(Vector3 p) => FieldGeometry.GroundAt(p) switch
        {
            SurfaceKind.Clay => Clay,
            SurfaceKind.WarningTrack => WarningTrack,
            _ => Grass
        };
    }

    public static class SurfaceKindExtensions
    {
        public static string DisplayName(this SurfaceKind kind) => kind switch
        {
            SurfaceKind.Grass => "grass",
            SurfaceKind.Clay => "infield clay",
            SurfaceKind.WarningTrack => "warning track",
            SurfaceKind.Fence => "fence",
            _ => "net"
        };
    }
}
