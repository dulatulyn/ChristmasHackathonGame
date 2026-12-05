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

        static int FixKitTransforms(GameObject root)
        {
            int repaired = 0;
            var cache = new Dictionary<Mesh, Matrix4x4?>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null) continue;
                if (!cache.TryGetValue(mesh, out var fix))
                {
                    fix = KitFix(mesh);
                    cache[mesh] = fix;
                }
                if (fix == null) continue;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null) continue;
                var size = renderer.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) > 0.15f) continue;
                var t = filter.transform;
                var matrix = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * fix.Value;
                t.localPosition = matrix.GetColumn(3);
                t.localRotation = Quaternion.LookRotation(matrix.GetColumn(2), matrix.GetColumn(1));
                t.localScale = new Vector3(matrix.GetColumn(0).magnitude, matrix.GetColumn(1).magnitude, matrix.GetColumn(2).magnitude);
                repaired++;
            }
            return repaired;
        }

        static Matrix4x4? KitFix(Mesh mesh)
        {
            string path = AssetDatabase.GetAssetPath(mesh);
            if (!path.StartsWith("Assets/ThirdParty/") || !path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return null;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) return null;
            var t = asset.transform;
            var filter = asset.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh != mesh) return null;
            if ((t.localScale - Vector3.one).sqrMagnitude < 0.0001f && Quaternion.Angle(t.localRotation, Quaternion.identity) < 0.01f) return null;
            return Matrix4x4.TRS(Vector3.zero, t.localRotation, t.localScale);
        }

        public static string Apply(GameObject root)
        {
            int kitRepaired = FixKitTransforms(root);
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
                else if (kitRepaired > 0 && renderer.shadowCastingMode == ShadowCastingMode.Off && size >= 6f)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                }
                bool keepVisible = emissive && size >= EmissiveKeepSize;
                if (size < DetailSize && !keepVisible && detailLayer >= 0)
                {
                    renderer.gameObject.layer = detailLayer;
                    detail++;
                }
                else if (detailLayer >= 0 && renderer.gameObject.layer == detailLayer && size >= DetailSize)
                {
                    renderer.gameObject.layer = 0;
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

            int hidden = RemoveHiddenColliders(root);
            var report = new StringBuilder();
            report.Append($"MapOptimizer: kit pieces repaired {kitRepaired}, hidden colliders removed {hidden}, spheres swapped {swapped}, detail layer {detail}, shadows off {shadowless}, static {statics}, triangles {trisBefore} -> {trisAfter}");
            return report.ToString();
        }

        static int RemoveHiddenColliders(GameObject root)
        {
            var visible = new List<Bounds>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var size = renderer.bounds.size;
                if (size.x > 40f || size.z > 40f) continue;
                visible.Add(renderer.bounds);
            }

            int removed = 0;
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
            {
                if (collider.isTrigger || collider.name.StartsWith("Bound") || IsGameplay(collider.transform, root.transform)) continue;
                if (collider.GetComponentInChildren<Renderer>(true) != null) continue;
                var b = WorldBounds(collider);
                float volume = Mathf.Max(0.0001f, b.size.x * b.size.y * b.size.z);
                bool any = false;
                var union = new Bounds(b.center, Vector3.zero);
                foreach (var rb in visible)
                {
                    if (!rb.Intersects(b)) continue;
                    var min = Vector3.Max(rb.min, b.min);
                    var max = Vector3.Min(rb.max, b.max);
                    var d = max - min;
                    if (d.x <= 0f || d.y <= 0f || d.z <= 0f) continue;
                    if (!any) union = new Bounds((min + max) * 0.5f, d);
                    else
                    {
                        union.Encapsulate(min);
                        union.Encapsulate(max);
                    }
                    any = true;
                }
                float covered = any ? union.size.x * union.size.y * union.size.z / volume : 0f;
                if (covered >= 0.3f) continue;
                var go = collider.gameObject;
                if (go.GetComponents<Component>().Length <= 2 && go.transform.childCount == 0) Object.DestroyImmediate(go);
                else Object.DestroyImmediate(collider);
                removed++;
            }
            return removed;
        }

        static Bounds WorldBounds(Collider collider)
        {
            if (collider is not BoxCollider box) return collider.bounds;
            var t = box.transform;
            var half = box.size * 0.5f;
            var result = new Bounds(t.TransformPoint(box.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var corner = box.center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                result.Encapsulate(t.TransformPoint(corner));
            }
            return result;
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
