using System.Collections.Generic;
using Christmas.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.GameMode
{
    public class SnowField : MonoBehaviour
    {
        public const float Cell = 0.5f;
        public const float SnowHeight = 0.2f;
        const int ChunkCells = 16;
        const float RefillPerSecond = 1f / 75f;
        const float RefillStep = 1.5f;

        public static SnowField Instance { get; private set; }

        public float radius = 44f;
        public float lakeRadius = 9f;
        public float warmRadius = 7f;
        public Transform[] bases = new Transform[3];
        public Transform[] bonfires = new Transform[0];
        public Material snowMaterial;
        public Material ballMaterial;
        public Material BallMaterial => ballMaterial != null ? ballMaterial : snowMaterial;

        float[] depth;
        int size;
        float half;
        bool[] dirty;
        int chunks;
        Mesh[] meshes;
        Vector3[][] vertexCache;
        Vector3[][] normalCache;
        bool built;
        float refillTimer;

        public Vector3 Center => transform.position;
        public int Size => size;

        void Awake()
        {
            Instance = this;
            half = radius + 2f;
            size = Mathf.CeilToInt(half * 2f / Cell);
            chunks = Mathf.CeilToInt(size / (float)ChunkCells);
            depth = new float[(size + 1) * (size + 1)];
            dirty = new bool[chunks * chunks];
            ResetSnow();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetSnow()
        {
            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= size; x++)
                depth[z * (size + 1) + x] = Capacity(x, z);
            MarkAll();
        }

        float Capacity(int x, int z)
        {
            float wx = x * Cell - half;
            float wz = z * Cell - half;
            float distance = Mathf.Sqrt(wx * wx + wz * wz);
            if (distance > radius + 1.5f) return -1f;
            if (distance < lakeRadius + 0.3f) return 0f;
            return 1f;
        }

        public bool Inside(Vector3 world)
        {
            Vector3 local = world - Center;
            local.y = 0f;
            return local.magnitude < radius;
        }

        public bool OnLake(Vector3 world)
        {
            Vector3 local = world - Center;
            local.y = 0f;
            return local.magnitude < lakeRadius;
        }

        public float WarmAt(Vector3 world)
        {
            float best = 0f;
            foreach (var fire in bonfires)
            {
                if (fire == null) continue;
                Vector3 offset = world - fire.position;
                offset.y = 0f;
                float distance = offset.magnitude;
                if (distance < warmRadius) best = Mathf.Max(best, 1f - distance / warmRadius);
            }
            return best;
        }

        public Vector3 BasePosition(int index)
        {
            if (index >= 0 && index < bases.Length && bases[index] != null) return bases[index].position;
            float angle = index * Mathf.PI * 2f / 3f;
            return Center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius * 0.7f;
        }

        public float DepthAt(Vector3 world)
        {
            Vector3 local = world - Center;
            int x = Mathf.RoundToInt((local.x + half) / Cell);
            int z = Mathf.RoundToInt((local.z + half) / Cell);
            if (x < 0 || z < 0 || x > size || z > size) return 0f;
            return Mathf.Max(0f, depth[z * (size + 1) + x]);
        }

        public float SnowAlong(Vector3 from, Vector3 direction, float length, float width)
        {
            float total = 0f;
            int samples = 6;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized * width * 0.5f;
            for (int i = 1; i <= samples; i++)
            {
                Vector3 point = from + direction * (length * i / samples);
                if (!Inside(point)) return total - 2f;
                total += DepthAt(point) + DepthAt(point + side) + DepthAt(point - side);
            }
            return total / (samples * 3f);
        }

        public float Carve(Vector3 world, float patchRadius)
        {
            Vector3 local = world - Center;
            int minX = Mathf.Max(0, Mathf.FloorToInt((local.x - patchRadius + half) / Cell));
            int maxX = Mathf.Min(size, Mathf.CeilToInt((local.x + patchRadius + half) / Cell));
            int minZ = Mathf.Max(0, Mathf.FloorToInt((local.z - patchRadius + half) / Cell));
            int maxZ = Mathf.Min(size, Mathf.CeilToInt((local.z + patchRadius + half) / Cell));
            float removed = 0f;
            float r2 = patchRadius * patchRadius;
            for (int z = minZ; z <= maxZ; z++)
            {
                float dz = z * Cell - half - local.z;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x * Cell - half - local.x;
                    if (dx * dx + dz * dz > r2) continue;
                    int i = z * (size + 1) + x;
                    if (depth[i] <= 0f) continue;
                    removed += depth[i];
                    depth[i] = 0f;
                    MarkVertex(x, z);
                }
            }
            return removed * Cell * Cell * SnowHeight;
        }

        void MarkVertex(int x, int z)
        {
            int cx = Mathf.Min(chunks - 1, x / ChunkCells);
            int cz = Mathf.Min(chunks - 1, z / ChunkCells);
            for (int oz = -1; oz <= 1; oz++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int nx = cx + ox;
                int nz = cz + oz;
                if (nx < 0 || nz < 0 || nx >= chunks || nz >= chunks) continue;
                int vx = x - nx * ChunkCells;
                int vz = z - nz * ChunkCells;
                if (vx < -1 || vz < -1 || vx > ChunkCells + 1 || vz > ChunkCells + 1) continue;
                dirty[nz * chunks + nx] = true;
            }
        }

        void MarkAll()
        {
            for (int i = 0; i < dirty.Length; i++) dirty[i] = true;
        }

        public void Tick(float dt)
        {
            refillTimer += dt;
            if (refillTimer < RefillStep) return;
            float amount = refillTimer * RefillPerSecond;
            refillTimer = 0f;
            bool changed = false;
            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= size; x++)
            {
                int i = z * (size + 1) + x;
                float value = depth[i];
                if (value < 0f || value >= 1f) continue;
                float cap = Capacity(x, z);
                if (cap <= 0f) continue;
                depth[i] = Mathf.Min(cap, value + amount);
                changed = true;
            }
            if (changed) MarkAll();
        }

        void LateUpdate()
        {
            if (Application.isBatchMode) return;
            var match = MatchManager.Instance;
            bool active = match != null && match.IsSpawned && MatchManager.IsSnowball;
            if (!active) return;
            if (!match.IsServer) Tick(Time.deltaTime);
            if (!built) BuildMeshes();
            for (int c = 0; c < dirty.Length; c++)
            {
                if (!dirty[c]) continue;
                dirty[c] = false;
                UpdateChunk(c);
            }
        }

        void BuildMeshes()
        {
            built = true;
            meshes = new Mesh[chunks * chunks];
            vertexCache = new Vector3[chunks * chunks][];
            normalCache = new Vector3[chunks * chunks][];
            var root = new GameObject("SnowLayer").transform;
            root.SetParent(transform, false);
            int verts = ChunkCells + 1;
            var triangles = new List<int>();
            for (int z = 0; z < ChunkCells; z++)
            for (int x = 0; x < ChunkCells; x++)
            {
                int a = z * verts + x;
                triangles.AddRange(new[] { a, a + verts, a + 1, a + 1, a + verts, a + verts + 1 });
            }
            var uv = new Vector2[verts * verts];
            for (int c = 0; c < meshes.Length; c++)
            {
                int cx = c % chunks;
                int cz = c / chunks;
                if (!ChunkInside(cx, cz)) continue;
                var mesh = new Mesh { name = $"Snow_{cx}_{cz}" };
                mesh.MarkDynamic();
                var vertices = new Vector3[verts * verts];
                for (int z = 0; z < verts; z++)
                for (int x = 0; x < verts; x++)
                {
                    int gx = cx * ChunkCells + x;
                    int gz = cz * ChunkCells + z;
                    vertices[z * verts + x] = new Vector3(gx * Cell - half, 0f, gz * Cell - half);
                    uv[z * verts + x] = new Vector2(gx * Cell * 0.25f, gz * Cell * 0.25f);
                }
                mesh.vertices = vertices;
                mesh.uv = uv;
                mesh.SetTriangles(triangles, 0);
                mesh.bounds = new Bounds(new Vector3((cx + 0.5f) * ChunkCells * Cell - half, 0.2f, (cz + 0.5f) * ChunkCells * Cell - half), new Vector3(ChunkCells * Cell + 1f, 2f, ChunkCells * Cell + 1f));
                meshes[c] = mesh;
                vertexCache[c] = vertices;
                normalCache[c] = new Vector3[verts * verts];
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = snowMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                dirty[c] = true;
            }
        }

        bool ChunkInside(int cx, int cz)
        {
            float x0 = cx * ChunkCells * Cell - half;
            float z0 = cz * ChunkCells * Cell - half;
            float x1 = x0 + ChunkCells * Cell;
            float z1 = z0 + ChunkCells * Cell;
            float nx = Mathf.Clamp(0f, x0, x1);
            float nz = Mathf.Clamp(0f, z0, z1);
            return nx * nx + nz * nz < (radius + 2f) * (radius + 2f);
        }

        float Height(int x, int z)
        {
            x = Mathf.Clamp(x, 0, size);
            z = Mathf.Clamp(z, 0, size);
            float d = depth[z * (size + 1) + x];
            return d < 0f ? -0.6f : d <= 0.02f ? -0.06f : d * SnowHeight - 0.03f;
        }

        void UpdateChunk(int c)
        {
            var mesh = meshes[c];
            if (mesh == null) return;
            int cx = c % chunks;
            int cz = c / chunks;
            int verts = ChunkCells + 1;
            var vertices = vertexCache[c];
            var normals = normalCache[c];
            for (int z = 0; z < verts; z++)
            for (int x = 0; x < verts; x++)
            {
                int gx = cx * ChunkCells + x;
                int gz = cz * ChunkCells + z;
                int i = z * verts + x;
                vertices[i].y = Height(gx, gz);
                float hl = Height(gx - 1, gz);
                float hr = Height(gx + 1, gz);
                float hd = Height(gx, gz - 1);
                float hu = Height(gx, gz + 1);
                normals[i] = new Vector3(hl - hr, Cell * 2f, hd - hu).normalized;
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
        }
    }
}
