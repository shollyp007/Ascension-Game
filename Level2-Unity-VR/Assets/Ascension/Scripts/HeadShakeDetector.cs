using UnityEngine;

namespace Ascension
{
    // Detects a clear "no" head shake: several fast left-right swings in a row.
    // Normal looking around (slow, or a single turn) does not trigger it.
    public class HeadShakeDetector : MonoBehaviour
    {
        public float minSpeed = 70f;        // degrees/second a swing must reach
        public float minSwingAngle = 8f;    // degrees a swing must cover
        public float maxSwingTime = 0.5f;   // seconds per swing
        public int swingsNeeded = 4;        // 4 swings = left-right-left-right
        public bool armed;

        public bool Triggered { get; private set; }

        float lastYaw, swingAngle, swingTime, sinceSwing, peakSpeed; int dir, count;

        void OnEnable() { lastYaw = transform.eulerAngles.y; }

        public void Consume() { Triggered = false; count = 0; }

        void Update()
        {
            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            float yaw = transform.eulerAngles.y;
            float d = Mathf.DeltaAngle(lastYaw, yaw); lastYaw = yaw;
            if (!armed) { count = 0; dir = 0; return; }

#if UNITY_EDITOR || UNITY_STANDALONE
            var kb = UnityEngine.InputSystem.Keyboard.current;   // Editor testing: H = shake head
            if (kb != null && kb.hKey.wasPressedThisFrame) Triggered = true;
#endif
            sinceSwing += dt;
            if (sinceSwing > 0.7f) count = 0;

            int nd = d > 0.02f ? 1 : d < -0.02f ? -1 : 0;
            if (nd == 0) return;
            if (nd != dir)
            {
                // direction reversed: was the swing that just ended a real one?
                if (dir != 0 && Mathf.Abs(swingAngle) >= minSwingAngle && swingTime <= maxSwingTime && peakSpeed >= minSpeed)
                {
                    count++; sinceSwing = 0f;
                    if (count >= swingsNeeded) { Triggered = true; count = 0; }
                }
                dir = nd; swingAngle = 0f; swingTime = 0f; peakSpeed = 0f;
            }
            swingAngle += d; swingTime += dt;
            peakSpeed = Mathf.Max(peakSpeed, Mathf.Abs(d) / dt);
        }
    }
}
