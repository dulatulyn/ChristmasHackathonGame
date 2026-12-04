using System;
using Christmas.Core;
using UnityEngine;

namespace Christmas.Heroes
{
    [Serializable]
    public class WeaponStats
    {
        public LocalizedText name;
        public FireMode fireMode = FireMode.Projectile;

        [Header("Damage")]
        [Min(0)] public float damage = 20f;
        [Min(1)] public int pelletsPerShot = 1;
        [Min(0)] public float splashRadius;
        [Min(0)] public float knockback;
        [Min(0)] public float selfBoost;

        [Header("Rate")]
        [Min(0.1f)] public float shotsPerSecond = 4f;
        [Min(0)] public int magazineSize = 12;
        [Min(0)] public float reloadTime = 1.5f;

        [Header("Ballistics")]
        [Min(1)] public float range = 40f;
        [Min(0)] public float projectileSpeed = 40f;
        [Min(0)] public float projectileGravity;
        [Min(0)] public float spreadDegrees;

        public float FireInterval => 1f / shotsPerSecond;
        public float DamagePerSecond => damage * pelletsPerShot * shotsPerSecond;
        public bool HasInfiniteAmmo => magazineSize == 0;
    }
}
