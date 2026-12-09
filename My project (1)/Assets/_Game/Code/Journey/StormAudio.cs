using UnityEngine;

namespace Game.Journey
{
    /// <summary>
    /// Черновой синтезированный звук: ветер нарастает, птицы смолкают, рация трещит.
    /// Настоящие записи — на этапе звука.
    /// </summary>
    [RequireComponent(typeof(Radio))]
    public class StormAudio : MonoBehaviour
    {
        const int Rate = 22050;

        [SerializeField] float calmWind = 0.04f;
        [SerializeField] float stormWind = 0.7f;
        [SerializeField] float birdsVolume = 0.2f;
        [SerializeField] float staticVolume = 0.25f;

        Radio radio;
        AudioSource wind, birds, noise;
        int heard;

        void Awake()
        {
            radio = GetComponent<Radio>();
            wind = Source(Wind(), true);
            birds = Source(Birds(), true);
            noise = Source(Static(), false);
        }

        void Update()
        {
            var storm = Storm.Current;
            var view = Camera.main;
            if (storm == null || !storm.IsSpawned || view == null)
            {
                wind.volume = birds.volume = 0f;
                return;
            }

            var config = storm.Config;
            float gap = storm.Gap(view.transform.position);
            if (storm.IsSheltered) gap = config.hearAt;
            float force = Mathf.InverseLerp(config.hearAt, -config.fullDepth * 0.3f, gap);

            wind.volume = Mathf.Lerp(wind.volume, Mathf.Lerp(calmWind, stormWind, force), 2f * Time.deltaTime);
            wind.pitch = Mathf.Lerp(0.8f, 1.3f, force) + (Mathf.PerlinNoise(Time.time * 0.5f, 1f) - 0.5f) * 0.3f * force;
            birds.volume = Mathf.MoveTowards(birds.volume, gap > config.hearAt ? birdsVolume : 0f, 0.1f * Time.deltaTime);

            if (radio.Spoken == heard) return;
            heard = radio.Spoken;
            noise.volume = staticVolume * Mathf.Lerp(0.5f, 1.5f, force);
            noise.Play();
        }

        AudioSource Source(AudioClip clip, bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.volume = 0f;
            source.playOnAwake = false;
            if (loop) source.Play();
            return source;
        }

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Wind()
        {
            var data = new float[Rate * 4];
            var random = new System.Random(1);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                low += ((float)random.NextDouble() * 2f - 1f - low) * 0.06f;
                // К краям петли тише, чтобы не щёлкала.
                float edge = Mathf.Clamp01(Mathf.Min(i, data.Length - i) / (Rate * 0.1f));
                data[i] = low * 2.5f * Mathf.Lerp(0.8f, 1f, edge);
            }
            return Clip("Wind", data);
        }

        static AudioClip Birds()
        {
            var data = new float[Rate * 7];
            var random = new System.Random(2);
            for (int chirp = 0; chirp < 9; chirp++)
            {
                int start = random.Next(0, data.Length - Rate);
                float tone = 2200f + random.Next(0, 1600);
                int length = Rate / 12;
                float phase = 0f;
                for (int i = 0; i < length; i++)
                {
                    float t = i / (float)length;
                    phase += (tone + 700f * Mathf.Sin(t * Mathf.PI * 3f)) / Rate;
                    data[start + i] += Mathf.Sin(phase * 2f * Mathf.PI) * Mathf.Sin(t * Mathf.PI) * 0.4f;
                }
            }
            return Clip("Birds", data);
        }

        static AudioClip Static()
        {
            var data = new float[Rate / 2];
            var random = new System.Random(3);
            for (int i = 0; i < data.Length; i++)
            {
                float crackle = random.NextDouble() < 0.03 ? 1f : 0.2f;
                data[i] = ((float)random.NextDouble() * 2f - 1f) * crackle * Mathf.Sin(Mathf.PI * i / data.Length);
            }
            return Clip("Static", data);
        }
    }
}
