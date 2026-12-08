using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Ascension
{
    // Casts a ray from the centre of the view, tracks which GazeTarget is being
    // looked at and for how long (dwell), and drives a small reticle.
    // In the Editor (no headset) the mouse turns the view so the scene can be tested.
    public class GazeController : MonoBehaviour
    {
        public float maxDistance = 60f;
        public Transform reticle;
        public float reticleDistance = 2.2f;
        public float mouseSensitivity = 0.12f;

        public GazeTarget Current { get; private set; }
        public float Dwell { get; private set; }
        public bool ActionPressedThisFrame { get; private set; }

        float yaw, pitch;
        Camera cam;

        void Awake() { cam = GetComponent<Camera>(); }

        bool HeadsetActive => XRSettings.isDeviceActive;

        void Update()
        {
            // Computer: the mouse turns the view like a first-person game (cursor captured after the title screen).
            // Holding the right button still works in the editor before the game has started.
            bool menuOpen = GameHUD.Instance && GameHUD.Instance.Paused;
            if (!HeadsetActive && !menuOpen && Mouse.current != null && (GameHUD.MouseLook || Mouse.current.rightButton.isPressed))
            {
                Vector2 d = Mouse.current.delta.ReadValue() * mouseSensitivity;
                yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
                Transform t = transform.parent ? transform.parent : transform; // rotate the head pivot, not the tracked camera
                t.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            // Arrow keys also look around (real time, so fast-forward does not make them spin).
            if (!HeadsetActive && !menuOpen && Keyboard.current != null)
            {
                float k = 75f * Time.unscaledDeltaTime; bool moved = false;
                if (Keyboard.current.leftArrowKey.isPressed) { yaw -= k; moved = true; }
                if (Keyboard.current.rightArrowKey.isPressed) { yaw += k; moved = true; }
                if (Keyboard.current.upArrowKey.isPressed) { pitch = Mathf.Max(pitch - k, -80f); moved = true; }
                if (Keyboard.current.downArrowKey.isPressed) { pitch = Mathf.Min(pitch + k, 80f); moved = true; }
                if (moved) { Transform t = transform.parent ? transform.parent : transform; t.localRotation = Quaternion.Euler(pitch, yaw, 0f); }
            }

            // "Action" = screen tap / Cardboard trigger / left click / Space.
            ActionPressedThisFrame = !menuOpen && (
                (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame));

            GazeTarget hitTarget = null;
            if (Physics.Raycast(transform.position, transform.forward, out RaycastHit hit, maxDistance))
                hitTarget = hit.collider.GetComponentInParent<GazeTarget>();

            if (hitTarget != Current)
            {
                if (Current) Current.isGazed = false;
                Current = hitTarget;
                Dwell = 0f;
                if (Current) Current.isGazed = true;
            }
            else if (Current) Dwell += Time.deltaTime;

            if (GameHUD.Instance) GameHUD.Instance.SetCrosshair(Current != null);
            if (reticle)
            {
                reticle.position = transform.position + transform.forward * reticleDistance;
                reticle.rotation = transform.rotation;
                float s = Current ? Mathf.Lerp(0.03f, 0.06f, Mathf.Clamp01(Dwell / 2f)) : 0.02f;
                reticle.localScale = Vector3.one * s;
            }
        }

        /// Turn the view towards a world direction (used by the V test key to watch a creature).
        public void TurnTowards(Vector3 worldDir, float rate)
        {
            if (worldDir.sqrMagnitude < 1e-6f) return;
            Vector3 e = Quaternion.LookRotation(worldDir.normalized, Vector3.up).eulerAngles;
            float ty = e.y, tp = e.x > 180f ? e.x - 360f : e.x;
            yaw = Mathf.LerpAngle(yaw, ty, rate); pitch = Mathf.Clamp(Mathf.Lerp(pitch, tp, rate), -80f, 80f);
            Transform t = transform.parent ? transform.parent : transform;
            t.localRotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        public bool Holding(string id, float seconds) => Current && Current.id == id && Dwell >= seconds;
        public bool LookingAt(string id) => Current && Current.id == id;
    }
}
