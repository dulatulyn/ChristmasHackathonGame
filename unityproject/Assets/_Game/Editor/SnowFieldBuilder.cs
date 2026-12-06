using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Christmas.GameMode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.EditorTools
{
    public static class SnowFieldBuilder
    {
        const string PrefabPath = "Assets/_Game/Prefabs/Map/ChristmasTown.prefab";
        const string Props = "Assets/ThirdParty/Props";
        public static readonly Vector3 FieldOffset = new(0f, 0f, 420f);
        const float Radius = 44f;
        const float LakeRadius = 9f;
        const float BaseRadius = 33f;

        [MenuItem("Christmas/Map/Build Snow Field")]
        public static void Build()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            var existing = root.transform.Find("SnowField");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var field = new GameObject("SnowField");
            field.transform.SetParent(root.transform, false);
            field.transform.localPosition = FieldOffset;
            Populate(field);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log("Snow field built");
        }

        public static void BuildFieldAndWebGL()
        {
            Build();
            BuildTools.BuildWebGL();
        }

        static void Populate(GameObject fieldGo)
        {
            var t = fieldGo.transform;
            var snow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/M_Snow.mat");
            var trail = IceRinkBuilder.TexturedMaterial("SnowTrail", "Assets/_Game/Art/Textures/Surfaces/snow_trampled/snow_trampled", new Color(0.55f, 0.62f, 0.74f), 0.1f);
            var ice = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/Ice.mat");
            var stone = PrototypeSceneBuilder.ToonMaterial("M_FieldStone", new Color(0.42f, 0.44f, 0.5f));
            var wood = PrototypeSceneBuilder.ToonMaterial("M_FieldLog", new Color(0.4f, 0.24f, 0.12f));
            var ember = PrototypeSceneBuilder.ToonMaterial("M_FieldEmber", new Color(1f, 0.45f, 0.1f));

            var field = fieldGo.AddComponent<SnowField>();
            field.radius = Radius;
            field.lakeRadius = LakeRadius;
            field.snowMaterial = snow;
            var ballMat = PrototypeSceneBuilder.ToonMaterial("M_Snowball", Color.white);
            ballMat.SetColor("_ShadeColor", new Color(0.72f, 0.8f, 0.95f));
            ballMat.SetColor("_Emission", new Color(0.24f, 0.27f, 0.33f));
            ballMat.SetFloat("_RimStrength", 0.9f);
            EditorUtility.SetDirty(ballMat);
            field.ballMaterial = ballMat;
            fieldGo.AddComponent<SnowballView>();

            var ground = new GameObject("Ground");
            ground.transform.SetParent(t, false);
            var groundMesh = IceRinkBuilder.SaveMesh(Disc(66f, 96, 0f, 0.08f), "SnowFieldGround");
            ground.AddComponent<MeshFilter>().sharedMesh = groundMesh;
            var groundRenderer = ground.AddComponent<MeshRenderer>();
            groundRenderer.sharedMaterial = trail;
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ground.AddComponent<MeshCollider>().sharedMesh = groundMesh;

            var lake = new GameObject("Lake");
            lake.transform.SetParent(t, false);
            lake.AddComponent<IceSurface>();
            var lakeMesh = IceRinkBuilder.SaveMesh(Disc(LakeRadius, 64, 0.04f, 0.25f), "SnowFieldLake");
            var lakeSurface = new GameObject("Ice");
            lakeSurface.transform.SetParent(lake.transform, false);
            lakeSurface.AddComponent<MeshFilter>().sharedMesh = lakeMesh;
            var lakeRenderer = lakeSurface.AddComponent<MeshRenderer>();
            lakeRenderer.sharedMaterial = ice;
            lakeRenderer.shadowCastingMode = ShadowCastingMode.Off;
            lakeSurface.AddComponent<MeshCollider>().sharedMesh = lakeMesh;
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2f;
                var rim = Primitive(lake.transform, PrimitiveType.Sphere, new Vector3(Mathf.Sin(a), 0.05f, Mathf.Cos(a)) * (LakeRadius + 0.25f), Vector3.one * Random.Range(0.6f, 0.95f), snow, false);
                rim.name = "SnowRim";
            }

            var bounds = new GameObject("Bounds").transform;
            bounds.SetParent(t, false);
            int segments = 48;
            for (int i = 0; i < segments; i++)
            {
                float a = (i + 0.5f) / segments * Mathf.PI * 2f;
                var wall = new GameObject("BoundWall");
                wall.transform.SetParent(bounds, false);
                wall.transform.localPosition = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (Radius + 1.6f);
                wall.transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                var box = wall.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 3f, 0.5f);
                box.size = new Vector3(2f * Mathf.PI * (Radius + 2f) / segments + 0.6f, 6f, 1f);
            }

            var decor = new GameObject("Decor").transform;
            decor.SetParent(t, false);
            var house = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/kaykit-holiday-bits/gingerbread_house_decorated.fbx");
            var tree = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/kaykit-holiday-bits/christmas_tree_decorated.fbx");
            var pine = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/kenney-holiday-kit/tree-decorated-snow.fbx");
            var snowmanA = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/kaykit-holiday-bits/snowman_A.fbx");
            var snowmanB = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/kaykit-holiday-bits/snowman_B.fbx");
            var lantern = AssetDatabase.LoadAssetAtPath<GameObject>($"{Props}/kaykit-holiday-bits/lantern_decorated.fbx");

            int houses = 20;
            for (int i = 0; i < houses; i++)
            {
                float a = (i + 0.5f) / houses * Mathf.PI * 2f;
                Vector3 dir = new(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Place(decor, house, dir * (Radius + 10f), Quaternion.LookRotation(-dir), 11f + (i % 3) * 1.2f, false);
                Place(decor, i % 2 == 0 ? tree : pine, new Vector3(Mathf.Sin(a + Mathf.PI / houses), 0f, Mathf.Cos(a + Mathf.PI / houses)) * (Radius + 5f), Quaternion.Euler(0f, i * 37f, 0f), 8f + (i % 4) * 1.2f, false);
            }

            float[] treeAngles = { 30f, 90f, 150f, 210f, 270f, 330f };
            foreach (float deg in treeAngles)
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 dir = new(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var go = Place(decor, pine, dir * 19f, Quaternion.Euler(0f, deg * 3f, 0f), 4.2f, true);
                if (go != null) go.name = "FieldTree";
            }

            var bonfires = new List<Transform>();
            for (int i = 0; i < 3; i++)
            {
                float deg = 60f + i * 120f;
                float a = deg * Mathf.Deg2Rad;
                Vector3 position = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 29f;
                bonfires.Add(Bonfire(t, position, stone, wood, ember));
            }
            field.bonfires = bonfires.ToArray();

            var gameplay = new GameObject("Gameplay").transform;
            gameplay.SetParent(t, false);
            field.bases = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                var team = TeamExtensions.SnowTeams[i];
                float deg = i * 120f;
                float a = deg * Mathf.Deg2Rad;
                Vector3 dir = new(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var baseGo = new GameObject($"Base_{team}");
                baseGo.transform.SetParent(gameplay, false);
                baseGo.transform.localPosition = dir * BaseRadius;
                baseGo.transform.localRotation = Quaternion.LookRotation(-dir);
                field.bases[i] = baseGo.transform;
                var ringMat = PrototypeSceneBuilder.ToonMaterial($"M_FieldBase_{team}", team.ToColor());
                var ring = Primitive(baseGo.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(6f, 0.02f, 6f), ringMat, false);
                ring.name = "BaseRing";
                Banner(baseGo.transform, new Vector3(0f, 0f, -3.6f), ringMat, wood);
                var light = new GameObject("BaseLight").AddComponent<Light>();
                light.transform.SetParent(baseGo.transform, false);
                light.transform.localPosition = new Vector3(0f, 5f, -2f);
                light.type = LightType.Point;
                light.range = 14f;
                light.intensity = 2.2f;
                light.color = Color.Lerp(team.ToColor(), new Color(1f, 0.9f, 0.75f), 0.6f);
                light.shadows = LightShadows.None;
                if (lantern != null) Place(baseGo.transform, lantern, new Vector3(2.6f, 0f, -3.4f), Quaternion.identity, 1.6f, false);
                var mascot = i == 1 ? snowmanB : snowmanA;
                if (mascot != null) Place(baseGo.transform, mascot, new Vector3(-2.8f, 0f, -3.4f), Quaternion.identity, 1.8f, false);
                for (int s = 0; s < 2; s++)
                {
                    var spawn = new GameObject($"Spawn_{team}_{s}");
                    spawn.transform.SetParent(baseGo.transform, false);
                    spawn.transform.localPosition = new Vector3(s == 0 ? -1.6f : 1.6f, 0.2f, -1.2f);
                    var point = spawn.AddComponent<TeamSpawnPoint>();
                    point.team = team;
                    point.snowField = true;
                }
            }
        }

        static GameObject Place(Transform parent, GameObject prefab, Vector3 position, Quaternion rotation, float height, bool collider)
        {
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                if (b.size.y > 0.01f) go.transform.localScale *= height / b.size.y;
                b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                go.transform.position += Vector3.up * (parent.position.y - b.min.y);
                foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.Off;
                if (collider)
                {
                    var capsule = go.AddComponent<CapsuleCollider>();
                    float s = go.transform.lossyScale.x;
                    capsule.radius = Mathf.Max(0.4f, b.size.x * 0.28f) / s;
                    capsule.height = b.size.y / s;
                    capsule.center = new Vector3(0f, b.size.y * 0.5f / s, 0f);
                }
            }
            return go;
        }

        static Transform Bonfire(Transform parent, Vector3 position, Material stone, Material wood, Material ember)
        {
            var root = new GameObject("Bonfire").transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                Primitive(root, PrimitiveType.Sphere, new Vector3(Mathf.Sin(a) * 0.95f, 0.18f, Mathf.Cos(a) * 0.95f), new Vector3(0.45f, 0.32f, 0.4f), stone, false);
            }
            for (int i = 0; i < 3; i++)
                Primitive(root, PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(0.16f, 0.6f, 0.16f), wood, false).transform.localRotation = Quaternion.Euler(70f, i * 60f, 0f);
            Primitive(root, PrimitiveType.Sphere, new Vector3(0f, 0.35f, 0f), new Vector3(0.7f, 0.35f, 0.7f), ember, false);
            var flame = new GameObject("Flame");
            flame.transform.SetParent(root, false);
            flame.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            flame.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = flame.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.2f), new Color(1f, 0.35f, 0.08f));
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 28f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.35f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = flame.GetComponent<ParticleSystemRenderer>();
            var fx = AssetDatabase.LoadAssetAtPath<FxLibrary>("Assets/_Game/Resources/FxLibrary.asset");
            if (fx != null && fx.particle != null) renderer.sharedMaterial = fx.particle;
            var light = new GameObject("FireLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            light.type = LightType.Point;
            light.range = 10f;
            light.intensity = 3f;
            light.color = new Color(1f, 0.55f, 0.2f);
            light.shadows = LightShadows.None;
            var collider = root.gameObject.AddComponent<CapsuleCollider>();
            collider.radius = 1.1f;
            collider.height = 2f;
            collider.center = new Vector3(0f, 1f, 0f);
            return root;
        }

        static void Banner(Transform parent, Vector3 position, Material cloth, Material wood)
        {
            var pole = Primitive(parent, PrimitiveType.Cylinder, position + new Vector3(0f, 1.6f, 0f), new Vector3(0.12f, 1.6f, 0.12f), wood, false);
            pole.name = "BannerPole";
            var flag = Primitive(parent, PrimitiveType.Cube, position + new Vector3(0.75f, 2.7f, 0f), new Vector3(1.4f, 0.9f, 0.05f), cloth, false);
            flag.name = "BannerFlag";
        }

        static GameObject Primitive(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Material material, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static Mesh Disc(float radius, int segments, float height, float uvScale)
        {
            var vertices = new List<Vector3> { new(0f, height, 0f) };
            var uvs = new List<Vector2> { Vector2.zero };
            var triangles = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var v = new Vector3(Mathf.Sin(a) * radius, height, Mathf.Cos(a) * radius);
                vertices.Add(v);
                uvs.Add(new Vector2(v.x * uvScale, v.z * uvScale));
            }
            for (int i = 1; i <= segments; i++) triangles.AddRange(new[] { 0, i, i + 1 });
            var mesh = new Mesh { vertices = vertices.ToArray(), uv = uvs.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
