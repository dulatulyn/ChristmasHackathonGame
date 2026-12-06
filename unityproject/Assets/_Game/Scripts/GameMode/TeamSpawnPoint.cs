using System.Collections.Generic;
using Christmas.Core;
using UnityEngine;

namespace Christmas.GameMode
{
    public class TeamSpawnPoint : MonoBehaviour
    {
        static readonly List<TeamSpawnPoint> Points = new();

        public Team team = Team.Red;
        public bool snowField;

        void OnEnable() => Points.Add(this);
        void OnDisable() => Points.Remove(this);

        static readonly Dictionary<Team, int> NextIndex = new();

        public static Transform Pick(Team team)
        {
            bool snow = MatchManager.IsSnowball;
            var candidates = Points.FindAll(p => p.team == team && p.snowField == snow);
            if (candidates.Count == 0) candidates = Points.FindAll(p => p.snowField == snow);
            if (candidates.Count == 0) candidates = Points;
            if (candidates.Count == 0) return null;
            NextIndex.TryGetValue(team, out int index);
            NextIndex[team] = index + 1;
            return candidates[index % candidates.Count].transform;
        }

        public static Vector3 Jitter(Vector3 position)
        {
            Vector2 offset = Random.insideUnitCircle * 1.2f;
            return position + new Vector3(offset.x, 0f, offset.y);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = team == Team.Blue ? new Color(0.2f, 0.5f, 1f) : new Color(1f, 0.25f, 0.25f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up, 0.5f);
            Gizmos.DrawLine(transform.position + Vector3.up, transform.position + Vector3.up + transform.forward * 1.5f);
        }
    }
}
