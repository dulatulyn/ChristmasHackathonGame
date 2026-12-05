using Christmas.Audio;
using Christmas.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Christmas.Heroes
{
    public class HeroFreeze : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color IceTint = new(0.58f, 0.82f, 1f);
        static readonly Color IceColor = new(0.66f, 0.88f, 1f, 0.38f);
        static readonly Color InnerColor = new(0.86f, 0.96f, 1f, 0.16f);
        static readonly Color FrostColor = new(0.95f, 0.98f, 1f, 0.6f);
        static readonly Color EdgeColor = new(0.9f, 0.98f, 1f, 0.85f);
        const float GrowTime = 0.3f;

        HeroAvatar avatar;
        Transform block;
        Renderer[] tinted;
        MaterialPropertyBlock[] saved;
        Vector3 anchor;
        Vector3 size;
        float frozenAt;
        float dropTarget;
        bool frozen;

        public float Drop { get; private set; }
        public bool Frozen => frozen;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void OnDisable() => Release(false);

        void LateUpdate()
        {
            bool dead = avatar.IsSpawned && avatar.Health != null && avatar.Health.IsDead.Value;
            if (dead && !frozen) Freeze();
            else if (!dead && frozen) Release(true);
            if (!frozen) return;

            float t = Time.time - frozenAt;
            Drop = Mathf.Min(dropTarget, 11f * t * t);
            if (avatar.ModelAnimator != null) avatar.ModelAnimator.speed = 0f;
            if (block == null) return;
            block.position = anchor - Vector3.up * Drop;
            float grow = Mathf.Clamp01(t / GrowTime);
            block.localScale = new Vector3(1f, Mathf.Max(0.03f, 1f - (1f - grow) * (1f - grow)), 1f);
        }

        void Freeze()
        {
            frozen = true;
            frozenAt = Time.time;
            anchor = transform.position;
            dropTarget = GroundDistance();
            size = ModelSize();
            if (avatar.ModelAnimator != null) avatar.ModelAnimator.speed = 0f;
            Tint();
            block = BuildBlock();
            Vector3 center = anchor + Vector3.up * size.y * 0.5f;
            GameAudio.Play(Sfx.IceEncase, center, 0.95f, 40f);
            FxPool.Puff(center, 12, new Color(0.86f, 0.95f, 1f), 0.7f, 2.4f);
            FxPool.Sparks(center, 12, new Color(0.62f, 0.9f, 1f), 3.5f);
        }

        void Release(bool shatter)
        {
            if (!frozen) return;
            frozen = false;
            Drop = 0f;
            if (avatar != null && avatar.ModelAnimator != null) avatar.ModelAnimator.speed = 1f;
            Untint();
            if (block == null) return;
            if (shatter) Shatter(block.position + Vector3.up * size.y * 0.5f);
            Destroy(block.gameObject);
            block = null;
        }

        float GroundDistance()
        {
            Vector3 origin = transform.position + Vector3.up * 0.3f;
            var hits = Physics.RaycastAll(origin, Vector3.down, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var hit in hits)
            {
                if (hit.collider.GetComponentInParent<HeroAvatar>() != null) continue;
                best = Mathf.Min(best, hit.distance);
            }
            return best == float.MaxValue ? 0f : Mathf.Max(0f, best - 0.3f);
        }

        Vector3 ModelSize()
        {
            var root = avatar.ModelRoot != null ? avatar.ModelRoot : transform;
            bool any = false;
            Bounds bounds = default;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                if (!any)
                {
                    bounds = r.bounds;
                    any = true;
                }
                else bounds.Encapsulate(r.bounds);
            }
            if (!any) return new Vector3(1f, 1.9f, 1f);
            float width = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 0.75f + 0.3f, 0.95f, 1.7f);
            float height = Mathf.Clamp(bounds.max.y - transform.position.y + 0.18f, 1.1f, 3.2f);
            return new Vector3(width, height, width);
        }

        void Tint()
        {
            var root = avatar.ModelRoot != null ? avatar.ModelRoot : transform;
            tinted = root.GetComponentsInChildren<Renderer>(true);
            saved = new MaterialPropertyBlock[tinted.Length];
            for (int i = 0; i < tinted.Length; i++)
            {
                var r = tinted[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var ice = new MaterialPropertyBlock();
                if (r.HasPropertyBlock())
                {
                    saved[i] = new MaterialPropertyBlock();
                    r.GetPropertyBlock(saved[i]);
                    r.GetPropertyBlock(ice);
                }
                ice.SetColor(BaseColorId, IceTint);
                r.SetPropertyBlock(ice);
            }
        }

        void Untint()
        {
            if (tinted == null) return;
            for (int i = 0; i < tinted.Length; i++)
            {
                var r = tinted[i];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                r.SetPropertyBlock(saved[i]);
            }
            tinted = null;
            saved = null;
        }

        Transform BuildBlock()
        {
            var root = new GameObject("IceBlock").transform;
            root.SetPositionAndRotation(anchor, Quaternion.Euler(0f, transform.eulerAngles.y + Random.Range(-14f, 14f), 0f));
            Vector3 middle = new(0f, size.y * 0.5f, 0f);
            Piece(root, middle, Quaternion.identity, size, IceColor);
            Piece(root, middle, Quaternion.Euler(0f, 45f, 0f), new Vector3(size.x * 0.8f, size.y * 0.96f, size.z * 0.8f), InnerColor);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f + Random.Range(-18f, 18f);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                float s = Random.Range(0.26f, 0.42f) * size.x;
                Vector3 position = dir * size.x * 0.52f + Vector3.up * Random.Range(0.08f, 0.3f) * size.y;
                Piece(root, position, Quaternion.Euler(Random.Range(-25f, 25f), angle, Random.Range(25f, 50f)), new Vector3(s, s * 1.5f, s), IceColor);
            }
            Piece(root, new Vector3(0f, size.y, 0f), Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(0f, 90f), Random.Range(-8f, 8f)), new Vector3(size.x * 0.9f, 0.1f, size.z * 0.9f), FrostColor);
            Edges(root);
            return root;
        }

        void Edges(Transform root)
        {
            var lib = FxLibrary.Instance;
            if (lib == null || lib.line == null) return;
            float x = size.x * 0.5f;
            float z = size.z * 0.5f;
            float y = size.y;
            Vector3[] bottom = { new(-x, 0f, -z), new(x, 0f, -z), new(x, 0f, z), new(-x, 0f, z), new(-x, 0f, -z) };
            Vector3[] top = new Vector3[5];
            for (int i = 0; i < 5; i++) top[i] = bottom[i] + Vector3.up * y;
            Line(root, bottom, lib.line);
            Line(root, top, lib.line);
            for (int i = 0; i < 4; i++) Line(root, new[] { bottom[i], top[i] }, lib.line);
        }

        static void Line(Transform root, Vector3[] points, Material material)
        {
            var go = new GameObject("Edge");
            go.transform.SetParent(root, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.positionCount = points.Length;
            line.SetPositions(points);
            line.startWidth = 0.035f;
            line.endWidth = 0.035f;
            line.startColor = EdgeColor;
            line.endColor = EdgeColor;
            line.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Transform Piece(Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.glow != null) renderer.sharedMaterial = lib.glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            CombatFx.Tint(renderer, color);
            return go.transform;
        }

        void Shatter(Vector3 center)
        {
            GameAudio.Play(Sfx.IceShatter, center, 0.95f, 45f);
            FxPool.Sparks(center, 24, new Color(0.7f, 0.92f, 1f), 7f);
            FxPool.Puff(center, 14, new Color(0.9f, 0.97f, 1f), 1f, 3.5f);
            var lib = FxLibrary.Instance;
            for (int i = 0; i < 14; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.name = "IceShard";
                Vector3 offset = Random.insideUnitSphere;
                offset.Scale(new Vector3(size.x * 0.45f, size.y * 0.45f, size.z * 0.45f));
                go.transform.SetPositionAndRotation(center + offset, Random.rotation);
                go.transform.localScale = new Vector3(Random.Range(0.1f, 0.26f), Random.Range(0.14f, 0.34f), Random.Range(0.08f, 0.2f));
                var renderer = go.GetComponent<Renderer>();
                if (lib != null && lib.glow != null) renderer.sharedMaterial = lib.glow;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                CombatFx.Tint(renderer, new Color(0.78f, 0.93f, 1f, 0.8f));
                var shard = go.AddComponent<IceShard>();
                Vector3 outward = offset;
                outward.y = 0f;
                if (outward.sqrMagnitude < 0.01f) outward = Random.onUnitSphere;
                shard.Velocity = outward.normalized * Random.Range(2.5f, 5.5f) + Vector3.up * Random.Range(2f, 5f);
            }
        }
    }

    public class IceShard : MonoBehaviour
    {
        public Vector3 Velocity;
        Vector3 spin;
        Vector3 startScale;
        float age;

        void Start()
        {
            spin = Random.insideUnitSphere * 720f;
            startScale = transform.localScale;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            age += dt;
            Velocity += Physics.gravity * dt;
            transform.position += Velocity * dt;
            transform.Rotate(spin * dt, Space.Self);
            transform.localScale = startScale * Mathf.Clamp01(1f - (age - 0.55f) / 0.45f);
            if (age >= 1f) Destroy(gameObject);
        }
    }
}
