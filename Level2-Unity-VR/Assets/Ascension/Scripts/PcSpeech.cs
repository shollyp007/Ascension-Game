using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace Ascension
{
    // Speech on a Windows computer: Windows' own speech recognizer listens for the phrases John can say
    // to Mara ("Lord, save me!", "I'm afraid", "I trust Him", "Yes") and hands them to VoiceInput,
    // the same way the phone's recognizer does on Android.
    public class PcSpeech : MonoBehaviour
    {
        public bool Running { get; private set; }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        KeywordRecognizer rec;
        static readonly string[] Phrases =
        {
            "lord save me", "save me", "help me", "jesus", "lord help me",
            "i'm afraid", "i am afraid", "i'm scared", "i can't",
            "i trust him", "i trust you", "i believe",
            "yes", "amen", "ready", "who is the light",
        };

        void Start()
        {
            var voice = GetComponent<VoiceInput>();
            if (!voice || !PhraseRecognitionSystem.isSupported) return;
            try
            {
                rec = new KeywordRecognizer(Phrases, ConfidenceLevel.Low);
                rec.OnPhraseRecognized += a => voice.Push(a.text);
                rec.Start();
                Running = true;
            }
            catch (System.Exception e) { Debug.LogWarning("[Ascension] Windows speech unavailable: " + e.Message); }
        }

        void OnDestroy()
        {
            if (rec != null) { if (rec.IsRunning) rec.Stop(); rec.Dispose(); }
        }
#endif
    }
}
