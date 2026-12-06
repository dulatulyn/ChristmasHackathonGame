using System;
using Christmas.Core;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Combat
{
    public class HeroWeapon : NetworkBehaviour
    {
        const float MaxOriginError = 3f;

        HeroAvatar avatar;
        float nextFireTime;
        float reloadEndTime;
        uint shotCounter;

        public int Ammo { get; private set; }
        public bool Reloading => reloadEndTime > 0f;
        public float ReloadProgress { get; private set; }
        public bool Blocked { get; set; }
        public event Action Fired;
        public event Action FiredVisual;
        public event Action ReloadStarted;

        WeaponStats Stats
        {
            get
            {
                if (avatar.Definition == null) return null;
                return avatar.Abilities != null && avatar.Abilities.TryGetWeaponOverride(out var overrideStats) ? overrideStats : avatar.Definition.primary;
            }
        }

        bool IsOverridden => avatar.Abilities != null && avatar.Abilities.TryGetWeaponOverride(out _);
        public WeaponStats CurrentStats => Stats;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        public override void OnNetworkSpawn()
        {
            if (IsOwner) Refill();
            avatar.Health.DeadChanged += OnDeadChanged;
        }

        public override void OnNetworkDespawn()
        {
            avatar.Health.DeadChanged -= OnDeadChanged;
        }

        void OnDeadChanged(bool dead)
        {
            if (!dead && IsOwner) Refill();
        }

        public void Refill()
        {
            Ammo = Stats != null ? Stats.magazineSize : 0;
            reloadEndTime = 0f;
            ReloadProgress = 0f;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner || Stats == null) return;
            TickReload();
            if (avatar.AiControlled || !CanAct()) return;

            if (GameInput.ReloadPressed) StartReload();
            if (GameInput.FireHeld && !Blocked && !avatar.Abilities.BlocksWeapon) TryFire(AimSolver.LocalAimPoint(avatar, Stats.range));
        }

        public bool CanAct() => avatar.Health.IsAlive && !avatar.Status.Stunned.Value && !GameMode.MatchManager.CombatLocked;

        public bool TryFire(Vector3 aimPoint)
        {
            var stats = Stats;
            if (stats == null || Time.time < nextFireTime || (Reloading && !IsOverridden) || !CanAct()) return false;
            if (!stats.HasInfiniteAmmo && Ammo <= 0)
            {
                StartReload();
                return false;
            }

            nextFireTime = Time.time + stats.FireInterval;
            if (!stats.HasInfiniteAmmo) Ammo--;
            Vector3 origin = avatar.AimOrigin.position;
            Vector3 direction = (aimPoint - origin).normalized;
            FireRpc(origin, direction, ++shotCounter);
            Fired?.Invoke();
            if (!stats.HasInfiniteAmmo && Ammo <= 0) StartReload();
            return true;
        }

        public void StartReload()
        {
            var stats = Stats;
            if (stats == null || stats.HasInfiniteAmmo || Reloading || Ammo >= stats.magazineSize) return;
            reloadEndTime = Time.time + stats.reloadTime;
            ReloadFxRpc();
        }

        [Rpc(SendTo.Everyone)]
        void ReloadFxRpc() => ReloadStarted?.Invoke();

        void TickReload()
        {
            if (!Reloading) return;
            float duration = Mathf.Max(0.01f, Stats.reloadTime);
            ReloadProgress = 1f - Mathf.Clamp01((reloadEndTime - Time.time) / duration);
            if (Time.time < reloadEndTime) return;
            Ammo = Stats.magazineSize;
            reloadEndTime = 0f;
            ReloadProgress = 0f;
        }

        [Rpc(SendTo.Server)]
        void FireRpc(Vector3 origin, Vector3 direction, uint seed)
        {
            var stats = Stats;
            if (stats == null || !CanAct()) return;
            if ((origin - avatar.AimOrigin.position).sqrMagnitude > MaxOriginError * MaxOriginError) origin = avatar.AimOrigin.position;
            avatar.Health.MarkCombat();
            ServerShoot(stats, origin, direction.normalized, seed);
            FiredFxRpc();
            if (avatar.Abilities.State.Value == HeroState.Sniper) avatar.Abilities.ServerConsumeCharge();
        }

        void ServerShoot(WeaponStats stats, Vector3 origin, Vector3 direction, uint seed)
        {
            var rng = new System.Random(unchecked((int)(seed * 7919u + (uint)NetworkObjectId)));
            var template = new DamageInfo { Amount = stats.damage, Attacker = avatar, Knockback = stats.knockback };

            switch (stats.fireMode)
            {
                case FireMode.Hitscan:
                case FireMode.Beam:
                {
                    var ends = new Vector3[stats.pelletsPerShot];
                    for (int i = 0; i < ends.Length; i++)
                    {
                        Vector3 dir = CombatUtil.Spread(direction, stats.spreadDegrees, rng);
                        if (CombatUtil.Raycast(origin, dir, stats.range, avatar, out var hit))
                        {
                            ends[i] = hit.point;
                            var target = CombatUtil.AvatarFrom(hit.collider);
                            var info = template;
                            info.Point = hit.point;
                            info.Direction = dir;
                            if (stats.splashRadius > 0f) CombatUtil.Explode(hit.point, stats.splashRadius, info, stats.selfBoost);
                            else if (target != null) target.Health.ServerApplyDamage(info);
                            else CombatUtil.ReportImpact(hit.point, 0f, info.Amount, avatar);
                        }
                        else
                        {
                            ends[i] = origin + dir * stats.range;
                        }
                    }
                    TracerRpc(origin, ends, stats.damage >= 80f ? 0.18f : 0.06f);
                    break;
                }
                default:
                {
                    bool lobbed = stats.fireMode == FireMode.Lobbed;
                    float gravityScale = lobbed ? Mathf.Max(1f, stats.projectileGravity) : stats.projectileGravity;
                    for (int i = 0; i < stats.pelletsPerShot; i++)
                    {
                        Vector3 dir = CombatUtil.Spread(direction, stats.spreadDegrees, rng);
                        var spec = new ProjectileSpec
                        {
                            Origin = origin + dir * 0.6f,
                            Velocity = dir * Mathf.Max(1f, stats.projectileSpeed),
                            Gravity = Physics.gravity.y * gravityScale,
                            Radius = 0.12f,
                            Lifetime = lobbed ? 6f : stats.range / Mathf.Max(1f, stats.projectileSpeed),
                            Scale = 1f,
                            Look = LookFor(avatar.Hero.Value),
                            Color = avatar.Definition.color,
                            OwnerId = NetworkObjectId,
                        };
                        var payload = new ProjectilePayload { Damage = template, SplashRadius = stats.splashRadius, SelfBoost = stats.selfBoost };
                        LaunchProjectile(spec, payload);
                    }
                    break;
                }
            }
        }

        public void LaunchProjectile(ProjectileSpec spec, ProjectilePayload payload)
        {
            ProjectileSystem.Instance.ServerLaunch(spec, avatar, payload, IsClient);
            ProjectileVisualRpc(spec);
        }

        [Rpc(SendTo.NotServer)]
        void ProjectileVisualRpc(ProjectileSpec spec) => ProjectileSystem.Instance.LaunchVisual(spec);

        [Rpc(SendTo.ClientsAndHost)]
        void TracerRpc(Vector3 origin, Vector3[] ends, float width)
        {
            Color color = avatar.Definition != null ? avatar.Definition.color : Color.white;
            Vector3 from = avatar.Muzzle != null ? avatar.Muzzle.position : origin;
            foreach (var end in ends) CombatFx.Tracer(from, end, color, width, width > 0.1f ? 0.25f : 0.08f);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void FiredFxRpc() => FiredVisual?.Invoke();

        [Rpc(SendTo.ClientsAndHost)]
        public void ImpactFxRpc(Vector3 point, float radius, Color32 color) => CombatFx.Impact(point, radius, color);

        public static ProjectileLook LookFor(HeroId hero) => hero switch
        {
            HeroId.Nutcracker => ProjectileLook.Nut,
            HeroId.SnowMaiden => ProjectileLook.Shard,
            HeroId.DedMoroz => ProjectileLook.Shard,
            HeroId.ChristmasTree => ProjectileLook.Needle,
            _ => ProjectileLook.Ball,
        };
    }
}
