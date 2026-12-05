using System.Collections.Generic;
using Christmas.Heroes;
using Christmas.Net;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public class AvatarSpawner : MonoBehaviour
    {
        [SerializeField] HeroAvatar avatarPrefab;

        readonly Dictionary<PlayerSession, HeroAvatar> avatars = new();

        public static AvatarSpawner Instance { get; private set; }

        static bool IsServer => NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

        void Awake() => Instance = this;

        void OnEnable()
        {
            PlayerSession.HeroRequested += OnHeroRequested;
            PlayerSession.Removed += OnSessionRemoved;
        }

        void OnDisable()
        {
            PlayerSession.HeroRequested -= OnHeroRequested;
            PlayerSession.Removed -= OnSessionRemoved;
        }

        public HeroAvatar Spawn(PlayerSession session)
        {
            Despawn(session);

            SpawnLocator.Pick(session.Team.Value, null, out var position, out var rotation);

            var avatar = Instantiate(avatarPrefab, position, rotation);
            avatar.ServerSetup(session);
            avatar.NetworkObject.SpawnWithOwnership(session.OwnerClientId, true);
            avatars[session] = avatar;
            if (session.OwnerClientId != NetworkManager.ServerClientId) avatar.ServerTeleport(position, rotation);
            return avatar;
        }

        public void Despawn(PlayerSession session)
        {
            if (avatars.TryGetValue(session, out var existing) && existing != null && existing.IsSpawned)
                existing.NetworkObject.Despawn();
            avatars.Remove(session);
        }

        public bool TryGetAvatar(PlayerSession session, out HeroAvatar avatar) =>
            avatars.TryGetValue(session, out avatar) && avatar != null;

        void OnHeroRequested(PlayerSession session)
        {
            if (IsServer) Spawn(session);
        }

        void OnSessionRemoved(PlayerSession session)
        {
            if (IsServer) Despawn(session);
        }
    }
}
