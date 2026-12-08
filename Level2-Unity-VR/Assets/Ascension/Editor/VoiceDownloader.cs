using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using UnityEditor;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Ascension > Download Level 2 Voices : fetches the Level 2 voice clips generated on Higgsfield
    // (Mara = "Celine", John = "Desmond", ElevenLabs engine, same voices as Level 1) into Resources/Voices.
    [InitializeOnLoad]
    public static class VoiceDownloader
    {
        const string Dir = "Assets/Ascension/Resources";
        static readonly Dictionary<string, string> Clips = new Dictionary<string, string>
        {
            { "Voices/mara_l2_01", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_dac9ba00-0c52-4699-a997-4713133df23b.mp3" },
            { "Voices/mara_l2_02", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050351_0c11157d-9323-43c0-a083-f9733936c4c9.mp3" },
            { "Voices/mara_l2_03", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_9b55cf57-8099-4aad-8cab-383b51cec9f0.mp3" },
            { "Voices/mara_l2_04", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050420_ba3f520e-9d3c-4287-a34b-065ec5fd5321.mp3" },
            { "Voices/mara_l2_05", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_231a9839-59a5-476d-aa9a-c63ee6dec0fd.mp3" },
            { "Voices/mara_l2_06", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_cc0ec6fa-451f-4ad6-892b-222f3e750df4.mp3" },
            { "Voices/mara_l2_07", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_109300b6-e645-4abc-b301-b911507d38de.mp3" },
            { "Voices/mara_l2_08", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050351_55164d3f-642b-489f-8f6a-3acca21493ec.mp3" },
            { "Voices/mara_l2_09", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050419_110d99c6-59e4-4acd-8c32-81b536e05461.mp3" },
            { "Voices/mara_l2_10", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050351_c5c30da5-381e-4ead-a42c-dd5a985022a3.mp3" },
            { "Voices/mara_l2_11", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_c34afc6a-ffc6-4184-955f-c1df61b7b00b.mp3" },
            { "Voices/mara_l2_12", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050352_cf3ebb09-6169-478b-b186-93d6ffd51782.mp3" },
            { "Voices/mara_l2_13", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_c133f883-e194-40e1-8cc7-669285204465.mp3" },
            { "Voices/mara_l2_14", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_ade25945-2cb2-48e2-8bfc-56687fb1f8b8.mp3" },
            { "Voices/mara_l2_15", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_35d8abf7-4ecf-497b-a3c6-b463b111b7d0.mp3" },
            { "Voices/mara_l2_16", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_2db4323e-8da5-4d9b-a872-47899f12ec43.mp3" },
            { "Voices/mara_l2_17", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_7309b9dc-1f77-4eba-907e-f9ab0ffefa83.mp3" },
            { "Voices/mara_l2_18", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050419_6cb3fdee-e8cb-4015-aac9-6c3db9280ab8.mp3" },
            { "Voices/mara_l2_19", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_c9b06d95-ce9d-4ea3-8afb-bf0b8f78c9da.mp3" },
            { "Voices/mara_l2_20", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_6392221b-28b1-4b77-93b5-76395621aecb.mp3" },
            { "Voices/mara_l2_21", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_97aac7be-a0b8-4150-a4d6-d4a7ac765425.mp3" },
            { "Voices/mara_l2_22", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_69642777-9b2e-4ef8-a30c-b744c75d2c4c.mp3" },
            { "Voices/mara_l2_23", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_5a399d28-4965-49b3-b59f-f5a1e2245071.mp3" },
            { "Voices/mara_l2_24", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050404_acacf619-7c01-4edd-8c68-1da8442adc1a.mp3" },
            { "Voices/mara_l2_25", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050411_7e509672-3cad-4398-998d-0b5fa633b86d.mp3" },
            { "Voices/mara_l2_26", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050411_3889b3e5-5948-48fc-8fe5-8cb1042a8888.mp3" },
            { "Voices/john_l2_01", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050410_50744975-6ea2-4239-a61c-72ee619ce41e.mp3" },
            { "Voices/john_l2_02", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050410_9c3ee107-4da2-41d9-803a-15ae9b10971e.mp3" },
            { "Voices/john_l2_03", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050411_ec357a46-0fff-4246-99b7-1b35d402f4b6.mp3" },
            { "Voices/john_l2_04", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261117_050410_ed84f7e0-dc7e-4466-910d-eb54263a3e20.mp3" },
            { "Voices/mara_l2_27", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261118_011758_195c9cf6-912d-4463-8dcc-44a056cfb872.mp3" },
            { "Voices/narr_ch2_title", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261123_212933_08ef4f72-9b31-4cf2-8ea5-e640cbb26857.mp3" },
            { "SFX/dragon_roar", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261118_011758_609ea52b-cda8-4e50-876a-3bb7407b314c.mp3" },
            { "SFX/pterosaur_screech", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261118_011758_59b8fc9e-af70-4c08-908c-62ea54a06792.mp3" },
            { "SFX/fire_breath", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261118_011758_29c058d8-ae64-4c0a-9448-d3f48020efb6.mp3" },
            { "SFX/wing_flaps", "https://d8j0ntlcm91z4.cloudfront.net/user_3JZ5zUJ8CvFC3X8dmDUbHBrQTGO/hf_20261118_011758_e97437b9-f17f-45c2-b3c4-c10979b303bc.mp3" },
        };

        static VoiceDownloader()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                foreach (var k in Clips.Keys) if (!File.Exists(Dir + "/" + k + ".mp3")) { Download(); break; }
            };
        }

        [MenuItem("Ascension/Download Level 2 Voices and Sounds")]
        public static void Download()
        {
            int ok = 0, fail = 0;
            using (var http = new HttpClient())
            {
                foreach (var kv in Clips)
                {
                    string path = Dir + "/" + kv.Key + ".mp3";
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    if (File.Exists(path) && new FileInfo(path).Length > 1000) { ok++; continue; }
                    try
                    {
                        var bytes = http.GetByteArrayAsync(kv.Value).GetAwaiter().GetResult();
                        File.WriteAllBytes(path, bytes); ok++;
                    }
                    catch (System.Exception e) { fail++; Debug.LogWarning("[Ascension] Voice download failed: " + kv.Key + " - " + e.Message); }
                }
            }
            File.WriteAllText("Builds/voice_download_log.txt", $"ok={ok} fail={fail} {System.DateTime.Now}");
            AssetDatabase.Refresh();
            Debug.Log($"[Ascension] Level 2 voices: {ok} ready, {fail} failed.");
        }
    }
}
