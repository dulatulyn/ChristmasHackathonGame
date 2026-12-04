using System;
using System.Linq;
using System.Text;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using UnityEditor;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class GameDataGenerator
    {
        const string DataRoot = "Assets/_Game/Data";
        const string HeroFolder = DataRoot + "/Heroes";
        const string RosterPath = DataRoot + "/HeroRoster.asset";
        const string RulesPath = DataRoot + "/GameRules.asset";

        [MenuItem("Christmas/Data/Create Missing Game Data")]
        public static void CreateMissing()
        {
            EnsureFolder(HeroFolder);

            var heroes = Enum.GetValues(typeof(HeroId))
                .Cast<HeroId>()
                .Select(GetOrCreateHero)
                .ToArray();

            var roster = LoadOrCreate<HeroRoster>(RosterPath);
            roster.heroes = heroes;
            EditorUtility.SetDirty(roster);

            LoadOrCreate<GameRules>(RulesPath);

            AssetDatabase.SaveAssets();
            Debug.Log($"Game data ready: {heroes.Length} heroes, roster and rules in {DataRoot}");
        }

        [MenuItem("Christmas/Data/Log Balance Table")]
        public static void LogBalanceTable()
        {
            var roster = AssetDatabase.LoadAssetAtPath<HeroRoster>(RosterPath);
            if (roster == null)
            {
                Debug.LogWarning("Roster not found, run Christmas/Data/Create Missing Game Data first");
                return;
            }

            var sb = new StringBuilder("Hero | Role | HP | Speed | Weapon | DPS | Gifts\n");
            foreach (var h in roster.heroes.Where(h => h != null))
            {
                sb.AppendLine($"{h.displayName.ru} | {h.role} | {h.maxHealth} | {h.moveSpeed} | {h.primary.fireMode} | {h.primary.DamagePerSecond:0} | {h.giftCapacity}");
            }
            Debug.Log(sb.ToString());
        }

        static HeroDefinition GetOrCreateHero(HeroId id)
        {
            string path = $"{HeroFolder}/Hero_{id}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
            if (existing != null) return existing;

            var hero = ScriptableObject.CreateInstance<HeroDefinition>();
            hero.id = id;
            Defaults[id](hero);
            AssetDatabase.CreateAsset(hero, path);
            return hero;
        }

        internal static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        static LocalizedText T(string ru, string en, string kk = "") => new(ru, kk, en);

        static readonly System.Collections.Generic.Dictionary<HeroId, Action<HeroDefinition>> Defaults = new()
        {
            [HeroId.Nutcracker] = Nutcracker,
            [HeroId.MouseKing] = MouseKing,
            [HeroId.SnowMaiden] = SnowMaiden,
            [HeroId.DedMoroz] = DedMoroz,
            [HeroId.ChristmasTree] = ChristmasTree,
            [HeroId.Snowman] = Snowman,
        };

        static void Nutcracker(HeroDefinition h)
        {
            h.displayName = T("Щелкунчик", "Nutcracker", "Жаңғақшақ");
            h.tagline = T("Деревянный солдат с артиллерией в зубах", "A wooden soldier with artillery in his teeth");
            h.role = HeroRole.Damage;
            h.color = new Color(0.82f, 0.16f, 0.18f);
            h.maxHealth = 200;
            h.moveSpeed = 4.7f;

            h.primary = new WeaponStats
            {
                name = T("Ореховая пушка", "Nut Cannon"),
                fireMode = FireMode.Projectile,
                damage = 24, shotsPerSecond = 3, magazineSize = 12, reloadTime = 1.6f,
                range = 50, projectileSpeed = 45, splashRadius = 1.2f, spreadDegrees = 0.5f,
            };
            h.ability1 = new AbilityStats
            {
                name = T("Щелчок", "Jaw Snap"),
                description = T("Щёлкает челюстью и бьёт по области перед собой", "Snaps his jaw and hits everything in front of him"),
                cooldown = 5.5f, damage = 60, radius = 3.5f, range = 3f,
            };
            h.ability2 = new AbilityStats
            {
                name = T("Мортира", "Mortar"),
                description = T("Навесной снаряд, урон по площади в точке падения", "Lobbed shell that damages an area on impact"),
                cooldown = 8, damage = 80, radius = 4f, range = 35f, speed = 22f,
            };
            h.ultimate = new AbilityStats
            {
                name = T("Ореховый шквал", "Nut Barrage"),
                description = T("Строчит орехами изо рта", "Fires a stream of walnuts from his mouth"),
                damage = 12, duration = 4f, count = 60, speed = 50f, range = 40f, radius = 1f,
            };
        }

        static void MouseKing(HeroDefinition h)
        {
            h.displayName = T("Мышиный король", "Mouse King", "Тышқан патша");
            h.tagline = T("Кусается, лечится и зовёт свою армию", "Bites, heals himself and calls his army");
            h.role = HeroRole.Tank;
            h.color = new Color(0.55f, 0.32f, 0.65f);
            h.maxHealth = 300;
            h.moveSpeed = 4.25f;

            h.primary = new WeaponStats
            {
                name = T("Сырная картечь", "Cheese Buckshot"),
                fireMode = FireMode.Hitscan,
                damage = 7, pelletsPerShot = 8, shotsPerSecond = 1.4f, magazineSize = 6, reloadTime = 2f,
                range = 15, spreadDegrees = 6f,
            };
            h.ability1 = new AbilityStats
            {
                name = T("Укус", "Royal Bite"),
                description = T("Рывок вперёд с укусом, лечит себя за счёт урона", "Lunges forward with a bite that heals him"),
                cooldown = 5, damage = 50, range = 6f, speed = 18f, lifesteal = 0.5f,
            };
            h.ability2 = new AbilityStats
            {
                name = T("Большой снежок", "Big Snowball"),
                description = T("Бросает огромный снежок, который отбрасывает врагов", "Throws a huge snowball that knocks enemies back"),
                cooldown = 7, damage = 70, radius = 2.5f, speed = 20f, range = 30f, knockback = 12f,
            };
            h.ultimate = new AbilityStats
            {
                name = T("Мышиная орда", "Mouse Horde"),
                description = T("Мыши бегут вперёд, кусают и травят врагов. Яд может убить мгновенно", "Mice rush forward, biting and poisoning enemies. Poison can kill instantly"),
                damage = 15, count = 12, speed = 9f, range = 25f, duration = 4f, lifesteal = 0.3f,
                status = StatusEffect.Poison, statusStrength = 5f, statusDuration = 5f, instantKillChance = 0.01f,
            };
        }

        static void SnowMaiden(HeroDefinition h)
        {
            h.displayName = T("Снегурочка", "Snow Maiden", "Ақшақар");
            h.tagline = T("Летает на верёвке и снимает с дальней дистанции", "Swings on a rope and snipes from afar");
            h.role = HeroRole.Damage;
            h.color = new Color(0.55f, 0.8f, 1f);
            h.maxHealth = 175;
            h.moveSpeed = 5.1f;

            h.primary = new WeaponStats
            {
                name = T("Ледяные иглы", "Ice Shards"),
                fireMode = FireMode.Projectile,
                damage = 18, shotsPerSecond = 5, magazineSize = 20, reloadTime = 1.4f,
                range = 45, projectileSpeed = 60, spreadDegrees = 1f,
            };
            h.ability1 = new AbilityStats
            {
                name = T("Снежная граната", "Snow Grenade"),
                description = T("Граната с уроном по площади, замедляет врагов", "Splash grenade that slows enemies"),
                cooldown = 6.5f, damage = 40, radius = 3.5f, speed = 18f, range = 25f,
                status = StatusEffect.Slow, statusStrength = 0.4f, statusDuration = 2f,
            };
            h.ability2 = new AbilityStats
            {
                name = T("Верёвка", "Grapple Rope"),
                description = T("Цепляется верёвкой и подтягивается к точке", "Hooks a rope and pulls herself to the point"),
                cooldown = 5.5f, range = 22f, speed = 25f,
            };
            h.ultimate = new AbilityStats
            {
                name = T("Снайперка", "Frost Sniper"),
                description = T("Снайперская винтовка на четыре выстрела", "A sniper rifle with four shots"),
                damage = 120, count = 4, range = 120f, duration = 12f,
            };
        }

        static void DedMoroz(HeroDefinition h)
        {
            h.displayName = T("Дед Мороз", "Ded Moroz", "Аяз Ата");
            h.tagline = T("Замораживает, бомбит из мешка и катает союзников на санях", "Freezes, bombs from his sack and gives allies a sleigh ride");
            h.role = HeroRole.Support;
            h.color = new Color(0.25f, 0.45f, 0.9f);
            h.maxHealth = 275;
            h.moveSpeed = 4.25f;
            h.giftCapacity = 2;

            h.primary = new WeaponStats
            {
                name = T("Посох мороза", "Frost Staff"),
                fireMode = FireMode.Projectile,
                damage = 20, shotsPerSecond = 3, magazineSize = 15, reloadTime = 1.5f,
                range = 40, projectileSpeed = 40,
            };
            h.ability1 = new AbilityStats
            {
                name = T("Ледяной вал", "Ice Wave"),
                description = T("Волна льда вперёд, урон и замедление", "A wave of ice that damages and slows"),
                cooldown = 5, damage = 45, range = 8f, radius = 3f,
                status = StatusEffect.Slow, statusStrength = 0.35f, statusDuration = 2f,
            };
            h.ability2 = new AbilityStats
            {
                name = T("Снежная бомба", "Snow Bomb"),
                description = T("Достаёт из мешка бомбу и бросает навесом", "Pulls a bomb from his sack and lobs it"),
                cooldown = 8, damage = 65, radius = 4.5f, speed = 16f, range = 25f,
            };
            h.ultimate = new AbilityStats
            {
                name = T("Сани", "Sleigh Ride"),
                description = T("Садится в сани и таранит врагов, союзник может запрыгнуть", "Rides a sleigh that rams enemies, an ally can hop on"),
                damage = 50, duration = 8f, speed = 11f, knockback = 15f, count = 1, radius = 1.5f,
            };
        }

        static void ChristmasTree(HeroDefinition h)
        {
            h.displayName = T("Ёлка", "Christmas Tree", "Шырша");
            h.tagline = T("Лечит шишками и светится так, что враги замирают", "Heals with pinecones and shines so bright enemies freeze");
            h.role = HeroRole.Support;
            h.color = new Color(0.15f, 0.62f, 0.28f);
            h.maxHealth = 200;
            h.moveSpeed = 4.4f;

            h.primary = new WeaponStats
            {
                name = T("Хвоинки", "Pine Needles"),
                fireMode = FireMode.Projectile,
                damage = 10, shotsPerSecond = 6, magazineSize = 30, reloadTime = 1.5f,
                range = 35, projectileSpeed = 50, spreadDegrees = 1.5f,
            };
            h.ability1 = new AbilityStats
            {
                name = T("Шишки-лекари", "Healing Cones"),
                description = T("Бросает шишки, вокруг них зона лечения", "Throws pinecones that create a healing zone"),
                cooldown = 9.5f, healPerSecond = 30, radius = 5f, duration = 5f, range = 15f,
            };
            h.ability2 = new AbilityStats
            {
                name = T("Гирлянда", "Garland Flash"),
                description = T("Вспышка в прицел, оглушает тех, в кого попала", "A flash where she aims that stuns whoever it hits"),
                cooldown = 8, damage = 20, range = 18f, radius = 2f,
                status = StatusEffect.Stun, statusDuration = 1.2f,
            };
            h.ultimate = new AbilityStats
            {
                name = T("Звёздный лазер", "Star Laser"),
                description = T("Звезда на макушке стреляет лазером по параболе", "The star on top fires an arcing laser"),
                damage = 90, duration = 3f, range = 35f, radius = 0.6f,
            };
        }

        static void Snowman(HeroDefinition h)
        {
            h.displayName = T("Снеговик", "Snowman", "Аққала");
            h.tagline = T("Взрывается, растекается и катается огромным комом", "Explodes, melts into the floor and rolls as a giant snowball");
            h.role = HeroRole.Tank;
            h.color = new Color(0.93f, 0.96f, 1f);
            h.maxHealth = 325;
            h.moveSpeed = 4.25f;

            h.primary = new WeaponStats
            {
                name = T("Снежкомёт", "Snowball Launcher"),
                fireMode = FireMode.Projectile,
                damage = 26, shotsPerSecond = 2.5f, magazineSize = 10, reloadTime = 1.8f,
                range = 40, projectileSpeed = 35, splashRadius = 1.6f, selfBoost = 20f,
            };
            h.ability1 = new AbilityStats
            {
                name = T("Снежный взрыв", "Snow Burst"),
                description = T("Взрывается под собой и летит туда, куда смотрит", "Explodes beneath himself and launches where he looks"),
                cooldown = 6.5f, damage = 40, radius = 3f, knockback = 17f,
            };
            h.ability2 = new AbilityStats
            {
                name = T("Сугроб", "Snowdrift"),
                description = T("Растекается по полу и быстро ползёт", "Melts into the floor and slides fast"),
                cooldown = 8, duration = 3f, speed = 9f,
            };
            h.ultimate = new AbilityStats
            {
                name = T("Снежный ком", "Giant Snowball"),
                description = T("Становится огромным комом и катится, подминая врагов", "Becomes a giant snowball that rolls over enemies"),
                damage = 40, duration = 8f, radius = 3f, speed = 9f, knockback = 10f,
            };
        }
    }
}
