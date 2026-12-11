using UnityEngine;

namespace Handball
{
    /// <summary>効果音をその場で合成する（音声ファイルを持たずに済ませる）。</summary>
    public class Sfx : MonoBehaviour
    {
        AudioSource src;
        AudioClip whistle, net, post, save, cheer, groan, thud;
        const int Rate = 22050;

        void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            whistle = Make("whistle", 0.45f, (t, i) => Mathf.Sin(2 * Mathf.PI * 3150f * t) * (0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * 38f * t)) * Env(t, 0.45f, 0.02f, 0.08f) * 0.5f);
            net = Make("net", 0.35f, (t, i) => Noise(i) * Mathf.Exp(-t * 9f) * 0.6f);
            post = Make("post", 0.7f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 880f * t) + 0.6f * Mathf.Sin(2 * Mathf.PI * 1320f * t)) * Mathf.Exp(-t * 6f) * 0.35f);
            save = Make("save", 0.18f, (t, i) => (Noise(i) * 0.6f + Mathf.Sin(2 * Mathf.PI * 140f * t)) * Mathf.Exp(-t * 25f) * 0.7f);
            thud = Make("thud", 0.12f, (t, i) => Mathf.Sin(2 * Mathf.PI * 90f * t) * Mathf.Exp(-t * 35f) * 0.8f);
            cheer = Make("cheer", 1.8f, (t, i) => Smooth(i, 6) * Env(t, 1.8f, 0.25f, 0.9f) * 0.45f);
            groan = Make("groan", 1.1f, (t, i) => Smooth(i, 14) * Env(t, 1.1f, 0.1f, 0.6f) * 0.35f);
        }

        static float Env(float t, float len, float attack, float release)
        {
            if (t < attack) return t / attack;
            if (t > len - release) return Mathf.Clamp01((len - t) / release);
            return 1f;
        }

        static uint seed = 12345;
        static float Noise(int i)
        {
            seed = seed * 1664525u + 1013904223u;
            return ((seed >> 8) & 0xFFFF) / 32768f - 1f;
        }

        static float last;
        static float Smooth(int i, int k)
        {
            last += (Noise(i) - last) / k;
            return last * Mathf.Sqrt(k) * 0.8f;
        }

        static AudioClip Make(string name, float seconds, System.Func<float, int, float> f)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate, i), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void P(AudioClip c, float vol = 1f) { if (c != null) src.PlayOneShot(c, vol); }
        public void Whistle() => P(whistle, 0.7f);
        public void Net() => P(net);
        public void Post() => P(post);
        public void Save() => P(save);
        public void Thud() => P(thud);
        public void Cheer() => P(cheer, 0.8f);
        public void Groan() => P(groan, 0.8f);
    }
}
