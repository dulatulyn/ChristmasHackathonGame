using System;
using UnityEngine;

namespace Christmas.Heroes
{
    [CreateAssetMenu(menuName = "Christmas/Hero Roster", fileName = "HeroRoster")]
    public class HeroRoster : ScriptableObject
    {
        public HeroDefinition[] heroes = Array.Empty<HeroDefinition>();

        public int Count => heroes.Length;

        public HeroDefinition Get(HeroId id)
        {
            foreach (var hero in heroes)
            {
                if (hero != null && hero.id == id) return hero;
            }
            Debug.LogError($"Hero {id} is missing from {name}");
            return null;
        }

        public bool TryGet(HeroId id, out HeroDefinition hero)
        {
            foreach (var candidate in heroes)
            {
                if (candidate != null && candidate.id == id)
                {
                    hero = candidate;
                    return true;
                }
            }
            hero = null;
            return false;
        }
    }
}
