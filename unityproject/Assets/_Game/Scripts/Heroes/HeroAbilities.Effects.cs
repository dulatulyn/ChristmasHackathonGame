using System;
using System.Collections;
using Christmas.Combat;
using Christmas.Core;
using UnityEngine;

namespace Christmas.Heroes
{
    public partial class HeroAbilities
    {
        static readonly Color SnowWhite = new(0.95f, 0.97f, 1f);
        static readonly Color IceBlue = new(0.6f, 0.85f, 1f);
        static readonly Color PineBrown = new(0.45f, 0.28f, 0.15f);
        static readonly Color HealGreen = new(0.3f, 1f, 0.45f);
        static readonly Color GarlandGold = new(1f, 0.85f, 0.3f);
        static readonly Color MouseGrey = new(0.55f, 0.52f, 0.55f);

        bool OwnerPreActivate(AbilitySlot slot, Vector3 origin, Vector3 aimPoint)
        {
            var stats = Def.GetAbility(slot);
            switch (avatar.Hero.Value, slot)
            {
                case (HeroId.MouseKing, AbilitySlot.Ability1):
                    avatar.Motor.AddImpulse(Flat(avatar.transform.forward) * stats.speed + Vector3.up * 2f);
                    return true;

                case (HeroId.SnowMaiden, AbilitySlot.Ability2):
                    var cam = avatar.IsBot.Value ? null : ThirdPersonCamera.Instance;
                    Ray ray = cam != null ? cam.AimRay : new Ray(origin, (aimPoint - origin).normalized);
                    float reach = stats.range + (cam != null ? Vector3.Distance(cam.transform.position, origin) : 0f);
                    if (!CombatUtil.Raycast(ray.origin, ray.direction, reach, avatar, out var hit)) return false;
                    if (Vector3.Distance(origin, hit.point) > stats.range) return false;
                    avatar.Motor.StartPull(hit.point, stats.speed, 1.3f);
                    return true;

                case (HeroId.Snowman, AbilitySlot.Ability1):
                    Vector3 look = AimDirection(origin, aimPoint);
                    avatar.Motor.AddImpulse(Flat(look) * stats.knockback + Vector3.up * stats.knockback * 0.7f);
                    return true;

                default:
                    return true;
            }

            Vector3 AimDirection(Vector3 from, Vector3 to)
            {
                Vector3 dir = to - from;
                return dir.sqrMagnitude > 0.01f ? dir.normalized : avatar.transform.forward;
            }
        }

        void ServerActivate(AbilitySlot slot, Vector3 origin, Vector3 aimPoint)
        {
            var stats = Def.GetAbility(slot);
            switch (avatar.Hero.Value, slot)
            {
                case (HeroId.Nutcracker, AbilitySlot.Ability1):
                    Burst(avatar.transform.position + Vector3.up + Flat(avatar.transform.forward) * stats.range * 0.6f, stats, Def.color);
                    break;
                case (HeroId.Nutcracker, AbilitySlot.Ability2):
                    Lob(stats, origin, aimPoint, ProjectileLook.Bomb, new Color(0.3f, 0.25f, 0.2f), 1f, null);
                    break;
                case (HeroId.Nutcracker, AbilitySlot.Ultimate):
                    ServerBeginState(HeroState.Barrage, stats.duration);
                    break;

                case (HeroId.MouseKing, AbilitySlot.Ability1):
                    StartCoroutine(Delayed(0.18f, () => Burst(avatar.transform.position + Vector3.up + Flat(avatar.transform.forward) * 1.4f, WithRadius(stats, 1.8f), Def.color)));
                    break;
                case (HeroId.MouseKing, AbilitySlot.Ability2):
                    Throw(stats, origin, aimPoint, ProjectileLook.Bomb, SnowWhite, 1.6f, 0.35f);
                    break;
                case (HeroId.MouseKing, AbilitySlot.Ultimate):
                    MouseHorde(stats);
                    break;

                case (HeroId.SnowMaiden, AbilitySlot.Ability1):
                    Lob(stats, origin, aimPoint, ProjectileLook.Ball, IceBlue, 0.9f, null);
                    break;
                case (HeroId.SnowMaiden, AbilitySlot.Ability2):
                    RopeFxRpc(aimPoint, 0.8f);
                    break;
                case (HeroId.SnowMaiden, AbilitySlot.Ultimate):
                    ServerBeginState(HeroState.Sniper, stats.duration, Mathf.Max(1, stats.count));
                    break;

                case (HeroId.DedMoroz, AbilitySlot.Ability1):
                    IceWave(stats, origin, aimPoint);
                    break;
                case (HeroId.DedMoroz, AbilitySlot.Ability2):
                    Lob(stats, origin, aimPoint, ProjectileLook.Bomb, SnowWhite, 1.3f, null);
                    break;
                case (HeroId.DedMoroz, AbilitySlot.Ultimate):
                    ServerBeginState(HeroState.Sleigh, stats.duration);
                    break;

                case (HeroId.ChristmasTree, AbilitySlot.Ability1):
                    Lob(stats, origin, aimPoint, ProjectileLook.Cone, PineBrown, 1.4f, (point, _) => StartCoroutine(HealZone(point, stats)));
                    break;
                case (HeroId.ChristmasTree, AbilitySlot.Ability2):
                    GarlandHook(stats, origin, aimPoint);
                    break;
                case (HeroId.ChristmasTree, AbilitySlot.Ultimate):
                    BeamTarget.Value = aimPoint;
                    ServerBeginState(HeroState.Laser, stats.duration);
                    break;

                case (HeroId.Snowman, AbilitySlot.Ability1):
                    Burst(avatar.transform.position + Vector3.up * 0.5f, stats, SnowWhite);
                    break;
                case (HeroId.Snowman, AbilitySlot.Ability2):
                    ServerBeginState(HeroState.Snowdrift, stats.duration);
                    break;
                case (HeroId.Snowman, AbilitySlot.Ultimate):
                    ServerBeginState(HeroState.GiantBall, stats.duration);
                    break;
            }
        }

        void Burst(Vector3 center, AbilityStats stats, Color color)
        {
            var info = DamageInfo.FromAbility(stats, avatar, stats.damage);
            info.Knockback = 0f;
            CombatUtil.Explode(center, stats.radius, info, 0f);
            avatar.Weapon.ImpactFxRpc(center, stats.radius, color);
        }

        void Lob(AbilityStats stats, Vector3 origin, Vector3 aimPoint, ProjectileLook look, Color color, float scale, Action<Vector3, HeroAvatar> onImpact)
        {
            float gravity = Physics.gravity.y;
            Vector3 target = ClampRange(origin, aimPoint, stats.range);
            var spec = new ProjectileSpec
            {
                Origin = origin + Vector3.up * 0.3f,
                Velocity = BallisticVelocity(origin + Vector3.up * 0.3f, target, Mathf.Max(8f, stats.speed), gravity),
                Gravity = gravity,
                Radius = 0.2f,
                Lifetime = 5f,
                Scale = scale,
                Look = look,
                Color = color,
                OwnerId = NetworkObjectId,
            };
            var payload = new ProjectilePayload
            {
                Damage = DamageInfo.FromAbility(stats, avatar, stats.damage),
                SplashRadius = stats.radius,
                ExplodeOnExpire = true,
                OnImpact = onImpact,
            };
            avatar.Weapon.LaunchProjectile(spec, payload);
        }

        void Throw(AbilityStats stats, Vector3 origin, Vector3 aimPoint, ProjectileLook look, Color color, float scale, float gravityScale)
        {
            Vector3 dir = (aimPoint - origin).normalized;
            var spec = new ProjectileSpec
            {
                Origin = origin + dir * 0.8f,
                Velocity = dir * Mathf.Max(5f, stats.speed),
                Gravity = Physics.gravity.y * gravityScale,
                Radius = 0.35f * scale,
                Lifetime = Mathf.Max(0.5f, stats.range / Mathf.Max(5f, stats.speed)),
                Scale = scale,
                Look = look,
                Color = color,
                OwnerId = NetworkObjectId,
            };
            var payload = new ProjectilePayload
            {
                Damage = DamageInfo.FromAbility(stats, avatar, stats.damage),
                SplashRadius = stats.radius,
            };
            avatar.Weapon.LaunchProjectile(spec, payload);
        }

        void MouseHorde(AbilityStats stats)
        {
            int count = Mathf.Max(1, stats.count);
            Vector3 forward = Flat(avatar.transform.forward);
            Vector3 start = avatar.transform.position + Vector3.up * 0.4f + forward * 0.8f;
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? Mathf.Lerp(-25f, 25f, i / (float)(count - 1)) : 0f;
                Vector3 dir = Quaternion.Euler(0f, angle + UnityEngine.Random.Range(-3f, 3f), 0f) * forward;
                float speed = stats.speed * UnityEngine.Random.Range(0.85f, 1.15f);
                var spec = new ProjectileSpec
                {
                    Origin = start + Quaternion.Euler(0f, 90f, 0f) * forward * (angle / 25f),
                    Velocity = dir * speed,
                    Gravity = 0f,
                    Radius = 0.3f,
                    Lifetime = stats.range / Mathf.Max(1f, speed),
                    Scale = 0.9f,
                    Look = ProjectileLook.Ball,
                    Color = MouseGrey,
                    OwnerId = NetworkObjectId,
                };
                var payload = new ProjectilePayload { Damage = DamageInfo.FromAbility(stats, avatar, stats.damage) };
                avatar.Weapon.LaunchProjectile(spec, payload);
            }
        }

        void IceWave(AbilityStats stats, Vector3 origin, Vector3 aimPoint)
        {
            Vector3 forward = Flat(aimPoint - origin);
            if (forward.sqrMagnitude < 0.01f) forward = Flat(avatar.transform.forward);
            Vector3 feet = avatar.transform.position + Vector3.up;

            foreach (var other in HeroAvatar.All)
            {
                if (!avatar.IsEnemyOf(other) || !other.Health.IsAlive) continue;
                Vector3 offset = other.transform.position + Vector3.up - feet;
                if (offset.magnitude > stats.range) continue;
                if (Vector3.Angle(forward, Flat(offset)) > 35f) continue;
                if (CombatUtil.Raycast(feet, offset.normalized, offset.magnitude, avatar, out var hit) && CombatUtil.AvatarFrom(hit.collider) != other) continue;

                var info = DamageInfo.FromAbility(stats, avatar, stats.damage);
                info.Point = other.transform.position + Vector3.up;
                info.Direction = offset;
                other.Health.ServerApplyDamage(info);
            }

            for (int i = 1; i <= 4; i++)
                avatar.Weapon.ImpactFxRpc(feet + forward * (stats.range * i / 4f) - Vector3.up * 0.5f, stats.radius * (0.4f + i * 0.15f), IceBlue);
        }

        void GarlandHook(AbilityStats stats, Vector3 origin, Vector3 aimPoint)
        {
            Vector3 dir = (aimPoint - origin).normalized;
            Vector3 end = origin + dir * stats.range;
            HeroAvatar target = null;
            if (CombatUtil.SphereCast(origin, Mathf.Max(0.3f, stats.radius), dir, stats.range, avatar, out var hit))
            {
                end = hit.point;
                var hitAvatar = CombatUtil.AvatarFrom(hit.collider);
                if (hitAvatar != null && avatar.IsEnemyOf(hitAvatar) && hitAvatar.Health.IsAlive) target = hitAvatar;
            }
            float travel = Vector3.Distance(origin, end) / Mathf.Max(10f, stats.speed);
            HookFxRpc(origin, end, target != null ? target.NetworkObjectId : ulong.MaxValue, travel);
            if (target != null) StartCoroutine(Delayed(travel, () => PullTarget(target, stats)));
        }

        void PullTarget(HeroAvatar target, AbilityStats stats)
        {
            if (target == null || !target.IsSpawned || !target.Health.IsAlive || !avatar.Health.IsAlive) return;
            var info = DamageInfo.FromAbility(stats, avatar, stats.damage);
            info.Status = StatusEffect.None;
            info.Point = target.transform.position + Vector3.up;
            info.Direction = avatar.transform.position - target.transform.position;
            target.Health.ServerApplyDamage(info);
            Vector3 destination = avatar.transform.position + Flat(avatar.transform.forward) * 1.8f + Vector3.up;
            float pullTime = Mathf.Clamp(Vector3.Distance(target.transform.position, destination) / 24f, 0.2f, 0.9f);
            target.Motor.PullRpc(destination, 24f, pullTime);
            if (stats.statusDuration > 0f)
                StartCoroutine(Delayed(pullTime, () =>
                {
                    if (target != null && target.IsSpawned && target.Health.IsAlive)
                        target.Status.ServerApply(StatusEffect.Stun, stats.statusStrength, stats.statusDuration, avatar, 0f);
                }));
        }

        IEnumerator HealZone(Vector3 point, AbilityStats stats)
        {
            ZoneFxRpc(point, stats.radius, stats.duration, HealGreen);
            const float tick = 0.25f;
            float elapsed = 0f;
            while (elapsed < stats.duration)
            {
                CombatUtil.HealArea(point, stats.radius, stats.healPerSecond * tick, avatar);
                yield return new WaitForSeconds(tick);
                elapsed += tick;
            }
        }

        static IEnumerator Delayed(float delay, Action action)
        {
            yield return new WaitForSeconds(delay);
            action();
        }

        static AbilityStats WithRadius(AbilityStats source, float radius)
        {
            var copy = source.Clone();
            copy.radius = radius;
            return copy;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }

        static Vector3 ClampRange(Vector3 origin, Vector3 target, float range)
        {
            if (range <= 0f) return target;
            Vector3 offset = target - origin;
            return offset.magnitude > range ? origin + offset.normalized * range : target;
        }

        static Vector3 BallisticVelocity(Vector3 from, Vector3 to, float speed, float gravity)
        {
            Vector3 delta = to - from;
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float time = Mathf.Clamp(horizontal / speed, 0.45f, 2.2f);
            Vector3 velocity = delta / time;
            velocity.y = delta.y / time - 0.5f * gravity * time;
            return velocity;
        }
    }
}
