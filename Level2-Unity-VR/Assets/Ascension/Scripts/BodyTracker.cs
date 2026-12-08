using System;
using System.Collections.Generic;
using Unity.InferenceEngine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

namespace Ascension
{
    // Full-body interaction on a computer: the webcam watches the player and Google's BlazePose model
    // (run inside Unity by the Inference Engine) finds 33 points on the body every frame.
    // From those points this class reads the gestures the level asks for:
    //   walking in place, both arms raised (shield), leaning (dodge), one arm reaching up,
    //   hands folded (pray), a nod (yes) and a head shake (no).
    // A small mirror view in the corner shows the player what the camera sees. W hides or shows it.
    public class BodyTracker : MonoBehaviour
    {
        public static BodyTracker Instance { get; private set; }

        // ---- What the level reads ----
        public bool Running { get; private set; }          // a webcam and the models are working
        public bool HasBody { get; private set; }          // a person is in view (shoulders seen)
        public bool Stepping => Time.time - lastStepAt < 1.0f;
        public int Steps { get; private set; }
        public bool ShieldUp { get; private set; }         // both wrists above the shoulders
        public bool Reaching { get; private set; }         // one hand high above the head
        public bool Praying { get; private set; }          // hands together in front of the chest
        public float Lean { get; private set; }            // -1 left .. +1 right (the player's own left/right)
        public float PrayHeld { get; private set; }
        public string Status { get; private set; } = "Starting camera...";

        bool nodded, shook, reached, prayed;
        public bool ConsumeNod() { bool b = nodded; nodded = false; return b; }
        public bool ConsumeShake() { bool b = shook; shook = false; return b; }
        public bool ConsumeReach() { bool b = reached; reached = false; return b; }
        public bool ConsumePray() { bool b = prayed; prayed = false; return b; }

        // ---- Model ----
        const int kNumAnchors = 2254, kNumKeypoints = 33, kDetectorSize = 224, kLandmarkerSize = 256;
        float[,] anchors;
        Worker detector, landmarker;
        Tensor<float> detIn, lmIn;
        WebCamTexture cam;
        Awaitable loop;
        readonly Vector2[] kp = new Vector2[kNumKeypoints];
        readonly float[] vis = new float[kNumKeypoints];
        bool haveKp;

        // BlazePose landmark numbers
        const int NOSE = 0, LSH = 11, RSH = 12, LEL = 13, REL = 14, LWR = 15, RWR = 16, LHIP = 23, RHIP = 24, LKN = 25, RKN = 26, LAN = 27, RAN = 28;

        public static BodyTracker Create()
        {
            if (Instance) return Instance;
            var go = new GameObject("Body Tracker (webcam)");
            DontDestroyOnLoad(go);
            return go.AddComponent<BodyTracker>();
        }

        void Awake() { Instance = this; }

        async void Start()
        {
            BuildPreview();
            if (WebCamTexture.devices.Length == 0) { Status = "No webcam found: keyboard controls only"; return; }
            var detAsset = Resources.Load<ModelAsset>("BodyTracking/pose_detection");
            var lmAsset = Resources.Load<ModelAsset>("BodyTracking/pose_landmarks_detector_full");
            var anchorsCsv = Resources.Load<TextAsset>("BodyTracking/pose_anchors");
            if (!detAsset || !lmAsset || !anchorsCsv) { Status = "Body-tracking models missing"; Debug.LogWarning("[Ascension] BlazePose models not found in Resources/BodyTracking"); return; }

            try
            {
                anchors = BlazeUtils.LoadAnchors(anchorsCsv.text, kNumAnchors);
                var detModel = ModelLoader.Load(detAsset);
                var graph = new FunctionalGraph();
                var input = graph.AddInput(detModel, 0);
                var outs = Functional.Forward(detModel, input);
                var best = BlazeUtils.ArgMaxFiltering(outs[0], outs[1]);
                detModel = graph.Compile(best.Item1, best.Item2, best.Item3);
                detector = new Worker(detModel, BackendType.GPUCompute);
                landmarker = new Worker(ModelLoader.Load(lmAsset), BackendType.GPUCompute);
                detIn = new Tensor<float>(new TensorShape(1, kDetectorSize, kDetectorSize, 3));
                lmIn = new Tensor<float>(new TensorShape(1, kLandmarkerSize, kLandmarkerSize, 3));

                camIndex = PickCamera();
                StartCamera();
                Running = true; Status = "Step into view";
            }
            catch (Exception e) { Status = "Body tracking unavailable"; Debug.LogWarning("[Ascension] Body tracking off: " + e.Message); return; }

            while (this && Running)
            {
                try
                {
                    if (testTex) { loop = Detect(testTex); await loop; await Awaitable.WaitForSecondsAsync(0.1f, destroyCancellationToken); }
                    else if (cam.didUpdateThisFrame && cam.width > 16) { loop = Detect(cam); await loop; }
                    else await Awaitable.NextFrameAsync(destroyCancellationToken);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception e) { Debug.LogWarning("[Ascension] Body tracking frame failed: " + e.Message); await Awaitable.WaitForSecondsAsync(0.5f); }
            }
        }

        async Awaitable Detect(Texture tex)
        {
            float w = tex.width, h = tex.height, size = Mathf.Max(w, h);
            float scale = size / kDetectorSize;
            var M = BlazeUtils.mul(BlazeUtils.TranslationMatrix(0.5f * (new Vector2(w, h) + new Vector2(-size, size))), BlazeUtils.ScaleMatrix(new Vector2(scale, -scale)));
            BlazeUtils.SampleImageAffine(tex, detIn, M);
            detector.Schedule(detIn);
            var aIdx = (detector.PeekOutput(0) as Tensor<int>).ReadbackAndCloneAsync();
            var aScore = (detector.PeekOutput(1) as Tensor<float>).ReadbackAndCloneAsync();
            var aBox = (detector.PeekOutput(2) as Tensor<float>).ReadbackAndCloneAsync();
            using var idxT = await aIdx; using var scoreT = await aScore; using var boxT = await aBox;

            if (scoreT[0] < 0.6f) { SetNoBody(); return; }
            int idx = idxT[0];
            var anchor = kDetectorSize * new float2(anchors[idx, 0], anchors[idx, 1]);
            var kp1 = BlazeUtils.mul(M, anchor + new float2(boxT[0, 0, 4], boxT[0, 0, 5]));
            var kp2 = BlazeUtils.mul(M, anchor + new float2(boxT[0, 0, 6], boxT[0, 0, 7]));
            var d = kp2 - kp1;
            float radius = 1.25f * math.length(d), theta = math.atan2(d.y, d.x);
            var origin2 = new float2(0.5f * kLandmarkerSize, 0.5f * kLandmarkerSize);
            float scale2 = radius / (0.5f * kLandmarkerSize);
            var M2 = BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.TranslationMatrix(kp1), BlazeUtils.ScaleMatrix(new float2(scale2, -scale2))), BlazeUtils.RotationMatrix(0.5f * Mathf.PI - theta)), BlazeUtils.TranslationMatrix(-origin2));
            BlazeUtils.SampleImageAffine(tex, lmIn, M2);
            landmarker.Schedule(lmIn);
            using var lm = await (landmarker.PeekOutput("Identity") as Tensor<float>).ReadbackAndCloneAsync();

            for (int i = 0; i < kNumKeypoints; i++)
            {
                var p = BlazeUtils.mul(M2, new float2(lm[5 * i + 0], lm[5 * i + 1]));
                var v = new Vector2(p.x, p.y);   // pixels, y up
                float visibility = Mathf.Min(lm[5 * i + 3], lm[5 * i + 4]);   // as in Unity's sample: both above 0.5 = seen
                kp[i] = haveKp ? Vector2.Lerp(kp[i], v, 0.55f) : v;
                vis[i] = visibility;
            }
            haveKp = true;
            ReadGestures(w, h);
        }

        // Virtual cameras (vMix, OBS, NDI, ...) show black or a program feed: prefer a real webcam. J switches camera.
        int camIndex;
        static readonly string[] Virtual = { "obs", "vmix", "ndi", "virtual", "xsplit", "snap", "manycam", "camo", "streamlabs", "nvidia broadcast", "droidcam", "epoccam", "iriun" };
        static bool IsVirtual(string n) { n = n.ToLowerInvariant(); foreach (var v in Virtual) if (n.Contains(v)) return true; return false; }
        int PickCamera()
        {
            var devs = WebCamTexture.devices; var list = new System.Text.StringBuilder();
            for (int i = 0; i < devs.Length; i++) list.AppendLine($"{i}: {devs[i].name}{(IsVirtual(devs[i].name) ? "  (virtual, skipped)" : "")}");
            Debug.Log("[Ascension] Webcams found:\n" + list);
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "webcams.txt"), list.ToString()); } catch (Exception) { }
            for (int i = 0; i < devs.Length; i++) if (!IsVirtual(devs[i].name)) return i;
            return 0;
        }
        void StartCamera()
        {
            if (cam) { cam.Stop(); Destroy(cam); }
            var devs = WebCamTexture.devices;
            camIndex = (camIndex % devs.Length + devs.Length) % devs.Length;
            cam = new WebCamTexture(devs[camIndex].name, 640, 480, 30);
            cam.Play();
            if (previewImage) previewImage.texture = cam;
            camName = devs[camIndex].name;
            // Testing aid: a photo named pose_test.jpg in the game's data folder replaces the webcam.
            var testPath = System.IO.Path.Combine(Application.persistentDataPath, "pose_test.jpg");
            if (System.IO.File.Exists(testPath))
            {
                testTex = new Texture2D(2, 2); testTex.LoadImage(System.IO.File.ReadAllBytes(testPath));
                if (previewImage) previewImage.texture = testTex;
                camName = "TEST PHOTO";
            }
            haveKp = false; leanBase = float.NaN;
        }
        string camName = ""; Texture2D testTex;
        float SrcW => testTex ? testTex.width : cam.width;
        float SrcH => testTex ? testTex.height : cam.height;

        void SetNoBody()
        {
            HasBody = false; ShieldUp = Reaching = Praying = false; PrayHeld = 0f;
            Status = "Step into view of the camera";
            UpdatePreview(false);
        }

        // ---------------- Gestures ----------------
        float lastStepAt = -10f, stepSign, reachHeld, leanBase = float.NaN, gestureCooldown;
        readonly List<Vector3> headHist = new List<Vector3>();   // (time, x, y) of the nose against the shoulders

        bool Seen(int i) => vis[i] > 0.5f;

        void ReadGestures(float w, float h)
        {
            if (!Seen(LSH) || !Seen(RSH)) { SetNoBody(); return; }
            HasBody = true;
            float t = Time.time;
            Vector2 ls = kp[LSH], rs = kp[RSH], ms = 0.5f * (ls + rs);
            float sw = Mathf.Max(8f, Vector2.Distance(ls, rs));           // shoulder width: everything is measured in it
            Vector2 nose = kp[NOSE], lw = kp[LWR], rw = kp[RWR];
            bool lwSeen = Seen(LWR), rwSeen = Seen(RWR);

            // Shield: both wrists above their shoulders.
            ShieldUp = lwSeen && rwSeen && lw.y > ls.y + 0.10f * sw && rw.y > rs.y + 0.10f * sw;

            // Reach: one hand well above the head, the other one down.
            bool lHigh = lwSeen && lw.y > nose.y + 0.35f * sw, rHigh = rwSeen && rw.y > nose.y + 0.35f * sw;
            bool lLow = !lwSeen || lw.y < ls.y, rLow = !rwSeen || rw.y < rs.y;
            Reaching = (lHigh && rLow) || (rHigh && lLow);
            reachHeld = Reaching ? reachHeld + Time.deltaTime : 0f;
            if (reachHeld > 0.3f && !reached && t > gestureCooldown) { reached = true; reachHeld = -10f; gestureCooldown = t + 1.5f; }

            // Pray: hands together in front of the chest.
            Vector2 wm = 0.5f * (lw + rw);
            Praying = lwSeen && rwSeen && Vector2.Distance(lw, rw) < 0.45f * sw && wm.y < nose.y && wm.y > ms.y - 1.8f * sw
                      && Mathf.Abs(wm.x - ms.x) < 0.6f * sw;
            PrayHeld = Praying ? PrayHeld + Time.deltaTime : 0f;
            if (PrayHeld > 1.2f && !prayed) { prayed = true; PrayHeld = -10f; }

            // Lean: the shoulders move sideways from where the player normally sits or stands.
            if (float.IsNaN(leanBase)) leanBase = ms.x;
            float raw = -(ms.x - leanBase) / sw;                     // the camera image is not mirrored: your right is image left
            Lean = Mathf.Clamp(raw * 1.6f, -1f, 1f);
            if (Mathf.Abs(raw) < 0.25f) leanBase = Mathf.Lerp(leanBase, ms.x, Time.deltaTime * 0.3f);   // slowly re-centre

            // Walk in place: knees lifting in turn, or (when the legs are out of view) arms swinging in turn.
            float signal, thresh;
            if (Seen(LKN) && Seen(RKN)) { signal = (kp[LKN].y - kp[RKN].y) / sw; thresh = 0.10f; }
            else if (lwSeen && rwSeen && lw.y < ls.y && rw.y < rs.y) { signal = (lw.y - rw.y) / sw; thresh = 0.22f; }
            else { signal = 0f; thresh = 1f; }
            if (Mathf.Abs(signal) > thresh)
            {
                float s = Mathf.Sign(signal);
                if (s != stepSign) { if (stepSign != 0f) { Steps++; lastStepAt = t; } stepSign = s; }
            }

            // Nod and shake: the nose moving against the shoulders.
            headHist.Add(new Vector3(t, (nose.x - ms.x) / sw, (nose.y - ms.y) / sw));
            while (headHist.Count > 0 && t - headHist[0].x > 1.2f) headHist.RemoveAt(0);
            if (t > gestureCooldown && headHist.Count > 8)
            {
                Swings(1, out float xRange, out int xTurns);
                Swings(2, out float yRange, out int yTurns);
                if (yTurns >= 2 && yRange > 0.12f && xRange < 0.7f * yRange) { nodded = true; gestureCooldown = t + 1.2f; headHist.Clear(); }
                else if (xTurns >= 3 && xRange > 0.18f && yRange < 0.7f * xRange) { shook = true; gestureCooldown = t + 1.2f; headHist.Clear(); }
            }

            Status = Describe();
            UpdatePreview(true);
        }

        // Range and number of direction changes of one axis of the head history.
        void Swings(int axis, out float range, out int turns)
        {
            float mn = float.MaxValue, mx = float.MinValue, mean = 0f;
            foreach (var p in headHist) { float v = axis == 1 ? p.y : p.z; mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); mean += v; }
            mean /= headHist.Count; range = mx - mn;
            float hyst = Mathf.Max(0.03f, range * 0.25f); int side = 0; turns = 0;
            foreach (var p in headHist)
            {
                float v = (axis == 1 ? p.y : p.z) - mean;
                int s = v > hyst ? 1 : v < -hyst ? -1 : 0;
                if (s != 0 && s != side) { if (side != 0) turns++; side = s; }
            }
        }

        string Describe()
        {
            var parts = new List<string>();
            if (Stepping) parts.Add("walking");
            if (ShieldUp) parts.Add("shield up");
            if (Reaching) parts.Add("reaching");
            if (Praying) parts.Add("praying");
            if (Lean < -0.35f) parts.Add("lean left");
            if (Lean > 0.35f) parts.Add("lean right");
            return parts.Count == 0 ? "Tracking you" : "Tracking  ·  " + string.Join("  ·  ", parts);
        }

        // ---------------- Mirror view (bottom right) ----------------
        RawImage previewImage; Text statusText; GameObject previewRoot;
        readonly Image[] dots = new Image[kNumKeypoints];
        static readonly int[] Shown = { NOSE, LSH, RSH, LEL, REL, LWR, RWR, LHIP, RHIP, LKN, RKN, LAN, RAN };
        const float PW = 240f, PH = 180f;

        void BuildPreview()
        {
            var canvasGo = new GameObject("Body Tracker View");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            previewRoot = new GameObject("Frame", typeof(RectTransform), typeof(Image));
            previewRoot.transform.SetParent(canvasGo.transform, false);
            var fr = (RectTransform)previewRoot.transform;
            fr.anchorMin = fr.anchorMax = fr.pivot = new Vector2(1f, 0f); fr.anchoredPosition = new Vector2(-24f, 150f); fr.sizeDelta = new Vector2(PW + 8f, PH + 40f);
            previewRoot.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.1f, 0.85f);

            var img = new GameObject("Camera", typeof(RectTransform), typeof(RawImage));
            img.transform.SetParent(previewRoot.transform, false);
            var ir = (RectTransform)img.transform;
            ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0.5f, 1f); ir.anchoredPosition = new Vector2(0f, -4f); ir.sizeDelta = new Vector2(PW, PH);
            previewImage = img.GetComponent<RawImage>();
            previewImage.uvRect = new Rect(1f, 0f, -1f, 1f);   // shown as a mirror
            previewImage.color = new Color(1f, 1f, 1f, 0.9f);

            foreach (int i in Shown)
            {
                var d = new GameObject("kp" + i, typeof(RectTransform), typeof(Image));
                d.transform.SetParent(img.transform, false);
                var r = (RectTransform)d.transform; r.anchorMin = r.anchorMax = Vector2.zero; r.sizeDelta = Vector2.one * (i == NOSE ? 9f : 8f);
                dots[i] = d.GetComponent<Image>();
                dots[i].color = (i == LWR || i == RWR) ? new Color(0.89f, 0.75f, 0.45f) : new Color(0.44f, 0.70f, 0.69f);
                dots[i].enabled = false;
            }

            var tx = new GameObject("Status", typeof(RectTransform), typeof(Text));
            tx.transform.SetParent(previewRoot.transform, false);
            var tr = (RectTransform)tx.transform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0.5f, 0f); tr.anchoredPosition = new Vector2(0f, 6f); tr.sizeDelta = new Vector2(PW, 34f);
            statusText = tx.GetComponent<Text>();
            statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            statusText.fontSize = 15; statusText.supportRichText = true; statusText.horizontalOverflow = HorizontalWrapMode.Overflow; statusText.verticalOverflow = VerticalWrapMode.Overflow; statusText.alignment = TextAnchor.MiddleCenter; statusText.color = new Color(0.95f, 0.92f, 0.86f);
            statusText.text = Status;
        }

        void UpdatePreview(bool body)
        {
            if (statusText) statusText.text = "BODY  ·  " + Status + (HasBody ? "" : "\n<size=12>" + camName + "  (J = next camera)</size>");
            if (!cam) return;
            foreach (int i in Shown)
            {
                if (!dots[i]) continue;
                dots[i].enabled = body && Seen(i);
                if (!dots[i].enabled) continue;
                var p = kp[i];
                ((RectTransform)dots[i].transform).anchoredPosition = new Vector2((1f - p.x / SrcW) * PW, p.y / SrcH * PH);   // mirrored like the picture
            }
        }

        void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.wKey.wasPressedThisFrame && previewRoot) previewRoot.SetActive(!previewRoot.activeSelf);
            if (kb != null && kb.jKey.wasPressedThisFrame && Running && WebCamTexture.devices.Length > 1) { camIndex++; StartCamera(); }
            if (!Running && statusText) statusText.text = "BODY  ·  " + Status;
        }

        void OnDestroy()
        {
            Running = false;
            loop?.Cancel();
            if (cam) cam.Stop();
            detector?.Dispose(); landmarker?.Dispose(); detIn?.Dispose(); lmIn?.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
