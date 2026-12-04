using System.Collections;
using Christmas.Combat;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public class RespawnController : MonoBehaviour
    {
        [SerializeField] GameRules rules;

        public static RespawnController Instance { get; private set; }
        public bool RespawnEnabled { get; set; } = true;

        void Awake() => Instance = this;
        void OnEnable() => Health.ServerDied += OnDied;
        void OnDisable() => Health.ServerDied -= OnDied;

        void OnDied(Health victim, HeroAvatar killer)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return;

            if (victim.Avatar.TryGetSession(out var victimSession)) victimSession.Deaths.Value++;
            if (killer != null && killer != victim.Avatar && killer.TryGetSession(out var killerSession)) killerSession.Kills.Value++;

            float delay = rules != null ? rules.respawnDelay : 5f;
            victim.RespawnAt.Value = manager.ServerTime.Time + delay;
            if (RespawnEnabled) StartCoroutine(Respawn(victim, delay));
        }

        IEnumerator Respawn(Health victim, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (victim == null || !victim.IsSpawned || !victim.IsDead.Value || !RespawnEnabled) yield break;
            ServerRespawnNow(victim.Avatar);
        }

        public void ServerRespawnNow(HeroAvatar avatar)
        {
            var point = TeamSpawnPoint.Pick(avatar.Team.Value);
            Vector3 position = point != null ? TeamSpawnPoint.Jitter(point.position) : Vector3.up;
            Quaternion rotation = point != null ? point.rotation : Quaternion.identity;
            avatar.ServerTeleport(position, rotation);
            avatar.Health.ServerRevive();
        }
    }
}
