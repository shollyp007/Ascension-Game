using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Ascension > Set Up Meshy John : imports the rigged Meshy John (made by Olusola in Meshy AI, Dec 2026;
    // a "MouthOpen" shape key for lip-sync was added in Blender, textures reduced to 2K) and makes
    // Resources/Characters/John.prefab. PlayerBody uses it for John's first-person body when it exists.
    [InitializeOnLoad]
    public static class CharacterSetup
    {
        const string Dir = "Assets/Ascension/Characters/John";
        const string Out = "Assets/Ascension/Resources/Characters";

        static CharacterSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(Out + "/John.prefab") && File.Exists(Dir + "/John.fbx")) BuildJohn();
            };
        }

        [MenuItem("Ascension/Set Up Meshy John")]
        public static void BuildJohn()
        {
            string fbx = Dir + "/John.fbx";
            var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (!mi) { Debug.LogWarning("[Ascension] Missing " + fbx); return; }
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importBlendShapes = true;
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.importAnimation = true;
            mi.clipAnimations = new ModelImporterClipAnimation[0];
            mi.SaveAndReimport();
            var takes = mi.importedTakeInfos;
            if (takes != null && takes.Length > 0)
            {
                var tk = takes[0];
                mi.clipAnimations = new[] { new ModelImporterClipAnimation {
                    name = "Walk", takeName = tk.name, firstFrame = tk.startTime * tk.sampleRate, lastFrame = tk.stopTime * tk.sampleRate,
                    loopTime = true, wrapMode = WrapMode.Loop } };
                mi.SaveAndReimport();
                Debug.Log($"[Ascension] John: take '{tk.name}' {tk.startTime:0.###}-{tk.stopTime:0.###}s @ {tk.sampleRate}fps -> Walk");
            }
            foreach (var (t, n) in new[] { ("BaseColor", false), ("Normal", true) })
            {
                var ti = AssetImporter.GetAtPath(Dir + "/T_John_" + t + ".png") as TextureImporter;
                if (!ti) continue;
                ti.textureType = n ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.maxTextureSize = 2048; ti.mipmapEnabled = true; ti.SaveAndReimport();
            }
            string matPath = Dir + "/M_John.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_John_BaseColor.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "/T_John_Normal.png"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.3f); mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            go.name = "John";
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterial = mat; r.updateWhenOffscreen = true;
                r.quality = SkinQuality.Bone4;
            }
            var anim = go.GetComponent<Animation>(); if (!anim) anim = go.AddComponent<Animation>();
            anim.playAutomatically = false;
            Directory.CreateDirectory(Out);
            PrefabUtility.SaveAsPrefabAsset(go, Out + "/John.prefab");
            Object.DestroyImmediate(go);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ascension] John prefab built (Resources/Characters/John).");
        }
    }
}
