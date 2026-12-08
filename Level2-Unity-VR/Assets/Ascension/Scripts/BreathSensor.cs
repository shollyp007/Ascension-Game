using UnityEngine;

namespace Ascension
{
    // Listens to the computer's microphone for a slow breath out: a soft, steady sound that lasts.
    // It learns the room's quiet level first, then reports how long the player has been breathing out.
    public class BreathSensor : MonoBehaviour
    {
        public static BreathSensor Instance { get; private set; }
        public bool Running { get; private set; }
        public bool Breathing { get; private set; }
        public float BreathHeld { get; private set; }     // seconds of steady breath so far
        public float Level { get; private set; }          // 0..1 for a meter

        AudioClip clip; string device; float floor = 0.004f, gap;
        readonly float[] buf = new float[1024];

        public static BreathSensor Create()
        {
            if (Instance) return Instance;
            var go = new GameObject("Breath Sensor (microphone)");
            DontDestroyOnLoad(go);
            return go.AddComponent<BreathSensor>();
        }

        void Awake() { Instance = this; }

        void Start()
        {
            if (Microphone.devices.Length == 0) return;
            device = Microphone.devices[0];
            clip = Microphone.Start(device, true, 2, 16000);
            Running = clip != null;
        }

        void Update()
        {
            if (!Running) return;
            int pos = Microphone.GetPosition(device) - buf.Length;
            if (pos < 0) return;
            clip.GetData(buf, pos);
            float sum = 0f;
            for (int i = 0; i < buf.Length; i++) sum += buf[i] * buf[i];
            float rms = Mathf.Sqrt(sum / buf.Length);
            // The quiet level of the room follows the softest sound slowly.
            floor = rms < floor ? Mathf.Lerp(floor, rms, 0.2f) : Mathf.Lerp(floor, rms, Time.unscaledDeltaTime * 0.02f);
            floor = Mathf.Max(floor, 0.0015f);
            Level = Mathf.Clamp01((rms - floor) / 0.08f);
            bool loud = rms > floor * 2.8f && rms > 0.006f;
            // A breath is steady: allow short dips of up to 0.25 s.
            if (loud) { gap = 0f; BreathHeld += Time.unscaledDeltaTime; }
            else { gap += Time.unscaledDeltaTime; if (gap > 0.25f) BreathHeld = 0f; }
            Breathing = BreathHeld > 0.4f;
        }

        void OnDestroy()
        {
            if (Running) Microphone.End(device);
            if (Instance == this) Instance = null;
        }
    }
}
