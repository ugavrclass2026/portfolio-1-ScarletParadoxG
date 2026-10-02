using UnityEngine;

namespace BattingTrainer
{
    /// <summary>Points a flag downwind and lifts it with wind speed (visual cue for the wind).</summary>
    public class WindIndicator : MonoBehaviour
    {
        public FieldEnvironment Environment;
        public float FullSpeed = 6f;   // m/s at which the flag stands straight out

        void Update()
        {
            if (Environment == null) return;
            Vector3 w = Environment.Wind;
            float lift = Mathf.Clamp01(w.magnitude / FullSpeed);
            Vector3 dir = w.sqrMagnitude > 0.01f ? w.normalized : Vector3.forward;
            float flutter = Mathf.Sin(Time.time * 6f) * 6f * lift;
            Quaternion target = Quaternion.LookRotation(dir, Vector3.up)
                              * Quaternion.Euler(Mathf.Lerp(80f, 5f, lift), flutter, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, Time.deltaTime * 4f);
        }
    }
}
