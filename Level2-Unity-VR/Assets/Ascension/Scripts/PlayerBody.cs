using UnityEngine;

namespace Ascension
{
    // John's virtual body: look down and you see your chest, legs and feet; hands can be raised into view.
    // Built from simple shapes at runtime (placeholder until a real character model is added).
    // Phone VR cannot track real hands/feet, so legs are animated from movement and hands are raised by the story.
    // On a headset with hand tracking (e.g. Quest), drive leftHand/rightHand from the tracked hands instead.
    public class PlayerBody : MonoBehaviour
    {
        public Transform cam;
        [Range(0, 1)] public float handsRaise = 0f;   // 0 = at sides, 1 = held up in front
        public Transform leftHand, rightHand;

        Transform root, torso, footL, footR;
        Transform[] legs = new Transform[2], upperArms = new Transform[2], foreArms = new Transform[2];
        float raiseS, phase, moveS; Vector3 lastPos;

        void Awake()
        {
            root = new GameObject("John Body").transform;
            root.SetParent(transform, false);
            var john = Resources.Load<GameObject>("Characters/John");
            if (john) { BuildMeshy(john); return; }
            var tunic = Mat(new Color(0.55f, 0.47f, 0.36f));
            var cloth = Mat(new Color(0.30f, 0.26f, 0.22f));
            var skin = Mat(new Color(0.60f, 0.42f, 0.30f));
            var sandal = Mat(new Color(0.25f, 0.17f, 0.10f));

            torso = Part(PrimitiveType.Capsule, "Torso", tunic);
            torso.localPosition = new Vector3(0f, 0.97f, -0.2f);
            torso.localScale = new Vector3(0.33f, 0.27f, 0.17f);
            for (int i = 0; i < 2; i++)
            {
                legs[i] = Part(PrimitiveType.Cylinder, i == 0 ? "Leg L" : "Leg R", cloth);
                upperArms[i] = Part(PrimitiveType.Cylinder, i == 0 ? "Upper Arm L" : "Upper Arm R", tunic);
                foreArms[i] = Part(PrimitiveType.Cylinder, i == 0 ? "Forearm L" : "Forearm R", skin);
            }
            footL = Foot("Foot L", sandal, skin); footR = Foot("Foot R", sandal, skin);
            // Tunic skirt to the knee and a rope belt.
            var skirt = Part(PrimitiveType.Cylinder, "Tunic Skirt", tunic);
            skirt.localPosition = new Vector3(0f, 0.62f, -0.12f); skirt.localScale = new Vector3(0.40f, 0.17f, 0.30f);
            var belt = Part(PrimitiveType.Cylinder, "Rope Belt", sandal);
            belt.localPosition = new Vector3(0f, 0.80f, -0.13f); belt.localScale = new Vector3(0.37f, 0.02f, 0.25f);
            var sash = Part(PrimitiveType.Cube, "Belt Knot", sandal);
            sash.localPosition = new Vector3(0.08f, 0.72f, -0.01f); sash.localScale = new Vector3(0.03f, 0.16f, 0.02f);
            leftHand = Hand("Hand L", skin, -1f); rightHand = Hand("Hand R", skin, 1f);
            lastPos = transform.position;
        }

        // A hand with a palm, four jointed fingers and a thumb (local +Z = towards the fingertips, +Y = back of the hand).
        Transform Hand(string name, Material skin, float side)
        {
            var h = new GameObject(name).transform; h.SetParent(root, false);
            var palm = Part(PrimitiveType.Capsule, "Palm", skin); palm.SetParent(h, false);
            palm.localPosition = new Vector3(0f, 0f, 0.035f); palm.localRotation = Quaternion.Euler(90f, 0f, 0f);
            palm.localScale = new Vector3(0.082f, 0.05f, 0.028f);
            float[] lens = { 0.072f, 0.082f, 0.078f, 0.06f };
            for (int f = 0; f < 4; f++)
            {
                float x = (f - 1.5f) * 0.019f * side, len = lens[f];
                for (int seg = 0; seg < 2; seg++)
                {
                    var bone = Part(PrimitiveType.Capsule, $"Finger {f + 1}.{seg + 1}", skin); bone.SetParent(h, false);
                    float l = len * (seg == 0 ? 0.55f : 0.45f), z = 0.072f + (seg == 0 ? l * 0.5f : len * 0.55f + l * 0.5f);
                    float curl = seg == 0 ? 0f : 0.006f;
                    bone.localPosition = new Vector3(x, -curl, z); bone.localRotation = Quaternion.Euler(90f + (seg == 0 ? 6f : 18f), 0f, 0f);
                    bone.localScale = new Vector3(0.017f, l * 0.5f, 0.017f);
                }
            }
            for (int seg = 0; seg < 2; seg++)
            {
                var th = Part(PrimitiveType.Capsule, "Thumb " + (seg + 1), skin); th.SetParent(h, false);
                th.localPosition = new Vector3(-side * (0.045f + seg * 0.018f), -0.008f, 0.03f + seg * 0.03f);
                th.localRotation = Quaternion.Euler(90f, -side * 40f, 0f);
                th.localScale = new Vector3(0.021f, 0.022f, 0.021f);
            }
            return h;
        }

        Transform Part(PrimitiveType t, string name, Material m)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name;
            var c = g.GetComponent<Collider>(); if (c) { c.enabled = false; Destroy(c); }   // never block the gaze ray
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.transform.SetParent(root, false);
            return g.transform;
        }

        // A bare foot on a leather sandal with a strap.
        Transform Foot(string name, Material sandal, Material skin)
        {
            var f = new GameObject(name).transform; f.SetParent(root, false);
            var sole = Part(PrimitiveType.Cube, "Sole", sandal); sole.SetParent(f, false);
            sole.localPosition = new Vector3(0f, -0.028f, 0.02f); sole.localScale = new Vector3(0.10f, 0.015f, 0.27f);
            var top = Part(PrimitiveType.Capsule, "Foot", skin); top.SetParent(f, false);
            top.localPosition = new Vector3(0f, 0f, 0.03f); top.localRotation = Quaternion.Euler(90f, 0f, 0f); top.localScale = new Vector3(0.085f, 0.12f, 0.05f);
            var strap = Part(PrimitiveType.Cube, "Strap", sandal); strap.SetParent(f, false);
            strap.localPosition = new Vector3(0f, 0.02f, 0.06f); strap.localScale = new Vector3(0.095f, 0.02f, 0.025f);
            return f;
        }

        static Material Mat(Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.2f);
            return m;
        }

        static void Limb(Transform cyl, Vector3 a, Vector3 b, float radius)
        {
            Vector3 d = b - a; float len = Mathf.Max(0.001f, d.magnitude);
            cyl.localPosition = (a + b) * 0.5f;
            cyl.localRotation = Quaternion.FromToRotation(Vector3.up, d / len);
            cyl.localScale = new Vector3(radius * 2f, len * 0.5f, radius * 2f);
        }

        void LateUpdate()
        {
            if (meshy) { MeshyUpdate(); return; }
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            // The body turns to follow where the head faces, a little lazily (like a real body).
            if (cam)
            {
                float yaw = Mathf.LerpAngle(root.eulerAngles.y, cam.eulerAngles.y, dt * 3f);
                root.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            // Legs step when the player moves.
            Vector3 p = transform.position; Vector3 delta = p - lastPos; delta.y = 0f; lastPos = p;
            float speed = delta.magnitude / dt;
            moveS = Mathf.MoveTowards(moveS, speed > 0.05f ? 1f : 0f, dt * 4f);
            phase += delta.magnitude * (2f * Mathf.PI / 1.3f);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, ph = phase + (i == 0 ? 0f : Mathf.PI);
                Vector3 hip = new Vector3(side * 0.1f, 0.74f, -0.12f);
                Vector3 foot = new Vector3(side * 0.1f, 0.035f + Mathf.Max(0f, Mathf.Cos(ph)) * 0.06f * moveS, 0.06f + Mathf.Sin(ph) * 0.16f * moveS);
                (i == 0 ? footL : footR).localPosition = foot;
                Limb(legs[i], hip, foot + new Vector3(0f, 0.04f, -0.05f), 0.065f);
            }

            // Arms and hands.
            raiseS = Mathf.MoveTowards(raiseS, handsRaise, dt * 0.9f);
            float k = Mathf.SmoothStep(0f, 1f, raiseS), t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 shoulder = new Vector3(side * 0.20f, 1.22f, -0.14f);
                Vector3 rest = new Vector3(side * 0.27f, 0.80f + Mathf.Sin(t * 1.3f + i) * 0.005f, 0.03f);
                Vector3 up = new Vector3(side * 0.14f, 1.10f + Mathf.Sin(t * 1.1f + i) * 0.008f, 0.38f);
                Vector3 hand = Vector3.Lerp(rest, up, k);
                Vector3 elbow = (shoulder + hand) * 0.5f + new Vector3(side * 0.07f, -0.10f, -0.06f) * k;
                Limb(upperArms[i], shoulder, elbow, 0.042f);
                Limb(foreArms[i], elbow, hand, 0.034f);
                Transform h = i == 0 ? leftHand : rightHand;
                h.localPosition = hand;
                // At rest: fingers point down, palms inward. Raised: palms up, turning slowly so you can study them.
                Quaternion restRot = Quaternion.Euler(90f, 0f, side * 90f);
                Quaternion upRot = Quaternion.Euler(-8f, -side * 12f, side * (180f + Mathf.Sin(t * 0.9f) * 40f * k));
                h.localRotation = Quaternion.Slerp(restRot, upRot, k);
            }
        }
    
        // ---------------- The real John (rigged in Meshy AI, Dec 2026) ----------------
        // First person: the head is hidden (the camera is his eyes); the Meshy walk clip plays while he moves,
        // the arms are posed by a two-bone IK for "look at your hands", and the jaw (a MouthOpen blend shape
        // made in Blender) follows his recorded voice so he really speaks when seen (mirror, recordings).
        bool meshy; Transform model; Animation anim; AnimationState walk;
        SkinnedMeshRenderer smr; int mouthIndex = -1; float talk; AudioSource voiceSrc;
        readonly Transform[] arm = new Transform[2], fore = new Transform[2], hnd = new Transform[2];
        Transform headBone;
        readonly float[] samples = new float[128];
        public float eyeHeight = 1.6f;
        [Tooltip("Forearm twist that turns the palms up when the hands are raised")] public float palmTwist = 90f;

        void BuildMeshy(GameObject prefab)
        {
            meshy = true;
            var go = Instantiate(prefab, root, false); go.name = "John (Meshy)";
            model = go.transform;
            // eyes at the camera: John's eyes are ~1.68 m in the model; scale him to the rig's eye height
            float sc = eyeHeight / 1.68f;
            model.localScale = Vector3.one * sc;
            model.localPosition = new Vector3(0f, 0f, -0.17f);   // the camera sits just behind his eyes
            model.localRotation = Quaternion.identity;
            foreach (var t in model.GetComponentsInChildren<Transform>())
            {
                switch (t.name)
                {
                    case "LeftArm": arm[0] = t; break; case "LeftForeArm": fore[0] = t; break; case "LeftHand": hnd[0] = t; break;
                    case "RightArm": arm[1] = t; break; case "RightForeArm": fore[1] = t; break; case "RightHand": hnd[1] = t; break;
                    case "neck": headBone = t; break;   // hide neck + head (first person)
                }
            }
            leftHand = hnd[0]; rightHand = hnd[1];
            smr = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr && smr.sharedMesh) mouthIndex = smr.sharedMesh.GetBlendShapeIndex("MouthOpen");
            if (smr) smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            anim = model.GetComponent<Animation>();
            if (anim && anim["Walk"] != null) { walk = anim["Walk"]; walk.wrapMode = WrapMode.Loop; walk.weight = 0f; walk.enabled = true; anim.Play("Walk"); }
            lastPos = transform.position;
        }

        void MeshyUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            if (cam)
            {
                float yaw = Mathf.LerpAngle(root.eulerAngles.y, cam.eulerAngles.y, dt * 3f);
                root.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            // walk while moving; at rest the arms hang naturally
            Vector3 p = transform.position; Vector3 delta = p - lastPos; delta.y = 0f; lastPos = p;
            float speed = delta.magnitude / dt;
            moveS = Mathf.MoveTowards(moveS, speed > 0.05f ? 1f : 0f, dt * 3f);
            if (walk != null) { walk.weight = moveS; walk.speed = Mathf.Clamp(speed / 1.3f, 0.3f, 1.6f); walk.enabled = true; anim.Sample(); }
            float t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                if (!arm[i] || !fore[i] || !hnd[i]) continue;
                float side = i == 0 ? -1f : 1f;   // Meshy "Left" = the character's left = -X (he faces +Z)
                if (moveS < 0.999f)
                {
                    var ra = arm[i].rotation; var rf = fore[i].rotation;
                    Aim(arm[i], fore[i], root.TransformDirection(new Vector3(side * 0.14f, -1f, 0.02f)));
                    Aim(fore[i], hnd[i], root.TransformDirection(new Vector3(side * 0.05f, -1f, 0.18f + Mathf.Sin(t * 1.3f + i) * 0.02f)));
                    arm[i].rotation = Quaternion.Slerp(arm[i].rotation, ra, moveS);
                    fore[i].rotation = Quaternion.Slerp(fore[i].rotation, rf, moveS);
                }
            }
            // hands raised into view
            raiseS = Mathf.MoveTowards(raiseS, handsRaise, dt * 0.9f);
            float k = Mathf.SmoothStep(0f, 1f, raiseS);
            if (k > 0.001f)
                for (int i = 0; i < 2; i++)
                {
                    if (!arm[i] || !fore[i] || !hnd[i]) continue;
                    float side = i == 0 ? -1f : 1f;
                    Vector3 target = root.TransformPoint(new Vector3(side * 0.16f, 1.12f + Mathf.Sin(t * 1.1f + i) * 0.008f, 0.36f));
                    Vector3 hint = root.TransformPoint(new Vector3(side * 0.45f, 0.9f, 0.05f));
                    var ra = arm[i].rotation; var rf = fore[i].rotation; var rh = hnd[i].rotation;
                    TwoBone(arm[i], fore[i], hnd[i], target, hint);
                    // palms up, turning slowly so you can study them
                    Vector3 fa = (hnd[i].position - fore[i].position).normalized;
                    fore[i].rotation = Quaternion.AngleAxis(side * (palmTwist + Mathf.Sin(t * 0.9f) * 30f), fa) * fore[i].rotation;
                    arm[i].rotation = Quaternion.Slerp(ra, arm[i].rotation, k);
                    fore[i].rotation = Quaternion.Slerp(rf, fore[i].rotation, k);
                    hnd[i].rotation = Quaternion.Slerp(rh, hnd[i].rotation, k);
                }
            // first person: no head in front of the camera
            if (headBone) headBone.localScale = Vector3.one * 0.001f;
            // lip-sync from John's voice
            if (!voiceSrc && cam) voiceSrc = cam.GetComponent<AudioSource>();
            float level = 0f;
            if (voiceSrc && voiceSrc.isPlaying)
            {
                voiceSrc.GetOutputData(samples, 0);
                float sum = 0f; foreach (var v in samples) sum += v * v;
                level = Mathf.Clamp01(Mathf.Sqrt(sum / samples.Length) * 9f);
            }
            talk = Mathf.Lerp(talk, level, 1f - Mathf.Exp(-dt * 18f));
            if (smr && mouthIndex >= 0) smr.SetBlendShapeWeight(mouthIndex, talk * 85f);
        }

        static void Aim(Transform bone, Transform child, Vector3 worldDir)
        {
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, worldDir) * bone.rotation;
        }

        static void TwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            float la = Vector3.Distance(a.position, b.position), lb = Vector3.Distance(b.position, c.position);
            Vector3 toT = target - a.position;
            float d = Mathf.Clamp(toT.magnitude, 0.01f, la + lb - 0.001f);
            Vector3 dir = toT.normalized;
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            Vector3 n = Vector3.Cross(dir, hint - a.position);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
            Vector3 elbow = a.position + Quaternion.AngleAxis(Mathf.Acos(cosA) * Mathf.Rad2Deg, n.normalized) * dir * la;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, a.position + dir * d - b.position) * b.rotation;
        }
    }
}
