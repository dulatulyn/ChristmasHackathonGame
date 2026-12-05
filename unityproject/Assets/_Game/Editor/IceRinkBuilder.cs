using System.Collections.Generic;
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
            var group = new GameObject("IceRinks").transform;
            group.SetParent(root.transform, false);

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
                built++;
            }
            AssetDatabase.SaveAssets();
            return $"IceRinkBuilder: {built} rinks";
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

        static Mesh SaveMesh(Mesh mesh, string name)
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

        static Material LitMaterial(string name, Color color, float smoothness, float metallic)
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
