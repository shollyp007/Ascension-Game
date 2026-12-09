using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.XR;

namespace Ascension
{
    // On-screen interface for playing on a computer (Unity editor or the Windows build):
    // title screen with how-to-play, objective, subtitles, a clear prompt naming the key to press,
    // a "hold" progress bar for gaze actions, a Faith meter on the water, and a controls panel (Tab / Esc).
    // In a phone VR viewer the HUD stays hidden and the in-world text is used instead.
    public class GameHUD : MonoBehaviour
    {
        public static GameHUD Instance { get; private set; }
        public static bool Desktop => !XRSettings.isDeviceActive;
        /// True while the mouse should turn the view (cursor locked, no menu open).
        public static bool MouseLook => Instance && Desktop && Instance.playing && !Instance.paused;
        public bool Paused => paused;

        Font font;
        Text subtitle, prompt, objective, card, faithLabel, controlsText, titleText, keyHint;
        Image subBack, promptBack, cardBack, holdFill, faithFill, walkFill, crosshair;
        GameObject holdBar, faithPanel, controlsPanel, titlePanel, cardPanel;
        bool playing, paused;
        // Demo callouts (K): names each course feature on screen as it happens, for the dev video.
        public static bool Callouts { get; private set; }
        GameObject featurePanel; Text featureText; float featureUntil; Button beginButton, linkButton; bool beginClicked; string linkUrl;

        public static GameHUD Create()
        {
            if (Instance) return Instance;
            var go = new GameObject("Game HUD");
            Instance = go.AddComponent<GameHUD>();
            Instance.Build();
            return Instance;
        }

        // ---------------- building the UI ----------------
        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            gameObject.AddComponent<GraphicRaycaster>();   // lets the mouse click buttons
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;

            Color panel = new Color(0.04f, 0.07f, 0.09f, 0.78f);
            Color gold = new Color(0.89f, 0.75f, 0.45f), cream = new Color(0.95f, 0.92f, 0.86f), teal = new Color(0.44f, 0.70f, 0.69f);

            // Crosshair: shows exactly what you are looking at.
            crosshair = Img(transform, "Crosshair", new Color(1f, 1f, 1f, 0.85f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));

            // Hold bar under the crosshair.
            holdBar = new GameObject("Hold Bar", typeof(RectTransform));
            holdBar.transform.SetParent(transform, false);
            Place((RectTransform)holdBar.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -34), new Vector2(160, 10));
            Img(holdBar.transform, "Back", new Color(0, 0, 0, 0.6f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            holdFill = Img(holdBar.transform, "Fill", gold, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero);
            holdFill.rectTransform.pivot = new Vector2(0, 0.5f);
            holdBar.SetActive(false);

            // Objective (top left).
            objective = Txt(transform, "Objective", 26, gold, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(900, 80));
            keyHint = Txt(transform, "Key Hint", 20, new Color(1, 1, 1, 0.55f), TextAnchor.UpperRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -36), new Vector2(700, 40));
            keyHint.text = "TAB  controls     ESC  pause     K  feature labels";

            // Feature callout badge (top right, under the key hint).
            var fcb = Img(transform, "Feature Callout", new Color(0.43f, 0.70f, 0.69f, 0.92f), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -110), new Vector2(620, 92));
            fcb.rectTransform.pivot = new Vector2(1, 1);
            featurePanel = fcb.gameObject;
            featureText = Txt(fcb.transform, "Text", 24, new Color(0.05f, 0.09f, 0.11f), TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-36, -8));
            featureText.GetComponent<Shadow>().enabled = false;
            featurePanel.SetActive(false);

            // A clickable button for the end of the chapter: read the passage online.
            linkButton = MakeButton(transform, "Read the passage", new Vector2(0.5f, 0.5f), new Vector2(0, -330), new Vector2(520, 70), new Color(0.89f, 0.75f, 0.45f));
            linkButton.onClick.AddListener(() => { if (!string.IsNullOrEmpty(linkUrl)) Application.OpenURL(linkUrl); });
            linkButton.gameObject.SetActive(false);

            if (!FindAnyObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es.transform.SetParent(transform, false);
            }

            // Subtitles (bottom centre).
            subBack = Img(transform, "Subtitle Back", panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(1300, 96));
            subtitle = Txt(subBack.transform, "Subtitle", 34, cream, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-40, -10));

            // Prompt: what to do now, and which key.
            promptBack = Img(transform, "Prompt Back", new Color(0.55f, 0.42f, 0.16f, 0.88f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 62), new Vector2(1100, 58));
            prompt = Txt(promptBack.transform, "Prompt", 28, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, 0));
            prompt.fontStyle = FontStyle.Bold;

            // Faith meter (top centre) on the water.
            faithPanel = new GameObject("Faith", typeof(RectTransform)); faithPanel.transform.SetParent(transform, false);
            Place((RectTransform)faithPanel.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(520, 80));
            faithLabel = Txt(faithPanel.transform, "Label", 22, cream, TextAnchor.UpperCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -12), new Vector2(0, 30));
            faithLabel.text = "FAITH  ·  eyes on the Light";
            var fb = Img(faithPanel.transform, "Faith Back", new Color(0, 0, 0, 0.6f), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -4), new Vector2(0, 16));
            faithFill = Img(fb.transform, "Fill", gold, Vector2.zero, new Vector2(1, 1), Vector2.zero, Vector2.zero); faithFill.rectTransform.pivot = new Vector2(0, 0.5f);
            var wb = Img(faithPanel.transform, "Walk Back", new Color(0, 0, 0, 0.5f), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 6), new Vector2(0, 6));
            walkFill = Img(wb.transform, "Fill", teal, Vector2.zero, new Vector2(0, 1), Vector2.zero, Vector2.zero); walkFill.rectTransform.pivot = new Vector2(0, 0.5f);
            faithPanel.SetActive(false);

            // Big centred card (journal, game over, lesson).
            cardBack = Img(transform, "Card", new Color(0.04f, 0.07f, 0.09f, 0.92f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1180, 620));
            cardPanel = cardBack.gameObject;
            card = Txt(cardBack.transform, "Text", 36, cream, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-80, -60));
            cardPanel.SetActive(false);

            // Controls panel.
            controlsPanel = Img(transform, "Controls", new Color(0.03f, 0.05f, 0.07f, 0.94f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240, 800)).gameObject;   // wide enough for the longest controls line
            controlsText = Txt(controlsPanel.transform, "Text", 28, cream, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-100, -80));
            controlsText.text = ControlsText("PAUSED", "Click or press ESC to carry on     ·     Q to quit the game");
            controlsPanel.SetActive(false);

            // Title screen.
            titlePanel = Img(transform, "Title", new Color(0.02f, 0.03f, 0.04f, 0.96f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            titleText = Txt(titlePanel.transform, "Text", 30, cream, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0, 40), new Vector2(-200, -120));
            beginButton = MakeButton(titlePanel.transform, "BEGIN", new Vector2(0.5f, 0f), new Vector2(0, 120), new Vector2(320, 84), new Color(0.89f, 0.75f, 0.45f));
            beginButton.onClick.AddListener(() => beginClicked = true);
            titlePanel.SetActive(false);

            SetSubtitle(""); SetPrompt(""); SetObjective("");
        }

        static string ControlsText(string heading, string footer) =>
            $"<size=40><color=#E3BE72><b>{heading}</b></color></size>\n\n" +
            "<color=#E3BE72>MOUSE</color>            look around (this is how you move your eyes)\n" +
            "<color=#E3BE72>ARROW KEYS</color>   look around without a mouse\n" +
            "<color=#E3BE72>W</color>                     step onto the plank, then HOLD W to walk on the\n" +
            "                           water towards Mara (keep the Light in the centre)\n" +
            "<color=#E3BE72>SPACE / CLICK</color>  act: step onto the plank, cry out \"Lord, save me!\"\n" +
            "<color=#E3BE72>1  2  3  4</color>          speak to Mara: 1 \"I'm afraid\"  2 \"I trust Him\"\n" +
            "                           3 \"Lord, save me!\"  4 \"Yes\"\n" +
            "<color=#E3BE72>H</color>                     shake your head in fear (see what happens)\n" +
            "<color=#E3BE72>F</color>  fast-forward (4x)    <color=#E3BE72>C</color>  next creature    <color=#E3BE72>V</color>  watch it\n" +
            "<color=#E3BE72>B</color>  creature close-up    <color=#E3BE72>K</color>  feature labels    <color=#E3BE72>O</color>  webcam view\n" +
            "<color=#9FB4B2>WEBCAM BODY:</color> walk in place = walk  ·  both arms up = shield (S)  ·  lean = dodge\n" +
            "      one arm up = reach for His hand  ·  fold hands = pray (P)  ·  nod = yes  ·  breathe out = calm (E)\n\n" +
            $"<color=#9FB4B2>{footer}</color>";

        // ---------------- public API ----------------
        static bool titleSeen;   // after "try again" the level restarts straight away
        public IEnumerator TitleScreen(AudioSource voice, AudioClip titleClip)
        {
            if (titleSeen) { playing = true; LockCursor(true); yield break; }
            titleSeen = true;
            playing = false; titlePanel.SetActive(true); SetSubtitle(""); SetPrompt(""); SetObjective("");
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            titleText.text =
                "<size=26><color=#9FB4B2>ASCENSION: THE SONSHIP</color></size>\n" +
                "<size=76><color=#E3BE72><b>The Test of Faith</b></color></size>\n" +
                "<size=30>Chapter Two</size>\n\n" +
                "<size=27>Mara has led John out of Greyhaven into the desert. Tonight he will learn\n" +
                "what Peter learned on the sea: keep your eyes on Him, and cry out when you sink.</size>\n\n" +
                "<size=26><color=#E3BE72>HOW TO PLAY</color>\n" +
                "Move the <b>MOUSE</b> to look   ·   <b>SPACE</b> or <b>CLICK</b> to act   ·   <b>TAB</b> for all controls\n" +
                "On the water, keep the <b>Light</b> in the centre of your view and you will walk.\n" +
                "If you start to sink, press <b>SPACE</b> to cry out.</size>\n\n" +
                "<size=28><color=#FFFFFF>Click <b>BEGIN</b> or press SPACE</color></size>";
            if (voice && titleClip) voice.PlayOneShot(titleClip, 1f);
            yield return new WaitForSecondsRealtime(0.6f);
            beginClicked = false;
            while (!(beginClicked || SpacePressed())) yield return null;
            titlePanel.SetActive(false);
            Feature(beginClicked ? "Button with a shape and text" : "Title screen: press SPACE", "BASIC");
            playing = true; LockCursor(true);
            yield return null;   // do not let the same press count as an action in the game
        }

        static bool SpacePressed() => Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame);

        static bool BeginPressed() =>
            (Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

        public void SetObjective(string s) { if (objective) objective.text = string.IsNullOrEmpty(s) ? "" : "OBJECTIVE  ·  " + s; }

        public void SetPrompt(string s)
        {
            if (!prompt) return;
            prompt.text = s ?? "";
            promptBack.gameObject.SetActive(!string.IsNullOrEmpty(s));
            promptBack.rectTransform.sizeDelta = new Vector2(Mathf.Clamp(prompt.preferredWidth + 70, 400, 1500), 58);
        }

        public void SetSubtitle(string s)
        {
            if (!subtitle) return;
            s = s ?? "";
            bool big = s.Contains("\n\n");   // journal, game over, lesson of the day
            cardPanel.SetActive(big && s.Length > 0);
            if (big)
            {
                string c = Regex.Replace(s, "<size=\\d+>", "<size=19><color=#9FB4B2>");
                c = c.Replace("</size>", "</color></size>");
                c = c.Replace("GAME OVER", "<size=64><color=#D2604A><b>GAME OVER</b></color></size>");
                c = Regex.Replace(c, "^(JOURNAL[^\n]*|THE LESSON OF THE DAY)", "<size=48><color=#E3BE72><b>$1</b></color></size>");
                card.text = c; subBack.gameObject.SetActive(false); return;
            }
            // Name in gold, line in cream.
            int colon = s.IndexOf(':');
            subtitle.text = colon > 0 && colon < 12 ? $"<color=#E3BE72><b>{s.Substring(0, colon)}</b></color>{s.Substring(colon)}" : s;
            subBack.gameObject.SetActive(s.Length > 0);
            subBack.rectTransform.sizeDelta = new Vector2(1300, Mathf.Max(70, subtitle.preferredHeight + 34));
        }

        public void SetHold(float k)
        {
            if (!holdBar) return;
            holdBar.SetActive(k > 0.01f && k < 1f);
            holdFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1);
        }

        public void SetFaith(bool show, float faith = 1f, float walked = 0f)
        {
            if (!faithPanel) return;
            faithPanel.SetActive(show);
            if (!show) return;
            faithFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(faith), 1);
            faithFill.color = Color.Lerp(new Color(0.75f, 0.25f, 0.2f), new Color(0.89f, 0.75f, 0.45f), faith);
            walkFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(walked), 1);
            faithLabel.text = faith > 0.6f ? "FAITH  ·  eyes on the Light" : faith > 0.3f ? "FAITH  ·  you are sinking" : "FAITH  ·  cry out!";
        }

        public void SetCrosshair(bool onTarget)
        {
            if (!crosshair) return;
            crosshair.rectTransform.sizeDelta = Vector2.one * (onTarget ? 16 : 8);
            crosshair.color = onTarget ? new Color(0.89f, 0.75f, 0.45f, 1f) : new Color(1f, 1f, 1f, 0.8f);
        }

        /// Shows which course feature is happening right now (only while feature labels are on: K).
        public void Feature(string name, string level = "BASIC")
        {
            if (!featurePanel) return;
            featureText.text = $"<size=18><b>{level} FEATURE</b></size>\n<b>{name}</b>";
            featureUntil = Time.unscaledTime + 4.5f;
            featurePanel.SetActive(Callouts);
        }

        /// A clickable link button (the cursor is freed so it can be clicked).
        public void ShowLink(string label, string url)
        {
            linkUrl = url; linkButton.GetComponentInChildren<Text>().text = label;
            linkButton.gameObject.SetActive(!string.IsNullOrEmpty(url));
            if (!string.IsNullOrEmpty(url)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; linkShown = true; playing = false; }   // stop mouse-look so the button can be clicked
        }
        bool linkShown;

        Button MakeButton(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
        {
            var img = Img(parent, label + " Button", c, anchor, anchor, pos, size);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            var cb = b.colors; cb.highlightedColor = new Color(1f, 0.9f, 0.7f); cb.pressedColor = new Color(0.8f, 0.65f, 0.35f); b.colors = cb;
            var t = Txt(img.transform, "Label", 30, new Color(0.08f, 0.1f, 0.12f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            t.text = label; t.fontStyle = FontStyle.Bold; t.GetComponent<Shadow>().enabled = false;
            return b;
        }

        // ---------------- pause / controls ----------------
        void Update()
        {
            var kb = Keyboard.current; var ms = Mouse.current;
            if (kb != null && kb.kKey.wasPressedThisFrame) { Callouts = !Callouts; if (!Callouts) featurePanel.SetActive(false); }
            if (featurePanel && featurePanel.activeSelf && Time.unscaledTime > featureUntil) featurePanel.SetActive(false);
            if (linkShown && kb != null && kb.qKey.wasPressedThisFrame)   // end of chapter: Q quits
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            if (!playing) return;
            bool toggle = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame);
            if (toggle) SetPaused(!paused);
            else if (paused && kb != null && kb.qKey.wasPressedThisFrame)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            else if (paused && ms != null && ms.leftButton.wasPressedThisFrame) SetPaused(false);
            // Clicking back into the game window re-captures the mouse.
            if (!paused && !linkShown && Cursor.lockState != CursorLockMode.Locked && ms != null && ms.leftButton.wasPressedThisFrame) LockCursor(true);
        }

        float savedScale = 1f;
        void SetPaused(bool p)
        {
            if (p == paused) return;
            paused = p; controlsPanel.SetActive(p);
            if (p) { savedScale = Time.timeScale; Time.timeScale = 0f; AudioListener.pause = true; LockCursor(false); }
            else { Time.timeScale = savedScale; AudioListener.pause = false; LockCursor(true); }
        }

        static void LockCursor(bool on)
        {
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        // ---------------- helpers ----------------
        static void Place(RectTransform r, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        { r.anchorMin = aMin; r.anchorMax = aMax; r.anchoredPosition = pos; r.sizeDelta = size; }

        Image Img(Transform parent, string name, Color c, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
            Place((RectTransform)go.transform, aMin, aMax, pos, size);
            return img;
        }

        Text Txt(Transform parent, string name, int size, Color c, TextAnchor anchor, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = c; t.alignment = anchor; t.supportRichText = true; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            var sh = go.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.7f); sh.effectDistance = new Vector2(2, -2);
            Place((RectTransform)go.transform, aMin, aMax, pos, sizeDelta);
            return t;
        }
    }
}
