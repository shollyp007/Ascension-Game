using UnityEngine;

namespace Ascension
{
    // Procedural sea. Waves scale with 'storm'. Waves are calmed close to the player
    // (steady horizon, no water over the camera) and the big swells stay off to the sides.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WaterSurface : MonoBehaviour
    {
        public int resolution = 120;
        public float size = 160f;
        [Range(0, 1)] public float storm = 0f;
        public Transform player;
        public float calmRadius = 9f;
        public float swellSide = 17f;
        public float levelOffset = 0f;   // raised while the player sinks: the sea rises around you
        public float baseLevel = 0f;

        Mesh mesh;
        Vector3[] baseVerts, verts; Color[] cols;
        float cell;

        void Awake()
        {
            mesh = new Mesh { name = "Sea" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            int n = resolution + 1;
            cell = size / resolution;
            baseVerts = new Vector3[n * n];
            var uv = new Vector2[n * n];
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    int i = z * n + x;
                    baseVerts[i] = new Vector3(-size / 2 + x * cell, 0f, -size / 2 + z * cell);
                    uv[i] = new Vector2((float)x / resolution, (float)z / resolution);
                }
            var tris = new int[resolution * resolution * 6];
            int t = 0;
            for (int z = 0; z < resolution; z++)
                for (int x = 0; x < resolution; x++)
                {
                    int i = z * n + x;
                    tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                    tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
                }
            verts = (Vector3[])baseVerts.Clone(); cols = new Color[verts.Length];
            mesh.vertices = verts; mesh.uv = uv; mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 20f, size));
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        // Ocean waves (Gerstner): water moves in circles, so crests are sharp and troughs are wide, like real swell.
        // Each: direction (degrees), wavelength (m), height at full storm (m), steepness.
        static readonly Vector4[] Waves =
        {
            new Vector4(18f, 40f, 1.4f, 0.6f), new Vector4(-22f, 24f, 0.8f, 0.65f),
            new Vector4(55f, 14f, 0.36f, 0.7f),  new Vector4(-60f, 9f, 0.18f, 0.7f),
        };
        static float[] dx, dz, kk, cc;
        static void Prepare()
        {
            if (kk != null) return;
            int n = Waves.Length; dx = new float[n]; dz = new float[n]; kk = new float[n]; cc = new float[n];
            for (int w = 0; w < n; w++)
            {
                float a = Waves[w].x * Mathf.Deg2Rad; dx[w] = Mathf.Sin(a); dz[w] = Mathf.Cos(a);
                kk[w] = 2f * Mathf.PI / Waves[w].y; cc[w] = Mathf.Sqrt(9.8f / kk[w]);
            }
        }

        /// Offset of the water surface at a point: x/z sideways motion, y height. foam = whitecaps 0..1, hn = height -1..1.
        public Vector3 Displace(float wx, float wz, float time, out float foam, out float hn)
        {
            Prepare();
            float px = player ? player.position.x : 0f, pz = player ? player.position.z : 0f;
            float amp = 0.07f + 0.93f * storm;
            Vector3 o = Vector3.zero; float crest = 0f, total = 0f;
            for (int w = 0; w < Waves.Length; w++)
            {
                float A = Waves[w].z * amp, Q = Waves[w].w, k = kk[w];
                float f = k * (dx[w] * wx + dz[w] * wz - cc[w] * time * 0.8f);
                float cs = Mathf.Cos(f), sn = Mathf.Sin(f);
                o.x += Q * A * dx[w] * cs; o.z += Q * A * dz[w] * cs; o.y += A * sn;
                crest += Q * A * k * sn; total += A;
            }
            // Big swells off to the sides (where the eye is pulled away from the Light)
            float side = Mathf.Abs(wx - px) - swellSide;
            o.y += storm * 2.4f * Mathf.Exp(-(side * side) / 40f) * (0.55f + 0.45f * Mathf.Sin(wz * 0.12f - time * 0.9f));
            // Calm close to the player: a steady horizon and no water over the camera
            float d = new Vector2(wx - px, wz - pz).magnitude;
            float calm = Mathf.Lerp(0.12f, 1f, Mathf.SmoothStep(0f, 1f, d / calmRadius));
            o *= calm;
            hn = Mathf.Clamp(o.y / Mathf.Max(0.05f, total * 0.8f), -1f, 1f);
            foam = Mathf.Clamp01((crest * calm - 0.12f) * 3f) * Mathf.Clamp01(storm * 1.5f);
            return o;
        }

        public float HeightAt(float wx, float wz, float time) => Displace(wx, wz, time, out _, out _).y;

        void LateUpdate()
        {
            if (player)
            {
                float sx = Mathf.Round(player.position.x / cell) * cell;
                float sz = Mathf.Round(player.position.z / cell) * cell;
                transform.position = new Vector3(sx, baseLevel + levelOffset, sz);
            }
            float time = Time.time;
            Vector3 o = transform.position;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 b = baseVerts[i];
                Vector3 d = Displace(b.x + o.x, b.z + o.z, time, out float foam, out float hn);
                verts[i] = new Vector3(b.x + d.x, d.y, b.z + d.z);
                cols[i] = new Color(foam, hn * 0.5f + 0.5f, 0f, 1f);
            }
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.RecalculateNormals();
        }
    }
}
