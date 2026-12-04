using Christmas.Bots;
using Christmas.Combat;
using Unity.AI.Navigation;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using Christmas.Net;
using Christmas.UI;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class PrototypeSceneBuilder
    {
        const string ScenePath = "Assets/_Game/Scenes/Prototype.unity";
        const string NetPrefabFolder = "Assets/_Game/Prefabs/Net";
        const string HeroPrefabFolder = "Assets/_Game/Prefabs/Heroes";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const string DataRoot = "Assets/_Game/Data";
        const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";
        const string MapPrefabPath = "Assets/_Game/Prefabs/Map/ChristmasTown.prefab";

        static readonly Vector4[] CoverLayout =
        {
            new(12f, 14f, 6f, 1.6f),
            new(-12f, 14f, 6f, 1.6f),
            new(0f, 22f, 10f, 2.2f),
            new(24f, 6f, 2f, 3f),
            new(-24f, 6f, 2f, 3f),
            new(8f, 32f, 3f, 3f),
            new(-8f, 32f, 3f, 3f),
            new(28f, 30f, 7f, 4.5f),
            new(-28f, 30f, 7f, 4.5f),
        };

        [MenuItem("Christmas/Setup/Build Prototype Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            GameDataGenerator.CreateMissing();
            GameDataGenerator.EnsureFolder(NetPrefabFolder);
            GameDataGenerator.EnsureFolder(HeroPrefabFolder);
            GameDataGenerator.EnsureFolder(MaterialFolder);
            GameDataGenerator.EnsureFolder("Assets/_Game/Scenes");

            string settingsPath = $"{DataRoot}/ConnectionSettings.asset";
            GameDataGenerator.LoadOrCreate<ConnectionSettings>(settingsPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(settingsPath);
            var settings = AssetDatabase.LoadAssetAtPath<ConnectionSettings>(settingsPath);
            var roster = AssetDatabase.LoadAssetAtPath<HeroRoster>($"{DataRoot}/HeroRoster.asset");

            var snow = SnowMaterial("M_Snow", new Color(0.8f, 0.85f, 0.96f), 1f);
            var cover = SnowMaterial("M_Cover", new Color(0.38f, 0.44f, 0.62f), 0.42f);
            var wood = SnowMaterial("M_Wood", new Color(0.5f, 0.3f, 0.2f), 0.38f);
            var body = ToonMaterial("M_HeroBody", Color.white);
            var dark = ToonMaterial("M_Dark", new Color(0.08f, 0.09f, 0.12f));
            BuildFxLibrary(body);

            var sessionPrefab = BuildSessionPrefab();
            var avatarPrefab = BuildAvatarPrefab(roster, body, dark);
            var giftPrefab = BuildGiftPrefab(body);
            var matchPrefab = BuildMatchPrefab(giftPrefab);
            var prefabList = RegisterNetworkPrefabs(sessionPrefab, avatarPrefab.gameObject, giftPrefab.gameObject, matchPrefab.gameObject);
            matchPrefabForScene = matchPrefab;

            BuildScene(scene, settings, roster, sessionPrefab, avatarPrefab, prefabList, snow, cover, wood);
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            Debug.Log($"Prototype scene ready: {ScenePath}");
        }

        static MatchManager matchPrefabForScene;
        static NavMeshSurface navMeshForScene;

        static readonly Vector3[] GiftLayout =
        {
            new(-7f, 0f, 0f),
            new(7f, 0f, 0f),
            new(0f, 6.05f, 0f),
            new(-20f, 0f, 10f),
            new(20f, 0f, 10f),
            new(-10f, 0f, 26f),
            new(10f, 0f, 26f),
            new(-31f, 0f, 19f),
            new(31f, 0f, 19f),
            new(-20f, 0f, -10f),
            new(20f, 0f, -10f),
            new(-10f, 0f, -26f),
            new(10f, 0f, -26f),
            new(-31f, 0f, -19f),
            new(31f, 0f, -19f),
        };

        static Gift BuildGiftPrefab(Material body)
        {
            var root = new GameObject("Gift");
            root.AddComponent<NetworkObject>();
            var gift = root.AddComponent<Gift>();
            var box = Primitive(PrimitiveType.Cube, "Box", root.transform, Vector3.zero, Vector3.one * 0.6f, body);
            var ribbon = ToonMaterial("M_Ribbon", new Color(1f, 0.85f, 0.3f));
            Primitive(PrimitiveType.Cube, "RibbonX", root.transform, Vector3.zero, new Vector3(0.62f, 0.62f, 0.12f), ribbon);
            Primitive(PrimitiveType.Cube, "RibbonZ", root.transform, Vector3.zero, new Vector3(0.12f, 0.62f, 0.62f), ribbon);
            Primitive(PrimitiveType.Sphere, "Bow", root.transform, new Vector3(0f, 0.36f, 0f), new Vector3(0.3f, 0.15f, 0.3f), ribbon);
            SetRef(gift, "boxRenderer", box.GetComponent<Renderer>());
            return SavePrefab(root, $"{NetPrefabFolder}/Gift.prefab").GetComponent<Gift>();
        }

        static MatchManager BuildMatchPrefab(Gift giftPrefab)
        {
            var root = new GameObject("MatchManager");
            root.AddComponent<NetworkObject>();
            var match = root.AddComponent<MatchManager>();
            SetRef(match, "rules", AssetDatabase.LoadAssetAtPath<GameRules>($"{DataRoot}/GameRules.asset"));
            SetRef(match, "giftPrefab", giftPrefab);
            return SavePrefab(root, $"{NetPrefabFolder}/MatchManager.prefab").GetComponent<MatchManager>();
        }

        static void BuildGameplayMarkers(Transform parent)
        {
            var glow = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/M_FxGlow.mat");
            foreach (var team in new[] { Team.Red, Team.Blue })
            {
                float side = team == Team.Red ? -1f : 1f;
                var zoneGo = new GameObject($"GiftZone_{team}");
                zoneGo.transform.SetParent(parent, false);
                zoneGo.transform.position = new Vector3(0f, 0f, 40f * side);
                var zone = zoneGo.AddComponent<GiftZone>();
                zone.team = team;
                zone.radius = 4.5f;
                var ring = Primitive(PrimitiveType.Cylinder, "Ring", zoneGo.transform, new Vector3(0f, 0.03f, 0f), new Vector3(zone.radius * 2f, 0.02f, zone.radius * 2f), glow);
                ring.AddComponent<TeamTint>().team = team;
            }

            var gifts = new GameObject("GiftSpawnPoints").transform;
            gifts.SetParent(parent, false);
            foreach (var position in GiftLayout)
            {
                var point = new GameObject("GiftSpawn");
                point.transform.SetParent(gifts, false);
                point.transform.position = position;
                point.AddComponent<GiftSpawnPoint>();
            }
        }

        static GameObject BuildSessionPrefab()
        {
            var go = new GameObject("PlayerSession");
            go.AddComponent<NetworkObject>();
            go.AddComponent<PlayerSession>();
            return SavePrefab(go, $"{NetPrefabFolder}/PlayerSession.prefab");
        }

        static HeroAvatar BuildAvatarPrefab(HeroRoster roster, Material body, Material dark)
        {
            var root = new GameObject("HeroAvatar");
            var controller = root.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.4f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.stepOffset = 0.4f;
            controller.skinWidth = 0.04f;

            root.AddComponent<NetworkObject>();
            var networkTransform = root.AddComponent<NetworkTransform>();
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            networkTransform.SyncRotAngleX = false;
            networkTransform.SyncRotAngleZ = false;
            networkTransform.SyncScaleX = false;
            networkTransform.SyncScaleY = false;
            networkTransform.SyncScaleZ = false;
            networkTransform.Interpolate = true;

            root.AddComponent<HeroMotor>();
            var avatar = root.AddComponent<HeroAvatar>();
            root.AddComponent<Health>();
            root.AddComponent<StatusEffects>();
            root.AddComponent<HeroWeapon>();
            root.AddComponent<HeroAbilities>();
            root.AddComponent<BotBrain>();
            root.AddComponent<HeroAnimator>();
            root.AddComponent<MovementFx>();

            var model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            var bodyMesh = Primitive(PrimitiveType.Capsule, "Body", model, new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.9f, 0.8f), body);
            Primitive(PrimitiveType.Cube, "Visor", model, new Vector3(0f, 1.45f, 0.33f), new Vector3(0.5f, 0.14f, 0.12f), dark);
            var ring = Primitive(PrimitiveType.Cylinder, "TeamRing", root.transform, new Vector3(0f, 0.03f, 0f), new Vector3(1.1f, 0.02f, 1.1f), body);
            var aim = new GameObject("AimOrigin").transform;
            aim.SetParent(root.transform, false);
            aim.localPosition = new Vector3(0f, 1.5f, 0f);

            var so = new SerializedObject(avatar);
            so.FindProperty("roster").objectReferenceValue = roster;
            var tinted = so.FindProperty("tintedRenderers");
            tinted.arraySize = 1;
            tinted.GetArrayElementAtIndex(0).objectReferenceValue = bodyMesh.GetComponent<Renderer>();
            so.FindProperty("teamMarker").objectReferenceValue = ring.GetComponent<Renderer>();
            so.FindProperty("aimOrigin").objectReferenceValue = aim;
            so.FindProperty("modelRoot").objectReferenceValue = model;
            so.ApplyModifiedPropertiesWithoutUndo();

            return SavePrefab(root, $"{HeroPrefabFolder}/HeroAvatar.prefab").GetComponent<HeroAvatar>();
        }

        static NetworkPrefabsList RegisterNetworkPrefabs(params GameObject[] prefabs)
        {
            var list = GameDataGenerator.LoadOrCreate<NetworkPrefabsList>(PrefabListPath);
            foreach (var prefab in prefabs)
            {
                if (!list.Contains(prefab)) list.Add(new NetworkPrefab { Prefab = prefab });
            }
            EditorUtility.SetDirty(list);
            return list;
        }

        static void BuildScene(UnityEngine.SceneManagement.Scene scene, ConnectionSettings settings, HeroRoster roster, GameObject sessionPrefab, HeroAvatar avatarPrefab,
            NetworkPrefabsList prefabList, Material snow, Material cover, Material wood)
        {

            var camera = Camera.main;
            camera.gameObject.AddComponent<ThirdPersonCamera>();
            camera.transform.SetPositionAndRotation(new Vector3(0f, 26f, -58f), Quaternion.Euler(24f, 0f, 0f));
            camera.farClipPlane = 170f;
            camera.backgroundColor = new Color(0.05f, 0.07f, 0.14f);

            var sun = Object.FindAnyObjectByType<Light>();
            sun.name = "Moon";
            sun.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
            sun.color = new Color(0.74f, 0.8f, 0.95f);
            sun.intensity = 0.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;

            var sky = GetSkybox();
            sky.SetVector("_SunDirection", -sun.transform.forward);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.3f, 0.33f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.29f, 0.27f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.15f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0125f;
            RenderSettings.fogColor = new Color(0.14f, 0.15f, 0.21f);

            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(camera).renderPostProcessing = true;
            var volume = new GameObject("GlobalVolume").AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = GetVolumeProfile();
            new GameObject("WinterAtmosphere").AddComponent<WinterAtmosphere>();

            MapOptimizer.OptimizePrefab();
            var mapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapPrefabPath);
            if (mapPrefab != null)
            {
                var map = (GameObject)PrefabUtility.InstantiatePrefab(mapPrefab, scene);
                map.name = "ChristmasTown";
                map.AddComponent<MapCombiner>();
                var mapSurface = map.AddComponent<NavMeshSurface>();
                mapSurface.collectObjects = CollectObjects.Children;
                mapSurface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
                navMeshForScene = mapSurface;
            }
            else
            {
                BuildGreyboxArena(snow, cover, wood);
            }

            var net = new GameObject("NetworkManager");
            var transport = net.AddComponent<UnityTransport>();
            var manager = net.AddComponent<NetworkManager>();
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.PlayerPrefab = sessionPrefab;
            if (!manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(prefabList))
                manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabList);
            manager.RunInBackground = true;
            settings = AssetDatabase.LoadAssetAtPath<ConnectionSettings>($"{DataRoot}/ConnectionSettings.asset");
            roster = AssetDatabase.LoadAssetAtPath<HeroRoster>($"{DataRoot}/HeroRoster.asset");
            SetRef(net.AddComponent<NetworkLauncher>(), "settings", settings);
            SetRef(net.AddComponent<MenuScreens>(), "roster", roster);
            var events = new GameObject("EventSystem");
            events.AddComponent<UnityEngine.EventSystems.EventSystem>();
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            var game = new GameObject("GameMode");
            SetRef(game.AddComponent<AvatarSpawner>(), "avatarPrefab", avatarPrefab);
            SetRef(game.AddComponent<RespawnController>(), "rules", AssetDatabase.LoadAssetAtPath<GameRules>($"{DataRoot}/GameRules.asset"));
            SetRef(game.AddComponent<GameHud>(), "roster", roster);
            SetRef(game.AddComponent<MatchBootstrap>(), "matchPrefab", matchPrefabForScene);
            var bots = game.AddComponent<BotManager>();
            SetRef(bots, "rules", AssetDatabase.LoadAssetAtPath<GameRules>($"{DataRoot}/GameRules.asset"));
            SetRef(bots, "navMesh", navMeshForScene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void BuildGreyboxArena(Material snow, Material cover, Material wood)
        {
            var arena = new GameObject("Arena").transform;
            Primitive(PrimitiveType.Plane, "Ground", arena, Vector3.zero, new Vector3(8f, 1f, 11f), snow, true);
            Primitive(PrimitiveType.Plane, "OuterGround", null, new Vector3(0f, -0.05f, 0f), new Vector3(60f, 1f, 60f), snow);
            var surface = arena.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            navMeshForScene = surface;
            Block(arena, "WallNorth", new Vector3(0f, 2f, 55f), new Vector3(80f, 4f, 1f), cover);
            Block(arena, "WallSouth", new Vector3(0f, 2f, -55f), new Vector3(80f, 4f, 1f), cover);
            Block(arena, "WallEast", new Vector3(40f, 2f, 0f), new Vector3(1f, 4f, 110f), cover);
            Block(arena, "WallWest", new Vector3(-40f, 2f, 0f), new Vector3(1f, 4f, 110f), cover);
            Block(arena, "CenterTree", new Vector3(0f, 3f, 0f), new Vector3(4f, 6f, 4f), wood);

            foreach (var c in CoverLayout)
            {
                foreach (float side in new[] { 1f, -1f })
                {
                    Block(arena, "Cover", new Vector3(c.x, c.w * 0.5f, c.y * side), new Vector3(c.z, c.w, Mathf.Max(1.5f, c.z * 0.35f)), c.w > 4f ? wood : cover);
                }
            }

            BuildGameplayMarkers(arena);

            var spawns = new GameObject("SpawnPoints").transform;
            for (int i = 0; i < 3; i++)
            {
                SpawnPoint(spawns, Team.Red, new Vector3(-5f + i * 5f, 0.1f, -49f), 0f);
                SpawnPoint(spawns, Team.Blue, new Vector3(-5f + i * 5f, 0.1f, 49f), 180f);
            }
        }

        static void BuildFxLibrary(Material solid)
        {
            GameDataGenerator.EnsureFolder("Assets/_Game/Resources");
            var glow = GetTransparentMaterial("M_FxGlow", "Universal Render Pipeline/Unlit", false);
            var line = GetTransparentMaterial("M_FxLine", "Universal Render Pipeline/Particles/Unlit", true);
            var particle = GetTransparentMaterial("M_FxParticle", "Universal Render Pipeline/Particles/Unlit", false);
            var library = GameDataGenerator.LoadOrCreate<FxLibrary>("Assets/_Game/Resources/FxLibrary.asset");
            library.solid = solid;
            library.glow = glow;
            library.line = line;
            library.particle = particle;
            EditorUtility.SetDirty(library);
        }

        static Material GetTransparentMaterial(string name, string shaderName, bool additive)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(shaderName));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(shaderName);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", additive ? 2f : 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
        }

        static void SpawnPoint(Transform parent, Team team, Vector3 position, float yaw)
        {
            var go = new GameObject($"Spawn_{team}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<TeamSpawnPoint>().team = team;
        }

        static void Block(Transform parent, string name, Vector3 position, Vector3 size, Material material) =>
            Primitive(PrimitiveType.Cube, name, parent, position, size, material, true);

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        static Material SnowMaterial(string name, Color color, float snow)
        {
            var material = ShaderMaterial(name, "Christmas/SnowLit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_SnowAmount", snow);
            EditorUtility.SetDirty(material);
            return material;
        }

        public static Material ToonMaterial(string name, Color color)
        {
            var material = ShaderMaterial(name, "Christmas/Toon");
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material ShaderMaterial(string name, string shaderName)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var shader = Shader.Find(shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            return material;
        }

        static Material GetSkybox()
        {
            var material = ShaderMaterial("M_SkyDusk", "Christmas/SkyGradient");
            material.SetColor("_TopColor", new Color(0.02f, 0.035f, 0.1f));
            material.SetColor("_HorizonColor", new Color(0.15f, 0.17f, 0.28f));
            material.SetColor("_BottomColor", new Color(0.1f, 0.11f, 0.18f));
            material.SetFloat("_HorizonSharpness", 0.45f);
            material.SetColor("_SunColor", new Color(0.75f, 0.82f, 1f));
            material.SetFloat("_SunSize", 2.2f);
            material.SetFloat("_SunGlow", 0.35f);
            material.SetFloat("_Stars", 1.3f);
            material.SetColor("_GlowColor", new Color(0.3f, 0.2f, 0.15f));
            material.SetFloat("_GlowHeight", 0.12f);
            material.SetColor("_CloudColor", new Color(0.09f, 0.1f, 0.17f, 0.75f));
            material.SetFloat("_CloudScale", 1.6f);
            material.SetFloat("_CloudSpeed", 0.008f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static UnityEngine.Rendering.VolumeProfile GetVolumeProfile()
        {
            const string path = "Assets/_Game/Settings/WinterVolume.asset";
            GameDataGenerator.EnsureFolder("Assets/_Game/Settings");
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.1f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.86f, 0.68f));
            bloom.downscale.Override(UnityEngine.Rendering.Universal.BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(5);
            bloom.highQualityFiltering.Override(false);

            var tonemap = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tonemap.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);

            var adjust = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            adjust.postExposure.Override(0.35f);
            adjust.contrast.Override(14f);
            adjust.saturation.Override(-4f);

            var white = profile.Add<UnityEngine.Rendering.Universal.WhiteBalance>(true);
            white.temperature.Override(5f);
            white.tint.Override(2f);

            var vignette = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vignette.intensity.Override(0.3f);
            vignette.smoothness.Override(0.45f);
            vignette.color.Override(new Color(0.02f, 0.03f, 0.08f));

            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static Material GetMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject SavePrefab(GameObject instance, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, path);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
