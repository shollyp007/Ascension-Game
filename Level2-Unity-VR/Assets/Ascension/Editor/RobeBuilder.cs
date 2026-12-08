using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Menu: Ascension -> Build Character Robes
    // Generates a floor-length robe with sleeves (and for Mara a headscarf) for the MetaHuman prefabs,
    // fitted around the actual body mesh and skinned to the character's bones, then adds it and the
    // HumanoidIdle component to each prefab. Re-running replaces the previous robe.
    public static class RobeBuilder
    {
        const string Root = "Assets/Ascension/Characters";

        class Style
        {
            public string name;
            public Color robe, trim, scarf;
            public bool headscarf;
            public float hemAboveFloor;
        }

        static readonly Style[] Styles =
        {
            new Style { name = "Mara", robe = new Color(0.16f, 0.33f, 0.32f), trim = new Color(0.58f, 0.40f, 0.18f), scarf = new Color(0.70f, 0.63f, 0.51f), headscarf = true, hemAboveFloor = 0.06f },
            new Style { name = "John", robe = new Color(0.43f, 0.33f, 0.23f), trim = new Color(0.78f, 0.72f, 0.60f), headscarf = false, hemAboveFloor = 0.09f },
        };

        [MenuItem("Ascension/Build Character Robes")]
        public static void BuildAll()
        {
            foreach (var s in Styles) Build(s);
            AssetDatabase.SaveAssets();
            Debug.Log("[RobeBuilder] Robes built for Mara and John.");
        }

        // ------------------------------------------------------------------ per character

        class Skeleton
        {
            public readonly Dictionary<string, Transform> byName = new Dictionary<string, Transform>();
            public Transform this[string n] => byName.TryGetValue(n, out var t) ? t : throw new System.Exception("Bone not found: " + n);
            public Vector3 P(string n) => this[n].position;
        }

        class MeshOut
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<BoneWeight1[]> w = new List<BoneWeight1[]>();
            public readonly List<int>[] tris = { new List<int>(), new List<int>() };
        }

        static void Build(Style style)
        {
            string dir = $"{Root}/{style.name}";
            string prefabPath = $"{dir}/MH_{style.name}.prefab";
            var go = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var anim = go.GetComponentInChildren<Animator>();
                var model = anim.transform;
                foreach (var old in new[] { "Robe", "Headscarf" })
                {
                    var t = model.Find(old);
                    if (t) Object.DestroyImmediate(t.gameObject);
                }

                var sk = new Skeleton();
                foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (!sk.byName.ContainsKey(t.name)) sk.byName[t.name] = t;

                var bodyVerts = BakeLod0(go, "BodyMesh");
                var faceVerts = BakeLod0(go, "FaceMesh");

                // Body vertices split into arms and trunk/legs (A-pose: arms hang away from the trunk).
                var trunk = new List<Vector3>();
                var arms = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>() };
                Vector3[] sh = { sk.P("upperarm_l"), sk.P("upperarm_r") }, el = { sk.P("lowerarm_l"), sk.P("lowerarm_r") }, wr = { sk.P("hand_l"), sk.P("hand_r") };
                float neckY = sk.P("neck_01").y;
                foreach (var p in bodyVerts)
                {
                    if (p.y > neckY + 0.02f) continue;
                    int side = p.x < 0 ? 0 : 1;
                    Vector3 tips = wr[side] + (wr[side] - el[side]).normalized * 0.22f;
                    float dArm = Mathf.Min(SegDist(p, sh[side], el[side]), Mathf.Min(SegDist(p, el[side], wr[side]), SegDist(p, wr[side], tips)));
                    float dAxis = new Vector2(p.x, p.z - sk.P("spine_03").z).magnitude;
                    bool arm = Mathf.Abs(p.x) > 0.11f && p.y < sh[side].y + 0.06f && dArm < dAxis * 0.85f && dArm < 0.12f;
                    if (arm) arms[side].Add(p); else trunk.Add(p);
                }

                var robeMesh = new MeshOut();
                BuildRobeBody(robeMesh, sk, trunk, style);
                for (int s = 0; s < 2; s++) BuildSleeve(robeMesh, sk, arms[s], s);
                var robeMats = new[] { Fabric($"{dir}/Materials/M_{style.name}_Robe.mat", style.robe, 0.18f), Fabric($"{dir}/Materials/M_{style.name}_RobeTrim.mat", style.trim, 0.22f) };
                Attach(model, "Robe", robeMesh, sk, $"{dir}/Meshes/SM_{style.name}_Robe.asset", robeMats, sk["pelvis"]);

                if (style.headscarf)
                {
                    var scarfMesh = new MeshOut();
                    var headPts = new List<Vector3>(faceVerts);
                    // The scarf drapes over the robe's shoulders, so it is fitted around the robe as well as the body.
                    foreach (var p in bodyVerts) if (p.y > sk.P("spine_05").y - 0.06f && Mathf.Abs(p.x) < 0.22f) headPts.Add(p);
                    foreach (var p in robeMesh.v) if (p.y > sk.P("spine_05").y - 0.06f && Mathf.Abs(p.x) < 0.24f) headPts.Add(p);
                    BuildHeadscarf(scarfMesh, sk, headPts);
                    var scarfMat = Fabric($"{dir}/Materials/M_{style.name}_Headscarf.mat", style.scarf, 0.15f);
                    Attach(model, "Headscarf", scarfMesh, sk, $"{dir}/Meshes/SM_{style.name}_Headscarf.asset", new[] { scarfMat }, sk["head"]);
                }

                if (!go.GetComponent<HumanoidIdle>()) go.AddComponent<HumanoidIdle>();
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Debug.Log($"[RobeBuilder] {style.name}: robe {robeMesh.tris[0].Count / 3 + robeMesh.tris[1].Count / 3} triangles.");
            }
            finally { PrefabUtility.UnloadPrefabContents(go); }
        }

        static List<Vector3> BakeLod0(GameObject go, string contains)
        {
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.name.Contains(contains) || !smr.name.EndsWith("LOD0")) continue;
                var m = new Mesh();
                smr.BakeMesh(m, true);
                var mtx = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                var list = new List<Vector3>(m.vertexCount);
                foreach (var v in m.vertices) list.Add(mtx.MultiplyPoint3x4(v));
                Object.DestroyImmediate(m);
                return list;
            }
            throw new System.Exception($"No {contains} LOD0 renderer found.");
        }

        // ------------------------------------------------------------------ robe body (lathe around the spine)

        const int Seg = 28;

        static void BuildRobeBody(MeshOut o, Skeleton sk, List<Vector3> pts, Style st)
        {
            float neckY = sk.P("neck_01").y;
            float topY = neckY - 0.025f;
            float hemY = st.hemAboveFloor;
            float hipY = sk.P("pelvis").y, kneeY = sk.P("calf_l").y, waistY = sk.P("spine_03").y - 0.01f;
            float shoulderY = sk.P("upperarm_l").y;

            // Ring heights: denser near the shoulders and the waist.
            var ys = new List<float>();
            for (float y = topY; y > shoulderY - 0.06f; y -= 0.022f) ys.Add(y);
            for (float y = ys[ys.Count - 1] - 0.035f; y > hipY - 0.05f; y -= 0.035f) ys.Add(y);
            for (float y = ys[ys.Count - 1] - 0.06f; y > hemY + 0.02f; y -= 0.06f) ys.Add(y);
            ys.Add(hemY);
            int R = ys.Count;

            var rad = new float[R, Seg];
            var centers = new Vector3[R];
            for (int i = 0; i < R; i++)
            {
                float y = ys[i];
                float cz = SpineZ(sk, Mathf.Max(y, hipY));
                centers[i] = new Vector3(0f, y, cz);
                float band = i == 0 ? 0.02f : Mathf.Max(0.015f, Mathf.Abs(ys[i - 1] - y) * 0.75f);
                FitRing(pts, centers[i], band, rad, i, 0.4f);
            }

            // Clearance, then shape: smooth the upper body, then let the skirt fall straight from the hips (A-line).
            int hipRing = 0;
            for (int i = 0; i < R; i++) if (ys[i] >= hipY - 0.12f) hipRing = i;
            for (int i = 0; i < R; i++)
                for (int s = 0; s < Seg; s++)
                    rad[i, s] += ys[i] > hipY ? 0.022f : 0.03f;
            for (int pass = 0; pass < 2; pass++) SmoothVertical(rad, 0, hipRing);
            for (int i = 1; i < R; i++)
                if (ys[i] < hipY - 0.05f)
                {
                    float drop = ys[i - 1] - ys[i];
                    float flare = ys[i] < kneeY ? 0.09f : 0.05f;
                    for (int s = 0; s < Seg; s++) rad[i, s] = Mathf.Max(rad[i, s], rad[i - 1, s] + drop * flare);
                }
            for (int i = 0; i < R; i++) SmoothAngular(rad, i);

            // Vertices: an extra inward collar ring on top and a turned hem at the bottom give the edges thickness.
            int baseIndex = o.v.Count;
            var ringStart = new List<int>();
            void Ring(float y, Vector3 c, System.Func<int, float> r, float v)
            {
                ringStart.Add(o.v.Count);
                for (int s = 0; s <= Seg; s++)
                {
                    float a = (s % Seg + 0.5f) / Seg * Mathf.PI * 2f - Mathf.PI;
                    var p = c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r(s % Seg);
                    p.y = y;
                    o.v.Add(p);
                    o.uv.Add(new Vector2((float)s / Seg * 4f, v));
                    o.w.Add(TrunkWeights(sk, p, hipY, kneeY));
                }
            }
            // Yoke: from the top ring the cloth slopes in over the shoulders to hug the neck.
            var neckC = new Vector3(0f, neckY + 0.012f, sk.P("neck_01").z);
            var neckRad = new float[R, Seg];
            FitRing(pts, neckC, 0.012f, neckRad, 0, 0.06f);
            for (int s = 0; s < Seg; s++) neckRad[0, s] = Mathf.Min(neckRad[0, s], 0.09f) + 0.014f;
            SmoothAngular(neckRad, 0);
            Ring(neckC.y + 0.006f, neckC, s => neckRad[0, s] * 0.96f, 0f);
            Ring(neckC.y, neckC, s => neckRad[0, s], 0.03f);
            Ring(Mathf.Lerp(neckC.y, topY, 0.55f), Vector3.Lerp(neckC, centers[0], 0.5f), s => Mathf.Lerp(neckRad[0, s], rad[0, s], 0.6f), 0.08f);
            for (int i = 0; i < R; i++) Ring(ys[i], centers[i], s => rad[i, s], (topY - ys[i]) * 3f);
            Ring(hemY + 0.03f, centers[R - 1], s => rad[R - 1, s] * 0.97f, (topY - hemY) * 3f + 0.1f);

            for (int i = 0; i + 1 < ringStart.Count; i++)
            {
                float yA = o.v[ringStart[i]].y, yB = o.v[ringStart[i + 1]].y;
                float mid = (yA + yB) * 0.5f;
                bool trim = Mathf.Abs(mid - waistY) < 0.03f || i + 1 >= ringStart.Count - 2 || i == 0;
                Quads(o, ringStart[i], ringStart[i + 1], Seg, trim ? 1 : 0);
            }
        }

        static float SpineZ(Skeleton sk, float y)
        {
            string[] names = { "pelvis", "spine_01", "spine_02", "spine_03", "spine_04", "spine_05", "neck_01" };
            for (int i = 0; i + 1 < names.Length; i++)
            {
                Vector3 a = sk.P(names[i]), b = sk.P(names[i + 1]);
                if (y <= b.y) return Mathf.Lerp(a.z, b.z, Mathf.InverseLerp(a.y, b.y, y));
            }
            return sk.P("neck_01").z;
        }

        static BoneWeight1[] TrunkWeights(Skeleton sk, Vector3 p, float hipY, float kneeY)
        {
            var wts = new Dictionary<string, float>();
            void Add(string b, float w) { if (w > 0.001f) wts[b] = (wts.TryGetValue(b, out var x) ? x : 0f) + w; }

            if (p.y >= hipY)
            {
                string[] names = { "pelvis", "spine_01", "spine_02", "spine_03", "spine_04", "spine_05", "neck_01" };
                bool done = false;
                for (int i = 0; i + 1 < names.Length && !done; i++)
                {
                    float a = sk.P(names[i]).y, b = sk.P(names[i + 1]).y;
                    if (p.y <= b || i + 2 == names.Length)
                    {
                        float k = Mathf.Clamp01(Mathf.InverseLerp(a, b, p.y));
                        Add(names[i], 1f - k); Add(names[i + 1], k); done = true;
                    }
                }
                // Shoulder area follows the clavicles.
                float shoulder = Mathf.Clamp01((p.y - (sk.P("spine_05").y - 0.04f)) / 0.1f) * Mathf.Clamp01((Mathf.Abs(p.x) - 0.07f) / 0.08f);
                if (shoulder > 0f)
                {
                    foreach (var k in new List<string>(wts.Keys)) wts[k] *= 1f - shoulder * 0.7f;
                    Add(p.x < 0 ? "clavicle_l" : "clavicle_r", shoulder * 0.7f);
                }
            }
            else
            {
                // Skirt: mostly pelvis, with growing influence from the legs on each side.
                float legK = Mathf.Clamp01((hipY - p.y) / Mathf.Max(0.01f, hipY - kneeY)) * 0.45f;
                float calfK = Mathf.Clamp01((kneeY - p.y) / Mathf.Max(0.01f, kneeY)) * 0.25f;
                float left = Mathf.Clamp01(0.5f - p.x / 0.12f);
                Add("pelvis", 1f - legK - calfK);
                Add("thigh_l", legK * left); Add("thigh_r", legK * (1f - left));
                Add(left >= 0.5f ? "calf_l" : "calf_r", calfK);
            }
            return Normalize(sk, wts);
        }

        // ------------------------------------------------------------------ sleeves

        const int SleeveSeg = 14;

        static void BuildSleeve(MeshOut o, Skeleton sk, List<Vector3> pts, int side)
        {
            string sfx = side == 0 ? "_l" : "_r";
            Vector3 clav = sk.P("clavicle" + sfx), sh = sk.P("upperarm" + sfx), el = sk.P("lowerarm" + sfx), wr = sk.P("hand" + sfx);
            Vector3 start = Vector3.Lerp(clav, sh, 0.55f) + Vector3.up * 0.01f;
            Vector3 cuff = Vector3.Lerp(el, wr, 0.9f);
            // Path: start -> shoulder -> elbow -> cuff, sampled into rings.
            var path = new List<Vector3> { start, sh, el, cuff };
            var lens = new List<float> { 0f };
            for (int i = 1; i < path.Count; i++) lens.Add(lens[i - 1] + Vector3.Distance(path[i - 1], path[i]));
            float total = lens[lens.Count - 1];
            const int rings = 13;

            Vector3 Along(float d, out Vector3 tangent, out float boneK, out int segIndex)
            {
                for (int i = 1; i < path.Count; i++)
                    if (d <= lens[i] || i == path.Count - 1)
                    {
                        float k = Mathf.Clamp01((d - lens[i - 1]) / Mathf.Max(1e-4f, lens[i] - lens[i - 1]));
                        tangent = (path[i] - path[i - 1]).normalized;
                        boneK = k; segIndex = i - 1;
                        return Vector3.Lerp(path[i - 1], path[i], k);
                    }
                tangent = Vector3.down; boneK = 0; segIndex = 0; return path[0];
            }

            var starts = new List<int>();
            Vector3 refUp = Vector3.forward;
            for (int r = 0; r < rings; r++)
            {
                float d = total * r / (rings - 1);
                var c = Along(d, out var tan, out var k, out var segI);
                // Smooth tangent across the elbow.
                var tPrev = (Along(Mathf.Max(0, d - 0.03f), out _, out _, out _) - c);
                var tNext = (Along(Mathf.Min(total, d + 0.03f), out _, out _, out _) - c);
                if ((tNext - tPrev).sqrMagnitude > 1e-6f) tan = (tNext - tPrev).normalized;
                var bx = Vector3.Cross(tan, refUp).normalized; var by = Vector3.Cross(bx, tan);

                // Radius from the arm vertices in this slab.
                var rr = new float[SleeveSeg];
                foreach (var p in pts)
                {
                    var q = p - c;
                    if (Mathf.Abs(Vector3.Dot(q, tan)) > 0.025f) continue;
                    var flat = q - tan * Vector3.Dot(q, tan);
                    float a = Mathf.Atan2(Vector3.Dot(flat, bx), Vector3.Dot(flat, by));
                    int s = Mathf.Clamp((int)((a + Mathf.PI) / (2f * Mathf.PI) * SleeveSeg), 0, SleeveSeg - 1);
                    rr[s] = Mathf.Max(rr[s], flat.magnitude);
                }
                float f = (float)r / (rings - 1);
                float minR = Mathf.Lerp(0.075f, 0.05f, f);
                float flare = f > 0.6f ? (f - 0.6f) / 0.4f * 0.05f : 0f;
                FillEmpty(rr, minR);
                for (int pass = 0; pass < 2; pass++) Inflate(rr);

                starts.Add(o.v.Count);
                for (int s = 0; s <= SleeveSeg; s++)
                {
                    float a = (s % SleeveSeg + 0.5f) / SleeveSeg * Mathf.PI * 2f - Mathf.PI;
                    float radius = Mathf.Max(rr[s % SleeveSeg], minR * 0.8f) + 0.02f + flare;
                    var p = c + (bx * Mathf.Sin(a) + by * Mathf.Cos(a)) * radius;
                    o.v.Add(p);
                    o.uv.Add(new Vector2((float)s / SleeveSeg * 2f, f * 2f));
                    var wts = new Dictionary<string, float>();
                    if (segI == 0) { wts["clavicle" + sfx] = 1f - k * 0.6f; wts["upperarm" + sfx] = k * 0.6f; }
                    else if (segI == 1)
                    {
                        float toElbow = Mathf.Clamp01((k - 0.8f) / 0.2f) * 0.5f;
                        float fromShoulder = Mathf.Clamp01(1f - k / 0.15f) * 0.3f;
                        wts["upperarm" + sfx] = 1f - toElbow - fromShoulder; wts["lowerarm" + sfx] = toElbow; wts["clavicle" + sfx] = fromShoulder;
                    }
                    else { float fromElbow = Mathf.Clamp01(1f - k / 0.2f) * 0.5f; wts["lowerarm" + sfx] = 1f - fromElbow; wts["upperarm" + sfx] = fromElbow; }
                    o.w.Add(Normalize(sk, wts));
                }
            }
            for (int r = 0; r + 1 < starts.Count; r++) Quads(o, starts[r], starts[r + 1], SleeveSeg, r + 2 >= starts.Count ? 1 : 0, true);
        }

        // ------------------------------------------------------------------ headscarf

        static void BuildHeadscarf(MeshOut o, Skeleton sk, List<Vector3> pts)
        {
            Vector3 head = sk.P("head");
            float crown = float.MinValue, chin = float.MaxValue, front = float.MinValue;
            foreach (var p in pts) if (p.y > head.y - 0.12f) { crown = Mathf.Max(crown, p.y); front = Mathf.Max(front, p.z); }
            foreach (var p in pts) if (p.z > head.z + 0.04f && Mathf.Abs(p.x) < 0.03f && p.y > head.y - 0.15f) chin = Mathf.Min(chin, p.y);
            float hairlineY = crown - 0.05f;
            float bottomY = sk.P("spine_05").y - 0.03f;
            var ys = new List<float>();
            for (float y = crown + 0.012f; y > bottomY; y -= 0.022f) ys.Add(y);
            ys.Add(bottomY);
            int R = ys.Count;
            var rad = new float[R, Seg];
            var centers = new Vector3[R];
            for (int i = 0; i < R; i++)
            {
                centers[i] = new Vector3(0f, ys[i], Mathf.Lerp(head.z, SpineZ(sk, ys[i]), Mathf.Clamp01((head.y - ys[i]) / 0.2f)));
                FitRing(pts, centers[i], 0.016f, rad, i, 0.03f);
            }
            for (int i = 0; i < R; i++) for (int s = 0; s < Seg; s++) rad[i, s] += 0.02f;
            // Below the jaw the cloth hangs: never narrower than the ring above, widening over the shoulders.
            for (int i = 1; i < R; i++)
                if (ys[i] < chin + 0.01f)
                    for (int s = 0; s < Seg; s++) rad[i, s] = Mathf.Max(rad[i, s], rad[i - 1, s] + (ys[i - 1] - ys[i]) * 0.25f);
            for (int pass = 0; pass < 2; pass++) SmoothVertical(rad, 0, R - 1);
            for (int i = 0; i < R; i++) SmoothAngular(rad, i);

            var starts = new List<int>();
            for (int i = 0; i < R; i++)
            {
                starts.Add(o.v.Count);
                for (int s = 0; s <= Seg; s++)
                {
                    float a = (s % Seg + 0.5f) / Seg * Mathf.PI * 2f - Mathf.PI;
                    float r = rad[i, s % Seg];
                    if (i == 0) r *= 0.35f; // close the crown
                    var p = centers[i] + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * r;
                    // Veil hem: shorter in front, longer down the back.
                    float hemShape = Mathf.Lerp(0.035f, -0.11f, Mathf.Abs(a) / Mathf.PI);
                    float hemK = i == R - 1 ? 1f : i == R - 2 ? 0.45f : 0f;
                    p.y = ys[i] + hemShape * hemK;
                    if (hemK > 0f && Mathf.Abs(a) > Mathf.PI * 0.5f) p += new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.02f * hemK;
                    o.v.Add(p);
                    o.uv.Add(new Vector2((float)s / Seg * 3f, i * 0.1f));
                    var wts = new Dictionary<string, float>();
                    float k = Mathf.Clamp01((head.y + 0.02f - p.y) / 0.16f);
                    float shoulder = Mathf.Clamp01((sk.P("neck_01").y - p.y) / 0.08f);
                    wts["head"] = 1f - k;
                    wts["neck_02"] = k * (1f - shoulder);
                    float clavK = Mathf.Clamp01((Mathf.Abs(p.x) - 0.07f) / 0.08f) * 0.7f;
                    wts["spine_05"] = k * shoulder * (1f - clavK);
                    wts[p.x < 0 ? "clavicle_l" : "clavicle_r"] = k * shoulder * clavK;
                    o.w.Add(Normalize(sk, wts));
                }
            }
            // Leave the face open from the hairline to just below the chin; the opening narrows towards the top.
            for (int i = 0; i + 1 < R; i++)
            {
                float mid = (ys[i] + ys[i + 1]) * 0.5f;
                bool faceBand = mid < hairlineY && mid > chin - 0.005f;
                float halfWidth = Mathf.Lerp(62f, 40f, Mathf.InverseLerp(hairlineY - 0.06f, hairlineY, mid));
                for (int s = 0; s < Seg; s++)
                {
                    float a = (s + 0.5f) / Seg * 360f - 180f;
                    if (faceBand && Mathf.Abs(a) < halfWidth) continue;
                    Quad(o, starts[i] + s, starts[i] + s + 1, starts[i + 1] + s, starts[i + 1] + s + 1, 0);
                }
            }
        }

        // ------------------------------------------------------------------ shared helpers

        static void FitRing(List<Vector3> pts, Vector3 c, float band, float[,] rad, int ring, float minR)
        {
            var rr = new float[Seg];
            foreach (var p in pts)
            {
                if (Mathf.Abs(p.y - c.y) > band) continue;
                float dx = p.x - c.x, dz = p.z - c.z;
                float a = Mathf.Atan2(dx, dz);
                int s = Mathf.Clamp((int)((a + Mathf.PI) / (2f * Mathf.PI) * Seg), 0, Seg - 1);
                rr[s] = Mathf.Max(rr[s], Mathf.Sqrt(dx * dx + dz * dz));
            }
            FillEmpty(rr, minR);
            for (int s = 0; s < Seg; s++) rad[ring, s] = rr[s];
        }

        static void FillEmpty(float[] rr, float fallback)
        {
            int n = rr.Length; bool any = false;
            for (int s = 0; s < n; s++) any |= rr[s] > 0f;
            if (!any) { for (int s = 0; s < n; s++) rr[s] = fallback; return; }
            var copy = (float[])rr.Clone();
            for (int s = 0; s < n; s++)
            {
                if (copy[s] > 0f) continue;
                int l = 1, r = 1;
                while (copy[(s - l + n) % n] <= 0f) l++;
                while (copy[(s + r) % n] <= 0f) r++;
                rr[s] = Mathf.Lerp(copy[(s - l + n) % n], copy[(s + r) % n], (float)l / (l + r));
            }
        }

        static void Inflate(float[] rr)
        {
            int n = rr.Length; var c = (float[])rr.Clone();
            for (int s = 0; s < n; s++) rr[s] = Mathf.Max(c[s], (c[(s + n - 1) % n] + c[s] * 2f + c[(s + 1) % n]) * 0.25f);
        }

        static void SmoothAngular(float[,] rad, int i)
        {
            var row = new float[Seg];
            for (int s = 0; s < Seg; s++) row[s] = rad[i, s];
            Inflate(row); Inflate(row);
            for (int s = 0; s < Seg; s++) rad[i, s] = row[s];
        }

        static void SmoothVertical(float[,] rad, int from, int to)
        {
            int R = rad.GetLength(0);
            var c = (float[,])rad.Clone();
            for (int i = Mathf.Max(1, from); i <= Mathf.Min(to, R - 2); i++)
                for (int s = 0; s < Seg; s++)
                    rad[i, s] = Mathf.Max(c[i, s], (c[i - 1, s] + 2f * c[i, s] + c[i + 1, s]) * 0.25f);
        }

        static void Quads(MeshOut o, int a, int b, int seg, int sub, bool flip = false)
        {
            for (int s = 0; s < seg; s++) Quad(o, a + s, a + s + 1, b + s, b + s + 1, sub, flip);
        }

        // a0,a1 on the upper ring, b0,b1 on the lower ring; outward-facing for counter-clockwise rings seen from above.
        static void Quad(MeshOut o, int a0, int a1, int b0, int b1, int sub, bool flip = false)
        {
            var t = o.tris[sub];
            if (flip) { t.Add(a0); t.Add(a1); t.Add(b0); t.Add(a1); t.Add(b1); t.Add(b0); }
            else { t.Add(a0); t.Add(b0); t.Add(a1); t.Add(a1); t.Add(b0); t.Add(b1); }
        }

        static float SegDist(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        // Bone weights are stored as indices into a per-mesh bone list resolved in Attach().
        static readonly List<string> boneOrder = new List<string>();

        static BoneWeight1[] Normalize(Skeleton sk, Dictionary<string, float> wts)
        {
            var list = new List<KeyValuePair<string, float>>(wts);
            list.RemoveAll(kv => kv.Value <= 0.001f);
            list.Sort((x, y) => y.Value.CompareTo(x.Value));
            if (list.Count > 4) list.RemoveRange(4, list.Count - 4);
            float sum = 0f; foreach (var kv in list) sum += kv.Value;
            var res = new BoneWeight1[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                sk[list[i].Key].GetType(); // validates the bone exists
                int idx = boneOrder.IndexOf(list[i].Key);
                if (idx < 0) { boneOrder.Add(list[i].Key); idx = boneOrder.Count - 1; }
                res[i] = new BoneWeight1 { boneIndex = idx, weight = list[i].Value / sum };
            }
            return res;
        }

        static void Attach(Transform model, string name, MeshOut o, Skeleton sk, string meshPath, Material[] mats, Transform rootBone)
        {
            var go = new GameObject(name);
            go.transform.SetParent(model, false);
            var toLocal = go.transform.worldToLocalMatrix;

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(meshPath) };
            var verts = new Vector3[o.v.Count];
            for (int i = 0; i < verts.Length; i++) verts[i] = toLocal.MultiplyPoint3x4(o.v[i]);
            mesh.vertices = verts;
            mesh.SetUVs(0, o.uv);
            mesh.subMeshCount = mats.Length;
            for (int s = 0; s < mats.Length; s++)
            {
                var tris = new List<int>(o.tris[s]);
                if (s == mats.Length - 1) for (int k = mats.Length; k < o.tris.Length; k++) tris.AddRange(o.tris[k]);
                mesh.SetTriangles(tris, s);
            }

            var bones = new Transform[boneOrder.Count];
            var bind = new Matrix4x4[boneOrder.Count];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = sk[boneOrder[i]];
                bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            }
            var counts = new byte[o.w.Count];
            var flat = new List<BoneWeight1>();
            for (int i = 0; i < o.w.Count; i++) { counts[i] = (byte)o.w[i].Length; flat.AddRange(o.w[i]); }
            var countsNative = new Unity.Collections.NativeArray<byte>(counts, Unity.Collections.Allocator.Temp);
            var weightsNative = new Unity.Collections.NativeArray<BoneWeight1>(flat.ToArray(), Unity.Collections.Allocator.Temp);
            mesh.SetBoneWeights(countsNative, weightsNative);
            countsNative.Dispose(); weightsNative.Dispose();
            mesh.bindposes = bind;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            boneOrder.Clear();

            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(mesh, meshPath);

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = rootBone;
            smr.sharedMaterials = mats;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(rootBone.InverseTransformPoint(go.transform.TransformPoint(mesh.bounds.center)), mesh.bounds.size * 1.5f);
        }

        static Material Fabric(string path, Color color, float smoothness)
        {
            var tex = WeaveTexture();
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color);
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(6f, 6f));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Cull", 0f); // both sides: the inside shows at the collar, hem and cuffs
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // Soft linen weave (greyscale, tinted by the material colour).
        static Texture2D WeaveTexture()
        {
            const string path = "Assets/Ascension/Characters/T_Linen_Weave.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGB24, true);
            var rnd = new System.Random(7);
            var rowNoise = new float[N]; var colNoise = new float[N];
            for (int i = 0; i < N; i++) { rowNoise[i] = (float)rnd.NextDouble(); colNoise[i] = (float)rnd.NextDouble(); }
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float warp = 0.5f + 0.5f * Mathf.Sin(x * Mathf.PI * 2f / 4f);
                    float weft = 0.5f + 0.5f * Mathf.Sin(y * Mathf.PI * 2f / 4f);
                    bool over = ((x / 4) + (y / 4)) % 2 == 0;
                    float thread = over ? warp : weft;
                    float slub = 0.06f * (rowNoise[y] - 0.5f) + 0.06f * (colNoise[x] - 0.5f);
                    float v = Mathf.Clamp01(0.86f + 0.1f * thread + slub + 0.03f * ((float)rnd.NextDouble() - 0.5f));
                    tex.SetPixel(x, y, new Color(v, v, v));
                }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat; imp.maxTextureSize = 256; imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
