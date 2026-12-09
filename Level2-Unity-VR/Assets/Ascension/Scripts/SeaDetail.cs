using UnityEngine;
using UnityEngine.Rendering;

namespace Ascension
{
    // Makes the sea read as deep, moving water: a dark green-blue body, a scrolling ripple normal map,
    // no washed-out sky reflection, and wind-blown spray off the wave crests that grows with the storm.
    [RequireComponent(typeof(WaterSurface))]
    public class SeaDetail : MonoBehaviour
    {
        WaterSurface water; Material mat; ParticleSystem spray, foam; Vector2 scroll; bool oceanShader; StormController storm;

        void Start()
        {
            water = GetComponent<WaterSurface>();
            var r = GetComponent<Renderer>();
            var ocean = Resources.Load<Material>("Materials/M_Ocean");
            if (ocean && ocean.shader && ocean.shader.isSupported)
            {
                mat = new Material(ocean); oceanShader = true;
                mat.SetTexture("_BumpMap", RippleNormals());
                mat.SetTexture("_FoamTex", FoamPattern());
                r.sharedMaterial = mat;
            }
            else
            {
                mat = r.material;
                mat.SetColor("_BaseColor", new Color(0.035f, 0.12f, 0.14f));
                mat.SetFloat("_Smoothness", 0.86f);
                SetReflections(false);
                mat.SetTexture("_BumpMap", RippleNormals()); mat.EnableKeyword("_NORMALMAP");
                mat.SetFloat("_BumpScale", 0.8f);
                mat.SetTextureScale("_BaseMap", new Vector2(22f, 22f));
            }
            storm = FindAnyObjectByType<StormController>();
            // The deep: a wide dark sea floor-to-horizon plane under the moving wave mesh, so past the
            // wave patch (and through any gap) the eye always sees deep water, never sand or pale sky.
            var deep = GameObject.CreatePrimitive(PrimitiveType.Plane);
            deep.name = "Deep Sea Horizon"; Destroy(deep.GetComponent<Collider>());
            deep.transform.SetParent(transform, false);
            deep.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            deep.transform.localScale = new Vector3(120f, 1f, 120f);
            var dm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            dm.SetColor("_BaseColor", new Color(0.008f, 0.04f, 0.06f)); dm.SetFloat("_Smoothness", 0.3f); dm.SetFloat("_Metallic", 0f);
            // no mirror: a glossy plane at grazing angles reflects the bright sky and reads as pale sand
            dm.SetFloat("_EnvironmentReflections", 0f); dm.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            dm.SetFloat("_SpecularHighlights", 0f); dm.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            deep.GetComponent<Renderer>().sharedMaterial = dm;
            deep.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            spray = Particles("Wave Spray", 0.05f, 0.22f, new Color(0.85f, 0.92f, 0.95f, 0.55f), 1.2f, 2.6f);
            var sh = spray.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60f, 0.2f, 60f);
            var vel = spray.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(2f, 5f); vel.y = new ParticleSystem.MinMaxCurve(0.6f, 2f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var main = spray.main; main.gravityModifier = 0.25f;

            foam = Particles("Foam", 0.4f, 1.4f, new Color(0.80f, 0.88f, 0.90f, 0.30f), 2.5f, 4.5f);
            var fs = foam.shape; fs.shapeType = ParticleSystemShapeType.Box; fs.scale = new Vector3(70f, 0.05f, 70f);
            var fm = foam.main; fm.startSpeed = 0f; fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            foam.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        ParticleSystem Particles(string name, float minSize, float maxSize, Color c, float minLife, float maxLife)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize); main.startColor = c; main.startSpeed = 0.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 3000;
            var em = ps.emission; em.rateOverTime = 0f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            var m = new Material(Shader.Find("Sprites/Default")); m.mainTexture = SoftDot(); pr.sharedMaterial = m;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        void Update()
        {
            if (!water) return;
            float s = water.storm;
            if (oceanShader)
            {
                mat.SetFloat("_Storm", s);
                // Calm: mirror the evening sky. Storm: a dark sky colour instead of the bright desert sky probe.
                mat.SetFloat("_ReflStrength", Mathf.Lerp(1f, 0f, Mathf.InverseLerp(0.15f, 0.6f, s)));
                mat.SetColor("_SkyColor", Color.Lerp(new Color(0.30f, 0.38f, 0.46f), new Color(0.08f, 0.12f, 0.17f), s));
                mat.SetFloat("_BumpScale", Mathf.Lerp(0.45f, 0.9f, s));
                float flash = 0f;
                if (storm && storm.flash) flash = storm.flash.intensity * 0.1f;
                mat.SetFloat("_Flash", flash);
            }
            else
            {
                scroll += new Vector2(0.018f, 0.011f) * (0.4f + s) * Time.deltaTime;
                mat.SetTextureOffset("_BaseMap", scroll);
                mat.SetFloat("_BumpScale", Mathf.Lerp(0.35f, 1.1f, s));
                if (reflecting && s > 0.35f) SetReflections(false);
                else if (!reflecting && s < 0.2f) SetReflections(true);
            }

            // Spray and foam sit at the water around the player, kept clear of the space right in front of the eyes.
            Vector3 p = water.player ? water.player.position : transform.position;
            float y = transform.position.y;
            if (spray)
            {
                spray.transform.position = new Vector3(p.x, y + 0.3f, p.z + 22f);
                var em = spray.emission; em.rateOverTime = Mathf.Lerp(0f, 260f, Mathf.InverseLerp(0.3f, 1f, s));
            }
            if (foam)
            {
                foam.transform.position = new Vector3(p.x, y + 0.08f, p.z + 18f);
                var em = foam.emission; em.rateOverTime = oceanShader ? 0f : Mathf.Lerp(4f, 90f, s);   // the ocean shader draws its own foam
            }
        }

        bool reflecting = true;
        void SetReflections(bool on)
        {
            reflecting = on;
            mat.SetFloat("_EnvironmentReflections", on ? 1f : 0f);
            if (on) mat.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); else mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.SetColor("_BaseColor", on ? new Color(0.03f, 0.13f, 0.19f) : new Color(0.035f, 0.12f, 0.14f));
        }

        // Tileable foam pattern: streaky cells, white where foam gathers.
        static Texture2D FoamPattern()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N * Mathf.PI * 2f, v = y / (float)N * Mathf.PI * 2f;
                    float a = Mathf.Sin(u * 3f + Mathf.Sin(v * 4f) * 1.3f) * Mathf.Sin(v * 3f + Mathf.Sin(u * 5f) * 1.1f);
                    float b = Mathf.Sin(u * 9f + v * 4f + Mathf.Sin(v * 7f)) * 0.5f;
                    float val = Mathf.Clamp01(Mathf.Abs(a) * 0.8f + b * 0.35f + 0.15f);
                    val = Mathf.Pow(val, 1.4f);
                    px[y * N + x] = new Color(1, 1, 1, val);
                }
            t.SetPixels(px); t.Apply(true); return t;
        }

        static Texture2D RippleNormals()
        {
            const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            float H(int x, int y)
            {
                x = (x % N + N) % N; y = (y % N + N) % N;
                float u = x / (float)N * Mathf.PI * 2f, v = y / (float)N * Mathf.PI * 2f;
                return Mathf.Sin(u * 3f + Mathf.Sin(v * 2f) * 1.5f) * 0.5f + Mathf.Sin(v * 5f + Mathf.Sin(u * 3f) * 1.2f) * 0.35f
                     + Mathf.Sin((u + v) * 7f) * 0.18f + Mathf.Sin((u * 2f - v) * 11f + Mathf.Cos(v * 4f)) * 0.12f;
            }
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (H(x + 1, y) - H(x - 1, y)) * 1.6f, dy = (H(x, y + 1) - H(x, y - 1)) * 1.6f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static Texture2D SoftDot()
        {
            const int N = 32; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    float a = Mathf.Clamp01(1f - d); t.SetPixel(x, y, new Color(1, 1, 1, a * a));
                }
            t.Apply(); return t;
        }
    }
}
