using System.Collections.Generic;
using Christmas.Core;
using Christmas.GameMode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.EditorTools
{
    public static class IceRinkBuilder
    {
        const string PrefabPath = "Assets/_Game/Prefabs/Map/ChristmasTown.prefab";
        const string MeshFolder = "Assets/_Game/Art/Meshes";
        const string MaterialFolder = "Assets/_Game/Art/Materials";
        const float InnerRadius = 4.9f;
        const float OuterX = 10.5f;
        const float OuterZ = 8.5f;
        const float RimWidth = 0.45f;
        const int Segments = 64;

        [MenuItem("Christmas/Map/Add Ice Rinks")]
        public static void AddToPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            string report = Apply(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log(report);
        }

        public static string Apply(GameObject root)
        {
            var existing = root.transform.Find("IceRinks");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);
            var oldFences = root.transform.Find("IceFences");
            if (oldFences != null) Object.DestroyImmediate(oldFences.gameObject);
            var group = new GameObject("IceRinks").transform;
            group.SetParent(root.transform, false);
            var fences = new GameObject("IceFences").transform;
            fences.SetParent(root.transform, false);
            var plankMaterial = TexturedMaterial("FenceWood", "Assets/_Game/Art/Textures/Surfaces/wood_planks/wood_planks", new Color(0.95f, 0.85f, 0.72f), 0.15f);
            var postMaterial = TexturedMaterial("FencePost", "Assets/_Game/Art/Textures/Surfaces/wood_dark/wood_dark", new Color(0.85f, 0.75f, 0.65f), 0.1f);

            GameDataGenerator.EnsureFolder(MeshFolder);
            GameDataGenerator.EnsureFolder(MaterialFolder);
            var ice = SaveMesh(Ring(InnerRadius, OuterX, OuterZ, 0.035f, 0f), "IceRing");
            var rim = SaveMesh(Ring(OuterX - RimWidth, OuterX + 0.15f, OuterZ + 0.15f, 0.12f, RimWidth), "IceRim");
            var iceMaterial = LitMaterial("Ice", new Color(0.68f, 0.86f, 1f), 0.94f, 0.04f);
            var rimMaterial = LitMaterial("IceRim", new Color(0.93f, 0.96f, 1f), 0.35f, 0f);

            int built = 0;
            foreach (var zone in root.GetComponentsInChildren<GiftZone>(true))
            {
                var rink = new GameObject($"IceRink_{zone.team}");
                rink.transform.SetParent(group, false);
                rink.transform.position = new Vector3(zone.transform.position.x, 0f, zone.transform.position.z);
                rink.AddComponent<IceSurface>();

                var surface = new GameObject("Ice");
                surface.transform.SetParent(rink.transform, false);
                surface.AddComponent<MeshFilter>().sharedMesh = ice;
                var renderer = surface.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = iceMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                surface.AddComponent<MeshCollider>().sharedMesh = ice;

                var edge = new GameObject("Rim");
                edge.transform.SetParent(rink.transform, false);
                edge.AddComponent<MeshFilter>().sharedMesh = rim;
                var edgeRenderer = edge.AddComponent<MeshRenderer>();
                edgeRenderer.sharedMaterial = rimMaterial;
                edgeRenderer.shadowCastingMode = ShadowCastingMode.Off;
                BuildFence(fences, zone.transform.position, zone.team, plankMaterial, postMaterial, rimMaterial);
                built++;
            }
            AssetDatabase.SaveAssets();
            return $"IceRinkBuilder: {built} rinks";
        }

        const int FenceSegments = 60;
        const float FenceHeight = 1.05f;
        const float GapHalfWidth = 1.7f;

        static void BuildFence(Transform parent, Vector3 center, Team team, Material plank, Material post, Material snow)
        {
            var root = new GameObject($"Fence_{team}").transform;
            root.SetParent(parent, false);
            root.position = new Vector3(center.x, 0f, center.z);
            float rx = OuterX + 0.45f;
            float rz = OuterZ + 0.45f;
            float gapAngle = GapHalfWidth / ((rx + rz) * 0.5f);
            float[] gaps = { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f };

            bool InGap(float angle)
            {
                foreach (float gap in gaps)
                {
                    float delta = Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, gap * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                    if (delta < gapAngle) return true;
                }
                return false;
            }

            Vector3 Point(float angle) => new(Mathf.Cos(angle) * rx, 0f, Mathf.Sin(angle) * rz);

            for (int i = 0; i < FenceSegments; i++)
            {
                float a0 = i / (float)FenceSegments * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)FenceSegments * Mathf.PI * 2f;
                if (InGap((a0 + a1) * 0.5f)) continue;
                Vector3 p0 = Point(a0);
                Vector3 p1 = Point(a1);
                Vector3 along = p1 - p0;
                float length = along.magnitude;
                var segment = new GameObject($"FenceSegment{i}");
                segment.transform.SetParent(root, false);
                segment.transform.localPosition = (p0 + p1) * 0.5f;
                segment.transform.localRotation = Quaternion.LookRotation(along.normalized, Vector3.up);
                var box = segment.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, FenceHeight * 0.5f, 0f);
                box.size = new Vector3(0.22f, FenceHeight, length);

                Piece(segment.transform, new Vector3(0f, 0.4f, 0f), new Vector3(0.06f, 0.17f, length + 0.03f), plank);
                Piece(segment.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.06f, 0.17f, length + 0.03f), plank);
                Piece(segment.transform, new Vector3(0f, FenceHeight * 0.5f, -length * 0.5f), new Vector3(0.15f, FenceHeight, 0.15f), post);
                Piece(segment.transform, new Vector3(0f, FenceHeight + 0.035f, -length * 0.5f), new Vector3(0.2f, 0.07f, 0.2f), snow);
                bool endsAtGap = InGap(a1 + Mathf.PI * 2f / FenceSegments * 0.5f);
                if (endsAtGap)
                {
                    Piece(segment.transform, new Vector3(0f, FenceHeight * 0.5f, length * 0.5f), new Vector3(0.15f, FenceHeight, 0.15f), post);
                    Piece(segment.transform, new Vector3(0f, FenceHeight + 0.035f, length * 0.5f), new Vector3(0.2f, 0.07f, 0.2f), snow);
                }
            }
        }

        static void Piece(Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        internal static Material TexturedMaterial(string name, string texturePrefix, Color tint, float smoothness)
        {
            var material = LitMaterial(name, tint, smoothness, 0f);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePrefix + "_albedo.jpg");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePrefix + "_normal.png");
            if (albedo != null) material.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f));
            EditorUtility.SetDirty(material);
            return material;
        }

        static Mesh Ring(float inner, float outerX, float outerZ, float height, float rimInnerShrink)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int i = 0; i <= Segments; i++)
            {
                float angle = i / (float)Segments * Mathf.PI * 2f;
                float c = Mathf.Cos(angle);
                float s = Mathf.Sin(angle);
                Vector3 outer = new(c * outerX, height, s * outerZ);
                Vector3 inside = rimInnerShrink > 0f
                    ? new Vector3(c * (outerX - rimInnerShrink), height, s * (outerZ - rimInnerShrink))
                    : new Vector3(c * inner, height, s * inner);
                vertices.Add(inside);
                vertices.Add(outer);
                uvs.Add(new Vector2(inside.x * 0.2f, inside.z * 0.2f));
                uvs.Add(new Vector2(outer.x * 0.2f, outer.z * 0.2f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int a = i * 2;
                triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }

            int topCount = vertices.Count;
            for (int i = 0; i <= Segments; i++)
            {
                Vector3 top = vertices[i * 2 + 1];
                vertices.Add(top);
                vertices.Add(new Vector3(top.x, 0f, top.z));
                uvs.Add(new Vector2(i / (float)Segments, 1f));
                uvs.Add(new Vector2(i / (float)Segments, 0f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int a = topCount + i * 2;
                triangles.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 });
            }

            var mesh = new Mesh { vertices = vertices.ToArray(), uv = uvs.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{MeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                existing.name = name;
                EditorUtility.SetDirty(existing);
                return existing;
            }
            mesh.name = name;
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        internal static Material LitMaterial(string name, Color color, float smoothness, float metallic)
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
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
