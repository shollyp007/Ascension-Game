using UnityEngine;
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
using Google.XR.Cardboard;
#endif

namespace Ascension
{
    // Cardboard housekeeping: keeps the screen on, scans the viewer QR code once,
    // handles the gear / close buttons and recentres on a long trigger hold.
    public class CardboardStartup : MonoBehaviour
    {
        void Start()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.brightness = 1.0f;
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
            if (!Api.HasDeviceParams()) Api.ScanDeviceParams();
#endif
        }

        void Update()
        {
#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
            if (Api.IsGearButtonPressed) Api.ScanDeviceParams();
            if (Api.IsCloseButtonPressed) Application.Quit();
            if (Api.IsTriggerHeldPressed) Api.Recenter();
            if (Api.HasNewDeviceParams()) Api.ReloadDeviceParams();
            Api.UpdateScreenParams();
#endif
        }
    }
}
