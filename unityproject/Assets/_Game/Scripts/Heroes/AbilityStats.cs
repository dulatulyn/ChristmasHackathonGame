using System;
using Christmas.Core;
using UnityEngine;

namespace Christmas.Heroes
{
    [Serializable]
    public class AbilityStats
    {
        public LocalizedText name;
        public LocalizedText description;
        [Min(0)] public float cooldown = 8f;

        [Header("Effect")]
        [Min(0)] public float damage;
        [Min(0)] public float healPerSecond;
        [Range(0, 1)] public float lifesteal;
        [Min(0)] public float knockback;

        [Header("Shape")]
        [Min(0)] public float radius;
        [Min(0)] public float range;
        [Min(0)] public float speed;
        [Min(0)] public float duration;
        [Min(0)] public int count;

        [Header("Status")]
        public StatusEffect status;
        [Min(0)] public float statusStrength;
        [Min(0)] public float statusDuration;
        [Range(0, 1)] public float instantKillChance;

        public AbilityStats Clone() => (AbilityStats)MemberwiseClone();
    }
}
