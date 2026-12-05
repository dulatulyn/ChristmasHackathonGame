using UnityEngine;

namespace Christmas.Combat
{
    public enum ProjectileLook : byte
    {
        Ball,
        Shard,
        Needle,
        Nut,
        Bomb,
        Cone,
    }

    public static class CombatFx
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        public static Transform CreateProjectile(ProjectileLook look, Color color, float scale)
        {
            var lib = FxLibrary.Instance;
            var go = GameObject.CreatePrimitive(look == ProjectileLook.Shard || look == ProjectileLook.Needle ? PrimitiveType.Capsule : PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = $"Projectile_{look}";

            var renderer = go.GetComponent<Renderer>();
            if (lib != null && lib.solid != null) renderer.sharedMaterial = lib.solid;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Tint(renderer, color);

            Vector3 size = look switch
            {
                ProjectileLook.Shard => new Vector3(0.12f, 0.3f, 0.12f),
                ProjectileLook.Needle => new Vector3(0.06f, 0.22f, 0.06f),
                ProjectileLook.Nut => Vector3.one * 0.24f,
                ProjectileLook.Bomb => Vector3.one * 0.55f,
                ProjectileLook.Cone => new Vector3(0.28f, 0.36f, 0.28f),
                _ => Vector3.one * 0.32f,
            };
            go.transform.localScale = size * Mathf.Max(0.1f, scale);

            if (lib != null && lib.line != null)
            {
                var trail = go.AddComponent<TrailRenderer>();
                trail.sharedMaterial = lib.line;
                trail.time = 0.12f;
                trail.startWidth = 0.12f * scale;
                trail.endWidth = 0f;
                trail.startColor = new Color(color.r, color.g, color.b, 0.7f);
                trail.endColor = new Color(color.r, color.g, color.b, 0f);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go.transform;
        }

        public static void Impact(Vector3 point, float radius, Color color)
        {
            Audio.GameAudio.Play(radius >= 2.4f ? Audio.Sfx.Explosion : color.b > color.r + 0.15f ? Audio.Sfx.ImpactIce : Audio.Sfx.ImpactSnow, point, radius >= 2.4f ? 0.9f : 0.45f, radius >= 2.4f ? 55f : 30f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Impact";
            go.transform.position = point;
            var renderer = go.GetComponent<Renderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.glow != null) renderer.sharedMaterial = lib.glow;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fade = go.AddComponent<FxFade>();
            fade.Play(renderer, color, Mathf.Max(0.5f, radius * 2f), radius > 0.5f ? 0.35f : 0.18f);
            FxPool.Puff(point, radius > 0.5f ? 14 : 5, Color.Lerp(color, Color.white, 0.6f), Mathf.Clamp(radius * 0.7f, 0.35f, 2.2f), 3f + radius * 1.5f);
            FxPool.Sparks(point, radius > 0.5f ? 14 : 6, color, 4f + radius);
        }

        public static void Zone(Vector3 point, float radius, Color color, float duration)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Zone";
            go.transform.position = point + Vector3.up * 0.05f;
            go.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
            var renderer = go.GetComponent<Renderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.glow != null) renderer.sharedMaterial = lib.glow;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Tint(renderer, new Color(color.r, color.g, color.b, 0.35f));
            Object.Destroy(go, duration);
        }

        public static void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.06f, float duration = 0.08f)
        {
            var go = new GameObject("Tracer");
            var line = go.AddComponent<LineRenderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.line != null) line.sharedMaterial = lib.line;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
            line.startWidth = width;
            line.endWidth = width * 0.5f;
            line.startColor = color;
            line.endColor = color;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<FxFade>().PlayLine(line, color, duration);
        }

        public static void Tint(Renderer renderer, Color color)
        {
            block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block);
        }
    }

    public class FxFade : MonoBehaviour
    {
        Renderer target;
        LineRenderer line;
        Color color;
        float endScale;
        float duration;
        float age;

        public void Play(Renderer renderer, Color tint, float scale, float time)
        {
            target = renderer;
            color = tint;
            endScale = scale;
            duration = time;
            transform.localScale = Vector3.one * scale * 0.3f;
        }

        public void PlayLine(LineRenderer renderer, Color tint, float time)
        {
            line = renderer;
            color = tint;
            duration = time;
        }

        void Update()
        {
            age += Time.deltaTime;
            float t = duration > 0f ? Mathf.Clamp01(age / duration) : 1f;
            Color faded = new(color.r, color.g, color.b, color.a * (1f - t));

            if (target != null)
            {
                transform.localScale = Vector3.one * Mathf.Lerp(endScale * 0.3f, endScale, 1f - (1f - t) * (1f - t));
                CombatFx.Tint(target, faded);
            }
            if (line != null)
            {
                line.startColor = faded;
                line.endColor = faded;
            }
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
