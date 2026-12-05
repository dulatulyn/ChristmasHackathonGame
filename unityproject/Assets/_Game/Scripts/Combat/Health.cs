using System;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Combat
{
    public class Health : NetworkBehaviour
    {
        public static event Action<Health, HeroAvatar> ServerDied;
        public static event Action<Health, float, Vector3, ulong> AnyDamaged;
        public static event Action<HeroAvatar, HeroAvatar> AnyKilled;

        public readonly NetworkVariable<float> Current = new();
        public readonly NetworkVariable<bool> IsDead = new();
        public readonly NetworkVariable<double> RespawnAt = new();

        const float RegenDelay = 3f;
        const float RegenPerSecond = 5f;
        const float RegenTick = 0.5f;

        HeroAvatar avatar;
        CharacterController controller;
        Renderer[] renderers;
        float lastCombatTime;
        float regenTimer;

        public event Action<float> Damaged;
        public event Action<bool> DeadChanged;

        public HeroAvatar Avatar => avatar;
        public HeroAvatar LastAttacker { get; private set; }
        public float Max => avatar.Definition != null ? avatar.Definition.maxHealth : 100f;
        public float Fraction => Max > 0f ? Mathf.Clamp01(Current.Value / Max) : 0f;
        public bool IsAlive => !IsDead.Value;
        public bool Regenerating => IsAlive && Current.Value < Max - 0.01f && Time.time - lastCombatTime >= RegenDelay;

        public void MarkCombat() => lastCombatTime = Time.time;

        void Update()
        {
            if (!IsServer || !IsSpawned || IsDead.Value) return;
            if (Time.time - lastCombatTime < RegenDelay || Current.Value >= Max)
            {
                regenTimer = 0f;
                return;
            }
            regenTimer += Time.deltaTime;
            if (regenTimer < RegenTick) return;
            regenTimer -= RegenTick;
            Current.Value = Mathf.Min(Max, Current.Value + RegenPerSecond * RegenTick);
        }

        void Awake()
        {
            avatar = GetComponent<HeroAvatar>();
            controller = GetComponent<CharacterController>();
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Current.Value = Max;
            IsDead.OnValueChanged += OnDeadChanged;
            ApplyDeadState(IsDead.Value);
        }

        public override void OnNetworkDespawn()
        {
            IsDead.OnValueChanged -= OnDeadChanged;
        }

        public bool ServerApplyDamage(DamageInfo info)
        {
            if (!IsServer || IsDead.Value || info.Amount <= 0f) return false;
            var attacker = info.Attacker;
            bool selfHit = attacker == avatar;
            if (attacker != null && !selfHit && !attacker.IsEnemyOf(avatar)) return false;

            float amount = Mathf.Min(info.Amount, Current.Value);
            Current.Value -= amount;
            MarkCombat();
            if (attacker != null) attacker.Health.MarkCombat();
            if (!selfHit) LastAttacker = attacker;

            if (attacker != null && !selfHit && info.Lifesteal > 0f) attacker.Health.ServerHeal(amount * info.Lifesteal, null);

            if (info.Knockback > 0f)
            {
                Vector3 push = info.Direction.sqrMagnitude > 0.001f ? info.Direction.normalized : avatar.transform.forward * -1f;
                push.y = Mathf.Max(push.y, 0.35f);
                avatar.Motor.AddImpulseRpc(push.normalized * info.Knockback);
            }

            if (info.Status != StatusEffect.None)
                avatar.Status.ServerApply(info.Status, info.StatusStrength, info.StatusDuration, attacker, info.InstantKillChance);

            DamagedRpc(amount, info.Point, attacker != null ? attacker.NetworkObjectId : ulong.MaxValue);
            if (Current.Value <= 0.01f && !IsDead.Value) ServerKill(attacker);
            return true;
        }

        public void ServerHeal(float amount, HeroAvatar healer)
        {
            if (!IsServer || IsDead.Value || amount <= 0f) return;
            float healed = Mathf.Min(amount, Max - Current.Value);
            if (healed <= 0f) return;
            Current.Value += healed;
        }

        public void ServerKill(HeroAvatar killer)
        {
            if (!IsServer || IsDead.Value) return;
            Current.Value = 0f;
            IsDead.Value = true;
            avatar.Status.ServerClear();
            avatar.Abilities.ServerEndState();
            var credited = killer != null ? killer : LastAttacker;
            KilledRpc(credited != null ? credited.NetworkObjectId : ulong.MaxValue);
            ServerDied?.Invoke(this, credited);
        }

        public void ServerRevive()
        {
            if (!IsServer) return;
            LastAttacker = null;
            Current.Value = Max;
            IsDead.Value = false;
            lastCombatTime = Time.time;
        }

        [Rpc(SendTo.ClientsAndHost)]
        void DamagedRpc(float amount, Vector3 point, ulong attackerId)
        {
            Damaged?.Invoke(amount);
            AnyDamaged?.Invoke(this, amount, point, attackerId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void KilledRpc(ulong killerId)
        {
            AnyKilled?.Invoke(FindAvatar(killerId), avatar);
        }

        public static HeroAvatar FindAvatar(ulong networkObjectId)
        {
            var manager = NetworkManager.Singleton;
            if (networkObjectId == ulong.MaxValue || manager == null || manager.SpawnManager == null) return null;
            return manager.SpawnManager.SpawnedObjects.TryGetValue(networkObjectId, out var obj) ? obj.GetComponent<HeroAvatar>() : null;
        }

        void OnDeadChanged(bool previous, bool current)
        {
            ApplyDeadState(current);
            DeadChanged?.Invoke(current);
        }

        public void RefreshRenderers()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            ApplyDeadState(IsSpawned && IsDead.Value);
        }

        void ApplyDeadState(bool dead)
        {
            if (controller != null) controller.enabled = !dead;
            StopAllCoroutines();
            if (dead && isActiveAndEnabled && avatar.ModelRoot != null && avatar.HasCustomModel) StartCoroutine(HideAfter(1.4f));
            else SetVisible(!dead);
        }

        System.Collections.IEnumerator HideAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (IsDead.Value) SetVisible(false);
        }

        void SetVisible(bool visible)
        {
            foreach (var r in renderers)
            {
                if (r != null) r.enabled = visible;
            }
        }
    }
}
