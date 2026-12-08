using System.Collections;
using UnityEngine;

namespace Ascension
{
    // Drives the whole atmosphere from one value: storm (0 = calm dusk, 1 = full storm).
    public class StormController : MonoBehaviour
    {
        [Range(0, 1)] public float storm = 0f;
        public Light sun;
        public Light flash;
        public ParticleSystem rain;
        public Transform player;
        public GameObject bolt;
        public AudioSource rainSrc, windSrc, thunderSrc;

        Material sky;
        float nextFlash = 3f;

        static readonly Color calmFog = new Color(0.86f, 0.64f, 0.48f), stormFog = new Color(0.16f, 0.20f, 0.24f);
        static readonly Color calmSun = new Color(1f, 0.72f, 0.48f), stormSun = new Color(0.55f, 0.62f, 0.75f);

        void Start()
        {
            if (RenderSettings.skybox) { sky = new Material(RenderSettings.skybox); RenderSettings.skybox = sky; }
            if (rainSrc) { rainSrc.clip = ProcAudio.Rain(); rainSrc.loop = true; rainSrc.volume = 0; rainSrc.Play(); }
            if (windSrc) { windSrc.clip = ProcAudio.Wind(); windSrc.loop = true; windSrc.volume = 0.06f; windSrc.Play(); }
            if (thunderSrc) thunderSrc.clip = ProcAudio.Thunder();
            if (bolt) bolt.SetActive(false);
            if (flash) flash.intensity = 0f;
            if (rain)
            {
                // Thin, soft streaks instead of solid bars.
                var main = rain.main; main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.02f);
                main.startColor = new Color(0.82f, 0.88f, 0.95f, 0.32f);
                var pr = rain.GetComponent<ParticleSystemRenderer>();
                var m = new Material(pr.sharedMaterial); m.mainTexture = Streak(); pr.sharedMaterial = m;
            }
        }

        static Texture2D Streak()
        {
            const int W = 8, H = 64; var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float across = 1f - Mathf.Abs((x + 0.5f) / W * 2f - 1f), along = Mathf.Sin((y + 0.5f) / H * Mathf.PI);
                    t.SetPixel(x, y, new Color(1, 1, 1, across * across * along));
                }
            t.Apply(); return t;
        }

        void Update()
        {
            float s = storm;
            RenderSettings.fogColor = Color.Lerp(calmFog, stormFog, s);
            RenderSettings.fogDensity = Mathf.Lerp(0.008f, 0.018f, s);
            if (sun) { sun.intensity = Mathf.Lerp(1.2f, 0.45f, s); sun.color = Color.Lerp(calmSun, stormSun, s); }
            if (sky)
            {
                sky.SetFloat("_Exposure", Mathf.Lerp(1.15f, 0.45f, s));
                sky.SetColor("_SkyTint", Color.Lerp(new Color(0.55f, 0.5f, 0.52f), new Color(0.3f, 0.33f, 0.38f), s));
                sky.SetFloat("_AtmosphereThickness", Mathf.Lerp(1.05f, 0.6f, s));
            }
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.62f, 0.55f, 0.60f), new Color(0.30f, 0.34f, 0.40f), s);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.70f, 0.52f, 0.40f), new Color(0.24f, 0.27f, 0.30f), s);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.35f, 0.27f, 0.20f), new Color(0.07f, 0.09f, 0.11f), s);

            if (rain) { var em = rain.emission; em.rateOverTime = Mathf.Lerp(0f, 2500f, Mathf.InverseLerp(0.2f, 1f, s)); }
            if (rainSrc) rainSrc.volume = 0.45f * Mathf.InverseLerp(0.15f, 1f, s);
            if (windSrc) windSrc.volume = 0.06f + 0.3f * s;

            if (s > 0.45f)
            {
                nextFlash -= Time.deltaTime;
                if (nextFlash <= 0f)
                {
                    nextFlash = Random.Range(4f, 9f) / Mathf.Max(0.5f, s);
                    StartCoroutine(Flash());
                }
            }
        }

        IEnumerator Flash()
        {
            Vector3 pp = player ? player.position : Vector3.zero;
            float side = Random.value < 0.5f ? -1f : 1f;
            // Strikes land off to the side, so they pull the player's gaze away from the Light.
            Vector3 p = pp + new Vector3(side * Random.Range(22f, 38f), 14f, Random.Range(18f, 45f));
            if (bolt) { bolt.transform.position = p; bolt.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-12f, 12f)); }
            if (flash) flash.transform.rotation = Quaternion.LookRotation((pp - p).normalized);
            for (int i = 0; i < 2; i++)
            {
                if (flash) flash.intensity = 2.5f * storm;
                if (bolt) bolt.SetActive(true);
                yield return new WaitForSeconds(0.07f);
                if (flash) flash.intensity = 0f;
                if (bolt) bolt.SetActive(false);
                yield return new WaitForSeconds(0.08f);
            }
            if (flash) flash.intensity = 1.2f * storm;
            yield return new WaitForSeconds(0.05f);
            if (flash) flash.intensity = 0f;
            yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
            if (thunderSrc && thunderSrc.clip) { thunderSrc.pitch = Random.Range(0.8f, 1.1f); thunderSrc.PlayOneShot(thunderSrc.clip, 0.55f * storm); }
        }
    }
}
