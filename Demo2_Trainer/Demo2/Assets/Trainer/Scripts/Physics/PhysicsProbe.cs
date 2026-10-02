using System.Collections;
using System.Text;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>Debug helper: launches a test ball and logs its state every fixed step.</summary>
    public class PhysicsProbe : MonoBehaviour
    {
        public Vector3 Start0 = new Vector3(-60f, 3f, -30f);
        public Vector3 Velocity = new Vector3(0f, -43.3f, 25f);
        public Vector3 Spin;
        public int Steps = 40;
        public int LogEvery = 1;
        public CollisionDetectionMode Mode = CollisionDetectionMode.ContinuousDynamic;

        IEnumerator Start()
        {
            var main = FindAnyObjectByType<TrainingSession>();
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "probe_ball";
            go.transform.localScale = Vector3.one * (2f * BaseballSpec.BallRadius);
            go.GetComponent<SphereCollider>().sharedMaterial = main.Ball.GetComponent<SphereCollider>().sharedMaterial;
            var rb = go.AddComponent<Rigidbody>();
            BallFlight.Configure(rb);
            rb.collisionDetectionMode = Mode;
            var b = go.AddComponent<BallFlight>();
            b.Environment = main.Environment;
            b.Hold(Start0);
            yield return new WaitForFixedUpdate();
            b.Launch(Start0, Velocity, Spin);
            rb.collisionDetectionMode = Mode;
            var sb = new StringBuilder();
            sb.AppendLine($"[Probe] mode {rb.collisionDetectionMode} kinematic {rb.isKinematic} interp {rb.interpolation}");
            b.Bounced += (s, p, v) => sb.AppendLine($"  bounce on {(s ? s.name : "null")} at {p} speed {v:0.00}");
            for (int i = 0; i < Steps; i++)
            {
                yield return new WaitForFixedUpdate();
                if (i % LogEvery == 0)
                    sb.AppendLine($"  {i,3} y {rb.position.y:0.0000} z {rb.position.z:0.000} v {rb.linearVelocity} w {rb.angularVelocity.magnitude:0.0} onGround {b.OnGround}");
            }
            Debug.Log(sb.ToString());
            Destroy(go);
            Destroy(this);
        }
    }
}
