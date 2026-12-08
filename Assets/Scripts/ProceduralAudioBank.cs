using UnityEngine;

namespace RopuchNightShift
{
    /// <summary>
    /// Generates lightweight procedural horror and store SFX clips at startup so all interactions
    /// and psychological cues have crisp audio without relying on external audio packs.
    /// </summary>
    public class ProceduralAudioBank : MonoBehaviour
    {
        public static ProceduralAudioBank Instance { get; private set; }

        public AudioClip FluorescentHumClip { get; private set; }
        public AudioClip ForestWindClip { get; private set; }
        public AudioClip DoorChimeClip { get; private set; }
        public AudioClip CashRegisterClip { get; private set; }
        public AudioClip SizzleClip { get; private set; }
        public AudioClip MopClip { get; private set; }
        public AudioClip ClickClip { get; private set; }
        public AudioClip FootstepClip { get; private set; }
        public AudioClip WindowKnockClip { get; private set; }
        public AudioClip BreathingClip { get; private set; }
        public AudioClip CrunchHorrorClip { get; private set; }
        public AudioClip HeartbeatClip { get; private set; }
        public AudioClip JumpscareStaticClip { get; private set; }
        public AudioClip RepelHissClip { get; private set; }
        public AudioClip AlertBeepClip { get; private set; }
        public AudioClip DoorCreakClip { get; private set; }
        public AudioClip MonsterRoarClip { get; private set; }
        public AudioClip MuffledCrunchClip { get; private set; }
        public AudioClip MorningChimeClip { get; private set; }

        private AudioSource _sfxSource;
        private AudioSource _ambientHumSource;
        private AudioSource _ambientWindSource;
        private AudioSource _heartbeatSource;

        private const int SampleRate = 22050;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            GenerateAllClips();
            SetupSources();
        }

        private void SetupSources()
        {
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _ambientHumSource = gameObject.AddComponent<AudioSource>();
            _ambientHumSource.clip = FluorescentHumClip;
            _ambientHumSource.loop = true;
            _ambientHumSource.volume = 0.08f;
            _ambientHumSource.spatialBlend = 0f;
            _ambientHumSource.Play();

            _ambientWindSource = gameObject.AddComponent<AudioSource>();
            _ambientWindSource.clip = ForestWindClip;
            _ambientWindSource.loop = true;
            _ambientWindSource.volume = 0.06f;
            _ambientWindSource.spatialBlend = 0f;
            _ambientWindSource.Play();

            _heartbeatSource = gameObject.AddComponent<AudioSource>();
            _heartbeatSource.clip = HeartbeatClip;
            _heartbeatSource.loop = true;
            _heartbeatSource.volume = 0f;
            _heartbeatSource.spatialBlend = 0f;
            _heartbeatSource.Play();
        }

        public void UpdateAmbientIntensity(float threatNormalized, bool inBackroom)
        {
            if (_ambientHumSource != null)
            {
                _ambientHumSource.volume = Mathf.Lerp(0.08f, 0.14f, threatNormalized);
                _ambientHumSource.pitch = Mathf.Lerp(1f, 0.88f, threatNormalized);
            }
            if (_ambientWindSource != null)
            {
                _ambientWindSource.volume = Mathf.Lerp(0.06f, 0.22f, threatNormalized);
            }
            if (_heartbeatSource != null)
            {
                float targetHeart = inBackroom ? Mathf.Max(0.35f, threatNormalized * 0.65f) : (threatNormalized > 0.45f ? (threatNormalized - 0.45f) * 0.9f : 0f);
                _heartbeatSource.volume = Mathf.MoveTowards(_heartbeatSource.volume, targetHeart, Time.deltaTime * 0.5f);
                _heartbeatSource.pitch = Mathf.Lerp(0.95f, 1.35f, threatNormalized);
            }
        }

        public void PlayOneShot(AudioClip clip, float volume = 0.7f, float pitchJitter = 0.05f)
        {
            if (clip == null || _sfxSource == null) return;
            _sfxSource.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            _sfxSource.PlayOneShot(clip, volume);
        }

        public void PlayAtPoint(AudioClip clip, Vector3 position, float volume = 0.75f)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        private void GenerateAllClips()
        {
            FluorescentHumClip = BuildClip("FluorescentHum", 2.0f, (t, dur) =>
            {
                float hum = Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.35f
                          + Mathf.Sin(2f * Mathf.PI * 200f * t) * 0.12f
                          + Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.2f;
                return hum * 0.25f;
            });

            ForestWindClip = BuildFilteredNoiseClip("ForestWind", 3.0f, 0.03f, 0.25f);

            DoorChimeClip = BuildClip("DoorChime", 0.9f, (t, dur) =>
            {
                float note1 = t < 0.3f ? Mathf.Sin(2f * Mathf.PI * 880f * t) * Mathf.Exp(-t * 7f) : 0f;
                float note2 = t >= 0.22f ? Mathf.Sin(2f * Mathf.PI * 660f * (t - 0.22f)) * Mathf.Exp(-(t - 0.22f) * 5.5f) : 0f;
                return (note1 + note2) * 0.45f;
            });

            CashRegisterClip = BuildClip("CashRegister", 0.65f, (t, dur) =>
            {
                float bell = Mathf.Sin(2f * Mathf.PI * 1760f * t) * Mathf.Exp(-t * 8f)
                           + Mathf.Sin(2f * Mathf.PI * 2640f * t) * 0.4f * Mathf.Exp(-t * 10f);
                float mech = t < 0.08f ? (Random.value * 2f - 1f) * 0.3f : 0f;
                return (bell * 0.4f + mech) * 0.7f;
            });

            SizzleClip = BuildFilteredNoiseClip("FryerSizzle", 1.2f, 0.35f, 0.35f);

            MopClip = BuildFilteredNoiseClip("MopScrub", 0.45f, 0.15f, 0.4f);

            ClickClip = BuildClip("SwitchClick", 0.07f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 65f);
                return (Mathf.Sin(2f * Mathf.PI * 1400f * t) + (Random.value * 2f - 1f) * 0.5f) * env * 0.5f;
            });

            FootstepClip = BuildClip("Footstep", 0.11f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 36f);
                float thump = Mathf.Sin(2f * Mathf.PI * 110f * t * (1f - t * 3f));
                return (thump * 0.6f + (Random.value * 2f - 1f) * 0.25f) * env * 0.4f;
            });

            WindowKnockClip = BuildClip("WindowKnock", 0.75f, (t, dur) =>
            {
                float sum = 0f;
                float[] knocks = { 0.02f, 0.22f, 0.44f };
                foreach (float k in knocks)
                {
                    if (t >= k && t < k + 0.12f)
                    {
                        float lt = t - k;
                        float env = Mathf.Exp(-lt * 42f);
                        sum += (Mathf.Sin(2f * Mathf.PI * 165f * lt) * 0.7f + Mathf.Sin(2f * Mathf.PI * 330f * lt) * 0.3f) * env;
                    }
                }
                return sum * 0.85f;
            });

            BreathingClip = BuildClip("HeavyBreathing", 1.8f, (t, dur) =>
            {
                float breathEnv = Mathf.Sin(Mathf.PI * t / dur);
                breathEnv *= breathEnv;
                float noise = (Random.value * 2f - 1f);
                float rasp = Mathf.Sin(2f * Mathf.PI * 95f * t) * 0.2f;
                return (noise * 0.35f + rasp) * breathEnv * 0.55f;
            });

            CrunchHorrorClip = BuildClip("CrunchHorror", 0.9f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 3.5f);
                float sub = Mathf.Sin(2f * Mathf.PI * (65f - 25f * t) * t) * 0.65f;
                float grit = (Random.value * 2f - 1f) * (Mathf.Sin(2f * Mathf.PI * 34f * t) * 0.5f + 0.5f);
                return Mathf.Clamp((sub + grit * 0.6f) * env, -1f, 1f);
            });

            HeartbeatClip = BuildClip("Heartbeat", 0.95f, (t, dur) =>
            {
                float b1 = t < 0.16f ? Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-t * 22f) : 0f;
                float b2 = (t >= 0.22f && t < 0.38f) ? Mathf.Sin(2f * Mathf.PI * 46f * (t - 0.22f)) * Mathf.Exp(-(t - 0.22f) * 24f) * 0.75f : 0f;
                return (b1 + b2) * 0.9f;
            });

            JumpscareStaticClip = BuildClip("JumpscareStatic", 1.5f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 1.4f);
                float scream = Mathf.Sin(2f * Mathf.PI * (240f + Mathf.Sin(t * 48f) * 90f) * t) * 0.5f
                             + Mathf.Sin(2f * Mathf.PI * 115f * t) * 0.4f;
                float noise = (Random.value * 2f - 1f) * 0.7f;
                return Mathf.Clamp((scream + noise) * env, -1f, 1f);
            });

            RepelHissClip = BuildClip("RepelHiss", 0.55f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 5f);
                float hiss = (Random.value * 2f - 1f) * 0.5f;
                float drop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(420f, 110f, t / dur) * t) * 0.35f;
                return (hiss + drop) * env;
            });

            AlertBeepClip = BuildClip("AlertBeep", 0.25f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 12f);
                return Mathf.Sin(2f * Mathf.PI * 520f * t) * env * 0.4f;
            });

            DoorCreakClip = BuildClip("DoorCreak", 0.55f, (t, dur) =>
            {
                float env = Mathf.Sin(Mathf.PI * t / dur);
                float freq = Mathf.Lerp(210f, 340f, t / dur) + Mathf.Sin(t * 32f) * 28f;
                float squeak = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f
                             + Mathf.Sin(2f * Mathf.PI * freq * 2.03f * t) * 0.22f;
                float wood = (Random.value * 2f - 1f) * 0.14f;
                return Mathf.Clamp((squeak + wood) * env * 0.55f, -1f, 1f);
            });

            MonsterRoarClip = BuildClip("MonsterRoar", 1.9f, (t, dur) =>
            {
                float attack = Mathf.Clamp01(t / 0.08f);
                float decay = Mathf.Exp(-t * 1.15f);
                float f1 = Mathf.Lerp(145f, 62f, t / dur) + Mathf.Sin(t * 42f) * 18f;
                float growl = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.6f
                            + Mathf.Sin(2f * Mathf.PI * (f1 * 1.52f) * t) * 0.4f
                            + Mathf.Sin(2f * Mathf.PI * (f1 * 3.1f) * t) * 0.25f;
                float rasp = (Random.value * 2f - 1f) * (0.45f + 0.35f * Mathf.Sin(t * 58f));
                return Mathf.Clamp((float)System.Math.Tanh((growl + rasp) * 1.7f) * attack * decay, -1f, 1f);
            });

            MuffledCrunchClip = BuildClip("MuffledCrunch", 1.8f, (t, dur) =>
            {
                float env = Mathf.Sin(Mathf.PI * t / dur);
                float pulse = Mathf.Pow(Mathf.Abs(Mathf.Sin(Mathf.PI * t * 2.2f)), 3f);
                float low = Mathf.Sin(2f * Mathf.PI * (55f + Mathf.Sin(t * 19f) * 12f) * t) * 0.65f;
                float crunch = (Random.value * 2f - 1f) * 0.45f * pulse;
                return Mathf.Clamp((low + crunch) * env * 0.8f, -1f, 1f);
            });

            MorningChimeClip = BuildClip("MorningChime", 1.6f, (t, dur) =>
            {
                float c1 = Mathf.Sin(2f * Mathf.PI * 523.25f * t) * Mathf.Exp(-t * 2.2f);
                float c2 = t > 0.25f ? Mathf.Sin(2f * Mathf.PI * 659.25f * (t - 0.25f)) * Mathf.Exp(-(t - 0.25f) * 2.2f) : 0f;
                float c3 = t > 0.50f ? Mathf.Sin(2f * Mathf.PI * 783.99f * (t - 0.50f)) * Mathf.Exp(-(t - 0.50f) * 2.0f) : 0f;
                return (c1 + c2 + c3) * 0.35f;
            });
        }

        private AudioClip BuildClip(string clipName, float duration, System.Func<float, float, float> sampleFunc)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(sampleFunc(t, duration), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip BuildFilteredNoiseClip(string clipName, float duration, float smoothing, float gain)
        {
            int samples = Mathf.Max(1, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[samples];
            float prev = 0f;
            for (int i = 0; i < samples; i++)
            {
                float white = Random.value * 2f - 1f;
                prev = Mathf.Lerp(prev, white, smoothing);
                float t = i / (float)SampleRate;
                float fade = Mathf.Clamp01(Mathf.Min(t / 0.1f, (duration - t) / 0.1f));
                data[i] = Mathf.Clamp(prev * gain * fade, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
