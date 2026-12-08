using System.IO;
using UnityEditor;
using UnityEngine;

namespace Ascension.EditorTools
{
    // Ascension > Build Creature Prefabs : sets up the optimised Meshy creatures (Dragon, Pterosaur)
    // for phone VR and makes prefabs in Resources/Creatures, plus the fire material.
    // The original Meshy downloads are kept outside Assets in SourceArt/Creatures (too heavy for a phone).
    [InitializeOnLoad]
    public static class CreatureSetup
    {
        const string Root = "Assets/Ascension/Creatures";
        const string Out = "Assets/Ascension/Resources/Creatures";

        static CreatureSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!File.Exists(Out + "/Dragon.prefab") && File.Exists(Root + "/Dragon/Dragon.fbx")) Build();
            };
        }

        [MenuItem("Ascension/Build Creature Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Out);
            var fireMat = FireMaterial();
            Make("Dragon", 8f, 0.75f, "SFX/dragon_roar", fireMat, 30);
            Make("Pterosaur", 6.5f, 1.0f, "SFX/pterosaur_screech", fireMat, 31);
            AssetDatabase.SaveAssets();
            Debug.Log("[Ascension] Creature prefabs built.");
        }

        static void Tex(string path, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.maxTextureSize = 1024; ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }

        static void Make(string name, float wingspan, float flapSpeed, string roar, Material fireMat, int flyEnd)
        {
            string dir = Root + "/" + name, fbx = dir + "/" + name + ".fbx";
            var mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (!mi) { Debug.LogWarning("[Ascension] Missing " + fbx); return; }
            mi.isReadable = true;                       // the code reads the mesh to size and centre the creature
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            // Rigged by Codex (Dec 2026); the Blender export (see SourceArt/Creatures) lays out one take:
            // frames 1..flyEnd = seamless wingbeat loop, 40..41 = jaw-open pose (layered on the jaw bone).
            mi.animationType = ModelImporterAnimationType.Legacy;
            mi.importAnimation = true;
            mi.clipAnimations = new ModelImporterClipAnimation[0];
            mi.SaveAndReimport();
            var takes = mi.importedTakeInfos;
            if (takes != null && takes.Length > 0)
            {
                var tk = takes[0];
                float fps = tk.sampleRate > 0f ? tk.sampleRate : 24f, s0 = tk.startTime * fps;
                ModelImporterClipAnimation C(string n, int a, int b, bool loop) => new ModelImporterClipAnimation
                { name = n, takeName = tk.name, firstFrame = s0 + a - 1, lastFrame = s0 + b - 1, loopTime = loop, wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever };
                mi.clipAnimations = new[] { C("Fly", 1, flyEnd, true), C("JawOpen", 40, 41, false) };
                mi.SaveAndReimport();
                Debug.Log($"[Ascension] {name}: take '{tk.name}' {tk.startTime:0.###}-{tk.stopTime:0.###}s @ {fps}fps -> Fly 1-{flyEnd}, JawOpen 40-41");
            }
            else Debug.LogWarning("[Ascension] " + name + ": no animation take found in " + fbx);
            Tex(dir + "/T_" + name + "_BaseColor.png", false);
            Tex(dir + "/T_" + name + "_Normal.png", true);

            string matPath = dir + "/M_" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/T_" + name + "_BaseColor.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/T_" + name + "_Normal.png"));
            mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness", 0.35f); mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Cull", 0f);                  // wing membranes are thin: draw both sides
            // Faint self-glow from its own texture so it never disappears into the night sky.
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "/T_" + name + "_BaseColor.png"));
            mat.SetColor("_EmissionColor", new Color(0.55f, 0.45f, 0.42f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(mat);

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject(name);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.transform.SetParent(root.transform, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            var an = inst.GetComponent<Animation>();
            if (an) { an.playAutomatically = false; var fly = AssetDatabase.LoadAllAssetsAtPath(fbx); foreach (var o in fly) if (o is AnimationClip c && !c.name.StartsWith("__preview")) an.AddClip(c, c.name); }
            var fc = root.AddComponent<Ascension.FlyingCreature>();
            fc.wingspan = wingspan; fc.flapSpeed = flapSpeed; fc.fireMaterial = fireMat; fc.roarClip = roar;
            PrefabUtility.SaveAsPrefabAsset(root, Out + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        // Soft round flame sprite + additive material for the fire breath.
        static Material FireMaterial()
        {
            string texPath = Root + "/T_FireSoft.png", matPath = Root + "/M_FireBreath.mat";
            if (!File.Exists(texPath))
            {
                int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    a *= 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                t.Apply();
                File.WriteAllBytes(texPath, t.EncodeToPNG());
                AssetDatabase.ImportAsset(texPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(texPath); ti.alphaIsTransparency = true; ti.SaveAndReimport();
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat)
            {
                mat = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            mat.SetColor("_TintColor", new Color(0.6f, 0.45f, 0.35f, 0.5f));
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
