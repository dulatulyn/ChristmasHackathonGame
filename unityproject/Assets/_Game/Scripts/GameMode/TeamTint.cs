using Christmas.Combat;
using Christmas.Core;
using UnityEngine;

namespace Christmas.GameMode
{
    public class TeamTint : MonoBehaviour
    {
        public Team team;
        [Range(0f, 1f)] public float alpha = 0.35f;

        void Start()
        {
            var renderer = GetComponent<Renderer>();
            Color color = team.ToColor();
            if (renderer != null) CombatFx.Tint(renderer, new Color(color.r, color.g, color.b, alpha));
        }
    }
}
