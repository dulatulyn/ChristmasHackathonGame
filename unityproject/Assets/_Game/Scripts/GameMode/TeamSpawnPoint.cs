using System.Collections.Generic;
using Christmas.Core;
using UnityEngine;

namespace Christmas.GameMode
{
    public class TeamSpawnPoint : MonoBehaviour
    {
        static readonly List<TeamSpawnPoint> Points = new();

        public Team team = Team.Red;

        void OnEnable() => Points.Add(this);
        void OnDisable() => Points.Remove(this);

        public static Transform Pick(Team team)
        {
            var candidates = Points.FindAll(p => p.team == team);
            if (candidates.Count == 0) candidates = Points;
            return candidates.Count == 0 ? null : candidates[Random.Range(0, candidates.Count)].transform;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = team == Team.Blue ? new Color(0.2f, 0.5f, 1f) : new Color(1f, 0.25f, 0.25f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up, 0.5f);
            Gizmos.DrawLine(transform.position + Vector3.up, transform.position + Vector3.up + transform.forward * 1.5f);
        }
    }
}
