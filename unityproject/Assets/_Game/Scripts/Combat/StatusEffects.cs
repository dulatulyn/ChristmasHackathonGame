using System.Collections.Generic;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.Combat
{
    public class StatusEffects : NetworkBehaviour
    {
        struct ActiveEffect
        {
            public StatusEffect Type;
            public float Strength;
            public float EndTime;
            public float NextTick;
            public HeroAvatar Source;
        }

        public readonly NetworkVariable<float> MoveMultiplier = new(1f);
        public readonly NetworkVariable<bool> Stunned = new();
        public readonly NetworkVariable<bool> Poisoned = new();

        readonly List<ActiveEffect> active = new();
        Health health;

        void Awake() => health = GetComponent<Health>();

        public void ServerApply(StatusEffect type, float strength, float duration, HeroAvatar source, float instantKillChance)
        {
            if (!IsServer || type == StatusEffect.None || health.IsDead.Value) return;

            if (type == StatusEffect.Poison && instantKillChance > 0f && Random.value < instantKillChance)
            {
                health.ServerKill(source);
                return;
            }

            active.Add(new ActiveEffect
            {
                Type = type,
                Strength = strength,
                EndTime = Time.time + Mathf.Max(0.05f, duration),
                NextTick = Time.time + 1f,
                Source = source,
            });
        }

        public void ServerClear()
        {
            if (!IsServer) return;
            active.Clear();
            Publish(1f, false, false);
        }

        void Update()
        {
            if (!IsServer || !IsSpawned) return;

            float now = Time.time;
            float multiplier = 1f;
            bool stunned = false;
            bool poisoned = false;
            float poisonDamage = 0f;
            HeroAvatar poisonSource = null;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                var effect = active[i];
                if (now >= effect.EndTime)
                {
                    active.RemoveAt(i);
                    continue;
                }

                switch (effect.Type)
                {
                    case StatusEffect.Slow:
                        multiplier = Mathf.Min(multiplier, 1f - Mathf.Clamp01(effect.Strength));
                        break;
                    case StatusEffect.Stun:
                        stunned = true;
                        break;
                    case StatusEffect.Poison:
                        poisoned = true;
                        if (now >= effect.NextTick)
                        {
                            effect.NextTick = now + 1f;
                            active[i] = effect;
                            poisonDamage += effect.Strength;
                            poisonSource = effect.Source;
                        }
                        break;
                }
            }

            Publish(multiplier, stunned, poisoned);

            if (poisonDamage > 0f)
                health.ServerApplyDamage(new DamageInfo { Amount = poisonDamage, Attacker = poisonSource, Point = transform.position + Vector3.up });
        }

        void Publish(float multiplier, bool stunned, bool poisoned)
        {
            if (!Mathf.Approximately(MoveMultiplier.Value, multiplier)) MoveMultiplier.Value = multiplier;
            if (Stunned.Value != stunned) Stunned.Value = stunned;
            if (Poisoned.Value != poisoned) Poisoned.Value = poisoned;
        }
    }
}
