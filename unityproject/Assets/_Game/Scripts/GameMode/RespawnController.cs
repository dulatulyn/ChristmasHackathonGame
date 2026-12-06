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

            float delay = MatchManager.IsSnowball ? 3f : rules != null ? rules.respawnDelay : 5f;
            victim.RespawnAt.Value = Core.GameClock.Now + delay;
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
            SpawnLocator.Pick(avatar.Team.Value, avatar, out var position, out var rotation);
            avatar.ServerTeleport(position, rotation);
            avatar.Health.ServerRevive();
        }
    }
}
