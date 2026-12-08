using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Ascension > Capture Character Portraits: renders head-and-shoulders portraits of the MetaHuman
    // John and Mara (from their prefabs) to Builds/Portraits, for slides and documents.
    public static class CapturePortraits
    {
        [MenuItem("Ascension/Capture Character Portraits")]
        public static void Capture()
        {
            Directory.CreateDirectory("Builds/Portraits");
            Shoot("Assets/Ascension/Characters/John/MH_John.prefab", "Builds/Portraits/John.png", new Color(0.05f, 0.11f, 0.13f));
            Shoot("Assets/Ascension/Characters/Mara/MH_Mara.prefab", "Builds/Portraits/Mara.png", new Color(0.05f, 0.11f, 0.13f));
            Debug.Log("[Ascension] Portraits saved to Builds/Portraits");
            EditorUtility.RevealInFinder("Builds/Portraits/John.png");
        }

        static Transform Find(Transform t, string n)
        {
            if (t.name.ToLower() == n) return t;
            foreach (Transform c in t) { var r = Find(c, n); if (r) return r; }
            return null;
        }

        static void Shoot(string prefabPath, string outPath, Color bg)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!prefab) { Debug.LogWarning("[Ascension] Missing " + prefabPath); return; }
            var root = new GameObject("PortraitRig");
            root.transform.position = new Vector3(500f, 0f, 500f);
            var ch = (GameObject)Object.Instantiate(prefab, root.transform);
            ch.transform.localPosition = Vector3.zero; ch.transform.localRotation = Quaternion.identity;
            foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

            // Head position: the "head" bone if there is one, else the top of the bounds.
            Bounds b = new Bounds(ch.transform.position, Vector3.zero);
            foreach (var r in ch.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            var headBone = Find(ch.transform, "head");
            Vector3 head = headBone ? headBone.position + Vector3.up * 0.05f : new Vector3(b.center.x, b.max.y - 0.14f, b.center.z);
            Vector3 fwd = ch.transform.forward;
            // Face the camera at the character's front (MetaHumans face +Z; check both and pick the side with the face bone in front).
            var camGo = new GameObject("PortraitCam"); camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = bg; cam.fieldOfView = 24f; cam.nearClipPlane = 0.05f;
            Vector3 camPos = head + fwd * 1.55f + Vector3.up * 0.02f - Vector3.up * 0.12f;
            cam.transform.position = camPos;
            cam.transform.LookAt(head - Vector3.up * 0.14f);

            // Soft key, fill and warm rim light.
            Light L(string n, Vector3 dirFrom, Color c, float i)
            {
                var g = new GameObject(n); g.transform.SetParent(root.transform, false);
                var l = g.AddComponent<Light>(); l.type = LightType.Directional; l.color = c; l.intensity = i;
                g.transform.rotation = Quaternion.LookRotation(-dirFrom.normalized); return l;
            }
            L("Key", fwd + Vector3.right * 0.8f + Vector3.up * 0.6f, new Color(1f, 0.93f, 0.85f), 1.3f);
            L("Fill", fwd - Vector3.right * 0.9f + Vector3.up * 0.1f, new Color(0.6f, 0.75f, 0.8f), 0.45f);
            L("Rim", -fwd + Vector3.up * 0.7f - Vector3.right * 0.4f, new Color(1f, 0.78f, 0.45f), 1.4f);

            var rt = new RenderTexture(1024, 1024, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
            Object.DestroyImmediate(root);
        }
    }
}
