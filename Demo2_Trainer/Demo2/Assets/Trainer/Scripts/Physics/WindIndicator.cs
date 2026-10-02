using UnityEngine;

namespace BattingTrainer
{
    /// <summary>Points a flag/windsock downwind and lifts it with wind speed (visual cue for the wind system).</summary>
    public class WindIndicator : MonoBehaviour
    {
        public FieldEnvironment Environment;
        [Tooltip("Wind speed (m/s) at which the flag stands straight out.")]
        public float FullSpeed = 7f;
        public float Height = 10f;

        void Update()
        {
            if (Environment == null) return;
            Vector3 w = Environment.LiveAir.WindAt(Height);
            float speed = w.magnitude;
            float lift = Mathf.Clamp01(speed / FullSpeed);
            Vector3 dir = speed > 0.05f ? w / speed : Vector3.forward;
            // flutter
            float flutter = Mathf.Sin(Time.time * (3f + speed)) * 6f * lift;
            Quaternion yaw = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z), Vector3.up) * Quaternion.Euler(0f, flutter, 0f);
            Quaternion droop = Quaternion.Euler(Mathf.Lerp(80f, 5f, lift), 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, yaw * droop, 1f - Mathf.Exp(-Time.deltaTime * 4f));
        }
    }
}
