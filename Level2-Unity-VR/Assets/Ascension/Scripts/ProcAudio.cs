using UnityEngine;

namespace Ascension
{
    // All sound is generated in code (like the web prototype), so the level needs no audio files.
    public static class ProcAudio
    {
        const int SR = 22050;

        static AudioClip Make(string name, float[] d)
        {
            var c = AudioClip.Create(name, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        public static AudioClip Rain()
        {
            int n = SR * 4; var d = new float[n]; var r = new System.Random(1); float y = 0;
            for (int i = 0; i < n; i++) { float w = (float)(r.NextDouble() * 2 - 1); y += 0.35f * (w - y); d[i] = y * 0.6f; }
            return Make("Rain", d);
        }

        public static AudioClip Wind()
        {
            int n = SR * 6; var d = new float[n]; var r = new System.Random(2); float y = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR; float w = (float)(r.NextDouble() * 2 - 1);
                y += 0.02f * (w - y);
                d[i] = y * 4f * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f / 6f));
            }
            return Make("Wind", d);
        }

        public static AudioClip Thunder()
        {
            int n = SR * 3; var d = new float[n]; var r = new System.Random(3); float y = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR; float w = (float)(r.NextDouble() * 2 - 1);
                y += 0.04f * (w - y);
                float env = Mathf.Min(1f, t / 0.05f) * Mathf.Exp(-t * 1.4f) * (1f + 0.5f * Mathf.Sin(t * 9f));
                d[i] = Mathf.Clamp(y * 6f * env, -1f, 1f);
            }
            return Make("Thunder", d);
        }

        public static AudioClip Heartbeat()
        {
            int n = SR; var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR;
                float a = Mathf.Sin(2 * Mathf.PI * 55f * t) * Mathf.Exp(-t * 18f);
                float t2 = t - 0.28f;
                float b = t2 > 0 ? 0.7f * Mathf.Sin(2 * Mathf.PI * 50f * t2) * Mathf.Exp(-t2 * 18f) : 0f;
                d[i] = (a + b) * 0.9f;
            }
            return Make("Heartbeat", d);
        }

        public static AudioClip Chime()
        {
            int n = (int)(SR * 2.5f); var d = new float[n]; float[] f = { 660f, 990f, 1320f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR, s = 0;
                foreach (var fr in f) s += Mathf.Sin(2 * Mathf.PI * fr * t);
                d[i] = s * 0.22f * Mathf.Exp(-t * 1.6f);
            }
            return Make("Chime", d);
        }

        public static AudioClip PeaceChord()
        {
            int n = SR * 6; var d = new float[n]; float[] f = { 220f, 277.18f, 329.63f, 440f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR, s = 0;
                foreach (var fr in f) s += Mathf.Sin(2 * Mathf.PI * fr * t);
                float env = Mathf.Min(1f, t / 1.5f) * Mathf.Min(1f, (6f - t) / 2f);
                d[i] = s * 0.12f * env;
            }
            return Make("Peace", d);
        }
        public static AudioClip Splash()
        {
            int n = (int)(SR * 2.2f); var d = new float[n]; var r = new System.Random(5); float y = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SR; float w = (float)(r.NextDouble() * 2 - 1);
                float cut = Mathf.Lerp(0.5f, 0.03f, Mathf.Clamp01(t / 1.2f));   // bright crash that sinks into a low rumble
                y += cut * (w - y);
                d[i] = Mathf.Clamp(y * 1.6f * Mathf.Min(1f, t / 0.02f) * Mathf.Exp(-t * 1.7f), -1f, 1f);
            }
            return Make("Splash", d);
        }
    }
}
