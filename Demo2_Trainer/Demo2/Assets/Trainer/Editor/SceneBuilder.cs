using System;
using System.Collections.Generic;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace BattingTrainer.EditorTools
{
    /// <summary>
    /// Builds the whole trainer scene from code (field, surfaces and their physics materials,
    /// pitching machine, ball, XR rig with the tracked bat, UI anchors, ambience) so the scene is
    /// reproducible and every physical parameter is visible in one place.
    /// </summary>
    public static class SceneBuilder
    {
        const string GenDir = "Assets/Trainer/Generated";
        const string ScenePath = "Assets/Scenes/BattingTrainer.unity";
        public const float FixedTimestep = 1f / 120f;
        // Clay and track sit this far above the grass slab: more than the summed PhysX contact
        // offsets (2 x 0.01 m), so the ball never touches both surfaces at once.
        const float SurfaceLift = 0.03f;

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        [MenuItem("Batting Trainer/Build Scene")]
        public static void Build()
        {
            Directory.CreateDirectory(GenDir);
            ConfigurePhysics();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateMaterials();

            // ---------------- lighting
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.55f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.3f, 0.2f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.88f);
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 420f;

            // ---------------- systems
            var trainer = new GameObject("Trainer");
            var env = trainer.AddComponent<FieldEnvironment>();
            var input = trainer.AddComponent<TrainerInput>();

            // ---------------- field
            var field = new GameObject("Field").transform;
            BuildField(field, env, out Transform[] ambientPoints);

            // ---------------- ball
            var ballGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ballGo.name = "Baseball";
            ballGo.transform.localScale = Vector3.one * (2f * BaseballSpec.BallRadius);
            ballGo.GetComponent<Renderer>().sharedMaterial = mats["Ball"];
            ballGo.GetComponent<SphereCollider>().sharedMaterial = PhysMat("Ball", 1f, 1f, PhysicsMaterialCombine.Multiply);
            var rb = ballGo.AddComponent<Rigidbody>();
            BallFlight.Configure(rb);
            rb.isKinematic = true;
            var ball = ballGo.AddComponent<BallFlight>();
            ball.Environment = env;
            var trail = ballGo.AddComponent<TrailRenderer>();
            trail.time = 2.5f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.035f), new Keyframe(1, 0.0f));
            trail.sharedMaterial = mats["Trail"];
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.numCapVertices = 2;

            // ---------------- pitching machine
            var machine = BuildMachine(env, ball, out Renderer machineLight);

            // ---------------- XR rig + bat
            BuildRig(out GameObject origin, out Transform head, out Transform left, out Transform right);
            origin.transform.position = new Vector3(-0.85f, 0f, 0.3f);
            origin.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            var batVisual = new GameObject("Bat");
            batVisual.AddComponent<MeshFilter>().sharedMesh = BatMeshAsset();
            var batR = batVisual.AddComponent<MeshRenderer>();
            batR.sharedMaterial = mats["Wood"];
            var batBodyGo = new GameObject("BatBody (kinematic)");
            var batBody = batBodyGo.AddComponent<Rigidbody>();
            batBody.isKinematic = true;
            batBody.useGravity = false;
            batBody.interpolation = RigidbodyInterpolation.None;
            batBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var cap = batBodyGo.AddComponent<CapsuleCollider>();
            cap.direction = 2;
            cap.radius = BaseballSpec.BatBarrelRadius;
            cap.height = BaseballSpec.BatLength;
            cap.center = new Vector3(0f, 0f, BaseballSpec.BatLength * 0.5f);

            var bat = trainer.AddComponent<TrackedBat>();
            bat.LeftGrip = left;
            bat.RightGrip = right;
            bat.BatVisual = batVisual.transform;
            bat.BatBody = batBody;
            bat.Ball = ball;
            bat.Input = input;
            batVisual.transform.SetParent(right, false);
            batVisual.transform.localPosition = bat.KnobOffset;

            // ---------------- feedback visuals
            var zoneGo = new GameObject("StrikeZone");
            var zone = zoneGo.AddComponent<LineRenderer>();
            zone.useWorldSpace = true;
            zone.widthMultiplier = 0.008f;
            zone.sharedMaterial = mats["Line"];
            zone.startColor = zone.endColor = new Color(1f, 1f, 1f, 0.7f);
            zone.shadowCastingMode = ShadowCastingMode.Off;

            var proj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            proj.name = "ProjectedLanding";
            UnityEngine.Object.DestroyImmediate(proj.GetComponent<Collider>());
            proj.transform.localScale = new Vector3(2.2f, 0.01f, 2.2f);
            proj.GetComponent<Renderer>().sharedMaterial = mats["Projected"];
            proj.SetActive(false);

            var wedgeGo = new GameObject("TargetWedge");
            var wedgeMf = wedgeGo.AddComponent<MeshFilter>();
            var wedgeMr = wedgeGo.AddComponent<MeshRenderer>();
            wedgeMr.sharedMaterial = mats["Target"];
            wedgeMr.shadowCastingMode = ShadowCastingMode.Off;

            // ---------------- audio + session
            var audio = trainer.AddComponent<TrainerAudio>();
            audio.Ball = ball; audio.Bat = bat; audio.Machine = machine; audio.Environment = env;
            audio.AmbientPoints = ambientPoints;

            var session = trainer.AddComponent<TrainingSession>();
            session.Machine = machine; session.Ball = ball; session.Bat = bat; session.Environment = env;
            session.Audio = audio; session.Input = input;
            session.XROrigin = origin.transform; session.Head = head;
            session.UnlitMaterial = mats["Marker"]; session.TransparentMaterial = mats["Projected"];
            session.MachineLight = machineLight; session.StrikeZoneLines = zone; session.Trail = trail;
            session.TargetWedge = wedgeMf; session.ProjectedMarker = proj.transform;

            var bot = trainer.AddComponent<DebugSwingBot>();
            bot.Machine = machine; bot.Bat = bat;

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"Batting trainer scene built at {ScenePath}");
        }

        // ================================================================== settings
        static void ConfigurePhysics()
        {
            Time.fixedDeltaTime = FixedTimestep;
            Time.maximumDeltaTime = 0.1f;
            var dyn = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
            dyn.FindProperty("m_BounceThreshold").floatValue = 1.0f;
            dyn.FindProperty("m_DefaultSolverIterations").intValue = 8;
            dyn.FindProperty("m_DefaultSolverVelocityIterations").intValue = 2;
            dyn.FindProperty("m_DefaultMaxAngularSpeed").floatValue = 1000f;
            dyn.ApplyModifiedPropertiesWithoutUndo();
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset")[0]);
            var fts = tm.FindProperty("Fixed Timestep");
            if (fts != null && fts.propertyType == SerializedPropertyType.Float) { fts.floatValue = FixedTimestep; tm.ApplyModifiedPropertiesWithoutUndo(); }
        }

        // ================================================================== materials & textures
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");
        static Shader UnlitShader => Shader.Find("Universal Render Pipeline/Unlit");
        static Shader ParticleUnlit => Shader.Find("Universal Render Pipeline/Particles/Unlit");

        static void CreateMaterials()
        {
            mats.Clear();
            mats["Grass"] = LitMat("Grass", Color.white, Tex("grass", 256, GrassPixel), 0.1f);
            mats["Dirt"] = LitMat("Dirt", Color.white, Tex("dirt", 256, (x, y) => Noisy(new Color(0.62f, 0.43f, 0.28f), x, y, 0.08f)), 0.05f);
            mats["Track"] = LitMat("WarningTrack", Color.white, Tex("track", 256, (x, y) => Noisy(new Color(0.5f, 0.3f, 0.22f), x, y, 0.1f)), 0.05f);
            mats["Chalk"] = UnlitMat("Chalk", new Color(0.95f, 0.95f, 0.92f), false);
            mats["Fence"] = LitMat("Fence", new Color(0.08f, 0.24f, 0.14f), null, 0.3f);
            mats["Pole"] = LitMat("FoulPole", new Color(1f, 0.85f, 0.1f), null, 0.4f);
            mats["Net"] = UnlitMat("Net", Color.white, true, Tex("net", 64, NetPixel, true));
            mats["Wood"] = LitMat("BatWood", Color.white, Tex("wood", 128, WoodPixel), 0.55f);
            mats["Ball"] = LitMat("BallLeather", Color.white, Tex("ball", 256, BallPixel), 0.25f);
            mats["Metal"] = LitMat("MachineMetal", new Color(0.15f, 0.25f, 0.55f), null, 0.6f, 0.6f);
            mats["Rubber"] = LitMat("Rubber", new Color(0.08f, 0.08f, 0.08f), null, 0.2f);
            mats["Glove"] = LitMat("Glove", new Color(0.35f, 0.18f, 0.08f), null, 0.3f);
            mats["Bark"] = LitMat("Bark", new Color(0.3f, 0.2f, 0.12f), null, 0.1f);
            mats["Leaves"] = LitMat("Leaves", new Color(0.16f, 0.36f, 0.14f), null, 0.05f);
            mats["Flag"] = LitMat("Flag", new Color(0.85f, 0.1f, 0.1f), null, 0.2f);
            mats["Marker"] = UnlitMat("Marker", Color.white, false);
            mats["Light"] = UnlitMat("MachineLight", new Color(0.6f, 0.05f, 0.05f), false);
            mats["Projected"] = UnlitMat("ProjectedLanding", new Color(0.2f, 0.85f, 1f, 0.45f), true);
            mats["Target"] = UnlitMat("TargetZone", new Color(0.2f, 1f, 0.3f, 0.28f), true);
            mats["Line"] = ParticleMat("ZoneLine");
            mats["Trail"] = ParticleMat("BallTrail");
            mats["Plate"] = LitMat("Plate", new Color(0.97f, 0.97f, 0.97f), null, 0.3f);
        }

        static Material Save(Material m, string name)
        {
            string path = $"{GenDir}/{name}.mat";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material LitMat(string name, Color c, Texture2D tex, float smooth, float metal = 0f)
        {
            var m = new Material(Lit) { name = name };
            m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            return Save(m, name);
        }

        static Material UnlitMat(string name, Color c, bool transparent, Texture2D tex = null)
        {
            var m = new Material(UnlitShader) { name = name };
            m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            if (transparent) MakeTransparent(m);
            m.enableInstancing = true;
            return Save(m, name);
        }

        static Material ParticleMat(string name)
        {
            var m = new Material(ParticleUnlit) { name = name };
            m.SetColor("_BaseColor", Color.white);
            MakeTransparent(m);
            return Save(m, name);
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static Texture2D Tex(string name, int size, Func<int, int, Color> pixel, bool alpha = false)
        {
            var t = new Texture2D(size, size, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    t.SetPixel(x, y, pixel(x, y));
            t.Apply();
            string path = $"{GenDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.alphaIsTransparency = alpha;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 4;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color Noisy(Color c, int x, int y, float amt)
        {
            float n = Mathf.PerlinNoise(x * 0.11f, y * 0.11f) * 0.6f + Mathf.PerlinNoise(x * 0.5f + 31f, y * 0.5f) * 0.4f;
            float h = (Hash(x, y) - 0.5f) * amt;
            return c * (1f + (n - 0.5f) * amt * 2f + h);
        }

        static float Hash(int x, int y)
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h & 0xFFFF) / 65535f;
        }

        // 256 px = one 10 m tile: two 5 m mowing stripes
        static Color GrassPixel(int x, int y)
        {
            bool stripe = (x / 128) % 2 == 0;
            var c = stripe ? new Color(0.24f, 0.47f, 0.17f) : new Color(0.20f, 0.40f, 0.14f);
            return Noisy(c, x, y, 0.12f);
        }

        static Color NetPixel(int x, int y)
        {
            bool line = x % 16 < 2 || y % 16 < 2;
            return line ? new Color(0.12f, 0.12f, 0.12f, 0.9f) : new Color(0, 0, 0, 0);
        }

        static Color WoodPixel(int x, int y)
        {
            // u = around the bat, v = along it (knob at 0). Handle wrapped in black tape for v < 0.2.
            float v = y / 128f;
            if (v < 0.2f) return Noisy(new Color(0.07f, 0.07f, 0.07f), x, y, 0.15f);
            float grain = Mathf.Sin(x * 0.9f + Mathf.PerlinNoise(x * 0.05f, y * 0.02f) * 6f) * 0.5f + 0.5f;
            var c = Color.Lerp(new Color(0.86f, 0.72f, 0.5f), new Color(0.72f, 0.56f, 0.36f), grain * 0.6f);
            if (v > 0.83f && v < 0.85f) c = new Color(0.1f, 0.1f, 0.1f); // brand stripe
            return c;
        }

        static Color BallPixel(int x, int y)
        {
            // Sphere primitive UVs are lat-long; the figure-eight seam becomes two waves.
            float u = x / 256f, v = y / 256f;
            float seam = 0.5f + 0.23f * Mathf.Sin(u * Mathf.PI * 4f);
            float d = Mathf.Abs(v - seam);
            var leather = new Color(0.96f, 0.95f, 0.9f);
            if (d < 0.012f) return new Color(0.85f, 0.95f, 0.9f) * leather;
            if (d < 0.03f && ((x + (int)(v * 256)) % 6) < 2) return new Color(0.8f, 0.1f, 0.12f);
            return leather;
        }

        // ================================================================== physics materials
        static PhysicsMaterial PhysMat(string name, float bounce, float friction, PhysicsMaterialCombine combine = PhysicsMaterialCombine.Average)
        {
            var m = new PhysicsMaterial(name)
            {
                bounciness = bounce,
                dynamicFriction = friction,
                staticFriction = friction,
                bounceCombine = combine,
                frictionCombine = combine
            };
            string path = $"{GenDir}/PM_{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void AddSurface(GameObject go, SurfaceKind kind, float rollingResistance, PhysicsMaterial pm)
        {
            var s = go.AddComponent<SurfaceProperties>();
            s.Kind = kind;
            s.RollingResistance = rollingResistance;
            foreach (var c in go.GetComponents<Collider>()) c.sharedMaterial = pm;
        }

        // ================================================================== field
        static void BuildField(Transform root, FieldEnvironment env, out Transform[] ambientPoints)
        {
            // Restitution / friction / rolling resistance per surface (see Demo2_Trainer/README.md for sources).
            var pmGrass = PhysMat("Grass", 0.45f, 0.40f);
            var pmDirt = PhysMat("InfieldClay", 0.50f, 0.55f);
            var pmTrack = PhysMat("WarningTrack", 0.45f, 0.60f);
            var pmFence = PhysMat("FencePadding", 0.25f, 0.50f);
            var pmNet = PhysMat("Net", 0.10f, 0.80f);

            // Grass: one big box collider (1 m thick) under a 360 m plane.
            var grass = GameObject.CreatePrimitive(PrimitiveType.Plane);
            grass.name = "Grass";
            grass.transform.SetParent(root, false);
            grass.transform.localScale = new Vector3(36f, 1f, 36f);
            grass.GetComponent<Renderer>().sharedMaterial = mats["Grass"];
            UnityEngine.Object.DestroyImmediate(grass.GetComponent<Collider>());
            var gbox = grass.AddComponent<BoxCollider>();
            gbox.size = new Vector3(10f, 1f, 10f);         // plane-local units: 360 m x 1 m thick slab, top at y = 0
            gbox.center = new Vector3(0f, -0.5f, 0f);
            var gm = mats["Grass"];
            gm.SetTextureScale("_BaseMap", new Vector2(36f, 36f));
            AddSurface(grass, SurfaceKind.Grass, 0.18f, pmGrass);
            var gs = grass.GetComponent<SurfaceProperties>();
            gs.BladeHeight = 0.03f;   // MLB outfield grass is cut to ~1-1.25 in
            gs.BladeDrag = 0.25f;

            Vector2 mound = new Vector2(0f, FieldGeometry.MoundToPlate);
            const float baseline = 27.43f;
            bool InDirt(Vector2 p)
            {
                float spray = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                if ((p - new Vector2(0f, 0.25f)).magnitude < 3.96f) return true;        // home-plate circle (13 ft)
                if ((p - mound).magnitude < 2.74f) return true;                          // pitcher's mound (9 ft)
                if ((p - mound).magnitude > FieldGeometry.InfieldDirtRadius) return false;
                if (Mathf.Abs(spray) > 49f || p.y < -1f) return false;
                float a = (p.x + p.y) / Mathf.Sqrt(2f), b = (p.y - p.x) / Mathf.Sqrt(2f);
                const float inset = 1.83f;                                                // 6 ft base paths
                bool innerGrass = a > inset && b > inset && a < baseline - inset && b < baseline - inset;
                return !innerGrass;
            }
            var dirt = RegionObject("InfieldClay", root, InDirt, new Rect(-35f, -6f, 70f, 55f), 0.35f, SurfaceLift, mats["Dirt"], 4f);
            AddSurface(dirt, SurfaceKind.Dirt, 0.15f, pmDirt);

            bool InTrack(Vector2 p)
            {
                float spray = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                if (Mathf.Abs(spray) > 46.5f) return false;
                float r = p.magnitude, f = FieldGeometry.FenceDistance(spray);
                return r > f - 4.6f && r < f + 0.2f;
            }
            var track = RegionObject("WarningTrack", root, InTrack, new Rect(-95f, 60f, 190f, 65f), 0.6f, SurfaceLift, mats["Track"], 4f);
            AddSurface(track, SurfaceKind.WarningTrack, 0.20f, pmTrack);

            // Chalk: foul lines, batter's boxes, plate, bases.
            var chalk = new GameObject("Chalk").transform;
            chalk.SetParent(root, false);
            foreach (float s in new[] { -45f, 45f })
            {
                float len = FieldGeometry.FenceDistance(s);
                var dir = Quaternion.Euler(0f, s, 0f) * Vector3.forward;
                Strip(chalk, "FoulLine", dir * (len * 0.5f) + Vector3.up * 0.02f, Quaternion.LookRotation(dir), new Vector3(0.08f, 0.004f, len), mats["Chalk"]);
            }
            float bx0 = BaseballSpec.PlateHalfWidth + 0.1524f, bx1 = bx0 + 1.22f, bz0 = 0.2159f - 0.915f, bz1 = 0.2159f + 0.915f;
            foreach (float side in new[] { -1f, 1f })
            {
                Box(chalk, side, bx0, bx1, bz0, bz1);
            }
            var plate = new GameObject("HomePlate");
            plate.transform.SetParent(root, false);
            plate.AddComponent<MeshFilter>().sharedMesh = SaveMesh(PlateMesh(), "HomePlate");
            plate.AddComponent<MeshRenderer>().sharedMaterial = mats["Plate"];
            foreach (var b in new[] { new Vector3(19.4f, 0.04f, 19.4f), new Vector3(0f, 0.04f, 38.8f), new Vector3(-19.4f, 0.04f, 19.4f) })
            {
                var bag = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bag.name = "Base";
                UnityEngine.Object.DestroyImmediate(bag.GetComponent<Collider>());
                bag.transform.SetParent(root, false);
                bag.transform.position = b;
                bag.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                bag.transform.localScale = new Vector3(0.38f, 0.08f, 0.38f);
                bag.GetComponent<Renderer>().sharedMaterial = mats["Plate"];
            }
            var moundGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            moundGo.name = "Mound";
            UnityEngine.Object.DestroyImmediate(moundGo.GetComponent<Collider>());
            moundGo.transform.SetParent(root, false);
            moundGo.transform.position = new Vector3(0f, 0.03f, FieldGeometry.MoundToPlate);
            moundGo.transform.localScale = new Vector3(5.4f, 0.03f, 5.4f);
            moundGo.GetComponent<Renderer>().sharedMaterial = mats["Dirt"];

            // Outfield fence (8 ft padded wall) from foul pole to foul pole.
            var fence = new GameObject("Fence").transform;
            fence.SetParent(root, false);
            for (float a = -45f; a < 45f; a += 3f)
            {
                float a0 = a, a1 = a + 3f;
                Vector3 p0 = Quaternion.Euler(0, a0, 0) * Vector3.forward * FieldGeometry.FenceDistance(a0);
                Vector3 p1 = Quaternion.Euler(0, a1, 0) * Vector3.forward * FieldGeometry.FenceDistance(a1);
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = "FenceSegment";
                seg.transform.SetParent(fence, false);
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 along = p1 - p0;
                Vector3 outward = Vector3.Cross(Vector3.up, along).normalized;
                if (Vector3.Dot(outward, mid) < 0) outward = -outward;
                seg.transform.position = mid + outward * 0.15f + Vector3.up * (FieldGeometry.FenceHeight * 0.5f);
                seg.transform.rotation = Quaternion.LookRotation(outward, Vector3.up);
                seg.transform.localScale = new Vector3(along.magnitude + 0.06f, FieldGeometry.FenceHeight, 0.3f);
                seg.GetComponent<Renderer>().sharedMaterial = mats["Fence"];
                AddSurface(seg, SurfaceKind.Fence, 0f, pmFence);
            }
            foreach (float s in new[] { -45f, 45f })
            {
                var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = "FoulPole";
                UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
                pole.transform.SetParent(root, false);
                pole.transform.position = Quaternion.Euler(0, s, 0) * Vector3.forward * (FieldGeometry.FenceDistance(s) + 0.4f) + Vector3.up * 8f;
                pole.transform.localScale = new Vector3(0.25f, 8f, 0.25f);
                pole.GetComponent<Renderer>().sharedMaterial = mats["Pole"];
            }
            foreach (var (deg, label) in new[] { (-45f, "325"), (-22.5f, "375"), (0f, "400"), (22.5f, "375"), (45f, "325") })
            {
                Vector3 p = Quaternion.Euler(0, deg, 0) * Vector3.forward * (FieldGeometry.FenceDistance(deg) - 0.05f) + Vector3.up * 1.5f;
                var sign = WorldPanel.Create("Distance " + label, fence, p, Vector3.up * 1.5f, new Vector2(3f, 1.4f), 200, "");
                sign.Set(label, "");
                sign.Title.color = Color.white;
                sign.Title.alignment = TextAnchor.MiddleCenter;
                sign.Tint(new Color(0, 0, 0, 0));
                sign.transform.localScale *= 1f;
            }

            // Backstop net behind the plate (catches pitches that are not hit and foul tips).
            var net = GameObject.CreatePrimitive(PrimitiveType.Cube);
            net.name = "BackstopNet";
            net.transform.SetParent(root, false);
            net.transform.position = new Vector3(0f, 3f, -4.0f);
            net.transform.localScale = new Vector3(14f, 6f, 0.15f);
            net.GetComponent<Renderer>().sharedMaterial = mats["Net"];
            mats["Net"].SetTextureScale("_BaseMap", new Vector2(14f / 0.5f, 6f / 0.5f));
            AddSurface(net, SurfaceKind.Net, 0f, pmNet);
            foreach (float x in new[] { -7f, 7f })
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                post.name = "NetPost";
                UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
                post.transform.SetParent(root, false);
                post.transform.position = new Vector3(x, 3.1f, -4.0f);
                post.transform.localScale = new Vector3(0.12f, 3.1f, 0.12f);
                post.GetComponent<Renderer>().sharedMaterial = mats["Rubber"];
            }

            // Wind flags: centre field and on the backstop.
            Flag(root, new Vector3(14f, 0f, 128f), 12f, 2.4f, env);
            Flag(root, new Vector3(-7f, 0f, -4.2f), 6.4f, 1.0f, env);

            // Trees around the park; the clusters double as ambient sound emitters.
            var trees = new GameObject("Trees").transform;
            trees.SetParent(root, false);
            var rng = new System.Random(7);
            for (int i = 0; i < 46; i++)
            {
                float ang = Mathf.Lerp(-120f, 120f, i / 45f) + (float)rng.NextDouble() * 4f;
                float dist = FieldGeometry.FenceDistance(Mathf.Clamp(ang, -45f, 45f)) + 18f + (float)rng.NextDouble() * 25f;
                if (Mathf.Abs(ang) > 45f) dist = 105f + (float)rng.NextDouble() * 20f;
                Tree(trees, Quaternion.Euler(0, ang, 0) * Vector3.forward * dist, 0.8f + (float)rng.NextDouble() * 0.6f);
            }
            var amb = new List<Transform>();
            foreach (var p in new[] { new Vector3(-75f, 2f, 75f), new Vector3(75f, 2f, 75f), new Vector3(0f, 2f, 150f), new Vector3(-100f, 2f, 5f), new Vector3(100f, 2f, 5f), new Vector3(-35f, 2f, -40f), new Vector3(35f, 2f, -40f) })
            {
                var a = new GameObject("Ambience").transform;
                a.SetParent(root, false);
                a.position = p;
                amb.Add(a);
            }
            ambientPoints = amb.ToArray();
        }

        static void Flag(Transform root, Vector3 basePos, float height, float size, FieldEnvironment env)
        {
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "FlagPole";
            UnityEngine.Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(root, false);
            pole.transform.position = basePos + Vector3.up * height * 0.5f;
            pole.transform.localScale = new Vector3(0.1f, height * 0.5f, 0.1f);
            pole.GetComponent<Renderer>().sharedMaterial = mats["Plate"];
            var pivot = new GameObject("FlagPivot");
            pivot.transform.SetParent(root, false);
            pivot.transform.position = basePos + Vector3.up * (height - size * 0.35f);
            var cloth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cloth.name = "Flag";
            UnityEngine.Object.DestroyImmediate(cloth.GetComponent<Collider>());
            cloth.transform.SetParent(pivot.transform, false);
            cloth.transform.localPosition = new Vector3(0f, 0f, size * 0.5f);
            cloth.transform.localScale = new Vector3(0.02f, size * 0.6f, size);
            cloth.GetComponent<Renderer>().sharedMaterial = mats["Flag"];
            var wi = pivot.AddComponent<WindIndicator>();
            wi.Environment = env;
            wi.Height = height;
        }

        static void Tree(Transform parent, Vector3 pos, float scale)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(parent, false);
            t.position = pos;
            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(trunk.GetComponent<Collider>());
            trunk.transform.SetParent(t, false);
            trunk.transform.localPosition = new Vector3(0, 3f * scale, 0);
            trunk.transform.localScale = new Vector3(0.6f, 3f, 0.6f) * scale;
            trunk.GetComponent<Renderer>().sharedMaterial = mats["Bark"];
            for (int i = 0; i < 2; i++)
            {
                var crown = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(crown.GetComponent<Collider>());
                crown.transform.SetParent(t, false);
                crown.transform.localPosition = new Vector3(i * 1.2f - 0.6f, (7f + i * 1.5f) * scale, i * 0.8f - 0.4f);
                crown.transform.localScale = Vector3.one * (6f - i) * scale;
                crown.GetComponent<Renderer>().sharedMaterial = mats["Leaves"];
                crown.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        static void Strip(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Material m)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = name;
            UnityEngine.Object.DestroyImmediate(s.GetComponent<Collider>());
            s.transform.SetParent(parent, false);
            s.transform.position = pos;
            s.transform.rotation = rot;
            s.transform.localScale = scale;
            s.GetComponent<Renderer>().sharedMaterial = m;
            s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Box(Transform parent, float side, float x0, float x1, float z0, float z1)
        {
            float y = SurfaceLift + 0.004f, w = 0.06f;
            float xa = side * x0, xb = side * x1, xm = (xa + xb) * 0.5f, zm = (z0 + z1) * 0.5f;
            Strip(parent, "BoxLine", new Vector3(xa, y, zm), Quaternion.identity, new Vector3(w, 0.004f, z1 - z0), mats["Chalk"]);
            Strip(parent, "BoxLine", new Vector3(xb, y, zm), Quaternion.identity, new Vector3(w, 0.004f, z1 - z0), mats["Chalk"]);
            Strip(parent, "BoxLine", new Vector3(xm, y, z0), Quaternion.identity, new Vector3(Mathf.Abs(xb - xa), 0.004f, w), mats["Chalk"]);
            Strip(parent, "BoxLine", new Vector3(xm, y, z1), Quaternion.identity, new Vector3(Mathf.Abs(xb - xa), 0.004f, w), mats["Chalk"]);
        }

        static GameObject RegionObject(string name, Transform parent, Func<Vector2, bool> inside, Rect bounds, float cell, float y, Material m, float uvMeters)
        {
            var mesh = SaveMesh(RegionMesh(inside, bounds, cell, y, uvMeters), name);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            return go;
        }

        static Mesh RegionMesh(Func<Vector2, bool> inside, Rect r, float cell, float y, float uvMeters)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var index = new Dictionary<(int, int), int>();
            int nx = Mathf.CeilToInt(r.width / cell), nz = Mathf.CeilToInt(r.height / cell);
            int V(int i, int j)
            {
                if (index.TryGetValue((i, j), out int k)) return k;
                float x = r.xMin + i * cell, z = r.yMin + j * cell;
                k = v.Count;
                v.Add(new Vector3(x, y, z));
                uv.Add(new Vector2(x / uvMeters, z / uvMeters));
                index[(i, j)] = k;
                return k;
            }
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var c = new Vector2(r.xMin + (i + 0.5f) * cell, r.yMin + (j + 0.5f) * cell);
                    if (!inside(c)) continue;
                    int a = V(i, j), b = V(i, j + 1), cc = V(i + 1, j), d = V(i + 1, j + 1);
                    t.AddRange(new[] { a, b, cc, b, d, cc });
                }
            var mesh = new Mesh { name = "Region", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh PlateMesh()
        {
            float hw = BaseballSpec.PlateHalfWidth, y = SurfaceLift + 0.004f;
            var v = new[] { new Vector3(0, y, 0), new Vector3(-hw, y, hw), new Vector3(-hw, y, 2 * hw), new Vector3(hw, y, 2 * hw), new Vector3(hw, y, hw) };
            var m = new Mesh { name = "HomePlate" };
            m.vertices = v;
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4 };
            m.RecalculateNormals();
            return m;
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            string path = $"{GenDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Mesh BatMeshAsset() => SaveMesh(new BatModel().BuildMesh(), "WoodBat34");

        // ================================================================== machine
        static PitchingMachine BuildMachine(FieldEnvironment env, BallFlight ball, out Renderer light)
        {
            var root = new GameObject("PitchingMachine");
            var pm = root.AddComponent<PitchingMachine>();
            Vector3 rel = pm.ReleasePoint;
            root.transform.position = new Vector3(rel.x, 0f, rel.z);

            // tripod
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Vector3 foot = root.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.55f;
                Vector3 top = root.transform.position + Vector3.up * (rel.y - 0.45f);
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = "Leg";
                UnityEngine.Object.DestroyImmediate(leg.GetComponent<Collider>());
                leg.transform.SetParent(root.transform, true);
                leg.transform.position = (foot + top) * 0.5f;
                leg.transform.up = (top - foot).normalized;
                leg.transform.localScale = new Vector3(0.05f, (top - foot).magnitude * 0.5f, 0.05f);
                leg.GetComponent<Renderer>().sharedMaterial = mats["Rubber"];
            }
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "MotorHousing";
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.position = new Vector3(rel.x, rel.y - 0.42f, rel.z + 0.12f);
            body.transform.localScale = new Vector3(0.36f, 0.22f, 0.5f);
            body.GetComponent<Renderer>().sharedMaterial = mats["Metal"];

            // head: two wheels either side of the ball path; rotates to the pitch's spin tilt
            var head = new GameObject("Head").transform;
            head.SetParent(root.transform, false);
            head.position = rel;
            head.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
            float off = BaseballSpec.BallRadius + pm.WheelRadius - 0.004f; // slight pinch
            Transform Wheel(string n, float sign)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                w.name = n;
                UnityEngine.Object.DestroyImmediate(w.GetComponent<Collider>());
                w.transform.SetParent(head, false);
                w.transform.localPosition = new Vector3(0f, sign * off, 0f);
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                w.transform.localScale = new Vector3(pm.WheelRadius * 2f, 0.04f, pm.WheelRadius * 2f);
                w.GetComponent<Renderer>().sharedMaterial = mats["Rubber"];
                // a white stripe so the spin is visible
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(stripe.GetComponent<Collider>());
                stripe.transform.SetParent(w.transform, false);
                stripe.transform.localScale = new Vector3(0.9f, 1.05f, 0.08f);
                stripe.GetComponent<Renderer>().sharedMaterial = mats["Plate"];
                return w.transform;
            }
            pm.TopWheel = Wheel("WheelA", 1f);
            pm.BottomWheel = Wheel("WheelB", -1f);
            var chute = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chute.name = "FeedChute";
            UnityEngine.Object.DestroyImmediate(chute.GetComponent<Collider>());
            chute.transform.SetParent(root.transform, false);
            chute.transform.position = rel + new Vector3(0f, 0.12f, 0.35f);
            chute.transform.rotation = Quaternion.Euler(-30f, 0f, 0f);
            chute.transform.localScale = new Vector3(0.1f, 0.06f, 0.5f);
            chute.GetComponent<Renderer>().sharedMaterial = mats["Metal"];

            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = "FeedLight";
            UnityEngine.Object.DestroyImmediate(lamp.GetComponent<Collider>());
            lamp.transform.SetParent(root.transform, false);
            lamp.transform.position = rel + new Vector3(0.3f, 0.55f, 0.1f);
            lamp.transform.localScale = Vector3.one * 0.16f;
            lamp.GetComponent<Renderer>().sharedMaterial = mats["Light"];
            light = lamp.GetComponent<Renderer>();

            pm.Head = head;
            pm.Ball = ball;
            pm.Environment = env;
            ball.transform.position = rel;
            return pm;
        }

        // ================================================================== XR rig
        static void BuildRig(out GameObject originGo, out Transform head, out Transform left, out Transform right)
        {
            originGo = new GameObject("XR Origin");
            var offset = new GameObject("Camera Offset").transform;
            offset.SetParent(originGo.transform, false);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(offset, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camGo.transform.localRotation = Quaternion.Euler(0f, -60f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 450f;
            camGo.AddComponent<AudioListener>();
            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("HeadPos", binding: "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("HeadRot", binding: "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("HeadState", binding: "<XRHMD>/trackingState", expectedControlType: "Integer"));
            head = camGo.transform;

            left = Controller(offset, "Left Controller", "LeftHand", new Vector3(-0.2f, 1.1f, 0.3f));
            right = Controller(offset, "Right Controller", "RightHand", new Vector3(0.2f, 1.1f, 0.3f));

            var xo = originGo.AddComponent<XROrigin>();
            xo.Camera = cam;
            xo.CameraFloorOffsetObject = offset.gameObject;
            xo.Origin = originGo;
            xo.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            xo.CameraYOffset = 0f;
        }

        static Transform Controller(Transform parent, string name, string usage, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tpd = go.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction(name + "Pos", binding: $"<XRController>{{{usage}}}/devicePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction(name + "Rot", binding: $"<XRController>{{{usage}}}/deviceRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction(name + "State", binding: $"<XRController>{{{usage}}}/trackingState", expectedControlType: "Integer"));
            // batting glove so the hand is visible
            var glove = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glove.name = "Glove";
            UnityEngine.Object.DestroyImmediate(glove.GetComponent<Collider>());
            glove.transform.SetParent(go.transform, false);
            glove.transform.localPosition = new Vector3(0f, -0.01f, -0.01f);
            glove.transform.localScale = new Vector3(0.05f, 0.09f, 0.1f);
            glove.GetComponent<Renderer>().sharedMaterial = mats["Glove"];
            return go.transform;
        }
    }
}
