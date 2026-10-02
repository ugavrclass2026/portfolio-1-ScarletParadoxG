using System.Collections.Generic;
using UnityEngine;

namespace BattingTrainer
{
    /// <summary>
    /// Spatialised 3D audio. Every source is a world-positioned AudioSource with spatialBlend = 1
    /// (distance attenuation + panning relative to the head-tracked AudioListener) and Doppler:
    ///  * the ball carries a looping air-rush source whose loudness/pitch follow its airspeed, so the
    ///    approach of a pitch is heard coming from the machine and sweeping past the batter;
    ///  * the bat crack plays at the contact point, bounce thuds where the ball lands, the machine hums
    ///    and thumps at the machine, the fence clangs where it is struck;
    ///  * ambience: wind beds in the trees around the field (louder with stronger wind) and birds.
    /// </summary>
    public class TrainerAudio : MonoBehaviour
    {
        public BallFlight Ball;
        public TrackedBat Bat;
        public PitchingMachine Machine;
        public FieldEnvironment Environment;
        public Transform[] AmbientPoints;

        AudioClip crackSweet, crackDull, whoosh, thump, hum, thudGrass, thudDirt, fence, net, beep, beepGo, chimeGood, chimeBad, wind;
        AudioClip[] birds;
        AudioSource ballSource, humSource;
        readonly List<AudioSource> windSources = new List<AudioSource>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        int poolNext;
        float nextBird;

        void Start()
        {
            crackSweet = ProceduralClips.BatCrack(true);
            crackDull = ProceduralClips.BatCrack(false);
            whoosh = ProceduralClips.Whoosh();
            thump = ProceduralClips.MachineThump();
            hum = ProceduralClips.MachineHum();
            thudGrass = ProceduralClips.GroundThud(false);
            thudDirt = ProceduralClips.GroundThud(true);
            fence = ProceduralClips.FenceClang();
            net = ProceduralClips.NetCatch();
            beep = ProceduralClips.Beep(880f, 0.12f);
            beepGo = ProceduralClips.Beep(1320f, 0.2f);
            chimeGood = ProceduralClips.Chime(true);
            chimeBad = ProceduralClips.Chime(false);
            wind = ProceduralClips.WindLoop();
            birds = new[] { ProceduralClips.BirdChirp(1), ProceduralClips.BirdChirp(2), ProceduralClips.BirdChirp(3) };

            for (int i = 0; i < 12; i++)
            {
                var go = new GameObject($"Sfx3D_{i}");
                go.transform.SetParent(transform, false);
                pool.Add(Make3D(go, null, false, 2f, 120f));
            }

            if (Ball != null)
            {
                ballSource = Make3D(Ball.gameObject, whoosh, true, 0.6f, 40f);
                ballSource.volume = 0f;
                ballSource.dopplerLevel = 1f;
                ballSource.Play();
                Ball.Bounced += OnBounce;
            }
            if (Machine != null)
            {
                humSource = Make3D(Machine.gameObject, hum, true, 1.5f, 40f);
                humSource.volume = 0f;
                humSource.Play();
                Machine.Pitched += _ => PlayAt(thump, Machine.ReleasePoint, 1f, Random.Range(0.95f, 1.05f));
            }
            if (Bat != null) Bat.Contact += OnContact;

            if (AmbientPoints != null)
            {
                foreach (var p in AmbientPoints)
                {
                    var s = Make3D(p.gameObject, wind, true, 8f, 150f);
                    s.time = Random.Range(0f, wind.length);
                    s.volume = 0.15f;
                    s.Play();
                    windSources.Add(s);
                }
            }
            nextBird = Time.time + 3f;
        }

        public static AudioSource Make3D(GameObject host, AudioClip clip, bool loop, float minDist, float maxDist)
        {
            var s = host.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.spatialBlend = 1f;                     // fully 3D
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = minDist;
            s.maxDistance = maxDist;
            s.dopplerLevel = 0.5f;
            s.spread = 0f;
            s.spatialize = true;                     // uses an HRTF spatializer plugin when one is selected
            return s;
        }

        public void PlayAt(AudioClip clip, Vector3 pos, float volume, float pitch = 1f, float minDist = 2f)
        {
            if (clip == null) return;
            var s = pool[poolNext];
            poolNext = (poolNext + 1) % pool.Count;
            s.transform.position = pos;
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume);
            s.pitch = pitch;
            s.minDistance = minDist;
            s.Play();
        }

        void OnContact(ContactReport c)
        {
            float rel = (c.BallVelocityIn - c.BatPointVelocity).magnitude;
            bool sweet = c.Cor > 0.42f;
            PlayAt(sweet ? crackSweet : crackDull, c.Point, Mathf.Clamp01(rel / 50f) * 0.8f + 0.2f, Random.Range(0.96f, 1.04f), 3f);
        }

        void OnBounce(SurfaceProperties surf, Vector3 point, float speed)
        {
            if (speed < 0.6f) return;
            float vol = Mathf.Clamp01(speed / 25f);
            var kind = surf != null ? surf.Kind : SurfaceKind.Other;
            switch (kind)
            {
                case SurfaceKind.Fence: PlayAt(fence, point, 0.3f + 0.7f * vol, Random.Range(0.95f, 1.05f), 4f); break;
                case SurfaceKind.Net: PlayAt(net, point, 0.3f + 0.7f * vol, 1f, 2f); break;
                case SurfaceKind.Dirt:
                case SurfaceKind.WarningTrack: PlayAt(thudDirt, point, vol, Random.Range(0.9f, 1.1f), 2f); break;
                default: PlayAt(thudGrass, point, vol, Random.Range(0.9f, 1.1f), 2f); break;
            }
        }

        public void Countdown(bool go) => PlayAt(go ? beepGo : beep, Machine != null ? Machine.ReleasePoint + Vector3.up * 0.4f : Vector3.zero, 0.5f);
        public void Chime(bool good, Vector3 at) => PlayAt(good ? chimeGood : chimeBad, at, 0.7f, 1f, 6f);

        void Update()
        {
            if (ballSource != null && Ball != null)
            {
                float speed = Ball.Body.isKinematic ? 0f : Ball.LastAero.Airspeed;
                // Aerodynamic noise power grows steeply with speed; a simple v^2 loudness law suffices here.
                float target = Mathf.Clamp01(speed * speed / (45f * 45f));
                ballSource.volume = Mathf.Lerp(ballSource.volume, target, 0.5f);
                ballSource.pitch = 0.7f + speed / 60f;
            }
            if (humSource != null && Machine != null)
            {
                float rpm = Machine.WheelRpmAverage;
                humSource.volume = Mathf.Clamp01(rpm / 2000f) * 0.35f;
                humSource.pitch = 0.5f + rpm / 2200f;
            }
            if (Environment != null)
            {
                float w = Environment.GustWindRef.magnitude;
                foreach (var s in windSources)
                {
                    s.volume = 0.08f + Mathf.Clamp01(w / 8f) * 0.5f;
                    s.pitch = 0.85f + Mathf.Clamp01(w / 10f) * 0.3f;
                }
            }
            if (Time.time > nextBird && AmbientPoints != null && AmbientPoints.Length > 0)
            {
                var p = AmbientPoints[Random.Range(0, AmbientPoints.Length)];
                PlayAt(birds[Random.Range(0, birds.Length)], p.position + Random.insideUnitSphere * 6f + Vector3.up * 4f, 0.35f, Random.Range(0.9f, 1.15f), 6f);
                nextBird = Time.time + Random.Range(4f, 11f);
            }
        }
    }
}
