using System.Collections.Generic;
using Christmas.Heroes;
using UnityEngine;

namespace Christmas.Combat
{
    public static class CombatUtil
    {
        public static event System.Action<Vector3, float, float, HeroAvatar> ServerImpact;

        public static void ReportImpact(Vector3 point, float radius, float amount, HeroAvatar attacker) => ServerImpact?.Invoke(point, radius, amount, attacker);

        static readonly RaycastHit[] Hits = new RaycastHit[32];
        static readonly Collider[] Overlaps = new Collider[64];
        static readonly HashSet<HeroAvatar> Processed = new();

        public static HeroAvatar AvatarFrom(Collider collider) =>
            collider != null ? collider.GetComponentInParent<HeroAvatar>() : null;

        public static bool Raycast(Vector3 origin, Vector3 direction, float range, HeroAvatar ignore, out RaycastHit hit) =>
            Cast(origin, direction, range, 0f, ignore, out hit);

        public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float range, HeroAvatar ignore, out RaycastHit hit) =>
            Cast(origin, direction, range, radius, ignore, out hit);

        static bool Cast(Vector3 origin, Vector3 direction, float range, float radius, HeroAvatar ignore, out RaycastHit hit)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, direction, Hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, direction, Hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            hit = default;
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var candidate = Hits[i];
                if (ignore != null && candidate.collider.transform.IsChildOf(ignore.transform)) continue;
                if (candidate.distance <= 0f && candidate.point == Vector3.zero) continue;
                if (candidate.distance >= best) continue;
                best = candidate.distance;
                hit = candidate;
                found = true;
            }
            return found;
        }

        public static Vector3 Spread(Vector3 direction, float degrees, System.Random rng)
        {
            if (degrees <= 0f) return direction;
            float angle = (float)rng.NextDouble() * 360f;
            float radius = Mathf.Sqrt((float)rng.NextDouble()) * degrees;
            Vector3 perpendicular = Vector3.Cross(direction, Vector3.up);
            if (perpendicular.sqrMagnitude < 0.0001f) perpendicular = Vector3.Cross(direction, Vector3.right);
            Vector3 axis = Quaternion.AngleAxis(angle, direction) * perpendicular.normalized;
            return Quaternion.AngleAxis(radius, axis) * direction;
        }

        public static void Explode(Vector3 center, float radius, DamageInfo template, float selfBoost)
        {
            if (radius <= 0f) return;
            ReportImpact(center, radius, template.Amount, template.Attacker);
            int count = Physics.OverlapSphereNonAlloc(center, radius, Overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Processed.Clear();
            for (int i = 0; i < count; i++)
            {
                var target = AvatarFrom(Overlaps[i]);
                if (target == null || !Processed.Add(target) || !target.Health.IsAlive) continue;

                Vector3 body = target.transform.position + Vector3.up * 0.9f;
                Vector3 offset = body - center;
                float falloff = Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(offset.magnitude / radius));

                if (target == template.Attacker)
                {
                    if (selfBoost > 0f)
                    {
                        Vector3 push = offset.sqrMagnitude > 0.01f ? offset.normalized : Vector3.up;
                        push.y = Mathf.Max(push.y, 0.6f);
                        target.Motor.AddImpulseRpc(push.normalized * selfBoost);
                    }
                    continue;
                }

                var info = template;
                info.Amount = template.Amount * falloff;
                info.Point = body;
                info.Direction = offset;
                target.Health.ServerApplyDamage(info);
            }
        }

        public static void HealArea(Vector3 center, float radius, float amount, HeroAvatar healer)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Processed.Clear();
            for (int i = 0; i < count; i++)
            {
                var target = AvatarFrom(Overlaps[i]);
                if (target == null || !Processed.Add(target) || !target.Health.IsAlive) continue;
                if (healer != null && healer.IsEnemyOf(target)) continue;
                target.Health.ServerHeal(amount, healer);
            }
        }
    }
}
