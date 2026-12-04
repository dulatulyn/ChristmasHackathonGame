using System.Collections.Generic;
using Christmas.Core;
using UnityEngine;

namespace Christmas.GameMode
{
    public class GiftZone : MonoBehaviour
    {
        static readonly List<GiftZone> Zones = new();

        public Team team = Team.Red;
        public float radius = 4.5f;

        void OnEnable() => Zones.Add(this);
        void OnDisable() => Zones.Remove(this);

        public static GiftZone For(Team team) => Zones.Find(z => z.team == team);

        public bool Contains(Vector3 position)
        {
            Vector3 offset = position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        public Vector3 SlotPosition(int index)
        {
            const int perRing = 6;
            int ring = index / perRing;
            int inRing = index % perRing;
            float angle = inRing * Mathf.PI * 2f / perRing + ring * 0.5f;
            float distance = 1.2f + ring * 0.25f;
            return transform.position + new Vector3(Mathf.Cos(angle) * distance, 0.35f + ring * 0.6f, Mathf.Sin(angle) * distance);
        }

        void OnDrawGizmos()
        {
            Gizmos.color = team.ToColor();
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
