using System.Collections.Generic;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// A 34 in / 32 oz wood bat described by its turned profile (radius vs. distance from the knob).
    /// Mass, centre of mass and moment of inertia are integrated numerically from the profile, which
    /// gives the effective mass the ball sees at any impact point:
    ///     1/M_eff = 1/M + b^2 / I_cm      (b = distance of the impact from the centre of mass)
    /// During the ~0.7 ms collision the hands cannot transmit significant force, so the bat behaves
    /// as a free rigid body (Nathan, Am. J. Phys. 68, 979 (2000)).
    /// </summary>
    public class BatModel
    {
        // Profile of a typical 34 in pro model (x from knob, radius), metres. Diameters from common
        // turning templates: knob 1.25 in, handle 0.94 in, barrel 2.5 in.
        static readonly Vector2[] Profile =
        {
            new Vector2(0.000f, 0.0150f),
            new Vector2(0.008f, 0.0160f),
            new Vector2(0.016f, 0.0125f),
            new Vector2(0.022f, 0.0119f),
            new Vector2(0.280f, 0.0125f),
            new Vector2(0.380f, 0.0170f),
            new Vector2(0.470f, 0.0240f),
            new Vector2(0.560f, 0.0300f),
            new Vector2(0.610f, BaseballSpec.BatBarrelRadius),
            new Vector2(0.845f, BaseballSpec.BatBarrelRadius),
            new Vector2(0.856f, 0.0300f),
            new Vector2(BaseballSpec.BatLength, 0.0250f),
        };

        public float Length => BaseballSpec.BatLength;
        public float Mass { get; }
        public float CenterOfMass { get; }    // m from knob
        public float InertiaCm { get; }       // kg m^2 about a transverse axis through the CM
        public float InertiaKnob6in { get; }  // swing weight about the 6 in pivot (industry standard)
        public float Density { get; }         // kg/m^3 implied by the profile volume
        public float SweetSpot => Length - BaseballSpec.SweetSpotFromTip;

        public BatModel()
        {
            const int n = 2000;
            float dx = Length / n;
            double vol = 0, mx = 0;
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) * dx;
                float r = RadiusAt(x);
                double dv = Mathf.PI * r * r * dx;
                vol += dv; mx += dv * x;
            }
            Density = (float)(BaseballSpec.BatMass / vol);
            Mass = BaseballSpec.BatMass;
            CenterOfMass = (float)(mx / vol);

            double icm = 0, i6 = 0;
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) * dx;
                float r = RadiusAt(x);
                double dm = Density * Mathf.PI * r * r * dx;
                // thin disc about a transverse diameter (r^2/4) + parallel axis
                icm += dm * (r * r / 4.0 + (x - CenterOfMass) * (x - CenterOfMass));
                i6 += dm * (r * r / 4.0 + (x - 0.1524) * (x - 0.1524));
            }
            InertiaCm = (float)icm;
            InertiaKnob6in = (float)i6;
        }

        public float RadiusAt(float x)
        {
            if (x <= Profile[0].x) return Profile[0].y;
            for (int i = 1; i < Profile.Length; i++)
            {
                if (x <= Profile[i].x)
                {
                    Vector2 a = Profile[i - 1], b = Profile[i];
                    return Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
                }
            }
            return Profile[Profile.Length - 1].y;
        }

        public float EffectiveMass(float x)
        {
            float b = x - CenterOfMass;
            return 1f / (1f / Mass + b * b / InertiaCm);
        }

        /// <summary>
        /// Ball-bat COR along the bat. Peaks at BBCOR 0.50 at the sweet spot and falls off as more
        /// of the collision energy goes into bending vibrations (Nathan 2000: node of the first mode
        /// near the sweet spot; impacts near the tip or the handle "sting" and lose energy).
        /// </summary>
        public float Cor(float x)
        {
            float d = x - SweetSpot;
            float width = d > 0f ? 0.11f : 0.26f;   // falls off faster toward the end cap than toward the handle
            float f = 1f - (d / width) * (d / width);
            return BaseballSpec.BatCorMax * Mathf.Clamp(f, 0.30f, 1f);
        }

        /// <summary>"Collision efficiency" q: BBS = q * v_pitch + (1 + q) * v_bat (Nathan 2000).</summary>
        public float CollisionEfficiency(float x)
        {
            float r = BaseballSpec.BallMass / EffectiveMass(x);
            return (Cor(x) - r) / (1f + r);
        }

        /// <summary>Builds a lathe mesh of the profile along +z (knob at z = 0).</summary>
        public Mesh BuildMesh(int segments = 24)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // rings
            int rings = 0;
            var xs = new List<float>();
            for (int i = 0; i < Profile.Length; i++) xs.Add(Profile[i].x);
            for (float x = 0.3f; x < 0.6f; x += 0.03f) xs.Add(x);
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
                    uvs.Add(new Vector2((float)s / segments, x / Length));
                }
                rings++;
            }
            int stride = segments + 1;
            for (int r = 0; r < rings - 1; r++)
                for (int s = 0; s < segments; s++)
                {
                    int a = r * stride + s, b = a + 1, c = a + stride, d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            // caps
            AddCap(verts, normals, uvs, tris, 0f, RadiusAt(0f), segments, false);
            AddCap(verts, normals, uvs, tris, Length, RadiusAt(Length), segments, true);

            var mesh = new Mesh { name = "WoodBat34" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddCap(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, float z, float r, int seg, bool front)
        {
            int center = v.Count;
            Vector3 nn = front ? Vector3.forward : Vector3.back;
            v.Add(new Vector3(0, 0, z)); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s <= seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f));
            }
            for (int s = 0; s < seg; s++)
            {
                if (front) { t.Add(center); t.Add(center + 1 + s); t.Add(center + 2 + s); }
                else { t.Add(center); t.Add(center + 2 + s); t.Add(center + 1 + s); }
            }
        }
    }
}
