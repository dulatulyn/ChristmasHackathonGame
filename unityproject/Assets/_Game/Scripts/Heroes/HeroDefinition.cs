using Christmas.Core;
using UnityEngine;

namespace Christmas.Heroes
{
    [CreateAssetMenu(menuName = "Christmas/Hero Definition", fileName = "Hero")]
    public class HeroDefinition : ScriptableObject
    {
        [Header("Identity")]
        public HeroId id;
        public LocalizedText displayName;
        public LocalizedText tagline;
        public HeroRole role;
        public Color color = Color.white;
        public Sprite portrait;
        public GameObject prefab;

        [Header("Model")]
        public GameObject modelPrefab;
        [Min(0.01f)] public float modelScale = 1f;
        public Vector3 modelOffset;
        public float modelYaw;

        [Header("Vitals")]
        [Min(1)] public float maxHealth = 200f;
        [Min(0)] public float moveSpeed = 5.5f;
        [Min(0)] public float jumpHeight = 1.2f;

        [Header("Gifts")]
        [Min(1)] public int giftCapacity = 1;
        [Range(0.1f, 1f)] public float carrySpeedMultiplier = 0.85f;

        [Header("Primary Fire")]
        public WeaponStats primary = new();

        [Header("Abilities")]
        public AbilityStats ability1 = new();
        public AbilityStats ability2 = new();
        public AbilityStats ultimate = new();

        [Header("Ultimate Charge")]
        [Min(1)] public float ultChargeRequired = 1000f;
        [Min(0)] public float ultChargePerSecond = 25f;

        public AbilityStats GetAbility(AbilitySlot slot) => slot switch
        {
            AbilitySlot.Ability1 => ability1,
            AbilitySlot.Ability2 => ability2,
            _ => ultimate,
        };
    }
}
