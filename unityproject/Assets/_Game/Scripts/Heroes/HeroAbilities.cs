using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Heroes
{
    public enum HeroState : byte
    {
        None,
        Barrage,
        Sniper,
        Laser,
        Sleigh,
        GiantBall,
        Snowdrift,
    }

    public partial class HeroAbilities : NetworkBehaviour
    {
        const float UltSyncInterval = 0.25f;
        const float ContactInterval = 0.2f;
        const float ContactRehit = 0.7f;
        const float LaserTick = 0.2f;

        public readonly NetworkVariable<float> UltCharge = new();
        public readonly NetworkVariable<double> Ability1ReadyAt = new();
        public readonly NetworkVariable<double> Ability2ReadyAt = new();
        public readonly NetworkVariable<HeroState> State = new();
        public readonly NetworkVariable<double> StateEndsAt = new();
        public readonly NetworkVariable<int> StateCharges = new();
        public readonly NetworkVariable<Vector3> BeamTarget = new(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        HeroAvatar avatar;
        float pendingUlt;
        float ultSyncTimer;
        float contactTimer;
        float laserTimer;
        float localLockUntil;
        readonly Dictionary<HeroAvatar, float> contactHits = new();
        WeaponStats barrageWeapon;
        WeaponStats sniperWeapon;

        HeroDefinition Def => avatar.Definition;
        double Now => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        public float UltRequired => Def != null ? Def.ultChargeRequired : 1000f;
        public float UltFraction => Mathf.Clamp01(UltCharge.Value / UltRequired);
        public float UltSecondsLeft => Def != null && Def.ultChargePerSecond > 0f ? Mathf.Max(0f, (UltRequired - UltCharge.Value) / Def.ultChargePerSecond) : 0f;
        public bool UltReady => UltCharge.Value >= UltRequired - 0.01f;
        public bool InState => State.Value != HeroState.None;
        public float StateRemaining => Mathf.Max(0f, (float)(StateEndsAt.Value - Now));
        public bool BlocksWeapon => State.Value is HeroState.Laser or HeroState.Snowdrift;

        public float SpeedMultiplier
        {
            get
            {
                if (Def == null || Def.moveSpeed <= 0f) return 1f;
                return State.Value switch
                {
                    HeroState.Sleigh or HeroState.GiantBall => Def.ultimate.speed / Def.moveSpeed,
                    HeroState.Snowdrift => Def.ability2.speed / Def.moveSpeed,
                    _ => 1f,
                };
            }
        }

        void Awake() => avatar = GetComponent<HeroAvatar>();

        public override void OnNetworkSpawn()
        {
            State.OnValueChanged += OnStateChanged;
            BuildWeaponOverrides();
            ApplyStateVisual(State.Value);
        }

        public override void OnNetworkDespawn()
        {
            State.OnValueChanged -= OnStateChanged;
            ClearStateVisual();
        }

        public float CooldownRemaining(AbilitySlot slot) => slot switch
        {
            AbilitySlot.Ability1 => Mathf.Max(0f, (float)(Ability1ReadyAt.Value - Now)),
            AbilitySlot.Ability2 => Mathf.Max(0f, (float)(Ability2ReadyAt.Value - Now)),
            _ => 0f,
        };

        public float CooldownFraction(AbilitySlot slot)
        {
            if (slot == AbilitySlot.Ultimate) return 1f - UltFraction;
            float cooldown = Def != null ? Def.GetAbility(slot).cooldown : 1f;
            return cooldown > 0f ? Mathf.Clamp01(CooldownRemaining(slot) / cooldown) : 0f;
        }

        public bool TryGetWeaponOverride(out WeaponStats stats)
        {
            stats = State.Value switch
            {
                HeroState.Barrage => barrageWeapon,
                HeroState.Sniper => sniperWeapon,
                _ => null,
            };
            return stats != null;
        }

        void Update()
        {
            if (!IsSpawned || Def == null) return;
            if (IsServer) ServerTick();
            if (IsOwner && !avatar.AiControlled) OwnerTick();
            if (State.Value == HeroState.Laser) UpdateLaserVisual();
            UpdateSlushTrail();
        }

        void OwnerTick()
        {
            var cam = ThirdPersonCamera.Instance;
            if (cam != null && avatar.IsLocalHuman)
            {
                bool aiming = GameInput.AimHeld && avatar.Health.IsAlive;
                cam.FovOverride = State.Value == HeroState.Sniper && aiming ? 20f
                    : avatar.Hero.Value == HeroId.SnowMaiden && aiming && State.Value == HeroState.None ? 40f
                    : 0f;
            }

            if (State.Value == HeroState.Laser) BeamTarget.Value = AimSolver.LocalAimPoint(avatar, Def.ultimate.range);
            if (!CanAct()) return;

            if (GameInput.Ability1Pressed) TryActivate(AbilitySlot.Ability1, AimSolver.LocalAimPoint(avatar, RangeOf(AbilitySlot.Ability1)));
            if (GameInput.Ability2Pressed) TryActivate(AbilitySlot.Ability2, AimSolver.LocalAimPoint(avatar, RangeOf(AbilitySlot.Ability2)));
            if (GameInput.UltimatePressed) TryActivate(AbilitySlot.Ultimate, AimSolver.LocalAimPoint(avatar, RangeOf(AbilitySlot.Ultimate)));
        }

        float RangeOf(AbilitySlot slot)
        {
            float range = Def.GetAbility(slot).range;
            return range > 0f ? range : 30f;
        }

        bool CanAct() => avatar.Health.IsAlive && !avatar.Status.Stunned.Value && !GameMode.MatchManager.CombatLocked;

        public bool CanActivate(AbilitySlot slot)
        {
            if (Def == null || !CanAct() || InState || Time.time < localLockUntil) return false;
            return slot == AbilitySlot.Ultimate ? UltReady : CooldownRemaining(slot) <= 0f;
        }

        public bool TryActivate(AbilitySlot slot, Vector3 aimPoint)
        {
            if (!CanActivate(slot)) return false;
            Vector3 origin = avatar.AimOrigin.position;
            if (!OwnerPreActivate(slot, origin, aimPoint)) return false;
            localLockUntil = Time.time + 0.35f;
            ActivateRpc(slot, origin, aimPoint);
            return true;
        }

        [Rpc(SendTo.Server)]
        void ActivateRpc(AbilitySlot slot, Vector3 origin, Vector3 aimPoint)
        {
            if (Def == null || !CanAct() || InState) return;

            if (slot == AbilitySlot.Ultimate)
            {
                if (!UltReady) return;
                UltCharge.Value = 0f;
                pendingUlt = 0f;
            }
            else
            {
                if (CooldownRemaining(slot) > 0.1f) return;
                double readyAt = Now + Def.GetAbility(slot).cooldown;
                if (slot == AbilitySlot.Ability1) Ability1ReadyAt.Value = readyAt;
                else Ability2ReadyAt.Value = readyAt;
            }

            if ((origin - avatar.AimOrigin.position).sqrMagnitude > 9f) origin = avatar.AimOrigin.position;
            avatar.Health.MarkCombat();
            ServerActivate(slot, origin, aimPoint);
            CastFxRpc(slot);
        }

        public event System.Action<AbilitySlot> Cast;

        [Rpc(SendTo.ClientsAndHost)]
        void CastFxRpc(AbilitySlot slot) => Cast?.Invoke(slot);

        public void ServerSetBeamTarget(Vector3 point)
        {
            if (IsOwner) BeamTarget.Value = point;
        }

        public void ServerResetCooldowns()
        {
            if (!IsServer) return;
            Ability1ReadyAt.Value = 0;
            Ability2ReadyAt.Value = 0;
        }

        void ServerTick()
        {
            if (!InState && avatar.Health.IsAlive) pendingUlt += Def.ultChargePerSecond * Time.deltaTime;

            ultSyncTimer += Time.deltaTime;
            if (ultSyncTimer >= UltSyncInterval && pendingUlt > 0f)
            {
                ultSyncTimer = 0f;
                UltCharge.Value = Mathf.Min(UltRequired, UltCharge.Value + pendingUlt);
                pendingUlt = 0f;
            }

            if (!InState) return;
            if (Now >= StateEndsAt.Value || !avatar.Health.IsAlive)
            {
                ServerEndState();
                return;
            }

            if (State.Value is HeroState.Sleigh or HeroState.GiantBall) ServerContactDamage();
            if (State.Value == HeroState.Laser) ServerLaserDamage();
        }

        public void ServerBeginState(HeroState state, float duration, int charges = 0)
        {
            State.Value = state;
            StateEndsAt.Value = Now + Mathf.Max(0.1f, duration);
            StateCharges.Value = charges;
            contactHits.Clear();
        }

        public void ServerEndState()
        {
            if (!IsServer || State.Value == HeroState.None) return;
            State.Value = HeroState.None;
            StateCharges.Value = 0;
        }

        public void ServerConsumeCharge()
        {
            if (!IsServer || StateCharges.Value <= 0) return;
            StateCharges.Value--;
            if (StateCharges.Value <= 0) ServerEndState();
        }

        void ServerContactDamage()
        {
            contactTimer += Time.deltaTime;
            if (contactTimer < ContactInterval) return;
            contactTimer = 0f;

            var stats = Def.ultimate;
            Vector3 center = avatar.transform.position + Vector3.up;
            float radius = Mathf.Max(1.2f, stats.radius);
            foreach (var other in HeroAvatar.All)
            {
                if (!avatar.IsEnemyOf(other) || !other.Health.IsAlive) continue;
                Vector3 offset = other.transform.position + Vector3.up - center;
                if (offset.sqrMagnitude > radius * radius) continue;
                if (contactHits.TryGetValue(other, out float last) && Time.time - last < ContactRehit) continue;
                contactHits[other] = Time.time;

                var info = DamageInfo.FromAbility(stats, avatar, stats.damage);
                info.Point = other.transform.position + Vector3.up;
                info.Direction = offset;
                other.Health.ServerApplyDamage(info);
            }
        }

        void ServerLaserDamage()
        {
            laserTimer += Time.deltaTime;
            if (laserTimer < LaserTick) return;
            laserTimer = 0f;

            var stats = Def.ultimate;
            var info = DamageInfo.FromAbility(stats, avatar, stats.damage * LaserTick);
            CombatUtil.Explode(BeamTarget.Value, Mathf.Max(1.2f, stats.radius * 2f), info, 0f);
        }

        void BuildWeaponOverrides()
        {
            if (Def == null) return;
            var ult = Def.ultimate;
            barrageWeapon = new WeaponStats
            {
                name = ult.name,
                fireMode = FireMode.Projectile,
                damage = ult.damage,
                shotsPerSecond = ult.duration > 0f && ult.count > 0 ? ult.count / ult.duration : 15f,
                magazineSize = 0,
                range = Mathf.Max(10f, ult.range),
                projectileSpeed = Mathf.Max(10f, ult.speed),
                splashRadius = ult.radius,
                spreadDegrees = 3f,
            };
            sniperWeapon = new WeaponStats
            {
                name = ult.name,
                fireMode = FireMode.Hitscan,
                damage = ult.damage,
                shotsPerSecond = 0.8f,
                magazineSize = 0,
                range = Mathf.Max(30f, ult.range),
            };
        }
    }
}
