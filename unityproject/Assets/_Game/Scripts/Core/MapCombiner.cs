using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.Core
{
    public class MapCombiner : MonoBehaviour
    {
        [SerializeField] float cellSize = 32f;
        [SerializeField] int maxVerticesPerMesh = 250000;

        readonly struct GroupKey
        {
            public readonly Material Material;
            public readonly int Layer;
            public readonly ShadowCastingMode Shadows;
            public readonly Vector2Int Cell;

            public GroupKey(Material material, int layer, ShadowCastingMode shadows, Vector2Int cell)
            {
                Material = material;
                Layer = layer;
                Shadows = shadows;
                Cell = cell;
            }
        }

        public int CombinedRenderers { get; private set; }
        public int SourceRenderers { get; private set; }

        void Start()
        {
            if (Application.isBatchMode) return;
            Combine();
        }

        void Combine()
        {
            var groups = new Dictionary<GroupKey, List<CombineInstance>>();
            var vertexCounts = new Dictionary<GroupKey, int>();
            var consumed = new List<MeshRenderer>();
            var toRoot = transform.worldToLocalMatrix;

            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || HasBehaviour(renderer.transform)) continue;
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
                var mesh = filter.sharedMesh;
                var materials = renderer.sharedMaterials;
                if (materials.Length == 0) continue;

                Vector3 center = toRoot.MultiplyPoint3x4(renderer.bounds.center);
                var cell = new Vector2Int(Mathf.FloorToInt(center.x / cellSize), Mathf.FloorToInt(center.z / cellSize));
                var matrix = toRoot * renderer.localToWorldMatrix;
                bool ok = true;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var material = materials[Mathf.Min(i, materials.Length - 1)];
                    if (material == null) { ok = false; break; }
                }
                if (!ok) continue;

                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    var material = materials[Mathf.Min(i, materials.Length - 1)];
                    var key = new GroupKey(material, renderer.gameObject.layer, renderer.shadowCastingMode, cell);
                    if (!groups.TryGetValue(key, out var list))
                    {
                        list = new List<CombineInstance>();
                        groups[key] = list;
                        vertexCounts[key] = 0;
                    }
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = matrix });
                    vertexCounts[key] += mesh.vertexCount;
                }
                consumed.Add(renderer);
            }

            if (groups.Count == 0) return;
            var parent = new GameObject("Combined").transform;
            parent.SetParent(transform, false);

            int created = 0;
            foreach (var pair in groups)
            {
                var chunk = new List<CombineInstance>();
                int vertices = 0;
                foreach (var instance in pair.Value)
                {
                    int count = instance.mesh.vertexCount;
                    if (chunk.Count > 0 && vertices + count > maxVerticesPerMesh)
                    {
                        Build(pair.Key, chunk, parent, created++);
                        chunk.Clear();
                        vertices = 0;
                    }
                    chunk.Add(instance);
                    vertices += count;
                }
                if (chunk.Count > 0) Build(pair.Key, chunk, parent, created++);
            }

            foreach (var renderer in consumed) renderer.enabled = false;
            CombinedRenderers = created;
            SourceRenderers = consumed.Count;
            Debug.Log($"MapCombiner: {consumed.Count} renderers -> {created} combined");
        }

        static void Build(GroupKey key, List<CombineInstance> instances, Transform parent, int index)
        {
            var mesh = new Mesh { name = $"Combined_{index}", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(instances.ToArray(), true, true, false);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);

            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.layer = key.Layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = key.Material;
            renderer.shadowCastingMode = key.Shadows;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        bool HasBehaviour(Transform target)
        {
            for (var t = target; t != null && t != transform; t = t.parent)
            {
                foreach (var behaviour in t.GetComponents<MonoBehaviour>())
                {
                    if (behaviour != null) return true;
                }
            }
            return false;
        }
    }
}
