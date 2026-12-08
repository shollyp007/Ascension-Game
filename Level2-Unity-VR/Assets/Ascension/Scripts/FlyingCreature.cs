using System.Collections;
using UnityEngine;

namespace Ascension
{
    // A fear creature (Meshy models: Dragon, Pterosaur). It flies in from the side of the storm,
    // hovers off to one side of John, breathes fire that roars past close to him (never straight
    // through the view, for comfort), then banks away and leaves. Looking at it pulls John's eyes
    // off the Light, so it is a test of focus, like the lightning.
    // The models have no skeleton, so the wings are flapped by bending the mesh in code.
    public class FlyingCreature : MonoBehaviour
    {
        [Header("Look")]
        public float wingspan = 7f;
        public float flapSpeed = 0.9f;        // flaps per second
        public float flapAngle = 32f;         // degrees
        [Header("Fire")]
        public Material fireMaterial;
        [Header("Sound")]
        public string roarClip = "SFX/dragon_roar";
        public string fireClip = "SFX/fire_breath";
        public string wingClip = "SFX/wing_flaps";

        public bool Done { get; private set; }
        public bool Breathing => breathing;   // fire is coming out right now

        Transform model, mouth, snout, snoutFwd;
        // Jaw: the lower jaw's vertices (weights painted in Blender as vertex colour R) swing open around a hinge.
        int[] jawIdx; float[] jawW; Vector3 hingeM, axisM; float jawSign = 1f, jawAngle, jawTarget;
        Vector3 snoutLocalDir = Vector3.forward;
        ParticleSystem core, smoke, embers; Light mouthGlow; float roarOpenUntil;
        MeshFilter mf; Mesh mesh;
        // Rigged creatures (Codex rig, Dec 2026): a skinned mesh with a flight-loop clip ("Fly")
        // and a jaw pose ("JawOpen") layered on the jaw bone. Older static meshes still bend in code.
        SkinnedMeshRenderer smr; Animation anim; AnimationState flyState, jawState; bool rigged; Transform meshT;
        Vector3[] baseV, work;
        Vector3 rM, uM, cM; float halfSpan, inner;
        float phase, flapAmount = 1f;
        ParticleSystem fire; Light fireLight;
        AudioSource voiceSrc, fireSrc, wingSrc;
        bool breathing;

        void Awake() { Setup(); }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r) return r; }
            return null;
        }

        void Setup()
        {
            smr = GetComponentInChildren<SkinnedMeshRenderer>();
            rigged = smr != null && smr.sharedMesh != null;
            if (rigged) { meshT = smr.transform; mesh = smr.sharedMesh; smr.updateWhenOffscreen = true; }
            else { mf = GetComponentInChildren<MeshFilter>(); mesh = mf.mesh; meshT = mf.transform; }   // instance, so wings can bend
            model = transform.GetChild(0);
            mouth = FindDeep(transform, "Mouth");
            var back = FindDeep(transform, "Back");
            baseV = mesh.vertices; work = rigged ? null : (Vector3[])baseV.Clone();

            // Orient: mouth direction -> forward (+Z), back -> up (+Y), wings along X. Then centre and scale.
            Vector3 cW = meshT.TransformPoint(mesh.bounds.center);
            Vector3 f = (mouth ? mouth.position : cW + transform.forward) - cW;
            Vector3 u = (back ? back.position : cW + transform.up) - cW;
            Quaternion X = transform.rotation * Quaternion.Inverse(Quaternion.LookRotation(f, u));
            model.rotation = X * model.rotation;
            Vector3 rightW = transform.right;
            float mn = float.MaxValue, mx = float.MinValue;
            foreach (var v in baseV) { float s = Vector3.Dot(meshT.TransformPoint(v), rightW); mn = Mathf.Min(mn, s); mx = Mathf.Max(mx, s); }
            float span = Mathf.Max(0.01f, mx - mn);
            model.localScale *= wingspan / span;
            cW = meshT.TransformPoint(mesh.bounds.center);
            model.position += transform.position - cW;

            // Wing-bend data in mesh space.
            rM = meshT.InverseTransformDirection(transform.right).normalized;
            uM = meshT.InverseTransformDirection(transform.up).normalized;
            cM = mesh.bounds.center;
            halfSpan = 0f;
            foreach (var v in baseV) halfSpan = Mathf.Max(halfSpan, Mathf.Abs(Vector3.Dot(v - cM, rM)));
            inner = halfSpan * 0.12f;
            phase = Random.value * 6.28f;

            // Where the fire really starts: the mouth opening (Snout), pointing along the snout (SnoutFwd).
            snout = FindDeep(transform, "Snout"); snoutFwd = FindDeep(transform, "SnoutFwd");
            if (!snout) snout = mouth;
            if (snout && snoutFwd) snoutLocalDir = transform.InverseTransformDirection((snoutFwd.position - snout.position).normalized);
            if (rigged) SetupRig(); else SetupJaw();

            BuildFire();

            // A warm light in front of and below the creature so it reads against the dark storm sky.
            var kl = new GameObject("Creature Light").AddComponent<Light>();
            kl.transform.SetParent(transform, false);
            kl.transform.localPosition = new Vector3(0f, -wingspan * 0.25f, wingspan * 0.55f);
            kl.type = LightType.Point; kl.color = new Color(1f, 0.62f, 0.38f);
            kl.range = wingspan * 1.6f; kl.intensity = 3.5f; kl.shadows = LightShadows.None;
            voiceSrc = Src(1f, 8f); fireSrc = Src(0.9f, 6f); wingSrc = Src(0.5f, 4f);
            var wc = Resources.Load<AudioClip>(wingClip);
            if (wc) { wingSrc.clip = wc; wingSrc.loop = true; wingSrc.Play(); }
        }

        void SetupRig()
        {
            anim = GetComponentInChildren<Animation>();
            if (!anim) { rigged = false; return; }
            anim.cullingType = AnimationCullingType.AlwaysAnimate;
            flyState = anim["Fly"];
            if (flyState) { flyState.wrapMode = WrapMode.Loop; flyState.layer = 0; anim.Play("Fly"); flyState.normalizedTime = Random.value; }
            jawState = anim["JawOpen"];
            var jaw = FindDeep(transform, "jaw");
            if (jawState && jaw)
            {
                jawState.layer = 1; jawState.AddMixingTransform(jaw, true);
                jawState.wrapMode = WrapMode.ClampForever; jawState.speed = 0f; jawState.normalizedTime = 1f;
                jawState.weight = 0f; jawState.enabled = true;
            }
        }

        void SetupJaw()
        {
            var hinge = FindDeep(transform, "JawHinge"); var axis = FindDeep(transform, "JawAxis"); var open = FindDeep(transform, "JawOpen");
            var cols = mesh.colors;
            if (!hinge || !axis || cols == null || cols.Length != baseV.Length) return;
            var idx = new System.Collections.Generic.List<int>(); var w = new System.Collections.Generic.List<float>();
            for (int i = 0; i < cols.Length; i++) if (cols[i].r > 0.01f) { idx.Add(i); w.Add(cols[i].r); }
            if (idx.Count == 0) return;
            jawIdx = idx.ToArray(); jawW = w.ToArray();
            hingeM = mf.transform.InverseTransformPoint(hinge.position);
            axisM = (mf.transform.InverseTransformPoint(axis.position) - hingeM).normalized;
            if (open && snout)
            {
                // Which way round opens the mouth: the way that moves the jaw towards the JawOpen marker.
                Vector3 r = mf.transform.InverseTransformPoint(snout.position) - hingeM, target = mf.transform.InverseTransformPoint(open.position);
                Vector3 a = hingeM + Quaternion.AngleAxis(15f, axisM) * r, b = hingeM + Quaternion.AngleAxis(-15f, axisM) * r;
                jawSign = (a - target).sqrMagnitude <= (b - target).sqrMagnitude ? 1f : -1f;
            }
        }

        AudioSource Src(float vol, float minDist)
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.spatialBlend = 1f; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = minDist; a.maxDistance = 90f;
            a.volume = vol; a.playOnAwake = false; a.dopplerLevel = 0.3f;
            return a;
        }

        // Fire breath in layers: a white-hot jet right at the mouth, rolling orange flames that widen,
        // dark smoke that lifts off the flame, and sparks that fall away. A glow lights the open mouth first.
        void BuildFire()
        {
            Transform at = snout ? snout : transform;
            // On a rigged creature the snout rides a bone that carries the FBX import scale; particles and
            // lights would inherit it, so they hang off an unscaled origin that follows the snout instead.
            if (rigged && snout)
            {
                fireAt = new GameObject("Fire Origin").transform;
                fireAt.SetParent(transform, false); fireAt.position = snout.position; at = fireAt;
            }
            var flameTex = FlameTexture(); var smokeTex = SmokeTexture();
            Material Additive() { var m = fireMaterial ? new Material(fireMaterial) : new Material(Shader.Find("Sprites/Default")); m.mainTexture = flameTex; return m; }

            // Main rolling flames
            fire = MakePS("Fire Breath", at, Additive(), 900);
            var main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(16f, 22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = -0.25f;
            var sh = fire.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 7f; sh.radius = 0.05f;
            var sz = fire.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.35f, 3.2f), new Keyframe(1f, 7.5f)));
            var col = fire.colorOverLifetime; col.enabled = true;
            col.color = Grad(new[] { (new Color(1f, 0.92f, 0.7f), 0f), (new Color(1f, 0.62f, 0.18f), 0.22f), (new Color(0.95f, 0.32f, 0.06f), 0.5f), (new Color(0.45f, 0.1f, 0.03f), 0.8f), (new Color(0.1f, 0.05f, 0.04f), 1f) },
                             new[] { (0.0f, 0f), (0.95f, 0.06f), (0.85f, 0.4f), (0.4f, 0.75f), (0f, 1f) });
            var lv = fire.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 7f; lv.dampen = 0.08f;   // the jet slows and billows
            var rot = fire.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
            var noise = fire.noise; noise.enabled = true; noise.strength = new ParticleSystem.MinMaxCurve(0.2f, 1.4f); noise.frequency = 0.8f; noise.scrollSpeed = 1.5f; noise.octaveCount = 2;

            // White-hot core jet
            core = MakePS("Fire Core", at, Additive(), 500);
            var cm = core.main; cm.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.22f); cm.startSpeed = new ParticleSystem.MinMaxCurve(20f, 26f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f); cm.startColor = new Color(1f, 0.95f, 0.85f, 1f);
            var csh = core.shape; csh.shapeType = ParticleSystemShapeType.Cone; csh.angle = 3f; csh.radius = 0.03f;
            var csz = core.sizeOverLifetime; csz.enabled = true; csz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var ccol = core.colorOverLifetime; ccol.enabled = true;
            ccol.color = Grad(new[] { (new Color(1f, 1f, 0.95f), 0f), (new Color(1f, 0.8f, 0.4f), 1f) }, new[] { (1f, 0f), (0.6f, 1f) });
            var cr = core.GetComponent<ParticleSystemRenderer>(); cr.renderMode = ParticleSystemRenderMode.Stretch; cr.velocityScale = 0.035f; cr.lengthScale = 1.5f;

            // Smoke (alpha-blended, dark) rising off the flames
            var smokeMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = smokeTex };
            smoke = MakePS("Fire Smoke", at, smokeMat, 400);
            var sm = smoke.main; sm.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f); sm.startSpeed = new ParticleSystem.MinMaxCurve(9f, 13f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f); sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); sm.gravityModifier = -0.12f;
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.16f, 0.13f, 0.12f, 0.5f), new Color(0.28f, 0.24f, 0.22f, 0.4f));
            var ssh = smoke.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 10f; ssh.radius = 0.1f;
            var slv = smoke.limitVelocityOverLifetime; slv.enabled = true; slv.limit = 2.5f; slv.dampen = 0.12f;
            var ssz = smoke.sizeOverLifetime; ssz.enabled = true; ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 6f));
            var scol = smoke.colorOverLifetime; scol.enabled = true;
            scol.color = Grad(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (0f, 0.15f), (0.8f, 0.35f), (0f, 1f) });
            var srot = smoke.rotationOverLifetime; srot.enabled = true; srot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            var sn = smoke.noise; sn.enabled = true; sn.strength = 0.8f; sn.frequency = 0.4f;
            smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f;   // behind the flames

            // Sparks
            embers = MakePS("Fire Sparks", at, Additive(), 300);
            var em = embers.main; em.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); em.startSpeed = new ParticleSystem.MinMaxCurve(10f, 18f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); em.gravityModifier = 0.6f; em.startColor = new Color(1f, 0.75f, 0.35f, 1f);
            var esh = embers.shape; esh.shapeType = ParticleSystemShapeType.Cone; esh.angle = 16f; esh.radius = 0.05f;
            var er = embers.GetComponent<ParticleSystemRenderer>(); er.renderMode = ParticleSystemRenderMode.Stretch; er.velocityScale = 0.04f;

            // Light: a glow in the mouth, and the fire's light that travels down the flame.
            mouthGlow = new GameObject("Mouth Glow").AddComponent<Light>();
            mouthGlow.transform.SetParent(at, false);
            mouthGlow.type = LightType.Point; mouthGlow.color = new Color(1f, 0.5f, 0.15f); mouthGlow.range = 4f; mouthGlow.intensity = 0f; mouthGlow.shadows = LightShadows.None;
            var lg = new GameObject("Fire Light");
            lg.transform.SetParent(fire.transform, false);
            lg.transform.localPosition = new Vector3(0f, 0f, 4f);
            fireLight = lg.AddComponent<Light>();
            fireLight.type = LightType.Point; fireLight.color = new Color(1f, 0.55f, 0.18f);
            fireLight.range = 30f; fireLight.intensity = 0f; fireLight.shadows = LightShadows.None;
        }

        ParticleSystem MakePS(string name, Transform parent, Material mat, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.duration = 1f; m.loop = true; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = max; m.scalingMode = ParticleSystemScalingMode.Shape;
            var e = ps.emission; e.rateOverTime = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        static Gradient Grad((Color c, float t)[] cols, (float a, float t)[] alphas)
        {
            var g = new Gradient(); var ck = new GradientColorKey[cols.Length]; var ak = new GradientAlphaKey[alphas.Length];
            for (int i = 0; i < cols.Length; i++) ck[i] = new GradientColorKey(cols[i].c, cols[i].t);
            for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t);
            g.SetKeys(ck, ak); return g;
        }

        // A soft, torn-edged flame puff (noise inside a round falloff), so the fire is not made of round dots.
        static Texture2D FlameTexture() => Puff(128, 4.5f, 0.55f, 11);
        static Texture2D SmokeTexture() => Puff(128, 3f, 0.35f, 29);
        static Texture2D Puff(int n, float freq, float rough, int seed)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            float o = seed * 7.13f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                    float nz = Mathf.PerlinNoise(u * freq + o, v * freq + o) * 0.65f + Mathf.PerlinNoise(u * freq * 2.7f - o, v * freq * 2.7f + o) * 0.35f;
                    float edge = Mathf.Clamp01(1f - d / (0.62f + rough * (nz - 0.5f) * 1.2f + 0.3f));
                    float a = Mathf.Pow(edge, 1.6f) * Mathf.Lerp(0.55f, 1f, nz);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            t.Apply(true); return t;
        }

        void Update()
        {
            if (rigged) { UpdateRig(); return; }
            // Wing flap by bending the mesh outward of the shoulders.
            phase += Time.deltaTime * flapSpeed * Mathf.PI * 2f;
            float a = flapAngle * Mathf.Deg2Rad * flapAmount * Mathf.Sin(phase);
            float ramp = halfSpan * 0.3f;
            for (int i = 0; i < baseV.Length; i++)
            {
                Vector3 v = baseV[i];
                float s = Vector3.Dot(v - cM, rM), ab = Mathf.Abs(s), d = ab - inner;
                if (d <= 0f) { work[i] = v; continue; }
                float th = a * Mathf.Clamp01(d / ramp) * (0.6f + 0.4f * d / halfSpan);
                float sg = s >= 0f ? 1f : -1f;
                work[i] = v + rM * (sg * (inner + d * Mathf.Cos(th) - ab)) + uM * (d * Mathf.Sin(th));
            }
            // Jaw: opens wide to breathe fire, half-open to roar, nearly shut otherwise.
            jawTarget = breathing ? 34f : (Time.time < roarOpenUntil ? 24f : 2f);
            jawAngle = Mathf.MoveTowards(jawAngle, jawTarget, Time.deltaTime * (jawTarget > jawAngle ? 140f : 60f));
            if (jawIdx != null && jawAngle > 0.05f)
            {
                Quaternion q = Quaternion.AngleAxis(jawSign * jawAngle, axisM);
                for (int k = 0; k < jawIdx.Length; k++)
                {
                    int i = jawIdx[k]; Vector3 v = work[i];
                    work[i] = Vector3.Lerp(v, hingeM + q * (v - hingeM), jawW[k]);
                }
            }
            mesh.vertices = work;

            float flick = Mathf.PerlinNoise(Time.time * 14f, 0.3f);
            if (breathing && fireLight) fireLight.intensity = 5f + flick * 6f;
            if (mouthGlow) mouthGlow.intensity = Mathf.MoveTowards(mouthGlow.intensity, glowTarget * (0.7f + 0.6f * flick), Time.deltaTime * 20f);
        }

        void UpdateRig()
        {
            // Wingbeats come from the rig's flight loop (about 0.8 beats a second); faster when it is working hard.
            if (flyState) flyState.speed = (flapSpeed / 0.8f) * Mathf.Lerp(0.85f, 1.2f, Mathf.InverseLerp(0.6f, 1.3f, flapAmount));
            jawTarget = breathing ? 34f : (Time.time < roarOpenUntil ? 24f : 0f);
            jawAngle = Mathf.MoveTowards(jawAngle, jawTarget, Time.deltaTime * (jawTarget > jawAngle ? 140f : 60f));
            if (jawState) { jawState.enabled = true; jawState.weight = Mathf.Clamp01(jawAngle / 34f); }
            float flick = Mathf.PerlinNoise(Time.time * 14f, 0.3f);
            if (breathing && fireLight) fireLight.intensity = 5f + flick * 6f;
            if (mouthGlow) mouthGlow.intensity = Mathf.MoveTowards(mouthGlow.intensity, glowTarget * (0.7f + 0.6f * flick), Time.deltaTime * 20f);
        }

        Transform fireAt;
        void LateUpdate() { if (fireAt && snout) fireAt.position = snout.position; }

        float glowTarget;
        void SetFire(bool on)
        {
            breathing = on;
            float r = on ? 1f : 0f;
            void Rate(ParticleSystem ps, float v) { if (!ps) return; var e = ps.emission; e.rateOverTime = v * r; if (on && !ps.isPlaying) ps.Play(); }
            Rate(fire, 260f); Rate(core, 220f); Rate(smoke, 45f); Rate(embers, 60f);
            if (!on && fireLight) fireLight.intensity = 0f;
        }

        // Aim the snout (not the body) at a point: the head turns, the body follows.
        Quaternion AimSnout(Quaternion body, Vector3 from, Vector3 at)
        {
            Vector3 d = at - from; if (d.sqrMagnitude < 1e-4f) return body;
            // The smallest turn that points the snout at the target: the body pitches up, it does not roll over.
            return Quaternion.FromToRotation(body * snoutLocalDir, d.normalized) * body;
        }

        static Vector3 Bez(Vector3 a, Vector3 b, Vector3 c, float t) { float u = 1f - t; return u * u * a + 2f * u * t * b + t * t * c; }

        // side: +1 = comes from John's right, -1 = from his left.
        public IEnumerator Attack(Transform head, Vector3 lightPos, float side)
        {
            Vector3 toL = lightPos - head.position; toL.y = 0f; toL = toL.sqrMagnitude > 0.01f ? toL.normalized : Vector3.forward;
            Vector3 rgt = Vector3.Cross(Vector3.up, toL);
            // Offsets relative to John (he keeps moving slowly).
            // Comes out of the storm AHEAD of John (inside his view while he watches the Light),
            // swoops toward him and hovers just off to one side, so it is clearly seen.
            Vector3 oStart = rgt * side * 22f + toL * 75f + Vector3.up * 20f;
            Vector3 oDip = rgt * side * 12f + toL * 32f + Vector3.up * 5f;
            Vector3 oHover = rgt * side * 6.5f + toL * 12f + Vector3.up * 2.6f;
            Vector3 oExit = -rgt * side * 55f + toL * 20f + Vector3.up * 32f;
            Vector3 Pp() { Vector3 p = head.position; p.y = 0f; return p; }

            transform.position = Pp() + oStart;
            Vector3 last = transform.position;

            // 1. Swoop in.
            float T = 6.5f, t = 0f; bool roared = false;
            while (t < T)
            {
                t += Time.deltaTime; float k = Mathf.SmoothStep(0f, 1f, t / T);
                Vector3 p = Pp() + Bez(oStart, oDip, oHover, k);
                if (!roared && t > 0.8f) { roared = true; Play(voiceSrc, roarClip); roarOpenUntil = Time.time + 1.8f; }
                Face(p - last, side * 25f * (1f - k)); transform.position = p; last = p;
                flapAmount = Mathf.Lerp(0.6f, 1.2f, k);
                yield return null;
            }

            // 2. Hover, turn the head to John, open the jaws and breathe fire past him.
            t = 0f; float hoverT = 7f;
            while (t < hoverT)
            {
                t += Time.deltaTime;
                Vector3 p = Pp() + oHover + Vector3.up * Mathf.Sin(t * 2.2f) * 0.6f;
                transform.position = p; last = p;
                // Aim the flames to rush past John on the creature's side, a little low: close, but not through his eyes.
                Vector3 aim = head.position + rgt * side * 2.4f - Vector3.up * 0.9f + toL * 1.5f;
                Vector3 mouthPos = snout ? snout.position : p;
                // Rear up part-way towards the target (like a dragon lifting its head to breathe), keeping the wings level-ish.
                Quaternion level = Quaternion.LookRotation((head.position - p).normalized, Vector3.up);
                Quaternion want2 = Quaternion.Slerp(level, AimSnout(level, mouthPos, aim), 0.75f);
                transform.rotation = Quaternion.Slerp(transform.rotation, want2, Time.deltaTime * 3f);
                flapAmount = 1.3f;
                // Two bursts: the mouth opens and glows, then the fire comes; a pause between so John can see the creature.
                bool want = (t > 1.5f && t < 3.6f) || (t > 4.7f && t < 6.4f);
                bool warm = (t > 0.9f && t < 3.6f) || (t > 4.2f && t < 6.4f);
                glowTarget = want ? 7f : warm ? 4f : 0f;
                if (warm && !want) roarOpenUntil = Time.time + 0.2f;   // jaws part before the flame
                if (want && !breathing) { SetFire(true); Play(fireSrc, fireClip); }
                if (!want && breathing) SetFire(false);
                if (snout && snoutFwd)
                {
                    // Flames leave along the snout, bent towards the target.
                    Vector3 sd = (snoutFwd.position - snout.position).normalized, ad = (aim - snout.position).normalized;
                    Quaternion dir = Quaternion.LookRotation(Vector3.Slerp(sd, ad, 0.6f), Vector3.up);
                    foreach (var ps in new[] { fire, core, smoke, embers }) if (ps) ps.transform.rotation = dir;
                }
                yield return null;
            }
            SetFire(false); glowTarget = 0f;
            if (fireLight) fireLight.intensity = 0f;

            // 3. Bank away and leave.
            Vector3 from = transform.position - Pp(); t = 0f; T = 5f;
            Vector3 oMid = (from + oExit) * 0.5f + toL * 12f + Vector3.up * 6f;
            Play(voiceSrc, roarClip, 0.6f);
            while (t < T)
            {
                t += Time.deltaTime; float k = Mathf.SmoothStep(0f, 1f, t / T);
                Vector3 p = Pp() + Bez(from, oMid, oExit, k);
                Face(p - last, -side * 30f); transform.position = p; last = p;
                flapAmount = 1.1f;
                yield return null;
            }
            Done = true;
            Destroy(gameObject);
        }

        // Testing / recording: hover in front of the viewer, side-on, and breathe fire twice past them, then leave.
        public IEnumerator Showcase(Transform head)
        {
            Vector3 fwd = head.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 rgt = Vector3.Cross(Vector3.up, fwd);
            float t = 0f;
            transform.position = head.position + fwd * 16f + rgt * 4f + Vector3.up * 1.5f;
            transform.rotation = Quaternion.LookRotation(-rgt, Vector3.up);
            while (t < 11f)
            {
                t += Time.deltaTime;
                Vector3 p = head.position + fwd * 16f + rgt * 4f + Vector3.up * (1.5f + Mathf.Sin(t * 2.2f) * 0.4f);
                transform.position = p;
                Vector3 aim = head.position - rgt * 6f + fwd * 10f - Vector3.up * 0.5f;   // past John, across his view
                Quaternion level = Quaternion.LookRotation((aim - p).normalized, Vector3.up);
                Quaternion want2 = Quaternion.Slerp(level, AimSnout(level, snout ? snout.position : p, aim), 0.75f);
                transform.rotation = Quaternion.Slerp(transform.rotation, want2, Time.deltaTime * 3f);
                flapAmount = 1.3f;
                bool want = (t > 1.5f && t < 4.5f) || (t > 6f && t < 9f);
                bool warm = (t > 0.9f && t < 4.5f) || (t > 5.4f && t < 9f);
                glowTarget = want ? 7f : warm ? 4f : 0f;
                if (warm && !want) roarOpenUntil = Time.time + 0.2f;
                if (t > 0.3f && t < 0.35f) { Play(voiceSrc, roarClip); roarOpenUntil = Time.time + 1.2f; }
                if (want && !breathing) { SetFire(true); Play(fireSrc, fireClip); }
                if (!want && breathing) SetFire(false);
                if (snout && snoutFwd)
                {
                    Vector3 sd = (snoutFwd.position - snout.position).normalized, ad = (aim - snout.position).normalized;
                    Quaternion dir = Quaternion.LookRotation(Vector3.Slerp(sd, ad, 0.6f), Vector3.up);
                    foreach (var ps in new[] { fire, core, smoke, embers }) if (ps) ps.transform.rotation = dir;
                }
                yield return null;
            }
            SetFire(false); glowTarget = 0f;
            Done = true; Destroy(gameObject);
        }

        void Face(Vector3 vel, float bank)
        {
            if (vel.sqrMagnitude < 1e-6f) return;
            Quaternion q = Quaternion.LookRotation(vel.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, bank);
            transform.rotation = Quaternion.Slerp(transform.rotation, q, Time.deltaTime * 2.5f);
        }

        void Play(AudioSource src, string clipName, float vol = 1f)
        {
            var c = Resources.Load<AudioClip>(clipName);
            if (c && src) src.PlayOneShot(c, vol);
        }

        public void FleeNow() { StopAllCoroutines(); Destroy(gameObject); }
    }
}
