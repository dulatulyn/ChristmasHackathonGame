using System.Collections.Generic;
using UnityEngine;

namespace Christmas.Combat
{
    public class GarlandHookFx : MonoBehaviour
    {
        static readonly Color[] BulbColors =
        {
            new(1f, 0.25f, 0.25f),
            new(1f, 0.85f, 0.3f),
            new(0.3f, 1f, 0.45f),
            new(0.35f, 0.6f, 1f),
        };

        const int Segments = 18;
        const float BulbSpacing = 0.7f;

        Transform owner;
        Transform target;
        Vector3 origin;
        Vector3 end;
        float travel;
        float hold;
        float age;
        LineRenderer line;
        readonly List<Transform> bulbs = new();

        public static void Spawn(Transform owner, Vector3 origin, Vector3 end, Transform target, float travel)
        {
            var go = new GameObject("GarlandHook");
            var fx = go.AddComponent<GarlandHookFx>();
            fx.owner = owner;
            fx.origin = origin;
            fx.end = end;
            fx.target = target;
            fx.travel = Mathf.Max(0.05f, travel);
            fx.hold = target != null ? 0.75f : 0.1f;
            fx.Build();
        }

        void Build()
        {
            line = gameObject.AddComponent<LineRenderer>();
            var lib = FxLibrary.Instance;
            if (lib != null && lib.line != null) line.sharedMaterial = lib.line;
            line.positionCount = Segments;
            line.startWidth = 0.05f;
            line.endWidth = 0.05f;
            line.startColor = new Color(0.12f, 0.35f, 0.15f);
            line.endColor = new Color(0.12f, 0.35f, 0.15f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            int count = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(origin, end) / BulbSpacing), 3, 32);
            for (int i = 0; i < count; i++)
            {
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(bulb.GetComponent<Collider>());
                bulb.transform.SetParent(transform, false);
                bulb.transform.localScale = new Vector3(0.14f, 0.2f, 0.14f);
                var renderer = bulb.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (lib != null && lib.solid != null) renderer.sharedMaterial = lib.solid;
                CombatFx.Tint(renderer, BulbColors[i % BulbColors.Length] * 1.6f);
                bulbs.Add(bulb.transform);
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            Vector3 from = owner != null ? owner.position + Vector3.up * 1.4f : origin;
            Vector3 tip;
            if (age < travel)
            {
                tip = Vector3.Lerp(from, end, age / travel);
            }
            else if (age < travel + hold)
            {
                tip = target != null ? target.position + Vector3.up * 1.1f : end;
            }
            else
            {
                float t = Mathf.Clamp01((age - travel - hold) / 0.25f);
                Vector3 anchor = target != null ? target.position + Vector3.up * 1.1f : end;
                tip = Vector3.Lerp(anchor, from, t);
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            float length = Vector3.Distance(from, tip);
            float sag = Mathf.Min(1.2f, length * 0.08f) * (age < travel ? 0.3f : 1f);
            for (int i = 0; i < Segments; i++)
            {
                float t = i / (float)(Segments - 1);
                line.SetPosition(i, Point(from, tip, sag, t));
            }
            for (int i = 0; i < bulbs.Count; i++)
            {
                float t = (i + 0.5f) / bulbs.Count;
                bulbs[i].position = Point(from, tip, sag, t) + Vector3.down * 0.08f;
                float twinkle = 0.8f + 0.4f * Mathf.Sin(Time.time * 14f + i * 1.7f);
                bulbs[i].localScale = new Vector3(0.14f, 0.2f, 0.14f) * twinkle;
            }
        }

        static Vector3 Point(Vector3 from, Vector3 to, float sag, float t) =>
            Vector3.Lerp(from, to, t) + Vector3.down * (4f * sag * t * (1f - t));
    }
}
