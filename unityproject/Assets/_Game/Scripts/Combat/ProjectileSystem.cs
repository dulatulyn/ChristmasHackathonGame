using System;
using System.Collections.Generic;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Combat
{
    public struct ProjectileSpec : INetworkSerializable
    {
        public Vector3 Origin;
        public Vector3 Velocity;
        public float Gravity;
        public float Radius;
        public float Lifetime;
        public float Scale;
        public ProjectileLook Look;
        public Color32 Color;
        public ulong OwnerId;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Origin);
            serializer.SerializeValue(ref Velocity);
            serializer.SerializeValue(ref Gravity);
            serializer.SerializeValue(ref Radius);
            serializer.SerializeValue(ref Lifetime);
            serializer.SerializeValue(ref Scale);
            serializer.SerializeValue(ref Look);
            serializer.SerializeValue(ref Color);
            serializer.SerializeValue(ref OwnerId);
        }
    }

    public class ProjectilePayload
    {
        public DamageInfo Damage;
        public float SplashRadius;
        public float SelfBoost;
        public bool ExplodeOnExpire;
        public Action<Vector3, HeroAvatar> OnImpact;
    }

    public class ProjectileSystem : MonoBehaviour
    {
        class Flying
        {
            public ProjectileSpec Spec;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Age;
            public HeroAvatar Owner;
            public ProjectilePayload Payload;
            public Transform Visual;
            public Vector3 VisualOffset;
        }

        static ProjectileSystem instance;
        readonly List<Flying> flying = new();

        public static ProjectileSystem Instance
        {
            get
            {
                if (instance == null) instance = new GameObject("ProjectileSystem").AddComponent<ProjectileSystem>();
                return instance;
            }
        }

        public void ServerLaunch(ProjectileSpec spec, HeroAvatar owner, ProjectilePayload payload, bool withVisual)
        {
            Add(spec, owner, payload, withVisual);
        }

        public void LaunchVisual(ProjectileSpec spec)
        {
            HeroAvatar owner = null;
            var manager = NetworkManager.Singleton;
            if (manager != null && manager.SpawnManager != null && manager.SpawnManager.SpawnedObjects.TryGetValue(spec.OwnerId, out var networkObject))
                owner = networkObject.GetComponent<HeroAvatar>();
            Add(spec, owner, null, true);
        }

        void Add(ProjectileSpec spec, HeroAvatar owner, ProjectilePayload payload, bool withVisual)
        {
            Vector3 offset = withVisual && owner != null && owner.Muzzle != null ? owner.Muzzle.position - spec.Origin : Vector3.zero;
            if (offset.sqrMagnitude > 4f) offset = Vector3.zero;
            flying.Add(new Flying
            {
                Spec = spec,
                Position = spec.Origin,
                Velocity = spec.Velocity,
                Owner = owner,
                Payload = payload,
                Visual = withVisual ? CombatFx.CreateProjectile(spec.Look, spec.Color, spec.Scale) : null,
                VisualOffset = offset,
            });
            if (withVisual) flying[^1].Visual.position = spec.Origin + offset;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var p = flying[i];
                p.Age += dt;
                p.Velocity += Vector3.up * (p.Spec.Gravity * dt);
                Vector3 step = p.Velocity * dt;
                float distance = step.magnitude;

                if (distance > 0f && CombatUtil.SphereCast(p.Position, p.Spec.Radius, step / distance, distance, p.Owner, out var hit))
                {
                    Finish(i, hit.point, CombatUtil.AvatarFrom(hit.collider));
                    continue;
                }

                p.Position += step;
                p.VisualOffset = Vector3.Lerp(p.VisualOffset, Vector3.zero, 1f - Mathf.Exp(-10f * dt));
                if (p.Visual != null)
                {
                    p.Visual.position = p.Position + p.VisualOffset;
                    if (p.Velocity.sqrMagnitude > 0.01f) p.Visual.up = p.Velocity.normalized;
                }

                if (p.Age >= p.Spec.Lifetime)
                {
                    if (p.Payload != null && p.Payload.ExplodeOnExpire) Finish(i, p.Position, null);
                    else Remove(i);
                }
            }
        }

        void Finish(int index, Vector3 point, HeroAvatar target)
        {
            var p = flying[index];
            Remove(index);
            if (p.Payload == null) return;

            var damage = p.Payload.Damage;
            damage.Point = point;
            damage.Direction = p.Velocity;

            if (p.Payload.SplashRadius > 0f)
                CombatUtil.Explode(point, p.Payload.SplashRadius, damage, p.Payload.SelfBoost);
            else if (target != null)
                target.Health.ServerApplyDamage(damage);
            else
                CombatUtil.ReportImpact(point, 0.2f, damage.Amount, p.Owner);

            p.Payload.OnImpact?.Invoke(point, target);

            if (p.Owner != null && p.Owner.IsSpawned)
                p.Owner.Weapon.ImpactFxRpc(point, Mathf.Max(0.3f, p.Payload.SplashRadius), p.Spec.Color);
        }

        void Remove(int index)
        {
            var visual = flying[index].Visual;
            if (visual != null) Destroy(visual.gameObject);
            flying.RemoveAt(index);
        }
    }
}
