using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.EditorTools
{
    public static class MapOptimizer
    {
        const string PrefabPath = "Assets/_Game/Prefabs/Map/ChristmasTown.prefab";
        const string MeshFolder = "Assets/_Game/Art/Meshes";
        const float DetailSize = 2.2f;
        const float ShadowSize = 3.5f;
        const float OccluderSize = 4f;
        const float BulbSize = 0.35f;
        const float SphereSwapSize = 1.6f;
        const float EmissiveKeepSize = 0.8f;

        [MenuItem("Christmas/Map/Optimize Map Prefab")]
        public static void OptimizePrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) return;
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            string report = Apply(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log(report);
        }

        public static string Apply(GameObject root)
        {
            var tiny = LowSphere("LowSphere20", 0);
            var low = LowSphere("LowSphere80", 1);
            int detailLayer = LayerMask.NameToLayer("Detail");
            int swapped = 0, detail = 0, shadowless = 0, statics = 0;
            long trisBefore = 0, trisAfter = 0;

            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || IsGameplay(renderer.transform, root.transform)) continue;

                var bounds = renderer.bounds;
                float size = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                trisBefore += Triangles(filter.sharedMesh);

                if (IsBuiltinSphere(filter.sharedMesh) && size < SphereSwapSize)
                {
                    filter.sharedMesh = size < BulbSize ? tiny : low;
                    swapped++;
                }
                trisAfter += Triangles(filter.sharedMesh);

                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.allowOcclusionWhenDynamic = true;

                bool emissive = IsEmissive(renderer);
                if (size < ShadowSize || emissive)
                {
                    if (renderer.shadowCastingMode != ShadowCastingMode.Off) shadowless++;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                bool keepVisible = emissive && size >= EmissiveKeepSize;
                if (size < DetailSize && !keepVisible && detailLayer >= 0)
                {
                    renderer.gameObject.layer = detailLayer;
                    detail++;
                }

                var flags = StaticEditorFlags.OccludeeStatic;
                if (size >= OccluderSize && !emissive) flags |= StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags);
                statics++;
            }

            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional) continue;
                light.shadows = LightShadows.None;
                light.renderMode = LightRenderMode.Auto;
            }

            var report = new StringBuilder();
            report.Append($"MapOptimizer: spheres swapped {swapped}, detail layer {detail}, shadows off {shadowless}, static {statics}, triangles {trisBefore} -> {trisAfter}");
            return report.ToString();
        }

        static bool IsGameplay(Transform transform, Transform root)
        {
            for (var t = transform; t != null && t != root; t = t.parent)
            {
                foreach (var behaviour in t.GetComponents<MonoBehaviour>())
                {
                    if (behaviour == null) continue;
                    string ns = behaviour.GetType().Namespace ?? "";
                    if (ns.StartsWith("Christmas.GameMode") || ns.StartsWith("Unity.Netcode")) return true;
                }
            }
            return false;
        }

        static bool IsBuiltinSphere(Mesh mesh) =>
            mesh.name == "Sphere" && AssetDatabase.GetAssetPath(mesh).StartsWith("Library/");

        static bool IsEmissive(Renderer renderer)
        {
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null) continue;
                foreach (var property in new[] { "_Emission", "_EmissionColor" })
                {
                    if (!material.HasProperty(property)) continue;
                    var color = material.GetColor(property);
                    if (color.r + color.g + color.b > 0.3f) return true;
                }
            }
            return false;
        }

        static long Triangles(Mesh mesh)
        {
            long total = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) total += mesh.GetIndexCount(i) / 3;
            return total;
        }

        static Mesh LowSphere(string name, int subdivisions)
        {
            string path = $"{MeshFolder}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            GameDataGenerator.EnsureFolder(MeshFolder);

            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var vertices = new List<Vector3>
            {
                new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
                new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
                new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1)
            };
            var triangles = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            for (int s = 0; s < subdivisions; s++)
            {
                var cache = new Dictionary<long, int>();
                var next = new List<int>();
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    int ab = Midpoint(a, b, vertices, cache);
                    int bc = Midpoint(b, c, vertices, cache);
                    int ca = Midpoint(c, a, vertices, cache);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                triangles = next;
            }

            var positions = new Vector3[vertices.Count];
            var normals = new Vector3[vertices.Count];
            var uvs = new Vector2[vertices.Count];
            for (int i = 0; i < vertices.Count; i++)
            {
                var n = vertices[i].normalized;
                normals[i] = n;
                positions[i] = n * 0.5f;
                uvs[i] = new Vector2(0.5f + Mathf.Atan2(n.z, n.x) / (2f * Mathf.PI), 0.5f + Mathf.Asin(n.y) / Mathf.PI);
            }

            var mesh = new Mesh { name = name, vertices = positions, normals = normals, uv = uvs, triangles = triangles.ToArray() };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static int Midpoint(int a, int b, List<Vector3> vertices, Dictionary<long, int> cache)
        {
            long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (cache.TryGetValue(key, out int index)) return index;
            vertices.Add((vertices[a].normalized + vertices[b].normalized) * 0.5f);
            index = vertices.Count - 1;
            cache[key] = index;
            return index;
        }
    }
}
