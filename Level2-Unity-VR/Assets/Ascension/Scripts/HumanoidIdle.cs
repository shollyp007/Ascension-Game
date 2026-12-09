using UnityEngine;

namespace Ascension
{
    // Procedural idle for a humanoid character that has no animation clips (the MetaHumans):
    // lowers the arms out of the A-pose, breathes, sways a little, turns the head towards a target
    // and nods / gestures while its AudioSource is speaking. Put it on the character root (the
    // object whose +Z is the character's forward). Works without an Animator Controller.
    [DefaultExecutionOrder(100)]
    public class HumanoidIdle : MonoBehaviour
    {
        [Tooltip("What the head turns towards. Empty = the main camera.")]
        public Transform lookTarget;
        [Range(0f, 1f)] public float lookWeight = 1f;
        public float maxYaw = 65f, maxPitchUp = 20f, maxPitchDown = 30f;

        [Header("Arms (directions in the character's own space: x = out to the side, y = up, z = forward)")]
        public Vector3 upperArmDir = new Vector3(0.16f, -1f, 0.06f);
        public Vector3 forearmDir = new Vector3(0.06f, -0.8f, 0.55f);
        [Tooltip("Forearm direction of the right arm at the height of a speaking gesture.")]
        public Vector3 gestureForearmDir = new Vector3(0.15f, -0.25f, 1f);

        [Header("Life")]
        public float breathPeriod = 4.6f, breathDegrees = 1.1f;
        public float swayPeriod = 7.5f, swayDegrees = 0.9f;
        [Tooltip("Speech nods and gestures follow this source (found on this object or a parent if empty).")]
        public AudioSource voice;

        [Header("Speech and walking")]
        [Tooltip("The MetaHuman jaw opens with the voice (lip-sync).")]
        public float jawOpenDegrees = 13f;
        [Tooltip("Step length in metres; the legs walk whenever the character root moves.")]
        public float stride = 0.62f;

        Animator anim;
        Transform hips, spine, chest, upperChest, neck, head;
        readonly Transform[] upper = new Transform[2], lower = new Transform[2], hand = new Transform[2], clav = new Transform[2];
        Transform[] driven; Quaternion[] rest;
        float yaw, pitch, talk, gesture, seed, mouth, walkK, walkPh;
        Transform jaw; Vector3 lastPos; Quaternion jawRest;
        readonly Transform[] thigh = new Transform[2], shin = new Transform[2], foot = new Transform[2];
        readonly float[] samples = new float[128];

        void Awake() { if (!Init()) enabled = false; }

        // Poses the character once (usable in the editor without entering Play mode).
        public void PreviewPose()
        {
            if (driven == null && !Init()) return;
            LateUpdate();
        }

        bool Init()
        {
            anim = GetComponentInChildren<Animator>();
            if (!anim || !anim.isHuman) return false;
            hips = Bone(HumanBodyBones.Hips); spine = Bone(HumanBodyBones.Spine); chest = Bone(HumanBodyBones.Chest);
            upperChest = Bone(HumanBodyBones.UpperChest) ?? chest; neck = Bone(HumanBodyBones.Neck); head = Bone(HumanBodyBones.Head);
            upper[0] = Bone(HumanBodyBones.LeftUpperArm); lower[0] = Bone(HumanBodyBones.LeftLowerArm); hand[0] = Bone(HumanBodyBones.LeftHand); clav[0] = Bone(HumanBodyBones.LeftShoulder);
            upper[1] = Bone(HumanBodyBones.RightUpperArm); lower[1] = Bone(HumanBodyBones.RightLowerArm); hand[1] = Bone(HumanBodyBones.RightHand); clav[1] = Bone(HumanBodyBones.RightShoulder);
            thigh[0] = Bone(HumanBodyBones.LeftUpperLeg); shin[0] = Bone(HumanBodyBones.LeftLowerLeg); foot[0] = Bone(HumanBodyBones.LeftFoot);
            thigh[1] = Bone(HumanBodyBones.RightUpperLeg); shin[1] = Bone(HumanBodyBones.RightLowerLeg); foot[1] = Bone(HumanBodyBones.RightFoot);
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "FACIAL_C_Jaw" || (jaw == null && t.name.ToLower().Contains("jaw") && !t.name.ToLower().Contains("jawline"))) jaw = t;
            if (jaw) jawRest = jaw.localRotation;
            lastPos = transform.position;
            driven = new[] { hips, spine, chest, upperChest, neck, head, upper[0], lower[0], upper[1], lower[1], clav[0], clav[1], thigh[0], shin[0], foot[0], thigh[1], shin[1], foot[1] };
            rest = new Quaternion[driven.Length];
            for (int i = 0; i < driven.Length; i++) if (driven[i]) rest[i] = driven[i].localRotation;
            seed = Random.value * 10f;
            return true;
        }

        Transform Bone(HumanBodyBones b) => anim.GetBoneTransform(b);

        void LateUpdate()
        {
            for (int i = 0; i < driven.Length; i++) if (driven[i]) driven[i].localRotation = rest[i];
            float t = Time.time + seed;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            // Walking: the legs step whenever the character moves (she used to glide).
            Vector3 mv = transform.position - lastPos; lastPos = transform.position;
            float horiz = new Vector2(mv.x, mv.z).magnitude;
            walkK = Mathf.MoveTowards(walkK, horiz / dt > 0.08f ? 1f : 0f, dt * 3f);
            walkPh += horiz / Mathf.Max(0.1f, stride) * Mathf.PI;
            Vector3 up = transform.up, right = transform.right, fwd = transform.forward;

            // Speech level -> talk amount (smoothed).
            if (!voice) voice = GetComponentInParent<AudioSource>();
            float level = 0f;
            if (voice && voice.isPlaying)
            {
                voice.GetOutputData(samples, 0);
                float sum = 0f; foreach (var s in samples) sum += s * s;
                level = Mathf.Clamp01(Mathf.Sqrt(sum / samples.Length) * 8f);
            }
            talk = Mathf.MoveTowards(talk, level, Time.deltaTime * 3f);
            gesture = Mathf.MoveTowards(gesture, voice && voice.isPlaying ? 1f : 0f, Time.deltaTime * 0.8f);

            // Sway (weight shift) and breathing.
            float sway = Mathf.Sin(t * 2f * Mathf.PI / swayPeriod);
            float breath = Mathf.Sin(t * 2f * Mathf.PI / breathPeriod);
            if (spine) spine.rotation = Quaternion.AngleAxis(sway * swayDegrees, fwd) * spine.rotation;
            if (chest) chest.rotation = Quaternion.AngleAxis(-sway * swayDegrees * 0.6f - breath * breathDegrees * 0.4f, fwd) * Quaternion.AngleAxis(-breath * breathDegrees * 0.5f, right) * chest.rotation;
            if (upperChest && upperChest != chest) upperChest.rotation = Quaternion.AngleAxis(-breath * breathDegrees * 0.6f, right) * upperChest.rotation;
            for (int s = 0; s < 2; s++)
                if (clav[s]) clav[s].rotation = Quaternion.AngleAxis(breath * 0.6f * (s == 0 ? 1f : -1f), fwd) * clav[s].rotation;

            // Arms out of the A-pose; the right forearm rises a little while speaking.
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                Vector3 ua = upperArmDir; ua.x *= side;
                Vector3 fa = forearmDir; fa.x *= side;
                if (s == 1) fa = Vector3.Slerp(fa, new Vector3(gestureForearmDir.x * side, gestureForearmDir.y, gestureForearmDir.z), gesture * (0.55f + 0.15f * Mathf.Sin(t * 1.7f)));
                Aim(upper[s], lower[s], transform.TransformDirection(ua));
                Aim(lower[s], hand[s], transform.TransformDirection(fa));
            }

            if (walkK > 0.001f)
            {
                Vector3 r = transform.right;
                for (int s = 0; s < 2; s++)
                {
                    float ph = walkPh + (s == 0 ? 0f : Mathf.PI);
                    float swing = Mathf.Sin(ph), lift = Mathf.Max(0f, Mathf.Cos(ph));
                    if (thigh[s]) thigh[s].rotation = Quaternion.AngleAxis(-swing * 24f * walkK - lift * 8f * walkK, r) * thigh[s].rotation;
                    if (shin[s]) shin[s].rotation = Quaternion.AngleAxis(lift * 38f * walkK, r) * shin[s].rotation;
                    if (foot[s]) foot[s].rotation = Quaternion.AngleAxis(-lift * 12f * walkK + swing * 6f * walkK, r) * foot[s].rotation;
                    // arms swing against the legs
                    if (upper[s]) upper[s].rotation = Quaternion.AngleAxis(swing * 14f * walkK, r) * upper[s].rotation;
                }
                if (hips) hips.rotation = Quaternion.AngleAxis(Mathf.Sin(walkPh) * 5f * walkK, up) * hips.rotation;
                if (spine) spine.rotation = Quaternion.AngleAxis(-Mathf.Sin(walkPh) * 4f * walkK, up) * Quaternion.AngleAxis(3f * walkK, right) * spine.rotation;
            }

            // Head and neck look at the target, with small nods while speaking.
            var target = lookTarget ? lookTarget : (Camera.main ? Camera.main.transform : null);
            float wantYaw = 0f, wantPitch = 0f;
            if (target && head)
            {
                Vector3 d = transform.InverseTransformDirection(target.position - head.position);
                wantYaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -maxYaw, maxYaw) * lookWeight;
                wantPitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -maxPitchUp, maxPitchDown) * lookWeight;
            }
            yaw = Mathf.LerpAngle(yaw, wantYaw, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            pitch = Mathf.Lerp(pitch, wantPitch, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            float nod = talk * 2.5f * Mathf.Sin(t * 5.3f) + breath * 0.4f;
            var look = Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch + nod, right);
            if (neck) neck.rotation = Quaternion.Slerp(Quaternion.identity, look, 0.4f) * neck.rotation;
            if (head) head.rotation = Quaternion.Slerp(Quaternion.identity, look, 0.6f) * head.rotation;

            // Lip-sync: the jaw follows the loudness of her voice (fast attack, softer release).
            mouth = Mathf.Lerp(mouth, level, 1f - Mathf.Exp(-dt * (level > mouth ? 22f : 12f)));
            if (jaw)
            {
                jaw.localRotation = jawRest;
                jaw.rotation = Quaternion.AngleAxis(mouth * jawOpenDegrees, transform.right) * jaw.rotation;
            }
        }

        static void Aim(Transform bone, Transform child, Vector3 worldDir)
        {
            if (!bone || !child) return;
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 1e-8f) return;
            bone.rotation = Quaternion.FromToRotation(cur, worldDir) * bone.rotation;
        }
    }
}
