using System.Collections.Generic;
using UnityEngine;

namespace Christmas.GameMode
{
    public class GiftSpawnPoint : MonoBehaviour
    {
        public static readonly List<GiftSpawnPoint> All = new();

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.35f, Vector3.one * 0.7f);
        }
    }
}
