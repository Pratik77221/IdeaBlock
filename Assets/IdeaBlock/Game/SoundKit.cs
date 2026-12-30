using UnityEngine;

namespace IdeaBlock.Game
{
    /// <summary>
    /// Every sound, made in code. A block rings when you knock on it: dull if the assumption is weak, bright if it is
    /// strong, so you can hear a plan's soft spots.
    /// </summary>
    public sealed class SoundKit : MonoBehaviour
    {
        const int Rate = 44100;
        // Pitch, length in seconds and loudness of the three tones in each knock, from weak to strong.
        static readonly float[][] Ring =
        {
            null,
            new[] { 210, .16f, .42f, 372, .10f, .26f, 590, .06f, .14f },
            new[] { 262, .13f, .45f, 455, .08f, .28f, 720, .05f, .16f },
            new[] { 420, .10f, .48f, 790, .06f, .28f, 1210, .04f, .15f },
            new[] { 540, .09f, .50f, 1010, .06f, .30f, 1560, .035f, .17f },
            new[] { 640, .10f, .52f, 1230, .06f, .30f, 1940, .035f, .18f },
        };

        readonly AudioClip[] knocks = new AudioClip[6];
        AudioClip creak, crack, rumble, click;
        readonly AudioSource[] voices = new AudioSource[10];
        int next;
        float quietUntil;

        void Awake()
        {
            for (int s = 1; s <= 5; s++)
            {
                var r = Ring[s];
                knocks[s] = Clip("Knock " + s, .25f, t =>
                {
                    float v = 0;
                    for (int i = 0; i < 9; i += 3) v += Mathf.Sin(2 * Mathf.PI * r[i] * t) * r[i + 2] * Fade(t, r[i + 1]);
                    return v + Noise() * .25f * Fade(t, .012f);
                });
            }
            float low = 0;
            creak = Clip("Creak", .5f, t =>
            {
                float pitch = 95 + 35 * Mathf.Sin(t * 9);
                float saw = Mathf.Repeat(t * pitch, 1) * 2 - 1;
                low += (saw * (.5f + .5f * Noise()) - low) * .12f;
                return low * Mathf.Sin(Mathf.PI * t / .5f) * .9f;
            });
            crack = Clip("Crack", .4f, t => Noise() * Fade(t, .05f) * .8f + Mathf.Sin(2 * Mathf.PI * 150 * t) * Fade(t, .18f) * .6f + (t > .06f ? Noise() * Fade(t - .06f, .04f) * .5f : 0));
            low = 0;
            rumble = Clip("Rumble", 1.8f, t => { low += (Noise() - low) * .035f; return low * 3.2f * Fade(t, 1.3f); });
            click = Clip("Click", .06f, t => Mathf.Sin(2 * Mathf.PI * 880 * t) * .3f * Fade(t, .03f));

            for (int i = 0; i < voices.Length; i++)
            {
                var go = new GameObject("Voice");
                go.transform.SetParent(transform);
                voices[i] = go.AddComponent<AudioSource>();
                voices[i].spatialBlend = 1;
                voices[i].minDistance = .8f;
                voices[i].playOnAwake = false;
            }
        }

        static float Fade(float t, float length) => Mathf.Min(1, t / .002f) * Mathf.Exp(-6.9f * t / length);
        static float Noise() => Random.Range(-1f, 1f);

        static AudioClip Clip(string name, float seconds, System.Func<float, float> wave)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave((float)i / Rate), -1, 1);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void Play(AudioClip clip, Vector3 at, float volume, float pitch = 1)
        {
            var voice = voices[next++ % voices.Length];
            voice.transform.position = at;
            voice.clip = clip;
            voice.volume = volume;
            voice.pitch = pitch;
            voice.Play();
        }

        public void Knock(int strength, Vector3 at, float volume = 1) => Play(knocks[strength], at, volume);
        public void Creak(Vector3 at, float volume) => Play(creak, at, volume, Random.Range(.85f, 1.15f));
        public void Crack(Vector3 at) => Play(crack, at, 1);
        public void Rumble(Vector3 at) => Play(rumble, at, 1);
        public void Click(Vector3 at) => Play(click, at, .5f);

        public void Land(Vector3 at, float speed)
        {
            if (Time.time < quietUntil) return;
            quietUntil = Time.time + .03f;
            Play(knocks[Random.Range(2, 5)], at, Mathf.Clamp01(speed / 4), Random.Range(.8f, 1.1f));
        }
    }
}
