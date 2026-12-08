using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ascension
{
    // Fills the empty desert with detail, built at runtime (no extra art files needed):
    // rippled sand, rolling dunes, rocks and boulders, dry scrub, distant mountains, the town of Greyhaven
    // behind you with lit windows, two trails of footprints (John and Mara walked out here), blowing sand,
    // and a real wooden plank. Everything sits under the Desert object, so it sinks with it when the sea comes.
    public class DesertDressing : MonoBehaviour
    {
        Transform root; ParticleSystem sand; readonly List<Material> sandMats = new List<Material>();
        Color sandColor = new Color(0.80f, 0.60f, 0.40f);
        System.Random rng = new System.Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public static DesertDressing Build(Transform desert, Vector3 player, Transform plank, Renderer floor = null)
        {
            if (!desert) return null;
            var go = new GameObject("Desert Dressing");
            go.transform.SetParent(desert, false);
            var d = go.AddComponent<DesertDressing>();
            d.root = go.transform;
            d.Make(desert, player, plank, floor);
            return d;
        }

        /// k = 0..1 while the desert turns into sea: everything flattens and the wind dies.
        public void Flood(float k)
        {
            if (!root) return;
            root.localScale = new Vector3(1f, Mathf.Lerp(1f, 0.02f, Mathf.SmoothStep(0f, 1f, k)), 1f);
            if (sand) { var em = sand.emission; em.rateOverTime = Mathf.Lerp(140f, 0f, k * 2f); }
            foreach (var m in sandMats) m.SetColor("_BaseColor", Color.Lerp(sandColor, new Color(0.25f, 0.2f, 0.15f), k));
        }

        void Make(Transform desert, Vector3 p, Transform plank, Renderer floor)
        {
            if (!floor) floor = desert.GetComponentInChildren<Renderer>();
            if (floor && floor.material.HasProperty("_BaseColor")) sandColor = floor.material.GetColor("_BaseColor");

            var ripple = RippleTexture();
            if (floor)
            {
                floor.material.SetTexture("_BaseMap", ripple);
                Vector3 size = floor.bounds.size;
                floor.material.SetTextureScale("_BaseMap", new Vector2(Mathf.Max(1f, size.x / 3f), Mathf.Max(1f, size.z / 3f)));
            }

            Dunes(p, ripple);
            Rocks(p);
            Scrub(p);
            Mountains(p);
            Greyhaven(p);
            Footprints(p);
            BlowingSand(p);
            if (plank) WoodPlank(plank);
        }

        // ---------------- materials ----------------
        static Material Lit(Color c, float smooth = 0.15f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
            return m;
        }

        static Material Glow(Color c, float strength)
        {
            var m = Lit(c * 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        GameObject MeshObj(string name, Mesh mesh, Material mat, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent ? parent : root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            return go;
        }

        // ---------------- sand ----------------
        Texture2D RippleTexture()
        {
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (float)N, v = y / (float)N;
                    // wind ripples: wavy stripes, tileable (whole number of waves across the tile)
                    float warp = Mathf.Sin(u * Mathf.PI * 4f) * 0.06f + Mathf.Sin(u * Mathf.PI * 10f + 1f) * 0.02f;
                    float ripple = Mathf.Sin((v + warp) * Mathf.PI * 2f * 9f);
                    float grain = Tile(x, y, N, 0.25f) * 0.5f + Tile(x, y, N, 0.06f) * 0.5f;
                    float g = 0.86f + ripple * 0.05f + (grain - 0.5f) * 0.14f + (Hash(x, y) - 0.5f) * 0.06f;
                    px[y * N + x] = new Color(g, g * 0.985f, g * 0.97f, 1f);
                }
            t.SetPixels(px); t.Apply(true);
            return t;
        }

        static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177u; return (h & 0xffff) / 65535f; }
        static float Tile(int x, int y, int n, float f)
        {
            // tileable value noise from 4 Perlin samples
            float u = x / (float)n, v = y / (float)n, s = n * f;
            float a = Mathf.PerlinNoise(u * s, v * s), b = Mathf.PerlinNoise((u - 1) * s + 50, v * s);
            float c = Mathf.PerlinNoise(u * s, (v - 1) * s + 50), d = Mathf.PerlinNoise((u - 1) * s + 50, (v - 1) * s + 50);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        void Dunes(Vector3 p, Texture2D ripple)
        {
            const int G = 140; const float Size = 520f;
            var verts = new Vector3[(G + 1) * (G + 1)]; var uvs = new Vector2[verts.Length];
            for (int z = 0; z <= G; z++)
                for (int x = 0; x <= G; x++)
                {
                    float wx = p.x + (x / (float)G - 0.5f) * Size, wz = p.z + (z / (float)G - 0.5f) * Size;
                    float dist = new Vector2(wx - p.x, wz - p.z).magnitude;
                    float mask = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(22f, 80f, dist));
                    // keep a low valley open towards Greyhaven (behind the player) so the town can be seen
                    Vector2 toTown = new Vector2(8f, -78f).normalized, dir = new Vector2(wx - p.x, wz - p.z) / Mathf.Max(dist, 0.01f);
                    float valley = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.97f, Vector2.Dot(dir, toTown))) * Mathf.InverseLerp(120f, 70f, dist);
                    mask *= 1f - 0.85f * Mathf.Clamp01(valley);
                    float n = Mathf.PerlinNoise(wx * 0.011f + 3.1f, wz * 0.019f + 7.7f);
                    float crest = 1f - Mathf.Abs(2f * n - 1f);            // sharp dune crests
                    float h = crest * crest * 13f + Mathf.PerlinNoise(wx * 0.05f, wz * 0.05f) * 2.2f;
                    h *= Mathf.Lerp(0.6f, 1.3f, Mathf.PerlinNoise(wx * 0.004f + 9f, wz * 0.004f));
                    verts[z * (G + 1) + x] = new Vector3(wx, -0.06f + h * mask, wz);
                    uvs[z * (G + 1) + x] = new Vector2(wx / 3f, wz / 3f);
                }
            var tris = new int[G * G * 6]; int i = 0;
            for (int z = 0; z < G; z++)
                for (int x = 0; x < G; x++)
                {
                    int a = z * (G + 1) + x, b = a + 1, c = a + G + 1, d = c + 1;
                    tris[i++] = a; tris[i++] = c; tris[i++] = b; tris[i++] = b; tris[i++] = c; tris[i++] = d;
                }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = verts, uv = uvs, triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            var mat = Lit(sandColor, 0.08f); mat.SetTexture("_BaseMap", ripple); sandMats.Add(mat);
            var go = MeshObj("Dunes", m, mat);
            go.transform.position = Vector3.zero;   // world-space vertices
        }

        // ---------------- rocks ----------------
        Mesh rockBase;
        Mesh RockMesh(int seed)
        {
            if (!rockBase) { var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); rockBase = s.GetComponent<MeshFilter>().sharedMesh; Destroy(s); }
            var v = rockBase.vertices;
            float o = seed * 13.37f;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 n = v[i].normalized;
                float k = 1f + 0.38f * (Mathf.PerlinNoise(n.x * 1.7f + o, n.y * 1.7f + n.z * 1.3f) - 0.5f) * 2f
                             + 0.12f * (Mathf.PerlinNoise(n.z * 5f + o, n.x * 5f - n.y * 3f) - 0.5f) * 2f;
                Vector3 q = n * 0.5f * k;
                if (q.y < -0.1f) q.y = -0.1f + (q.y + 0.1f) * 0.3f;   // flatter underside
                v[i] = q;
            }
            var m = new Mesh { vertices = v, triangles = rockBase.triangles, uv = rockBase.uv };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        bool Clear(Vector3 p, float x, float z, float r)
        {
            float dx = x - p.x, dz = z - p.z;
            if (dx * dx + dz * dz < r * r) return false;
            if (Mathf.Abs(dx) < 5f && dz > -2f && dz < 18f) return false;   // keep the way to Mara clear
            return true;
        }

        void Rocks(Vector3 p)
        {
            var parent = new GameObject("Rocks").transform; parent.SetParent(root, false);
            var mats = new[] { Lit(new Color(0.42f, 0.32f, 0.24f), 0.1f), Lit(new Color(0.52f, 0.40f, 0.29f), 0.1f), Lit(new Color(0.34f, 0.27f, 0.22f), 0.12f) };
            var meshes = new Mesh[8]; for (int i = 0; i < meshes.Length; i++) meshes[i] = RockMesh(i + 1);
            int placed = 0;
            for (int tries = 0; placed < 70 && tries < 600; tries++)
            {
                float ang = R(0f, Mathf.PI * 2f), dist = Mathf.Pow(R(0f, 1f), 0.7f) * 120f + 7f;
                float x = p.x + Mathf.Cos(ang) * dist, z = p.z + Mathf.Sin(ang) * dist;
                if (!Clear(p, x, z, 7f)) continue;
                float s = dist < 25f ? R(0.25f, 0.9f) : R(0.6f, 3.5f);
                if (rng.NextDouble() < 0.1 && dist > 35f) s = R(4f, 8f);     // a few big boulders
                var go = MeshObj("Rock", meshes[rng.Next(meshes.Length)], mats[rng.Next(mats.Length)], parent);
                go.transform.position = new Vector3(x, -s * 0.12f + (dist > 30f ? 0.4f : 0f), z);
                go.transform.rotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
                go.transform.localScale = new Vector3(s * R(0.9f, 1.6f), s * R(0.55f, 1f), s * R(0.9f, 1.5f));
                placed++;
                // small stones around bigger rocks
                if (s > 1.5f)
                    for (int k = 0; k < 4; k++)
                    {
                        var st = MeshObj("Stone", meshes[rng.Next(meshes.Length)], mats[rng.Next(mats.Length)], parent);
                        float a2 = R(0f, 6.28f), d2 = s * R(0.7f, 1.4f), ss = s * R(0.12f, 0.3f);
                        st.transform.position = new Vector3(x + Mathf.Cos(a2) * d2, go.transform.position.y * 0.5f, z + Mathf.Sin(a2) * d2);
                        st.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                        st.transform.localScale = new Vector3(ss * 1.3f, ss * 0.7f, ss);
                    }
            }
        }

        // ---------------- dry scrub ----------------
        void Scrub(Vector3 p)
        {
            var twig = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var twigMesh = twig.GetComponent<MeshFilter>().sharedMesh; Destroy(twig);
            var mats = new[] { Lit(new Color(0.30f, 0.24f, 0.16f)), Lit(new Color(0.38f, 0.36f, 0.22f)), Lit(new Color(0.45f, 0.37f, 0.25f)) };
            var parent = new GameObject("Scrub").transform; parent.SetParent(root, false);
            for (int mi = 0; mi < mats.Length; mi++)
            {
                var combine = new List<CombineInstance>();
                for (int b = 0; b < 30; b++)
                {
                    float ang = R(0f, Mathf.PI * 2f), dist = R(4f, 90f);
                    float x = p.x + Mathf.Cos(ang) * dist, z = p.z + Mathf.Sin(ang) * dist;
                    if (!Clear(p, x, z, 4f)) continue;
                    float size = R(0.35f, 0.9f);
                    int twigs = rng.Next(9, 16);
                    for (int t = 0; t < twigs; t++)
                    {
                        float len = size * R(0.5f, 1f);
                        var rot = Quaternion.Euler(R(-55f, 55f), R(0f, 360f), R(-55f, 55f));
                        Vector3 dir = rot * Vector3.up;
                        var mtx = Matrix4x4.TRS(new Vector3(x, 0f, z) + dir * len * 0.5f, rot, new Vector3(0.018f, len * 0.5f, 0.018f));
                        combine.Add(new CombineInstance { mesh = twigMesh, transform = mtx });
                        // a forked tip
                        var rot2 = rot * Quaternion.Euler(R(20f, 40f), R(0f, 360f), 0f);
                        var mtx2 = Matrix4x4.TRS(new Vector3(x, 0f, z) + dir * len * 0.9f + (rot2 * Vector3.up) * len * 0.2f, rot2, new Vector3(0.012f, len * 0.2f, 0.012f));
                        combine.Add(new CombineInstance { mesh = twigMesh, transform = mtx2 });
                    }
                }
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(combine.ToArray(), true, true);
                MeshObj("Scrub " + mi, m, mats[mi], parent);
            }
        }

        // ---------------- mountains ----------------
        void Mountains(Vector3 p)
        {
            var layers = new[] { (r: 135f, h: 26f, c: new Color(0.55f, 0.40f, 0.34f)), (r: 170f, h: 42f, c: new Color(0.50f, 0.40f, 0.42f)) };
            int li = 0;
            foreach (var L in layers)
            {
                const int Seg = 180;
                var v = new List<Vector3>(); var t = new List<int>();
                for (int i = 0; i <= Seg; i++)
                {
                    float a = i / (float)Seg * Mathf.PI * 2f;
                    float n = Mathf.PerlinNoise(i * 0.09f + li * 20f, li * 5f) * 0.7f + Mathf.PerlinNoise(i * 0.35f, 3f + li) * 0.3f;
                    float h = L.h * (0.35f + n);
                    float r = L.r + Mathf.PerlinNoise(i * 0.2f, 9f + li) * 20f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(new Vector3(p.x, -3f, p.z) + dir * (r + 25f));
                    v.Add(new Vector3(p.x, h, p.z) + dir * r);
                    if (i > 0)
                    {
                        int b = v.Count - 4;
                        t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 });
                        t.AddRange(new[] { b, b + 2, b + 1, b + 2, b + 3, b + 1 });   // both sides
                    }
                }
                var m = new Mesh(); m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
                var go = MeshObj("Mountains " + li, m, Lit(L.c, 0.05f));
                go.transform.position = Vector3.zero;
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                li++;
            }
        }

        // ---------------- Greyhaven, the town John came from (behind him) ----------------
        void Greyhaven(Vector3 p)
        {
            var town = new GameObject("Greyhaven (distant)").transform; town.SetParent(root, false);
            town.position = new Vector3(p.x + 8f, 0f, p.z - 78f);
            var plaster = new[] { Lit(new Color(0.80f, 0.72f, 0.60f)), Lit(new Color(0.72f, 0.64f, 0.52f)), Lit(new Color(0.66f, 0.56f, 0.45f)) };
            var roof = Lit(new Color(0.45f, 0.28f, 0.20f));
            var window = Glow(new Color(1f, 0.62f, 0.25f), 3.5f);
            var wood = Lit(new Color(0.32f, 0.22f, 0.14f));

            for (int i = 0; i < 16; i++)
            {
                float x = R(-34f, 34f), z = R(-12f, 10f);
                float w = R(4f, 7.5f), d = R(4f, 7f), h = R(3.5f, 7.5f);
                var house = Box("House", town, new Vector3(x, h / 2f, z), new Vector3(w, h, d), plaster[rng.Next(plaster.Length)]);
                house.transform.localRotation = Quaternion.Euler(0f, R(-12f, 12f), 0f);
                if (rng.NextDouble() < 0.45) Box("Roof Edge", house.transform, new Vector3(0f, 0.52f, 0f), new Vector3(1.06f, 0.06f, 1.06f), roof);
                int wins = rng.Next(1, 4);
                for (int k = 0; k < wins; k++)
                    Box("Window", house.transform, new Vector3(R(-0.35f, 0.35f), R(-0.1f, 0.25f), 0.505f), new Vector3(0.09f, 0.14f, 0.02f), window);
            }
            // the chapel and its bell tower
            Box("Chapel", town, new Vector3(-6f, 4.5f, 2f), new Vector3(9f, 9f, 14f), plaster[0]);
            Box("Chapel Roof", town, new Vector3(-6f, 9.6f, 2f), new Vector3(9.6f, 1.2f, 14.6f), roof);
            var tower = Box("Bell Tower", town, new Vector3(-6f, 8f, 10f), new Vector3(3.6f, 16f, 3.6f), plaster[0]);
            Box("Belfry", town, new Vector3(-6f, 14.5f, 11.82f), new Vector3(1.4f, 2.2f, 0.05f), window);
            Box("Cross V", town, new Vector3(-6f, 18.2f, 10f), new Vector3(0.25f, 2.6f, 0.25f), wood);
            Box("Cross H", town, new Vector3(-6f, 18.6f, 10f), new Vector3(1.5f, 0.25f, 0.25f), wood);
            // town wall and gate
            Box("Wall L", town, new Vector3(-22f, 2f, 14f), new Vector3(28f, 4f, 1.2f), plaster[2]);
            Box("Wall R", town, new Vector3(22f, 2f, 14f), new Vector3(28f, 4f, 1.2f), plaster[2]);
            Box("Gate L", town, new Vector3(-6.5f, 3.2f, 14f), new Vector3(2f, 6.4f, 2f), plaster[1]);
            Box("Gate R", town, new Vector3(6.5f, 3.2f, 14f), new Vector3(2f, 6.4f, 2f), plaster[1]);
            Box("Gate Arch", town, new Vector3(0f, 6.2f, 14f), new Vector3(15f, 1.2f, 2f), plaster[1]);
            // a warm glow over the town
            var lg = new GameObject("Town Glow").AddComponent<Light>();
            lg.transform.SetParent(town, false); lg.transform.localPosition = new Vector3(0f, 6f, 4f);
            lg.type = LightType.Point; lg.color = new Color(1f, 0.6f, 0.3f); lg.range = 40f; lg.intensity = 6f; lg.shadows = LightShadows.None;
            // palms
            var trunk = Lit(new Color(0.40f, 0.30f, 0.20f)); var leaf = Lit(new Color(0.25f, 0.35f, 0.16f));
            for (int i = 0; i < 6; i++)
            {
                var palm = new GameObject("Palm").transform; palm.SetParent(town, false);
                palm.localPosition = new Vector3(R(-30f, 30f), 0f, R(14f, 20f));
                float h = R(7f, 10f);
                var tr = Prim(PrimitiveType.Cylinder, "Trunk", palm, new Vector3(0f, h / 2f, 0f), new Vector3(0.35f, h / 2f, 0.35f), trunk);
                tr.localRotation = Quaternion.Euler(R(-6f, 6f), 0f, R(-6f, 6f));
                for (int f = 0; f < 7; f++)
                {
                    var fr = Prim(PrimitiveType.Cube, "Frond", palm, new Vector3(0f, h, 0f), new Vector3(0.5f, 0.05f, 3.2f), leaf);
                    fr.localRotation = Quaternion.Euler(R(20f, 35f), f * 51f, 0f);
                    fr.localPosition += fr.forward * 1.4f;
                }
            }
        }

        GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var t = Prim(PrimitiveType.Cube, name, parent, pos, size, m);
            return t.gameObject;
        }

        static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name;
            var c = g.GetComponent<Collider>(); if (c) Destroy(c);   // never block the gaze ray
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.transform;
        }

        // ---------------- footprints: John and Mara walked out from the town ----------------
        void Footprints(Vector3 p)
        {
            var mat = Lit(sandColor * 0.72f, 0.05f); sandMats.Add(mat);
            var sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = sph.GetComponent<MeshFilter>().sharedMesh; Destroy(sph);
            var combine = new List<CombineInstance>();
            void Trail(Vector3 from, Vector3 to, float stride, float seedX)
            {
                Vector3 d = to - from; d.y = 0f; float len = d.magnitude; Vector3 fwd = d / len, side = Vector3.Cross(Vector3.up, fwd);
                int n = Mathf.FloorToInt(len / stride);
                for (int i = 0; i < n; i++)
                {
                    float wob = Mathf.PerlinNoise(i * 0.05f, seedX) * 2f - 1f;
                    Vector3 c = from + fwd * (i * stride) + side * (wob * 1.2f + ((i & 1) == 0 ? -0.13f : 0.13f));
                    var rot = Quaternion.LookRotation(fwd);
                    combine.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(new Vector3(c.x, -0.005f, c.z), rot, new Vector3(0.12f, 0.02f, 0.28f)) });
                }
            }
            Vector3 town = new Vector3(p.x + 8f, 0f, p.z - 62f);
            Trail(town, new Vector3(p.x, 0f, p.z - 0.6f), 0.72f, 1f);              // John
            Trail(town + Vector3.right * 1.2f, new Vector3(p.x + 0.4f, 0f, p.z + 3.2f), 0.66f, 4f);   // Mara walked ahead
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(combine.ToArray(), true, true);
            var go = MeshObj("Footprints", m, mat); go.transform.position = Vector3.zero;
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------- blowing sand ----------------
        void BlowingSand(Vector3 p)
        {
            var go = new GameObject("Blowing Sand"); go.transform.SetParent(root, false);
            go.transform.position = new Vector3(p.x - 14f, 0.25f, p.z + 4f);
            sand = go.AddComponent<ParticleSystem>();
            sand.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sand.main;
            main.duration = 5f; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f); main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(sandColor.r, sandColor.g * 0.95f, sandColor.b * 0.9f, 0.35f), new Color(1f, 0.9f, 0.75f, 0.2f));
            main.maxParticles = 1500; main.simulationSpace = ParticleSystemSimulationSpace.World; main.gravityModifier = 0.02f;
            main.prewarm = true;
            var em = sand.emission; em.rateOverTime = 140f;
            var sh = sand.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1f, 0.5f, 40f);
            go.transform.rotation = Quaternion.LookRotation(Vector3.right);   // blows across the view, left to right
            sh.scale = new Vector3(40f, 0.6f, 1f);
            var noise = sand.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.4f;
            var col = sand.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default")); mat.mainTexture = SoftDot();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off;
            sand.Play();
        }

        static Texture2D SoftDot()
        {
            const int N = 32; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
                }
            t.Apply(); return t;
        }

        // ---------------- the plank: real wood, three boards, softly lit ----------------
        static void WoodPlank(Transform plank)
        {
            var r = plank.GetComponent<Renderer>(); if (!r) return;
            const int W = 64, H = 512;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int board = x * 3 / W; float bx = (x * 3f / W) - board;
                    float grain = Mathf.Sin((bx * 9f + Mathf.PerlinNoise(board * 7f, y * 0.012f) * 6f) * Mathf.PI) * 0.5f + 0.5f;
                    float knots = Mathf.PerlinNoise(x * 0.15f + board * 30f, y * 0.04f);
                    float g = 0.75f + grain * 0.15f - Mathf.Max(0f, knots - 0.72f) * 1.2f + (Hash(x, y) - 0.5f) * 0.05f;
                    if (bx < 0.04f || bx > 0.96f) g *= 0.45f;                  // gaps between the boards
                    if ((y + board * 90) % 170 < 3) g *= 0.6f;                   // board ends
                    if (Mathf.Abs(bx - 0.5f) < 0.06f && (y % 128) is > 20 and < 26) g *= 0.35f;   // nails
                    t.SetPixel(x, y, new Color(g, g * 0.82f, g * 0.62f, 1f));
                }
            t.Apply(true);
            var m = r.material;
            m.SetTexture("_BaseMap", t);
            m.SetColor("_BaseColor", new Color(0.80f, 0.62f, 0.42f));
            m.SetTexture("_EmissionMap", t);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.38f) * 0.28f);
            m.SetFloat("_Smoothness", 0.25f);
        }
    }
}
