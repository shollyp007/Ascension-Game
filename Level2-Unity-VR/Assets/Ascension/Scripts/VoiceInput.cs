using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ascension
{
    // Lets John speak to Mara. On Android it uses the phone's built-in speech recognition
    // (no extra service or cost). In the Unity editor, number keys stand in for speech:
    //   1 = "I'm afraid"   2 = "I trust Him"   3 = "Lord, save me"   4 = "Yes"
    public class VoiceInput : MonoBehaviour
    {
        public bool Available { get; private set; } = true;
        readonly Queue<string> heard = new Queue<string>();
        readonly object gate = new object();
        bool wantListen, restart, permissionAsked; float restartAt;

        AndroidJavaObject activity, recognizer, intent; Listener listener;
        static bool OnAndroid => Application.platform == RuntimePlatform.Android;

        void Start()
        {
            // Ask for the microphone at launch, before the phone goes into the viewer.
            if (OnAndroid && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                permissionAsked = true;
            }
        }

        public void Begin() { wantListen = true; restart = true; restartAt = 0f; }
        public void End()
        {
            wantListen = false;
            if (OnAndroid && recognizer != null)
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() => { try { recognizer.Call("cancel"); } catch (Exception) { } }));
        }

        public bool TryGet(out string phrase)
        {
            lock (gate) { if (heard.Count > 0) { phrase = heard.Dequeue(); return true; } }
            phrase = null; return false;
        }

        public void Push(string s) { if (!string.IsNullOrEmpty(s)) lock (gate) heard.Enqueue(s.ToLowerInvariant()); }

        void Update()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && wantListen)
            {
                if (kb.digit1Key.wasPressedThisFrame) Push("i'm afraid");
                if (kb.digit2Key.wasPressedThisFrame) Push("i trust him");
                if (kb.digit3Key.wasPressedThisFrame) Push("lord save me");
                if (kb.digit4Key.wasPressedThisFrame) Push("yes");
            }
#endif
            if (!OnAndroid || !wantListen || !restart || !Available) return;
            if (Time.unscaledTime < restartAt) return;
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
            {
                if (!permissionAsked) { UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone); permissionAsked = true; }
                restartAt = Time.unscaledTime + 2f; return;
            }
            restart = false;
            StartNative();
        }

        void StartNative()
        {
            try
            {
                if (activity == null)
                    using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        activity = up.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        if (recognizer == null)
                        {
                            using (var sr = new AndroidJavaClass("android.speech.SpeechRecognizer"))
                            {
                                if (!sr.CallStatic<bool>("isRecognitionAvailable", activity)) { Available = false; return; }
                                recognizer = sr.CallStatic<AndroidJavaObject>("createSpeechRecognizer", activity);
                            }
                            listener = new Listener(this);
                            recognizer.Call("setRecognitionListener", listener);
                            intent = new AndroidJavaObject("android.content.Intent", "android.speech.action.RECOGNIZE_SPEECH");
                            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.LANGUAGE_MODEL", "free_form").Dispose();
                            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.PARTIAL_RESULTS", true).Dispose();
                            intent.Call<AndroidJavaObject>("putExtra", "android.speech.extra.MAX_RESULTS", 3).Dispose();
                            intent.Call<AndroidJavaObject>("putExtra", "calling_package", Application.identifier).Dispose();
                        }
                        recognizer.Call("startListening", intent);
                    }
                    catch (Exception e) { Debug.LogWarning("[Ascension] Voice start failed: " + e.Message); Retry(3f); }
                }));
            }
            catch (Exception e) { Debug.LogWarning("[Ascension] Voice unavailable: " + e.Message); Available = false; }
        }

        void Retry(float delay) { restartAt = Time.unscaledTime + delay; restart = true; }

        // Receives results from Android. Handled by name so odd argument types can never break it.
        class Listener : AndroidJavaProxy
        {
            readonly VoiceInput owner; float nextDelay = 0.3f;
            public Listener(VoiceInput o) : base("android.speech.RecognitionListener") { owner = o; }

            public override AndroidJavaObject Invoke(string methodName, AndroidJavaObject[] javaArgs)
            {
                switch (methodName)
                {
                    case "onResults":
                    case "onPartialResults":
                        try
                        {
                            if (javaArgs != null && javaArgs.Length > 0 && javaArgs[0] != null)
                                using (var list = javaArgs[0].Call<AndroidJavaObject>("getStringArrayList", "results_recognition"))
                                    if (list != null)
                                    {
                                        int n = list.Call<int>("size");
                                        for (int i = 0; i < n; i++)
                                            using (var item = list.Call<AndroidJavaObject>("get", i))
                                                if (item != null) owner.Push(item.Call<string>("toString"));
                                    }
                        }
                        catch (Exception e) { Debug.LogWarning("[Ascension] Voice result error: " + e.Message); }
                        if (methodName == "onResults") { nextDelay = 0.3f; owner.restartFromListener(nextDelay); }
                        return null;
                    case "onError":
                        nextDelay = Mathf.Min(nextDelay * 1.5f, 3f);   // back off if errors repeat
                        owner.restartFromListener(nextDelay);
                        return null;
                    case "onReadyForSpeech": case "onBeginningOfSpeech": case "onRmsChanged":
                    case "onBufferReceived": case "onEndOfSpeech": case "onEvent":
                    case "onSegmentResults": case "onEndOfSegmentedSession": case "onLanguageDetection":
                        return null;
                }
                return base.Invoke(methodName, javaArgs);
            }
        }

        // Called from Android's thread: only set flags here.
        float pendingDelay = -1f;
        void restartFromListener(float delay) { lock (gate) pendingDelay = delay; }
        void LateUpdate()
        {
            float d; lock (gate) { d = pendingDelay; pendingDelay = -1f; }
            if (d >= 0f) Retry(d);
        }

        void OnDestroy()
        {
            if (OnAndroid && recognizer != null && activity != null)
            {
                var r = recognizer; recognizer = null;
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() => { try { r.Call("destroy"); } catch (Exception) { } }));
            }
        }
    }
}
