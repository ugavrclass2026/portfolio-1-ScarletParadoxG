using System.Collections.Generic;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Shape of a 34 in wood bat (radius along its length, used both for collision and for the
    /// mesh) and how well it hits at each point (coefficient of restitution).
    /// Positions x are measured from the knob along the bat axis.
    /// </summary>
    public class BatModel
    {
        // (distance from knob, radius) in metres: knob, thin handle, taper, 2.5 in barrel, rounded end.
        static readonly Vector2[] Profile =
        {
            new Vector2(0.000f, 0.0150f),
            new Vector2(0.016f, 0.0125f),
            new Vector2(0.280f, 0.0125f),
            new Vector2(0.470f, 0.0240f),
            new Vector2(0.610f, BaseballSpec.BatBarrelRadius),
            new Vector2(0.845f, BaseballSpec.BatBarrelRadius),
            new Vector2(BaseballSpec.BatLength, 0.0260f),
        };

        public float Length => BaseballSpec.BatLength;
        public float SweetSpot => Length - BaseballSpec.SweetSpotFromTip;

        public float RadiusAt(float x)
        {
            if (x <= Profile[0].x) return Profile[0].y;
            for (int i = 1; i < Profile.Length; i++)
                if (x <= Profile[i].x)
                    return Mathf.Lerp(Profile[i - 1].y, Profile[i].y, (x - Profile[i - 1].x) / (Profile[i].x - Profile[i - 1].x));
            return Profile[Profile.Length - 1].y;
        }

        /// <summary>
        /// Coefficient of restitution along the bat: 0.50 at the sweet spot, dropping off toward the
        /// end cap and the handle (there the bat vibrates and absorbs the energy instead - the "sting").
        /// </summary>
        public float Cor(float x)
        {
            float d = x - SweetSpot;
            float width = d > 0f ? 0.11f : 0.26f;     // drops faster toward the tip than toward the handle
            float f = 1f - (d / width) * (d / width);
            return BaseballSpec.BatCorMax * Mathf.Clamp(f, 0.3f, 1f);
        }

        /// <summary>
        /// Nathan's "collision efficiency": exit speed = q * pitch speed + (1 + q) * bat speed,
        /// q = (e - r) / (1 + r) with r = ball mass / effective bat mass. Shown on the result panel.
        /// </summary>
        public float CollisionEfficiency(float x)
        {
            float r = BaseballSpec.BallMass / BaseballSpec.BatEffectiveMass;
            return (Cor(x) - r) / (1f + r);
        }

        /// <summary>Builds a mesh of the profile spun around the +z axis (knob at z = 0).</summary>
        public Mesh BuildMesh(int segments = 24)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            var xs = new List<float>();
            foreach (var p in Profile) xs.Add(p.x);
            for (float x = 0.3f; x < 0.6f; x += 0.03f) xs.Add(x);   // extra rings along the taper
            xs.Sort();

            foreach (float x in xs)
            {
                float r = RadiusAt(x);
                for (int s = 0; s <= segments; s++)
                {
                    float a = s * Mathf.PI * 2f / segments;
                    var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    verts.Add(new Vector3(n.x * r, n.y * r, x));
                    normals.Add(n);
                }
            }
            int stride = segments + 1;
            for (int ring = 0; ring < xs.Count - 1; ring++)
                for (int s = 0; s < segments; s++)
                {
                    int a = ring * stride + s, b = a + 1, c = a + stride, d = c + 1;
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }
            AddCap(verts, normals, tris, 0f, RadiusAt(0f), segments, false);
            AddCap(verts, normals, tris, Length, RadiusAt(Length), segments, true);

            var mesh = new Mesh { name = "WoodBat34" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddCap(List<Vector3> v, List<Vector3> n, List<int> t, float z, float r, int seg, bool front)
        {
            int center = v.Count;
            Vector3 nn = front ? Vector3.forward : Vector3.back;
            v.Add(new Vector3(0, 0, z)); n.Add(nn);
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); n.Add(nn);
            }
            for (int s = 0; s < seg; s++)
            {
                if (front) t.AddRange(new[] { center, center + 1 + s, center + 2 + s });
                else t.AddRange(new[] { center, center + 2 + s, center + 1 + s });
            }
        }
    }
}
