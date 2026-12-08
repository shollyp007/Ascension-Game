using System.Collections;
using UnityEngine;

namespace Ascension
{
    // Level 2, Act I test: Mara teaches metanoia, the plank appears, John steps onto it.
    public class DesertSequence : MonoBehaviour
    {
        public GazeController gaze;
        public Transform rig;          // player root (moved when stepping onto the plank)
        public Transform mara;
        public Transform plank;
        public TextMesh subtitle;
        public TextMesh prompt;
        public Light plankGlow;

        public float stepDwell = 2f;   // seconds of looking at the plank to step on

        Vector3 plankFullScale;

        void Start()
        {
            plankFullScale = plank.localScale;
            plank.localScale = new Vector3(plankFullScale.x, plankFullScale.y, 0.001f);
            plank.gameObject.SetActive(false);
            if (plankGlow) plankGlow.intensity = 0f;
            Say("", "");
            StartCoroutine(Run());
        }

        void Say(string line, string hint)
        {
            if (subtitle) subtitle.text = Wrap(line, 42);
            if (prompt) prompt.text = hint;
        }

        IEnumerator Run()
        {
            yield return new WaitForSeconds(1.5f);
            Say("", "Look at Mara");
            while (!gaze.Holding("mara", 1.0f)) yield return null;

            yield return Line("Mara: John, come out here with me. Away from the noise of the village.", 4f);
            yield return Line("Mara: There is a word I want you to learn. Metanoia. A changed mind.", 4.5f);
            yield return Line("Mara: It means to turn. To turn from fear... to trust.", 4f);
            yield return Line("Mara: Trust is not a feeling, John. It is a step.", 3.5f);

            // The plank forms
            plank.gameObject.SetActive(true);
            float t = 0f;
            while (t < 1.5f)
            {
                t += Time.deltaTime;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.5f);
                plank.localScale = new Vector3(plankFullScale.x, plankFullScale.y, Mathf.Max(0.001f, plankFullScale.z * k));
                if (plankGlow) plankGlow.intensity = 2.5f * k;
                yield return null;
            }

            Say("Mara: Step onto it, John.", "Look down at the plank (hold) or tap");
            while (!(gaze.Holding("plank", stepDwell) || (gaze.LookingAt("plank") && gaze.ActionPressedThisFrame)))
                yield return null;

            // Slow, player-started movement onto the plank (comfort: no sudden jumps)
            Say("", "");
            Vector3 from = rig.position;
            Vector3 to = new Vector3(plank.position.x, rig.position.y + 0.08f, plank.position.z);
            float d = Vector3.Distance(from, to), speed = 0.9f, u = 0f;
            while (u < 1f)
            {
                u += Time.deltaTime * speed / Mathf.Max(0.01f, d);
                rig.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, u));
                yield return null;
            }

            yield return Line("Mara: Good. Now be still. Whatever happens next, keep your eyes on the Light.", 5f);
            Say("", "End of Act I test");
        }

        IEnumerator Line(string text, float seconds)
        {
            Say(text, "");
            yield return new WaitForSeconds(seconds);
        }

        void Update()
        {
            // Mara gently turns to face John
            if (mara && rig)
            {
                Vector3 look = rig.position - mara.position; look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    mara.rotation = Quaternion.Slerp(mara.rotation, Quaternion.LookRotation(look), Time.deltaTime * 1.5f);
            }
        }

        static string Wrap(string s, int width)
        {
            if (string.IsNullOrEmpty(s)) return s;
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
