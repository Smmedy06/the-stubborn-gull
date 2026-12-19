using System.Collections.Generic;
using UnityEngine;

namespace StubbornGull
{
    public enum Sfx { Cannon, Hit, Splash, Thud, Sink, Coin, Click, Sail, Wind, Chart, Fanfare, Fail }

    /// <summary>
    /// Singleton sound manager. All effects are synthesised at startup, so the game needs no
    /// audio files. Sounds far from the camera are quieter.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        const int Rate = 44100;
        readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        AudioSource ambience;
        int next;
        public float MasterVolume = 0.8f;

        public static void EnsureInstance()
        {
            if (Instance != null) return;
            var go = new GameObject("[AudioManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<AudioManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            for (int i = 0; i < 12; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                voices.Add(s);
            }
            Generate();
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.clip = MakeOcean();
            ambience.loop = true;
            ambience.volume = 0.35f * MasterVolume;
            ambience.Play();
        }

        public static void Play(Sfx sfx, Vector2 at, float volume = 1f)
        {
            if (Instance == null) return;
            var cam = Camera.main;
            float atten = 1f;
            if (cam != null)
            {
                float d = Vector2.Distance(cam.transform.position, at);
                atten = Mathf.Clamp01(1f - (d - 8f) / 22f);
            }
            Instance.PlayClip(sfx, volume * atten);
        }

        public static void Play(Sfx sfx) { if (Instance != null) Instance.PlayClip(sfx, 1f); }

        void PlayClip(Sfx sfx, float volume)
        {
            if (volume <= 0.01f || !clips.TryGetValue(sfx, out var clip)) return;
            var v = voices[next];
            next = (next + 1) % voices.Count;
            v.pitch = Random.Range(0.92f, 1.08f);
            v.PlayOneShot(clip, volume * MasterVolume);
        }

        // ------------------------------------------------------------------ synthesis

        static float Noise(ref uint seed)
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return (seed & 0xFFFF) / 32768f - 1f;
        }

        AudioClip Clip(string name, float[] data)
        {
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        void Generate()
        {
            clips[Sfx.Cannon] = Boom(0.9f, 55f, 7f, 0.12f, 0.95f);
            clips[Sfx.Hit] = Crunch();
            clips[Sfx.Splash] = NoiseBurst(0.5f, 0.35f, 10f, 0.6f);
            clips[Sfx.Thud] = Boom(0.35f, 70f, 14f, 0.25f, 0.8f);
            clips[Sfx.Sink] = Sink();
            clips[Sfx.Coin] = Tones(new[] { 988f, 1319f }, 0.09f, 0.5f);
            clips[Sfx.Click] = Tones(new[] { 660f }, 0.05f, 0.35f);
            clips[Sfx.Sail] = NoiseBurst(0.35f, 0.15f, 6f, 0.4f);
            clips[Sfx.Wind] = Gust();
            clips[Sfx.Chart] = Tones(new[] { 523f, 659f, 784f, 1047f }, 0.13f, 0.45f);
            clips[Sfx.Fanfare] = Tones(new[] { 392f, 523f, 659f, 784f, 659f, 784f, 1047f }, 0.18f, 0.45f);
            clips[Sfx.Fail] = Tones(new[] { 392f, 349f, 311f, 262f }, 0.25f, 0.45f);
        }

        AudioClip Boom(float dur, float freq, float decay, float noiseCut, float vol)
        {
            int n = (int)(dur * Rate);
            var d = new float[n];
            uint seed = 12345;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(ref seed) - lp) * noiseCut;
                float env = Mathf.Exp(-t * decay);
                float body = Mathf.Sin(2 * Mathf.PI * freq * t * (1f - t * 0.4f)) * Mathf.Exp(-t * decay * 0.8f);
                d[i] = (lp * 1.6f * env + body * 0.8f) * vol * Mathf.Clamp01(t * 400f);
            }
            return Clip("boom", d);
        }

        AudioClip Crunch()
        {
            int n = (int)(0.35f * Rate);
            var d = new float[n];
            uint seed = 777;
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(ref seed) - lp) * 0.35f;
                float crackle = (i % 900 < 250) ? 1f : 0.4f;
                d[i] = lp * crackle * Mathf.Exp(-t * 11f) * 0.9f + Mathf.Sin(2 * Mathf.PI * 110 * t) * Mathf.Exp(-t * 20f) * 0.5f;
            }
            return Clip("crunch", d);
        }

        AudioClip NoiseBurst(float dur, float cut, float decay, float vol)
        {
            int n = (int)(dur * Rate);
            var d = new float[n];
            uint seed = 4242;
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(ref seed) - lp) * cut;
                float env = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * decay);
                d[i] = lp * env * vol * 1.5f;
            }
            return Clip("noise", d);
        }

        AudioClip Sink()
        {
            int n = (int)(1.6f * Rate);
            var d = new float[n];
            uint seed = 99;
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(ref seed) - lp) * 0.05f;
                float bubbles = Mathf.Sin(2 * Mathf.PI * (180 + 60 * Mathf.Sin(t * 40)) * t) * 0.15f * Mathf.Exp(-t * 2f);
                d[i] = (lp * 2.2f + bubbles) * Mathf.Exp(-t * 1.8f) * Mathf.Clamp01(t * 30f);
            }
            return Clip("sink", d);
        }

        AudioClip Gust()
        {
            int n = (int)(2.2f * Rate);
            var d = new float[n];
            uint seed = 31337;
            float lp = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float cut = 0.02f + 0.05f * Mathf.Sin(t / 2.2f * Mathf.PI);
                lp += (Noise(ref seed) - lp) * cut;
                lp2 += (lp - lp2) * 0.3f;
                d[i] = lp2 * 5f * Mathf.Sin(t / 2.2f * Mathf.PI) * 0.6f;
            }
            return Clip("gust", d);
        }

        AudioClip Tones(float[] notes, float noteLen, float vol)
        {
            int per = (int)(noteLen * Rate);
            var d = new float[per * notes.Length + Rate / 5];
            for (int k = 0; k < notes.Length; k++)
            for (int i = 0; i < per + Rate / 5 && k * per + i < d.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 7f);
                float s = Mathf.Sin(2 * Mathf.PI * notes[k] * t) + 0.3f * Mathf.Sin(4 * Mathf.PI * notes[k] * t);
                d[k * per + i] += s * env * vol * 0.6f;
            }
            return Clip("tones", d);
        }

        AudioClip MakeOcean()
        {
            int n = Rate * 8;
            var d = new float[n];
            uint seed = 2024;
            float lp = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += (Noise(ref seed) - lp) * 0.04f;
                lp2 += (lp - lp2) * 0.2f;
                float swell = 0.55f + 0.45f * Mathf.Sin(t / 8f * Mathf.PI * 2f * 2f); // two swells per loop
                d[i] = lp2 * 3.2f * swell;
            }
            // Cross-fade the loop seam.
            int fade = Rate / 2;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] = d[i] * k + d[n - fade + i] * (1f - k);
            }
            var c = AudioClip.Create("ocean", n - fade, 1, Rate, false);
            var trimmed = new float[n - fade];
            System.Array.Copy(d, trimmed, n - fade);
            c.SetData(trimmed, 0);
            return c;
        }
    }
}
