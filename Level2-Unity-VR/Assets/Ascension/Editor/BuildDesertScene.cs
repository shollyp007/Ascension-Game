using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Ascension.EditorTools
{
    // Builds the Level 2 Act I desert test scene from code, so it can be rebuilt any time
    // from the menu: Ascension > Build Desert Test Scene.
    [InitializeOnLoad]
    public static class BuildDesertScene
    {
        const string ScenePath = "Assets/Ascension/Scenes/L2_TestOfFaith.unity";
        const string MatDir = "Assets/Ascension/Materials";
        const string Marker = "Library/Ascension_L2Built_v3.txt";

        static BuildDesertScene()
        {
            // Build automatically the first time these scripts compile.
            if (!File.Exists(Marker))
                EditorApplication.delayCall += () =>
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                    File.WriteAllText(Marker, System.DateTime.Now.ToString("o"));
                    Build();
                };
        }

        [MenuItem("Ascension/Build Level 2 Scene")]
        public static void Build()
        {
            PlayerSettings.productName = "Ascension Test of Faith";
            PlayerSettings.companyName = "OlusolaAdeaga";
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------- Materials ----------
            var sand = Lit("Sand", new Color(0.86f, 0.70f, 0.49f), 0.15f);
            var dune = Lit("Dune", new Color(0.80f, 0.60f, 0.40f), 0.1f);
            var cloak = Lit("MaraCloak", new Color(0.18f, 0.36f, 0.34f), 0.25f);
            var skin = Lit("MaraSkin", new Color(0.55f, 0.35f, 0.23f), 0.35f);
            var plankMat = Lit("PlankGlow", new Color(0.62f, 0.44f, 0.24f), 0.3f, new Color(1.0f, 0.75f, 0.35f) * 0.55f);
            var reticleMat = Unlit("Reticle", new Color(1f, 0.95f, 0.85f));

            // ---------- Sky, light, fog ----------
            var sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetFloat("_SunSize", 0.06f);
            sky.SetFloat("_AtmosphereThickness", 1.05f);
            sky.SetColor("_SkyTint", new Color(0.55f, 0.5f, 0.52f));
            sky.SetColor("_GroundColor", new Color(0.55f, 0.42f, 0.32f));
            sky.SetFloat("_Exposure", 1.15f);
            Save(sky, "DuskSky");
            RenderSettings.skybox = sky;

            var sunGo = new GameObject("Sun (dusk)");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.72f, 0.48f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(6f, 155f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.55f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.70f, 0.52f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.27f, 0.20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.86f, 0.64f, 0.48f);

            // ---------- Ground and dunes ----------
            var env = new GameObject("Desert");
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Desert Floor";
            ground.transform.SetParent(env.transform);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.GetComponent<Renderer>().sharedMaterial = sand;

            var rnd = new System.Random(7);
            for (int i = 0; i < 14; i++)
            {
                float ang = (float)(rnd.NextDouble() * Mathf.PI * 2);
                float dist = 45f + (float)rnd.NextDouble() * 70f;
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                d.name = "Dune " + (i + 1);
                d.transform.SetParent(env.transform);
                d.transform.position = new Vector3(Mathf.Cos(ang) * dist, -2.5f, Mathf.Sin(ang) * dist);
                d.transform.localScale = new Vector3(30f + (float)rnd.NextDouble() * 30f, 7f + (float)rnd.NextDouble() * 6f, 16f + (float)rnd.NextDouble() * 14f);
                d.transform.rotation = Quaternion.Euler(0f, (float)rnd.NextDouble() * 180f, 0f);
                d.GetComponent<Renderer>().sharedMaterial = dune;
                Object.DestroyImmediate(d.GetComponent<Collider>());
            }

            // ---------- Player rig (Cardboard) ----------
            var rig = new GameObject("Player Rig (John)");
            var head = new GameObject("Head Pivot");
            head.transform.SetParent(rig.transform);
            head.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(head.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            camGo.AddComponent<AudioListener>();
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.positionInput = new InputActionProperty(new InputAction("HeadPosition", binding: "<XRHMD>/centerEyePosition"));
            tpd.rotationInput = new InputActionProperty(new InputAction("HeadRotation", binding: "<XRHMD>/centerEyeRotation"));

            var reticle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            reticle.name = "Gaze Reticle";
            Object.DestroyImmediate(reticle.GetComponent<Collider>());
            reticle.GetComponent<Renderer>().sharedMaterial = reticleMat;
            reticle.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var gaze = camGo.AddComponent<Ascension.GazeController>();
            gaze.reticle = reticle.transform;

            var subtitle = MakeText("Subtitle", camGo.transform, new Vector3(0f, -0.38f, 2.2f), 0.012f, new Color(0.95f, 0.92f, 0.86f));
            var prompt = MakeText("Prompt", camGo.transform, new Vector3(0f, -0.62f, 2.2f), 0.009f, new Color(0.89f, 0.75f, 0.45f));

            // ---------- Mara ----------
            var mara = new GameObject("Mara");
            mara.transform.position = new Vector3(0f, 0f, 3.6f);
            mara.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            AddMaraModel(mara, cloak, skin);
            var maraTarget = mara.AddComponent<Ascension.GazeTarget>();
            maraTarget.id = "mara";

            // ---------- The plank ----------
            var plank = Prim(PrimitiveType.Cube, "Plank", null, new Vector3(0f, 0.04f, 1.7f), new Vector3(0.7f, 0.08f, 2.4f), plankMat);
            var plankTarget = plank.AddComponent<Ascension.GazeTarget>();
            plankTarget.id = "plank";
            var glowGo = new GameObject("Plank Glow");
            glowGo.transform.SetParent(plank.transform, false);
            glowGo.transform.localPosition = new Vector3(0f, 6f, 0f);
            var glow = glowGo.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.78f, 0.4f);
            glow.range = 4f;
            glow.intensity = 0f;

            // ---------- Sea ----------
            var waterMat = Lit("Sea", new Color(0.05f, 0.20f, 0.23f), 0.88f);
            var waterGo = new GameObject("Sea");
            waterGo.AddComponent<MeshFilter>();
            var wr = waterGo.AddComponent<MeshRenderer>();
            wr.sharedMaterial = waterMat;
            wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var water = waterGo.AddComponent<Ascension.WaterSurface>();
            water.player = rig.transform;

            // ---------- The Light (stands for Jesus) ----------
            var lightMat = Lit("TheLight", new Color(1f, 0.92f, 0.75f), 0.5f, new Color(1f, 0.85f, 0.55f) * 4f);
            var beamMat = Lit("LightBeam", new Color(1f, 0.95f, 0.85f), 0.2f, new Color(1f, 0.9f, 0.7f) * 1.2f);
            var theLight = new GameObject("The Light");
            theLight.transform.position = new Vector3(0f, 0f, 44f);
            Prim(PrimitiveType.Cube, "Cross Vertical", theLight.transform, new Vector3(0f, 2.2f, 0f), new Vector3(0.28f, 3.2f, 0.28f), lightMat);
            Prim(PrimitiveType.Cube, "Cross Beam", theLight.transform, new Vector3(0f, 3.0f, 0f), new Vector3(1.7f, 0.28f, 0.28f), lightMat);
            var beam = Prim(PrimitiveType.Cylinder, "Beam", theLight.transform, new Vector3(0f, 40f, 0f), new Vector3(0.5f, 37f, 0.5f), beamMat);
            beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var col in theLight.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            var lp = new GameObject("Glow").AddComponent<Light>();
            lp.transform.SetParent(theLight.transform, false);
            lp.transform.localPosition = new Vector3(0f, 3f, -1.5f);
            lp.type = LightType.Point; lp.range = 30f; lp.intensity = 3f; lp.color = new Color(1f, 0.85f, 0.6f);

            // ---------- Storm: lightning, rain ----------
            var flashGo = new GameObject("Lightning Flash");
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Directional; flash.color = new Color(0.85f, 0.9f, 1f); flash.intensity = 0f;
            var boltMat = Lit("Bolt", Color.white, 0f, new Color(0.9f, 0.95f, 1f) * 6f);
            var bolt = Prim(PrimitiveType.Cube, "Lightning Bolt", null, Vector3.zero, new Vector3(0.35f, 28f, 0.35f), boltMat);
            Object.DestroyImmediate(bolt.GetComponent<Collider>());

            var rainGo = new GameObject("Rain");
            rainGo.transform.SetParent(rig.transform, false);
            rainGo.transform.localPosition = new Vector3(0f, 9f, 5f);
            rainGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = rainGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 1.0f; main.startSpeed = 22f; main.startSize = 0.025f; main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.8f, 0.85f, 0.9f, 0.45f);
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(30f, 30f, 1f);
            var emis = ps.emission; emis.rateOverTime = 0f;
            var pr = rainGo.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch; pr.lengthScale = 4f; pr.velocityScale = 0.02f;
            pr.sharedMaterial = Save(new Material(Shader.Find("Sprites/Default")), "RainDrop");

            // ---------- Post processing (fear vignette) ----------
            string profPath = MatDir + "/Level2Volume.asset";
            AssetDatabase.DeleteAsset(profPath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profPath);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.2f); vig.smoothness.Override(0.55f); vig.color.Override(Color.black);
            AssetDatabase.AddObjectToAsset(vig, profile);
            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true; vol.sharedProfile = profile;

            // ---------- Systems ----------
            var systems = new GameObject("Systems");
            systems.AddComponent<Ascension.CardboardStartup>();
            AudioSource Src(string n) { var a = new GameObject(n).AddComponent<AudioSource>(); a.transform.SetParent(systems.transform); a.playOnAwake = false; a.spatialBlend = 0f; return a; }
            var stormCtl = systems.AddComponent<Ascension.StormController>();
            stormCtl.sun = sun; stormCtl.flash = flash; stormCtl.rain = ps; stormCtl.player = rig.transform; stormCtl.bolt = bolt;
            stormCtl.rainSrc = Src("Rain Audio"); stormCtl.windSrc = Src("Wind Audio"); stormCtl.thunderSrc = Src("Thunder Audio");

            var seq = systems.AddComponent<Ascension.Level2Sequence>();
            seq.gaze = gaze;
            seq.rig = rig.transform;
            seq.mara = mara.transform;
            seq.plank = plank.transform;
            seq.plankGlow = glow;
            seq.desert = env.transform;
            seq.desertFloor = ground.GetComponent<Renderer>();
            seq.water = water;
            seq.storm = stormCtl;
            seq.theLight = theLight.transform;
            seq.volume = vol;
            seq.subtitle = subtitle;
            seq.prompt = prompt;
            seq.heartSrc = Src("Heartbeat Audio");
            seq.sfxSrc = Src("SFX Audio");

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Ascension] Level 2 scene built: " + ScenePath);
        }

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 localPos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            if (parent) g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }

        static TextMesh MakeText(string name, Transform parent, Vector3 localPos, float size, Color c)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            var tm = g.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            tm.text = "";
            g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            return tm;
        }

        // MetaHuman Mara (robe, headscarf and HumanoidIdle come from Ascension -> Build Character Robes),
        // with an invisible capsule for gaze. Falls back to the old shapes if the prefab is missing.
        public static void AddMaraModel(GameObject mara, Material cloak, Material skin)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ascension/Characters/Mara/MH_Mara.prefab");
            if (prefab)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, mara.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                var col = mara.GetComponent<CapsuleCollider>() ? mara.GetComponent<CapsuleCollider>() : mara.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.85f, 0f); col.height = 1.7f; col.radius = 0.3f;
                return;
            }
            Prim(PrimitiveType.Capsule, "Body (cloak)", mara.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.52f, 0.85f, 0.42f), cloak);
            Prim(PrimitiveType.Sphere, "Head", mara.transform, new Vector3(0f, 1.62f, 0.05f), Vector3.one * 0.23f, skin);
            var hood = Prim(PrimitiveType.Sphere, "Hood", mara.transform, new Vector3(0f, 1.68f, -0.09f), new Vector3(0.29f, 0.31f, 0.27f), cloak);
            Object.DestroyImmediate(hood.GetComponent<Collider>());
        }

        static Material Lit(string name, Color baseColor, float smooth, Color? emission = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return Save(m, name);
        }

        static Material Unlit(string name, Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", c);
            return Save(m, name);
        }

        static Material Save(Material m, string name)
        {
            string p = MatDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (existing) { EditorUtility.CopySerialized(m, existing); return existing; }
            AssetDatabase.CreateAsset(m, p);
            return m;
        }
    }
}
