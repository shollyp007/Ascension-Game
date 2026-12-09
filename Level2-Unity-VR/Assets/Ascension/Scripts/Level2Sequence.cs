using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ascension
{
    // Level 2 "The Test of Faith": desert -> plank -> the desert becomes sea -> storm ->
    // walk on water by keeping your gaze on the Light -> sink when you look away ->
    // cry out "Lord, save me!" -> rescue -> "Peace, be still" -> journal.
    // Reactive VR: John's body and hands, voice talk with Mara, and a fearful head shake makes John fall
    // (game over) followed by Mara's lesson of the day.
    public class Level2Sequence : MonoBehaviour
    {
        [Header("Player")]
        public GazeController gaze;
        public Transform rig;

        [Header("World")]
        public Transform mara;
        public Transform plank;
        public Light plankGlow;
        public Transform desert;          // ground + dunes
        public Renderer desertFloor;
        public WaterSurface water;
        public StormController storm;
        public Transform theLight;        // the goal (stands for Jesus)
        public Volume volume;

        [Header("Text")]
        public TextMesh subtitle;
        public TextMesh prompt;

        [Header("Audio")]
        public AudioSource heartSrc;
        public AudioSource sfxSrc;

        [Header("Tuning")]
        public float stepDwell = 2f;
        public float focusAngle = 22f;     // degrees from view centre that counts as "eyes on the Light"
        public float walkSpeed = 0.9f;     // m/s at full focus
        public float cryHold = 1.5f;       // seconds looking up to cry out

        public enum ShakeMode { FallAtOnce, SinkFastThenFall }
        [Header("Reactive VR")]
        [Tooltip("FallAtOnce: shaking your head in fear ends the game. SinkFastThenFall: you sink fast and have a few seconds to cry out first.")]
        public ShakeMode shakeMode = ShakeMode.SinkFastThenFall;
        public float mercySeconds = 6f;

        PlayerBody body; HeadShakeDetector shake; VoiceInput voice;
        float sink, fallDeadline = -1f, replyUntil, lastReplyAt = -10f;
        bool rescuing, voiceCry, voiceYes, fallen, inWalk;
        Renderer fadeR; AudioClip splash; Vector3 lightFullScale; string lastReplyKind;

        GameHUD hud; string holdId; float holdNeed = 1f; DesertDressing dressing;

        // Full-body interaction on a computer (webcam + microphone + Windows speech). All optional: keys stand in.
        BodyTracker bodyT; BreathSensor breath;
        bool Tracking => bodyT && bodyT.Running && bodyT.HasBody;
        static bool Key(System.Func<UnityEngine.InputSystem.Keyboard, UnityEngine.InputSystem.Controls.KeyControl> k, bool held = false)
        { var kb = UnityEngine.InputSystem.Keyboard.current; return kb != null && (held ? k(kb).isPressed : k(kb).wasPressedThisFrame); }
        Transform shieldRoot; Light shieldLight; float shieldK, dodgeX, baseX, stormCalm, burnK;
        int stepsAtStart, shieldBlocks, dodges;
        readonly System.Collections.Generic.HashSet<string> featSeen = new System.Collections.Generic.HashSet<string>();
        void FeatOnce(string name, string level = "BASIC") { if (featSeen.Add(name)) Feat(name, level); }

        // Stats for the journal
        float walkTime, focusTime; int cries;

        Vector3 plankFullScale;
        Vignette vignette;
        AudioClip chime, peace;

        void Start()
        {
            plankFullScale = plank.localScale;
            plank.localScale = new Vector3(plankFullScale.x, plankFullScale.y, 0.001f);
            plank.gameObject.SetActive(false);
            if (plankGlow) plankGlow.intensity = 0f;
            if (theLight) theLight.gameObject.SetActive(false);
            if (water) { water.gameObject.SetActive(false); water.storm = 0f; }
            if (storm) storm.storm = 0f;
            if (volume && volume.profile) volume.profile.TryGet(out vignette);
            if (heartSrc) { heartSrc.clip = ProcAudio.Heartbeat(); heartSrc.loop = true; heartSrc.volume = 0f; heartSrc.Play(); }
            chime = ProcAudio.Chime(); peace = ProcAudio.PeaceChord(); splash = ProcAudio.Splash();
            if (theLight) lightFullScale = theLight.localScale;

            // Reactive VR parts (added at runtime so the scene file does not need rebuilding).
            body = rig.GetComponent<PlayerBody>(); if (!body) body = rig.gameObject.AddComponent<PlayerBody>();
            body.cam = gaze.transform;
            shake = gaze.GetComponent<HeadShakeDetector>(); if (!shake) shake = gaze.gameObject.AddComponent<HeadShakeDetector>();
            voice = GetComponent<VoiceInput>(); if (!voice) voice = gameObject.AddComponent<VoiceInput>();

            var fq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fq.name = "Fade"; Destroy(fq.GetComponent<Collider>());
            fq.transform.SetParent(gaze.transform, false);
            fq.transform.localPosition = new Vector3(0f, 0f, 0.3f);
            fq.transform.localScale = Vector3.one * 3f;
            fadeR = fq.GetComponent<Renderer>();
            fadeR.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0f, 0f, 0f, 0f) };
            fadeR.shadowCastingMode = ShadowCastingMode.Off; fadeR.enabled = false;
            // Text always draws after the fade and the journal card.
            if (subtitle) subtitle.GetComponent<Renderer>().material.renderQueue = 3100;
            if (prompt) prompt.GetComponent<Renderer>().material.renderQueue = 3100;
            // Playing on a computer: a proper on-screen interface instead of the floating VR text.
            if (GameHUD.Desktop)
            {
                hud = GameHUD.Create();
                if (subtitle) subtitle.GetComponent<Renderer>().enabled = false;
                if (prompt) prompt.GetComponent<Renderer>().enabled = false;
                if (gaze.reticle) gaze.reticle.gameObject.SetActive(false);
                var cam = gaze.GetComponent<Camera>(); if (cam) cam.farClipPlane = Mathf.Max(cam.farClipPlane, 600f);
                // The player's body, breath and voice become controllers.
                bodyT = BodyTracker.Create();
                breath = BreathSensor.Create();
                if (!GetComponent<PcSpeech>()) gameObject.AddComponent<PcSpeech>();
            }
            // More life in the world: dunes, rocks, scrub, mountains, Greyhaven behind you, blowing sand, a wooden plank.
            dressing = DesertDressing.Build(desert, rig.position, plank, desertFloor);
            if (water && !water.GetComponent<SeaDetail>()) water.gameObject.AddComponent<SeaDetail>();
            Say("", "");
            StartCoroutine(Run());
        }

        // Recorded voice for each spoken line (clips live in Resources/Voices).
        static readonly System.Collections.Generic.Dictionary<string, string> VoiceClips = new System.Collections.Generic.Dictionary<string, string>
        {
            { "Mara: John, come out here with me. Away from the noise of the village.", "mara_l2_01" },
            { "Mara: There is a word I want you to learn. Metanoia. A changed mind.", "mara_l2_02" },
            { "Mara: It means to turn. To turn from fear... to trust.", "mara_l2_03" },
            { "Mara: Trust is not a feeling, John. It is a step.", "mara_l2_04" },
            { "Mara: Step onto it, John.", "mara_l2_05" },
            { "Mara: Good. Now look down, John. Look at your hands.", "mara_l2_06" },
            { "Mara: These hands cannot hold you up. But they can reach for Him.", "mara_l2_07" },
            { "Mara: Now be still. Whatever happens, do not be afraid.", "mara_l2_08" },
            { "Mara: Look at me, John. I am standing on the water.", "mara_l2_09" },
            { "Mara: Do you see the Light? Come. Keep your eyes on Him.", "mara_l2_10" },
            { "Mara: (taking your hand) O you of little faith, why did you doubt?", "mara_l2_11" },
            { "Mara: Look to the Light again.", "mara_l2_12" },
            { "Mara: Peace, be still.", "mara_l2_13" },
            { "Mara: You walked on the water, John. Not because you were strong...", "mara_l2_14" },
            { "Mara: ...but because you kept looking at Him. That is metanoia.", "mara_l2_15" },
            { "Mara: I know, John. Do not look at the waves. Look at Him.", "mara_l2_16" },
            { "Mara: Then walk, John. He is holding you.", "mara_l2_17" },
            { "Mara: Do not look at them, John! Keep your eyes on the Light!", "mara_l2_27" },
            { "Mara: The Light is Jesus, John. He is the One who calls you.", "mara_l2_18" },
            { "Mara: John. Open your eyes. You are safe.", "mara_l2_19" },
            { "Mara: The storm did not make you fall. Fear did.", "mara_l2_20" },
            { "Mara: You shook your head and said no, before the water ever failed you.", "mara_l2_21" },
            { "Mara: Peter saw the wind and was afraid. But as he began to sink, he cried out.", "mara_l2_22" },
            { "Mara: \"You will keep him in perfect peace, whose mind is stayed on You, because he trusts in You.\"", "mara_l2_23" },
            { "Mara: That is the lesson of today. Metanoia: turn your mind from the waves to Him.", "mara_l2_24" },
            { "Mara: Fear will come again. When it does, do not shake your head. Lift it, and cry out.", "mara_l2_25" },
            { "Mara: Rest now. Tomorrow, we walk again.", "mara_l2_26" },
            { "Mara: Before you step, pray with me, John. Fold your hands.", "mara_l2_28" },
            { "Mara: Amen. He hears you.", "mara_l2_29" },
            { "Mara: Breathe, John. Slowly. Let your heart be still.", "mara_l2_30" },
            { "Mara: Breathe with me, John. Slowly... in, and out.", "mara_l2_31" },
            { "John: Mara... the ground is gone. The sea is everywhere.", "john_l2_01" },
            { "John: I can't do this. I'll drown.", "john_l2_02" },
            { "John: Lord, save me!", "john_l2_03" },
            { "John: No... no, I can't!", "john_l2_04" },
        };
        AudioSource maraSrc, johnSrc; string lastSpoken; float lastClipLength;

        // Plays the recorded clip for a line, if there is one. Returns its length (0 if none).
        float Speak(string line)
        {
            lastClipLength = 0f;
            if (string.IsNullOrEmpty(line) || !VoiceClips.TryGetValue(line, out string name)) return 0f;
            var clip = Resources.Load<AudioClip>("Voices/" + name);
            if (!clip) return 0f;
            bool john = name.StartsWith("john");
            if (!maraSrc)
            {
                // Mara's voice comes from where she stands; John's is "in your own head".
                maraSrc = mara.gameObject.AddComponent<AudioSource>();
                maraSrc.spatialBlend = 0.6f; maraSrc.rolloffMode = AudioRolloffMode.Linear; maraSrc.minDistance = 3f; maraSrc.maxDistance = 60f;
                maraSrc.transform.localPosition += Vector3.zero;
                johnSrc = gaze.gameObject.AddComponent<AudioSource>(); johnSrc.spatialBlend = 0f;
                maraSrc.playOnAwake = johnSrc.playOnAwake = false;
            }
            var src = john ? johnSrc : maraSrc;
            src.Stop(); src.clip = clip; src.volume = 1f; src.Play();
            lastClipLength = clip.length;
            return clip.length;
        }

        void Say(string line, string hint)
        {
            if (line != null && line != lastSpoken) { lastSpoken = line; Speak(line); }
            if (subtitle != null && line != null) subtitle.text = Wrap(line, 44);
            if (prompt != null && hint != null) prompt.text = hint;
            if (hud)
            {
                if (line != null) hud.SetSubtitle(line);
                if (hint != null) hud.SetPrompt(PcHint(hint));
            }
        }

        // The phone prompts talk about gaze and taps; on a computer, name the mouse and the keys.
        static string PcHint(string h)
        {
            var bt = BodyTracker.Instance;
            if (bt && bt.Running)
                switch (h)
                {
                    case "Look down at the plank (hold) or tap": return "NOD YES to step onto the plank  (or press W)";
                    case "Look at the Light to walk": return "WALK IN PLACE to walk on the water towards Mara  (or hold W)";
                    case "You are sinking. Cry out: look up and hold, or tap": return "You are sinking! REACH ONE ARM UP for His hand, or say \"Lord, save me!\"  (SPACE)";
                    case "You are going under! Cry out: \"Lord, save me!\"": return "You are going under! REACH UP now, or cry out \"Lord, save me!\"  (SPACE)";
                    case "Look back to the Light... or cry out": return "Turn back to the Light... or reach up for His hand";
                }
            switch (h)
            {
                case "Look at Mara": return "Move the MOUSE to look at Mara";
                case "Look down at the plank (hold) or tap": return "Press  W  to step forward onto the plank  (or look down at it and press SPACE)";
                case "Look down at your hands": return "Move the MOUSE down to look at your hands";
                case "Look at the Light to walk": return "HOLD  W  to walk on the water towards Mara  ·  keep the Light in the centre";
                case "Eyes on the Light": return "Eyes on the Light! Turn back to it with the MOUSE";
                case "Look back to the Light... or cry out": return "Turn back to the Light... or press SPACE to cry out";
                case "You are sinking. Cry out: look up and hold, or tap": return "You are sinking! Press SPACE to cry out \"Lord, save me!\"";
                case "You are going under! Cry out: \"Lord, save me!\"": return "You are going under! Press SPACE now to cry out";
                case "Look at Mara and hold, or tap, to try again": return "Press SPACE to try again";
                case "Tap to play again": return "Chapter complete  ·  SPACE to play again  ·  Q to quit";
                default: return h;
            }
        }

        void Objective(string s) { if (hud) hud.SetObjective(s); }

        // ---------------- Guidance: where to step, and the way across the water ----------------
        static Material s_glowMat;
        static Material GlowMat()
        {
            if (s_glowMat) return s_glowMat;
            const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); t.SetPixel(x, y, new Color(1, 1, 1, a * a));
            }
            t.Apply();
            s_glowMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = t };
            return s_glowMat;
        }
        static GameObject Quad(string n, Transform parent, Color c, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = n; Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.material = new Material(m) { color = c };   // own instance: bright and reliable on every platform
            return q;
        }

        // A bobbing golden arrow over the near end of the plank and two glowing footprints on it.
        GameObject BuildStepGuide()
        {
            var root = new GameObject("Step Guide");
            Vector3 near = plank.position - plank.forward * (plankFullScale.z * 0.5f - 0.45f);
            root.transform.position = new Vector3(near.x, 0f, near.z);
            root.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(plank.forward, Vector3.up));
            var gold = new Color(1f, 0.9f, 0.55f, 1f);
            var arrowM = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.8f, 0.4f) };
            var arrow = new GameObject("Arrow"); arrow.transform.SetParent(root.transform, false); arrow.transform.localPosition = new Vector3(0, 1.1f, 0.55f);
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(shaft.GetComponent<Collider>());
            shaft.transform.SetParent(arrow.transform, false); shaft.transform.localScale = new Vector3(0.06f, 0.16f, 0.06f); shaft.transform.localPosition = new Vector3(0, 0.2f, 0);
            shaft.GetComponent<Renderer>().sharedMaterial = arrowM;
            for (int s = -1; s <= 1; s += 2)
            {   // the arrow head: two slanted bars making a "V" pointing down
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(bar.GetComponent<Collider>());
                bar.transform.SetParent(arrow.transform, false);
                bar.transform.localScale = new Vector3(0.06f, 0.24f, 0.06f);
                bar.transform.localPosition = new Vector3(s * 0.075f, 0.02f, 0);
                bar.transform.localRotation = Quaternion.Euler(0, 0, -s * 40f);   // a "V": the arrow points down at the plank
                bar.GetComponent<Renderer>().sharedMaterial = arrowM;
            }
            var halo = Quad("Halo", arrow.transform, new Color(1f, 0.8f, 0.45f, 0.55f), GlowMat());
            halo.transform.localScale = Vector3.one * 0.7f; halo.transform.localPosition = new Vector3(0, 0.12f, 0);
            for (int f = 0; f < 2; f++)
            {
                var fp = Quad("Footprint", root.transform, gold, GlowMat());
                fp.transform.localPosition = new Vector3(f == 0 ? -0.12f : 0.12f, 0.095f, f == 0 ? -0.05f : 0.12f);
                fp.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                fp.transform.localScale = new Vector3(0.16f, 0.32f, 1f);
            }
            var ring = Quad("Step Here", root.transform, new Color(1f, 0.8f, 0.45f, 0.5f), GlowMat());
            ring.transform.localPosition = new Vector3(0, 0.09f, 0.03f); ring.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            ring.transform.localScale = new Vector3(0.9f, 0.9f, 1f);
            return root;
        }
        void AnimateStepGuide(GameObject g)
        {
            if (!g) return;
            var a = g.transform.Find("Arrow");
            if (a) { a.localPosition = new Vector3(0, 1.05f + Mathf.Sin(Time.time * 3.2f) * 0.12f, 0.55f); a.Rotate(0, 60f * Time.deltaTime, 0, Space.Self); }
            float p = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            var ring = g.transform.Find("Step Here"); if (ring) ring.localScale = new Vector3(0.9f * p, 0.9f * p, 1f);
        }

        // A trail of soft golden lights on the water from John's feet to Mara and on to the Light.
        const int PathDots = 16;
        GameObject BuildWaterPath()
        {
            var root = new GameObject("Water Path");
            for (int i = 0; i < PathDots; i++)
            {
                var d = Quad("Path Light " + i, root.transform, new Color(1f, 0.85f, 0.5f, 0.6f), GlowMat());
                d.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            }
            return root;
        }
        void UpdateWaterPath(GameObject path, Vector3 from, Vector3 maraPos, Vector3 goal, float focus, bool moving)
        {
            if (!path) return;
            float t = Time.time;
            for (int i = 0; i < PathDots; i++)
            {
                var tr = path.transform.GetChild(i);
                float s = 1.2f + i * 1.25f - Mathf.Repeat(t * (moving ? 1.4f : 0.5f), 1.25f);   // the lights drift forward, like steps
                Vector3 dir = (new Vector3(maraPos.x, 0, maraPos.z) - new Vector3(from.x, 0, from.z));
                Vector3 p = s < dir.magnitude ? from + dir.normalized * s
                                              : new Vector3(maraPos.x, 0, maraPos.z) + (new Vector3(goal.x, 0, goal.z) - new Vector3(maraPos.x, 0, maraPos.z)).normalized * (s - dir.magnitude);
                p.y = (water ? water.HeightAt(p.x, p.z, t) + water.transform.position.y : 0f) + 0.14f;
                tr.position = p;
                float sz = Mathf.Lerp(0.75f, 0.45f, i / (float)PathDots);
                tr.localScale = new Vector3(sz, sz, 1f);
                float a = Mathf.Lerp(0.35f, 0.95f, focus) * (1f - i / (float)PathDots * 0.6f) * Mathf.Clamp01(s / 1.5f);
                tr.GetComponent<Renderer>().material.color = new Color(1f, 0.88f, 0.55f, a);
            }
        }
        void Feat(string name, string level = "BASIC") { if (hud) hud.Feature(name, level); }
        void Hold(string id, float seconds) { holdId = id; holdNeed = seconds; }

        IEnumerator Line(string text, float seconds)
        {
            lastClipLength = 0f;
            Say(text, "");
            // Wait for the recorded voice to finish (plus a breath); fall back to the reading time.
            yield return new WaitForSeconds(lastClipLength > 0f ? lastClipLength + 0.45f : seconds);
        }

        IEnumerator Run()
        {
            // ---------------- Title screen (computer only) ----------------
            if (hud) yield return hud.TitleScreen(sfxSrc, Resources.Load<AudioClip>("Voices/narr_ch2_title"));

            // ---------------- ACT I: the desert ----------------
            yield return new WaitForSeconds(1.5f);
            Objective("Find Mara and look at her");
            Say("", "Look at Mara"); Hold("mara", 1f);
            while (!(gaze.Holding("mara", 1.0f) || (gaze.LookingAt("mara") && gaze.ActionPressedThisFrame))) yield return null;
            Hold(null, 1f); Objective("Listen to Mara");
            Feat("Play an audio sound: Mara's recorded voice, placed in 3D space");

            yield return Line("Mara: John, come out here with me. Away from the noise of the village.", 4f);
            yield return Line("Mara: There is a word I want you to learn. Metanoia. A changed mind.", 4.5f);
            yield return Line("Mara: It means to turn. To turn from fear... to trust.", 4f);
            yield return Line("Mara: Trust is not a feeling, John. It is a step.", 3.5f);
            yield return Pray();

            plank.gameObject.SetActive(true);
            Feat("Hide and show + Scale up: the plank appears and grows");
            yield return Animate(1.5f, k =>
            {
                plank.localScale = new Vector3(plankFullScale.x, plankFullScale.y, Mathf.Max(0.001f, plankFullScale.z * k));
                if (plankGlow) plankGlow.intensity = 2.5f * k;
            });

            Objective("Step onto the plank: walk forward onto the glowing footprints");
            var guide = BuildStepGuide();
            Say("Mara: Step onto it, John.", "Look down at the plank (hold) or tap"); Hold("plank", stepDwell);
            voice.Begin(); voiceYes = false; if (bodyT) bodyT.ConsumeNod();
            bool nodded = false;
            while (!(gaze.Holding("plank", stepDwell) || voiceYes || (nodded = bodyT && bodyT.ConsumeNod()) ||
                     (gaze.ActionPressedThisFrame && (gaze.LookingAt("plank") || (hud && gaze.transform.forward.y < -0.25f))) ||
                     (hud && (Key(k => k.wKey) || Key(k => k.enterKey)))))
            { AnimateStepGuide(guide); yield return null; }
            if (guide) Destroy(guide);
            Hold(null, 1f);
            if (nodded) FeatOnce("Head gesture (webcam AI): nod YES and John steps out", "ADVANCED");
            Feat("Move an object to a target spot: John steps onto the plank");

            Say("", "");
            Vector3 from = rig.position;
            Vector3 to = new Vector3(plank.position.x, 0.08f, plank.position.z);
            yield return Animate(Vector3.Distance(from, to) / 0.9f, k => rig.position = Vector3.Lerp(from, to, k));
            // "Look at your hands": the hands rise into view when the player looks down.
            Objective("Look at your hands");
            Say("Mara: Good. Now look down, John. Look at your hands.", "Look down at your hands");
            float waited = 0f;
            while (gaze.transform.forward.y > -0.3f && waited < 8f) { waited += Time.deltaTime; yield return null; }
            body.handsRaise = 1f;
            Feat("Play an animation: John's hands rise into view");
            yield return new WaitForSeconds(2.5f);
            yield return Line("Mara: These hands cannot hold you up. But they can reach for Him.", 4.5f);
            body.handsRaise = 0f;
            Objective("Be still");
            yield return Line("Mara: Now be still. Whatever happens, do not be afraid.", 4f);

            // ---------------- The desert becomes the sea ----------------
            water.gameObject.SetActive(true);
            water.baseLevel = -2.5f;
            Feat("Modify textures and materials: dry sand darkens and floods");
            StartCoroutine(Later(4.6f, () => Feat("Two scenes with a transition: the desert becomes the stormy sea", "ADVANCED")));
            Color sandC = desertFloor.material.GetColor("_BaseColor");
            Color wetC = new Color(0.25f, 0.2f, 0.15f);
            yield return Animate(8f, k =>
            {
                desert.position = new Vector3(0f, Mathf.Lerp(0f, -4f, k), 0f);
                desertFloor.material.SetColor("_BaseColor", Color.Lerp(sandC, wetC, k));
                water.baseLevel = Mathf.Lerp(-2.5f, 0f, k);
                storm.storm = Mathf.Lerp(0f, 0.35f, k);
                water.storm = storm.storm;
                if (dressing) dressing.Flood(k);
            });
            desert.gameObject.SetActive(false);

            // ---------------- ACT II: the storm ----------------
            Vector3 maraFrom = mara.position, maraTo = new Vector3(-2f, 0f, rig.position.z + 5.5f);
            StartCoroutine(Animate(6f, k => mara.position = Vector3.Lerp(maraFrom, maraTo, k)));
            StartCoroutine(Animate(6f, k => { storm.storm = Mathf.Lerp(0.35f, 1f, k); water.storm = storm.storm; }));
            Feat("Lighting change: the sunset darkens into storm, lightning flashes", "ADVANCED");
            yield return Line("John: Mara... the ground is gone. The sea is everywhere.", 3.5f);
            yield return Line("Mara: Look at me, John. I am standing on the water.", 3.5f);
            yield return Line("John: I can't do this. I'll drown.", 3f);

            theLight.gameObject.SetActive(true);
            Vector3 lightScale = theLight.localScale;
            yield return Animate(2f, k => theLight.localScale = lightScale * Mathf.Max(0.01f, k));
            yield return Line("Mara: Do you see the Light? Come. Keep your eyes on Him.", 4f);
            Objective("Walk on the water to Mara and the Light");
            Feat("Move fast and slow: walking speed follows your gaze on the Light");
            Say("", "Look at the Light to walk");

            // ---------------- ACT III: the walk ----------------
            yield return Walk();

            // ---------------- Peace, be still ----------------
            shake.armed = false; voice.End();
            Say("", ""); Objective(""); if (hud) hud.SetFaith(false);
            if (breath && breath.Running) yield return BreatheCalm();
            if (sfxSrc) sfxSrc.PlayOneShot(peace, 0.7f);
            float s0 = storm.storm;
            yield return Line("Mara: Peace, be still.", 1f);
            yield return Animate(5f, k =>
            {
                storm.storm = Mathf.Lerp(s0, 0f, k);
                water.storm = Mathf.Lerp(s0, 0.05f, k);
                if (vignette) vignette.intensity.value = Mathf.Lerp(vignette.intensity.value, 0.15f, k);
                if (heartSrc) heartSrc.volume = Mathf.Lerp(heartSrc.volume, 0f, k);
            });
            yield return Line("Mara: You walked on the water, John. Not because you were strong...", 4f);
            yield return Line("Mara: ...but because you kept looking at Him. That is metanoia.", 4.5f);

            // ---------------- Journal ----------------
            float pct = walkTime > 0 ? 100f * focusTime / walkTime : 0f;
            int m = (int)(walkTime / 60f), sec = (int)(walkTime % 60f);
            Objective("Chapter complete");
            ShowCard();
            Say("JOURNAL  ·  The Test of Faith\n\n" +
                $"Eyes on the Light: {pct:0}% of the walk\n" +
                $"Times you cried out: {cries}\n" +
                (bodyT && bodyT.Running ? $"Steps you walked: {bodyT.Steps - stepsAtStart}   ·   Fire blocked by your shield: {shieldBlocks}\n" : "") +
                $"Time on the water: {m}:{sec:00}\n\n" +
                "Matthew 14:29-31  ·  Isaiah 26:3  ·  Mark 4:39\n" +
                "<size=38>Scripture taken from the New King James Version. Copyright 1982 by Thomas Nelson.\nUsed by permission. All rights reserved.</size>",
                "");
            yield return new WaitForSeconds(3f);
            Say(null, "Tap to play again");
            if (hud)
            {
                hud.ShowLink("Read Matthew 14:22-33 (NKJV)", "https://www.biblegateway.com/passage/?search=Matthew%2014%3A22-33&version=NKJV");
                Feat("Open a URL: read the passage in the browser");
            }
            while (!(hud ? UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame : gaze.ActionPressedThisFrame)) yield return null;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        IEnumerator Walk()
        {
            Vector3 goal = theLight.position;
            float startZ = rig.position.z, endZ = goal.z - 9f, total = Mathf.Max(1f, endZ - startZ);
            float progress = 0f, focusS = 0f, upHold = 0f, rescueT = 0f;
            sink = 0f; rescuing = false; inWalk = true; voiceCry = false;
            shake.Consume(); shake.armed = true;   // from here, a fearful head shake puts John under
            baseX = rig.position.x; dodgeX = 0f; stormCalm = 0f;
            if (bodyT) { bodyT.ConsumeReach(); bodyT.ConsumeShake(); bodyT.ConsumeNod(); stepsAtStart = bodyT.Steps; }
            int creaturesSent = 0; float lastCreatureAt = -100f, walkClock = 0f; bool warned = false;
            var path = BuildWaterPath();

            while (progress < 1f)
            {
                float dt = Time.deltaTime;
                walkTime += dt; walkClock += dt;
                Transform c = gaze.transform;

                float ang = Vector3.Angle(c.forward, (goal + Vector3.up * 2f) - c.position);
                float focus = ang < focusAngle ? 1f : 0f;
                focusS = Mathf.MoveTowards(focusS, focus, dt * 3f);
                if (focus > 0.5f) focusTime += dt;

                upHold = c.forward.y > 0.6f ? upHold + dt : 0f;
                bool reachNow = bodyT && bodyT.ConsumeReach();
                bool cry = !rescuing && sink > 0.2f && (upHold >= cryHold || gaze.ActionPressedThisFrame || voiceCry || reachNow);
                if (cry && reachNow) FeatOnce("Body tracking (webcam AI): reach up and take His hand", "ADVANCED");
                if (cry && voiceCry) FeatOnce("Speech recognition: you cry out \"Lord, save me!\"", "ADVANCED");
                // A fearful head shake (seen by the webcam) only counts once John is already afraid.
                if (bodyT && bodyT.ConsumeShake() && sink > 0.2f && !rescuing && !fallen) { FeatOnce("Head gesture (webcam AI): shaking your head in fear"); OnHeadShake(); }
                if (bodyT && bodyT.ConsumeNod() && !rescuing) { FeatOnce("Head gesture (webcam AI): nod YES, Mara answers"); Reply("trust", "Mara: Then walk, John. He is holding you.", 3.5f); }
                voiceCry = false;
                if (cry)
                {
                    cries++; rescuing = true; rescueT = 0f; upHold = 0f; fallDeadline = -1f;
                    if (sfxSrc) sfxSrc.PlayOneShot(chime, 0.6f);
                    StartCoroutine(RescueLines());
                }

                if (fallDeadline > 0f && Time.time > fallDeadline) { BeginFall(); yield break; }

                // Fear creatures fly in one after the other: the Dragon from the right, then the Pterosaur from the left.
                // They come early (the dragon a few seconds into the walk, the pterosaur soon after), whatever the progress.
                if (creaturesSent == 0 && (walkClock >= 6f || progress >= 0.08f || forceCreature)) { SendCreature("Dragon", 1f); creaturesSent = 1; forceCreature = false; lastCreatureAt = Time.time; warned = false; }
                else if (creaturesSent == 1 && (forceCreature || Time.time - lastCreatureAt > 13f))
                { SendCreature("Pterosaur", -1f); creaturesSent = 2; forceCreature = false; lastCreatureAt = Time.time; warned = false; }
                if (!warned && creaturesSent > 0 && Time.time - lastCreatureAt > 5.5f && !rescuing)
                { warned = true; StartCoroutine(Line("Mara: Do not look at them, John! Keep your eyes on the Light!", 3f)); }

                // The rule: below the sinking point, looking back restores you. Past it, only crying out does.
                if (rescuing)
                {
                    rescueT += dt;
                    sink = Mathf.MoveTowards(sink, 0f, dt * 0.45f);
                    if (rescueT > 4f && sink <= 0.01f) rescuing = false;
                }
                else if (sink >= 0.55f) sink = Mathf.Min(1f, sink + dt * 0.04f);
                else if (focusS > 0.5f) sink = Mathf.Max(0f, sink - dt * 0.3f);
                else sink = Mathf.Min(1f, sink + dt * 0.11f * (1f - focusS));

                // On a computer with a webcam, John only moves while the player walks in place.
                bool body = Tracking;
                // Phone: walking is automatic while you look at the Light. Computer: hold W (or ↑ on the keypad side: walk in place with a webcam).
                bool pcKeys = hud && !body;
                bool wHeld = Key(k => k.wKey, true);
                float stepK = body ? ((bodyT.Stepping || wHeld) ? 1f : 0f) : (pcKeys ? (wHeld ? 1f : 0f) : 1f);
                if (pcKeys && wHeld && focusS > 0.5f) FeatOnce("Keyboard: hold W to walk on the water towards Mara");
                UpdateWaterPath(path, rig.position, mara.position, goal, focusS, stepK > 0f && focusS > 0.5f);
                if (body && bodyT.Stepping && focusS > 0.5f) FeatOnce("Body tracking (webcam AI): walk in place to walk on the water", "ADVANCED");
                if (!rescuing && focusS > 0.5f && sink < 0.55f)
                    progress = Mathf.Min(1f, progress + walkSpeed * (1f - sink) * stepK * dt / total);

                // Fire: raise both arms for the shield of faith, or lean out of the way.
                FlyingCreature fire = null;
                foreach (var fc in creatures) if (fc && fc.Breathing && Vector3.Distance(fc.transform.position, c.position) < 45f) fire = fc;
                bool shieldUp = (body && bodyT.ShieldUp) || Key(k => k.sKey, true);
                float lean = body ? bodyT.Lean : 0f;
                dodgeX = Mathf.MoveTowards(dodgeX, lean * 0.8f, dt * 2f);
                bool dodging = Mathf.Abs(lean) > 0.35f;
                UpdateShield(shieldUp, fire, dt);
                bool burning = false;
                if (fire)
                {
                    if (shieldUp) { if (FeatSeenAdd("shield")) shieldBlocks++; FeatOnce("Body tracking (webcam AI): raise both arms, the shield of faith stops the fire", "ADVANCED"); }
                    else if (dodging) { FeatOnce("Body tracking (webcam AI): lean your body to dodge the flames"); }
                    else if (!rescuing) { burning = true; sink = Mathf.Min(1f, sink + dt * 0.12f); }
                }
                else featSeen.Remove("shield");
                burnK = Mathf.MoveTowards(burnK, burning ? 1f : 0f, dt * (burning ? 3f : 1.5f));

                // Breath: a slow breath out calms the storm and steadies John.
                bool calmBreath = breath && breath.BreathHeld > 1.2f;
                if (calmBreath && !rescuing) { sink = Mathf.Max(0f, sink - dt * 0.15f); FeatOnce("Microphone: breathe out slowly to calm the storm", "ADVANCED"); }
                stormCalm = Mathf.MoveTowards(stormCalm, calmBreath ? 0.35f : 0f, dt * (calmBreath ? 0.25f : 0.08f));

                float z = Mathf.Lerp(startZ, endZ, progress);
                rig.position = new Vector3(baseX + dodgeX, 0f, z);
                water.levelOffset = sink * 1.5f;   // the sea rises; the camera never drops
                storm.storm = Mathf.Max(0.15f, Mathf.Lerp(1f, 0.6f, progress) - stormCalm);
                water.storm = storm.storm;

                Vector3 maraTarget = rescuing ? new Vector3(rig.position.x - 1.0f, 0f, z + 1.7f)
                                              : new Vector3(-2f, 0f, z + 5.5f);
                maraTarget.y = water.levelOffset;
                mara.position = Vector3.MoveTowards(mara.position, maraTarget, dt * (rescuing ? 3.5f : 1.5f));

                float fear = Mathf.Max(sink, (1f - focusS) * 0.5f);
                if (vignette)
                {
                    vignette.intensity.value = 0.2f + 0.4f * Mathf.Max(fear, burnK * 0.8f);
                    vignette.color.overrideState = true;
                    vignette.color.value = Color.Lerp(Color.black, new Color(0.9f, 0.32f, 0.05f), burnK);
                }
                if (heartSrc) heartSrc.volume = Mathf.Clamp01(sink * 1.3f) * 0.7f;

                if (hud) hud.SetFaith(true, 1f - sink, progress);
                if (rescuing) Say(null, "");
                else if (fire && !shieldUp && !dodging && hud) Say(null, body ? "FIRE! Raise BOTH ARMS for the shield of faith, or lean away  (or hold S)" : "FIRE! Hold S to raise the shield of faith");
                else if (fallDeadline > 0f) Say(null, "You are going under! Cry out: \"Lord, save me!\"");
                else if (sink >= 0.55f) Say(null, "You are sinking. Cry out: look up and hold, or tap");
                else if (sink > 0.2f) Say(null, "Look back to the Light... or cry out");
                else if (focusS < 0.5f) Say(null, "Eyes on the Light");
                else if (body && !bodyT.Stepping && !wHeld && hud) Say(null, "WALK IN PLACE to walk on the water towards Mara  (or hold W)");
                else if (pcKeys && !wHeld) Say(null, "HOLD  W  to walk on the water towards Mara  ·  keep the Light in the centre");
                else Say(null, "");

                yield return null;
            }
            water.levelOffset = 0f; inWalk = false;
            if (path) Destroy(path);
            UpdateShield(false, null, 1f); burnK = 0f;
            if (vignette) vignette.color.value = Color.black;
            foreach (var c in creatures) if (c) c.FleeNow();
        }

        bool FeatSeenAdd(string k) => featSeen.Add(k);

        // Before the first step, John prays: hands folded in front of the chest (webcam), or P.
        IEnumerator Pray()
        {
            Objective("Pray with Mara");
            bool body = bodyT && bodyT.Running;
            if (bodyT) bodyT.ConsumePray();
            Say("Mara: Before you step, pray with me, John. Fold your hands.",
                body ? "FOLD YOUR HANDS together in front of your chest to pray  (or press P)" : (hud ? "Press P to pray" : "Tap to pray"));
            float t = 0f, limit = hud ? 25f : 8f; bool byBody = false;
            while (t < limit)
            {
                t += Time.deltaTime;
                if (bodyT && bodyT.ConsumePray()) { byBody = true; break; }
                if (Key(k => k.pKey) || (!hud && gaze.ActionPressedThisFrame)) break;
                if (hud && bodyT) hud.SetHold(Mathf.Clamp01(bodyT.PrayHeld / 1.2f));
                yield return null;
            }
            if (hud) hud.SetHold(0f);
            if (sfxSrc) sfxSrc.PlayOneShot(chime, 0.6f);
            if (byBody) FeatOnce("Body tracking (webcam AI): fold your hands to pray", "ADVANCED");
            body = false;
            yield return Line("Mara: Amen. He hears you.", 2.5f);
        }

        // "Peace, be still": the player's own slow breath calms the storm (microphone), or hold E.
        IEnumerator BreatheCalm()
        {
            Objective("Breathe: calm the storm");
            Say("Mara: Breathe with me, John. Slowly... in, and out.", "Breathe OUT slowly and steadily into the microphone  (or hold E)");
            float calm = 0f, t = 0f, s0 = storm.storm;
            while (calm < 3f && t < 15f)
            {
                t += Time.deltaTime;
                bool b = (breath && breath.BreathHeld > 0.4f) || Key(k => k.eKey, true);
                if (b) { calm += Time.deltaTime; FeatOnce("Microphone: breathe out slowly to calm the storm", "ADVANCED"); }
                storm.storm = Mathf.Lerp(s0, s0 * 0.45f, calm / 3f);
                water.storm = storm.storm;
                if (hud) hud.SetHold(calm / 3f);
                yield return null;
            }
            if (hud) hud.SetHold(0f);
        }

        // The shield of faith: a disc of golden light in front of John while both arms are raised.
        void UpdateShield(bool up, FlyingCreature fire, float dt)
        {
            if (!shieldRoot)
            {
                shieldRoot = new GameObject("Shield of Faith").transform;
                shieldRoot.SetParent(gaze.transform, false);
                shieldRoot.localPosition = new Vector3(0f, -0.08f, 0.9f);
                var gold = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.82f, 0.42f, 0.32f), renderQueue = 3050 };
                var bright = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.9f, 0.6f, 0.85f), renderQueue = 3051 };
                Transform Part(PrimitiveType t, Material m, Vector3 pos, Vector3 scale, Vector3 rot)
                {
                    var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
                    g.transform.SetParent(shieldRoot, false); g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = rot;
                    var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return g.transform;
                }
                Part(PrimitiveType.Cylinder, gold, Vector3.zero, new Vector3(0.62f, 0.004f, 0.62f), new Vector3(90f, 0f, 0f));
                Part(PrimitiveType.Cube, bright, new Vector3(0f, 0f, -0.006f), new Vector3(0.05f, 0.42f, 0.004f), Vector3.zero);
                Part(PrimitiveType.Cube, bright, new Vector3(0f, 0.06f, -0.006f), new Vector3(0.3f, 0.05f, 0.004f), Vector3.zero);
                shieldLight = new GameObject("Shield Light").AddComponent<Light>();
                shieldLight.transform.SetParent(shieldRoot, false); shieldLight.transform.localPosition = new Vector3(0f, 0f, 0.3f);
                shieldLight.type = LightType.Point; shieldLight.color = new Color(1f, 0.8f, 0.45f); shieldLight.range = 6f; shieldLight.shadows = LightShadows.None;
                shieldRoot.localScale = Vector3.zero;
            }
            shieldK = Mathf.MoveTowards(shieldK, up ? 1f : 0f, dt * (up ? 6f : 3f));
            float pulse = fire && up ? 1f + 0.06f * Mathf.Sin(Time.time * 30f) : 1f;
            shieldRoot.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, shieldK) * pulse;
            shieldRoot.gameObject.SetActive(shieldK > 0.01f);
            if (shieldLight) shieldLight.intensity = shieldK * (fire && up ? 4f : 1.5f);
        }

        IEnumerator RescueLines()
        {
            yield return Line("John: Lord, save me!", 1.8f);
            yield return Line("Mara: (taking your hand) O you of little faith, why did you doubt?", 3.5f);
            yield return Line("Mara: Look to the Light again.", 2.5f);
            if (breath && breath.Running && featSeen.Add("breath-invite"))
            {
                Say("Mara: Breathe, John. Slowly. Let your heart be still.", "Breathe out slowly into the microphone: the storm will ease");
                yield return new WaitForSeconds(3.5f);
            }
            Say("", null);
        }

        // ---------------- Fear creatures ----------------
        bool forceCreature; int showcaseN;
        readonly System.Collections.Generic.List<FlyingCreature> creatures = new System.Collections.Generic.List<FlyingCreature>();

        void SendCreature(string name, float side)
        {
            var prefab = Resources.Load<GameObject>("Creatures/" + name);
            if (!prefab) { Debug.LogWarning("[Ascension] Creature prefab missing: " + name); return; }
            var c = Instantiate(prefab).GetComponent<FlyingCreature>();
            Feat("Play an animation + Chase: the " + name.ToLower() + " flies at John, jaws open, fire");
            creatures.Add(c);
            c.StartCoroutine(c.Attack(gaze.transform, theLight.position, side));
        }

        // ---------------- Reactive VR ----------------
        void SetFade(float a)
        {
            if (!fadeR) return;
            fadeR.enabled = a > 0.001f;
            fadeR.material.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
        }

        void ShowCard()
        {
            if (!subtitle || hud) return;   // on a computer the HUD draws its own card
            subtitle.transform.localPosition += new Vector3(0f, 0.55f, 0.3f);
            // Dark card behind long text so it reads against the bright Light.
            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(card.GetComponent<Collider>());
            card.name = "Text Card";
            card.transform.SetParent(subtitle.transform.parent, false);
            card.transform.localPosition = subtitle.transform.localPosition + new Vector3(0f, 0f, 0.05f);
            card.transform.localScale = new Vector3(1.75f, 0.95f, 1f);
            card.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.05f, 0.09f, 0.11f, 0.95f) };
        }

        void OnHeadShake()
        {
            if (fallen || rescuing) return;   // Mara already has him
            if (shakeMode == ShakeMode.SinkFastThenFall && inWalk)
            {
                sink = Mathf.Max(sink, 0.85f);
                if (fallDeadline < 0f) { fallDeadline = Time.time + mercySeconds; Feat("Wait 6 seconds, then trigger: cry out in time, or fall"); }
                return;
            }
            BeginFall();
        }

        void BeginFall()
        {
            if (fallen) return;
            fallen = true; inWalk = false; shake.armed = false; voice.End();
            foreach (var c in creatures) if (c) c.FleeNow();
            StopAllCoroutines();
            StartCoroutine(Fall());
        }

        // John shakes his head in fear and falls. Comfort: the view fades and the sea rises; the camera never drops.
        IEnumerator Fall()
        {
            Say("John: No... no, I can't!", "");
            Objective(""); if (hud) hud.SetFaith(false);
            if (sfxSrc) sfxSrc.PlayOneShot(splash, 0.7f);
            float lo0 = water ? water.levelOffset : 0f, h0 = heartSrc ? heartSrc.volume : 0f;
            yield return Animate(1.6f, k =>
            {
                SetFade(k);
                if (water) water.levelOffset = Mathf.Lerp(lo0, 2.3f, k);
                if (heartSrc) heartSrc.volume = Mathf.Lerp(h0, 0.8f, k);
            });
            Say("John shook his head in fear...\nand fell beneath the waves.\n\nGAME OVER", "");
            yield return new WaitForSeconds(2f);
            if (heartSrc) heartSrc.volume = 0f;
            yield return new WaitForSeconds(3f);

            // Under the dark: still the storm and bring Mara close.
            if (storm) storm.storm = 0f;
            if (water) { water.storm = 0.05f; water.levelOffset = 0f; }
            if (vignette) vignette.intensity.value = 0.15f;
            if (plank) plank.gameObject.SetActive(false);
            if (theLight) { theLight.gameObject.SetActive(true); theLight.localScale = lightFullScale; }
            body.handsRaise = 0f;
            rig.position = new Vector3(rig.position.x, 0f, rig.position.z);
            Vector3 fwd = gaze.transform.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            mara.position = rig.position + fwd * 2.4f - Vector3.Cross(Vector3.up, fwd) * 0.4f;
            Say("", "");
            if (sfxSrc) sfxSrc.PlayOneShot(peace, 0.5f);
            yield return Animate(3f, k => SetFade(1f - k));

            // Mara's lesson of the day.
            yield return Line("Mara: John. Open your eyes. You are safe.", 4f);
            yield return Line("Mara: The storm did not make you fall. Fear did.", 4f);
            yield return Line("Mara: You shook your head and said no, before the water ever failed you.", 5f);
            yield return Line("Mara: Peter saw the wind and was afraid. But as he began to sink, he cried out.", 5.5f);
            yield return Line("Mara: \"You will keep him in perfect peace, whose mind is stayed on You, because he trusts in You.\"", 7f);
            yield return Line("Mara: That is the lesson of today. Metanoia: turn your mind from the waves to Him.", 6f);
            yield return Line("Mara: Fear will come again. When it does, do not shake your head. Lift it, and cry out.", 6f);
            yield return Line("Mara: Rest now. Tomorrow, we walk again.", 4f);

            ShowCard();
            Say("THE LESSON OF THE DAY\n\n" +
                "Fear says no before the water ever fails.\n" +
                "Keep your mind stayed on Him, and cry out.\n\n" +
                "Isaiah 26:3  ·  Matthew 14:30-31\n" +
                "<size=38>Scripture taken from the New King James Version. Copyright 1982 by Thomas Nelson.\nUsed by permission. All rights reserved.</size>",
                "Look at Mara and hold, or tap, to try again");
            yield return new WaitForSeconds(2f);
            while (!(gaze.Holding("mara", 2f) || gaze.ActionPressedThisFrame)) yield return null;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // John speaks; Mara answers. Guided phrases only (works offline, and Mara only says what we wrote).
        void HandleVoice()
        {
            while (voice && voice.TryGet(out string h))
            {
                bool Has(params string[] w) { foreach (var x in w) if (h.Contains(x)) return true; return false; }
                if (Has("save me", "help me", "lord help", "jesus")) { voiceCry = true; continue; }
                if (Has("yes", "okay", "ready", "i will")) voiceYes = true;
                if (!inWalk || rescuing || fallen) continue;
                if (Has("afraid", "scared", "can't", "cannot", "drown", "fear"))
                    Reply("fear", "Mara: I know, John. Do not look at the waves. Look at Him.", 4f);
                else if (Has("trust", "believe", "faith"))
                    Reply("trust", "Mara: Then walk, John. He is holding you.", 3.5f);
                else if (Has("who", "what is the light", "where"))
                    Reply("who", "Mara: The Light is Jesus, John. He is the One who calls you.", 4f);
            }
            if (replyUntil > 0f && Time.time > replyUntil) { replyUntil = 0f; if (inWalk && !rescuing) Say("", null); }
        }

        void Reply(string kind, string line, float seconds)
        {
            if (kind == lastReplyKind && Time.time - lastReplyAt < 5f) return;   // speech arrives in repeats
            lastReplyKind = kind; lastReplyAt = Time.time;
            Feat("AI: speech recognition, Mara answers what John says", "ADVANCED");
            Say(line, null); replyUntil = Time.time + seconds;
        }

        IEnumerator Later(float seconds, System.Action a) { yield return new WaitForSeconds(seconds); a(); }

        IEnumerator Animate(float seconds, System.Action<float> step)
        {
            float t = 0f;
            while (t < seconds) { t += Time.deltaTime; step(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds))); yield return null; }
            step(1f);
        }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            // Editor testing only: F toggles 4x speed.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame) Time.timeScale = Time.timeScale > 1f ? 1f : 4f;
            if (kb != null && kb.cKey.wasPressedThisFrame) forceCreature = true;   // C = send the next creature now
            if (kb != null && kb.bKey.wasPressedThisFrame)   // B = showcase: a creature hovers in front of John and breathes fire (testing / recording)
            {
                var prefab = Resources.Load<GameObject>("Creatures/" + (showcaseN++ % 2 == 0 ? "Dragon" : "Pterosaur"));
                if (prefab) { var c = Instantiate(prefab).GetComponent<FlyingCreature>(); creatures.Add(c); c.StartCoroutine(c.Showcase(gaze.transform)); }
            }
            if (kb != null && kb.vKey.isPressed)   // V (hold) = watch the creature, for testing and recording
                foreach (var cr in creatures)
                    if (cr)
                    {
                        gaze.TurnTowards(cr.transform.position - gaze.transform.position, Time.unscaledDeltaTime * 6f);
                        break;
                    }
#endif
            if (shake && shake.Triggered) { shake.Consume(); OnHeadShake(); }
            if (hud) hud.SetHold(holdId != null && gaze.LookingAt(holdId) ? gaze.Dwell / holdNeed : 0f);
            HandleVoice();
            if (mara && rig)
            {
                Vector3 look = rig.position - mara.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    mara.rotation = Quaternion.Slerp(mara.rotation, Quaternion.LookRotation(look), Time.deltaTime * 1.5f);
            }
        }

        static string Wrap(string s, int width)
        {
            if (string.IsNullOrEmpty(s) || s.Contains("\n")) return s;
            var words = s.Split(' '); var sb = new System.Text.StringBuilder(); int line = 0;
            foreach (var w in words)
            {
                if (line + w.Length > width && line > 0) { sb.Append('\n'); line = 0; }
                else if (line > 0) { sb.Append(' '); line++; }
                sb.Append(w); line += w.Length;
            }
            return sb.ToString();
        }
    }
}
