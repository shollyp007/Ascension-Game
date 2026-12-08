using System.IO;
using UnityEditor.Android;

namespace Ascension.EditorTools
{
    // Adds what Android needs for speech recognition (microphone permission + permission to find
    // the phone's speech service) to the app manifest on every Android build.
    public class AndroidVoiceManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifest = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            if (!File.Exists(manifest)) return;
            string xml = File.ReadAllText(manifest);
            int at = xml.IndexOf("<application");
            if (at < 0) return;
            string add = "";
            if (!xml.Contains("android.permission.RECORD_AUDIO"))
                add += "  <uses-permission android:name=\"android.permission.RECORD_AUDIO\" />\n";
            if (!xml.Contains("android.speech.RecognitionService"))
                add += "  <queries>\n    <intent>\n      <action android:name=\"android.speech.RecognitionService\" />\n    </intent>\n  </queries>\n";
            if (add.Length == 0) return;
            File.WriteAllText(manifest, xml.Insert(at, add));
        }
    }
}
