using System.Collections;
using System.Text;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Play-mode checks of the PhysX-side systems (surface bounce, friction/rolling, CCD), which the
    /// offline harness cannot cover. Add this component in Play mode (or call Run) and it writes
    /// VALIDATION_PLAYMODE.md next to the project. Uses separate test balls away from the batter.
    /// </summary>
    public class PlayModeChecks : MonoBehaviour
    {
        public PhysicsMaterial BallMaterial;
        readonly StringBuilder sb = new StringBuilder();

        void Start() => StartCoroutine(Run());

        BallFlight MakeBall(Vector3 pos, string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.localScale = Vector3.one * (2f * BaseballSpec.BallRadius);
            var col = go.GetComponent<SphereCollider>();
            if (BallMaterial == null)
            {
                var main = FindAnyObjectByType<TrainingSession>();
                if (main != null) BallMaterial = main.Ball.GetComponent<SphereCollider>().sharedMaterial;
            }
            col.sharedMaterial = BallMaterial;
            var rb = go.AddComponent<Rigidbody>();
            BallFlight.Configure(rb);
            var b = go.AddComponent<BallFlight>();
            b.Environment = FindAnyObjectByType<FieldEnvironment>();
            b.Hold(pos);
            return b;
        }

        IEnumerator Run()
        {
            sb.AppendLine("# Play-mode physics checks (PhysX surfaces)");
            sb.AppendLine();
            sb.AppendLine($"Fixed timestep {Time.fixedDeltaTime * 1000f:0.00} ms. Each test uses its own ball away from the batter.");
            sb.AppendLine();

            // 1. Drop tests: e = sqrt(h_bounce / h_drop) (air drag on a 2 m drop is negligible: <0.5 %)
            sb.AppendLine("## Drop test (restitution)");
            sb.AppendLine();
            sb.AppendLine("| Surface | Drop (m) | Impact speed (m/s) | Rebound apex (m) | Measured e | PhysicsMaterial e |");
            sb.AppendLine("|---|---|---|---|---|---|");
            yield return Drop(new Vector3(60f, 0f, -30f), "grass", 0.45f);
            yield return Drop(new Vector3(0f, 0.03f, 42f), "infield clay", 0.50f);
            yield return Drop(new Vector3(0f, 0.03f, 119.5f), "warning track", 0.45f);
            sb.AppendLine();

            // 2. CCD: a 50 m/s ball fired steeply into the ground, for each collision detection mode.
            sb.AppendLine("## High-speed ground impact (CCD)");
            sb.AppendLine();
            sb.AppendLine($"50 m/s at 60° below horizontal onto the grass slab (ball travels {50f * Time.fixedDeltaTime * 100f:0} cm per step; radius {BaseballSpec.BallRadius * 100f:0.0} cm).");
            sb.AppendLine();
            sb.AppendLine("| Rigidbody collision mode | Lowest centre height (cm) | Penetration (cm) | Rebound vy (m/s) |");
            sb.AppendLine("|---|---|---|---|");
            var modes = new[] { CollisionDetectionMode.Discrete, CollisionDetectionMode.ContinuousDynamic, CollisionDetectionMode.ContinuousSpeculative };
            for (int i = 0; i < modes.Length; i++)
            {
                Vector3 start = new Vector3(-60f + 8f * i, 3f, -30f);
                var ccd = MakeBall(start, "ccd_" + modes[i]);
                ccd.Launch(start, Quaternion.Euler(60f, 0f, 0f) * Vector3.forward * 50f, Vector3.zero);
                ccd.Body.collisionDetectionMode = modes[i];
                float minY = 10f, vyUp = 0f;
                for (float t = 0; t < 0.4f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    minY = Mathf.Min(minY, ccd.Body.position.y);
                    vyUp = Mathf.Max(vyUp, ccd.Body.linearVelocity.y);
                }
                sb.AppendLine($"| {modes[i]}{(i == 2 ? " (used)" : "")} | {minY * 100f:0.0} | {Mathf.Max(0f, BaseballSpec.BallRadius - minY) * 100f:0.0} | {vyUp:0.0} |");
                Destroy(ccd.gameObject);
            }
            sb.AppendLine();

            // 2b. Oblique bounce: friction during the impact.
            sb.AppendLine("## Oblique bounce (friction during impact)");
            sb.AppendLine();
            sb.AppendLine("25 m/s at 20° below horizontal, no spin. Coulomb prediction: tangential loss = min(μ(1+e)v_n, (2/7)v_t) (rolling cap for I = 0.4 mR²).");
            sb.AppendLine();
            sb.AppendLine("| Surface | v_t in | v_t out | Coulomb v_t out | v_n out | e·v_n in | Spin out (rpm) |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            yield return Oblique(new Vector3(62f, 0f, -36f), "grass (PhysX contact only)", 0.45f, 0.40f, false);
            yield return Oblique(new Vector3(66f, 0f, -36f), "grass", 0.45f, 0.40f);
            yield return Oblique(new Vector3(-4f, 0.03f, 36f), "infield clay", 0.50f, 0.55f);
            sb.AppendLine();

            // 3. Roll-out: ball placed rolling on the surface at v0; distance to stop.
            sb.AppendLine("## Roll-out (rolling resistance + blade drag)");
            sb.AppendLine();
            sb.AppendLine("| Surface | v0 (m/s) | Distance to stop (m) | Time (s) |");
            sb.AppendLine("|---|---|---|---|");
            yield return Roll(new Vector3(70f, 0f, -20f), "grass", 5f);
            yield return Roll(new Vector3(70f, 0f, -10f), "grass", 15f);
            yield return Roll(new Vector3(-6f, 0.03f, 38f), "infield clay", 5f);
            sb.AppendLine();

            // 4. Skipping grounder: 40 m/s, 6° down onto the outfield grass.
            yield return Grounder();

            string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../VALIDATION_PLAYMODE.md"));
#if UNITY_EDITOR
            System.IO.File.WriteAllText(path, sb.ToString());
#endif
            Debug.Log("[PlayModeChecks]\n" + sb);
        }

        IEnumerator Drop(Vector3 ground, string label, float eMat)
        {
            float h = 2f;
            Vector3 p = ground + Vector3.up * (h + BaseballSpec.BallRadius);
            var b = MakeBall(p, "drop_" + label);
            b.Launch(p, Vector3.zero, Vector3.zero);
            float impact = 0f, apex = 0f; bool bounced = false;
            for (float t = 0; t < 2.5f; t += Time.fixedDeltaTime)
            {
                float vy = b.Body.linearVelocity.y;
                yield return new WaitForFixedUpdate();
                float vy2 = b.Body.linearVelocity.y;
                if (!bounced && vy < 0f && vy2 > 0f) { bounced = true; impact = -vy; }
                if (bounced) apex = Mathf.Max(apex, b.Body.position.y - ground.y - BaseballSpec.BallRadius);
                if (bounced && vy2 < 0f && b.Body.position.y - ground.y < 0.2f) break;
            }
            float e = Mathf.Sqrt(Mathf.Max(0f, apex) / h);
            sb.AppendLine($"| {label} | {h:0.0} | {impact:0.00} | {apex:0.000} | {e:0.000} | {eMat:0.00} |");
            Destroy(b.gameObject);
        }

        IEnumerator Oblique(Vector3 ground, string label, float e, float mu, bool impactModel = true)
        {
            float v = 25f, ang = 20f * Mathf.Deg2Rad;
            Vector3 vin = new Vector3(0f, -Mathf.Sin(ang), Mathf.Cos(ang)) * v;
            // start so that it lands at 'ground'
            float tFly = 0.06f;
            Vector3 start = ground + Vector3.up * BaseballSpec.BallRadius - vin * tFly;
            var b = MakeBall(start, "oblique_" + label);
            if (!impactModel) b.ImpactModelThreshold = float.MaxValue;
            b.Launch(start, vin, Vector3.zero);
            Vector3 vBefore = vin, vAfter = vin; float spinAfter = 0f; bool done = false;
            for (float t = 0; t < 0.3f && !done; t += Time.fixedDeltaTime)
            {
                Vector3 prev = b.Body.linearVelocity;
                yield return new WaitForFixedUpdate();
                Vector3 now = b.Body.linearVelocity;
                if (prev.y < 0f && now.y > 0f) { vBefore = prev; vAfter = now; spinAfter = b.Body.angularVelocity.magnitude * BaseballSpec.RadsToRpm; done = true; }
            }
            float vt = vBefore.z, vn = -vBefore.y;
            float coulomb = vt - Mathf.Min(mu * (1f + e) * vn, vt * 2f / 7f);
            sb.AppendLine($"| {label} | {vt:0.00} | {vAfter.z:0.00} | {coulomb:0.00} | {vAfter.y:0.00} | {e * vn:0.00} | {spinAfter:0} |");
            Destroy(b.gameObject);
        }

        IEnumerator Roll(Vector3 ground, string label, float v0)
        {
            Vector3 p = ground + Vector3.up * BaseballSpec.BallRadius;
            var b = MakeBall(p, "roll_" + label);
            // rolling without slipping along +z: v = w x r  ->  w = (v0/R) about +x
            b.Launch(p, new Vector3(0f, 0f, v0), new Vector3(v0 / BaseballSpec.BallRadius, 0f, 0f));
            float t = 0f;
            Vector3 start = p;
            while (t < 30f)
            {
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
                if (t > 0.2f && b.Body.linearVelocity.magnitude < 0.05f) break;
            }
            float d = Vector3.Distance(new Vector3(start.x, 0, start.z), new Vector3(b.Body.position.x, 0, b.Body.position.z));
            sb.AppendLine($"| {label} | {v0:0} | {d:0.0} | {t:0.0} |");
            Destroy(b.gameObject);
        }

        IEnumerator Grounder()
        {
            Vector3 p = new Vector3(80f, 1f, -40f);
            var b = MakeBall(p, "grounder");
            Vector3 v = Quaternion.Euler(6f, 0f, 0f) * Vector3.forward * 40f;
            b.Launch(p, v, new Vector3(40f / BaseballSpec.BallRadius * 0.3f, 0f, 0f)); // some topspin
            int bounces = 0;
            b.Bounced += (s, pt, sp) => { if (sp > 0.6f) bounces++; };
            float t = 0f;
            while (t < 30f)
            {
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime;
                if (t > 0.5f && b.Body.linearVelocity.magnitude < 0.05f) break;
            }
            float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(b.Body.position.x, 0, b.Body.position.z));
            sb.AppendLine("## Skipping ground ball");
            sb.AppendLine();
            sb.AppendLine($"40 m/s (89 mph) launched 6° downward from 1 m onto outfield grass with topspin: {bounces} bounces, stopped after {d:0} m ({d * BaseballSpec.MToFt:0} ft) in {t:0.0} s.");
            sb.AppendLine();
            Destroy(b.gameObject);
        }
    }
}
