using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public class MatchBootstrap : MonoBehaviour
    {
        [SerializeField] MatchManager matchPrefab;

        NetworkManager manager;

        void Start()
        {
            manager = NetworkManager.Singleton;
            if (manager != null) manager.OnServerStarted += OnServerStarted;
        }

        void OnDestroy()
        {
            if (manager != null) manager.OnServerStarted -= OnServerStarted;
        }

        void OnServerStarted()
        {
            if (MatchManager.Instance != null) return;
            var match = Instantiate(matchPrefab);
            match.NetworkObject.Spawn(true);
        }
    }
}
