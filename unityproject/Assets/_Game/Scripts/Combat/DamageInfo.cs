using Christmas.Heroes;
using UnityEngine;

namespace Christmas.Combat
{
    public struct DamageInfo
    {
        public float Amount;
        public HeroAvatar Attacker;
        public Vector3 Point;
        public Vector3 Direction;
        public float Knockback;
        public float Lifesteal;
        public StatusEffect Status;
        public float StatusStrength;
        public float StatusDuration;
        public float InstantKillChance;

        public static DamageInfo FromAbility(AbilityStats stats, HeroAvatar attacker, float amount) => new()
        {
            Amount = amount,
            Attacker = attacker,
            Knockback = stats.knockback,
            Lifesteal = stats.lifesteal,
            Status = stats.status,
            StatusStrength = stats.statusStrength,
            StatusDuration = stats.statusDuration,
            InstantKillChance = stats.instantKillChance,
        };
    }
}
