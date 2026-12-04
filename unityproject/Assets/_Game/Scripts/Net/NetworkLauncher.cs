using Christmas.Core;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Christmas.Net
{
    [RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public class NetworkLauncher : MonoBehaviour
    {
        [SerializeField] ConnectionSettings settings;

        NetworkManager manager;
        UnityTransport transport;
        OfflineTransport offline;

        public static NetworkLauncher Instance { get; private set; }
        public static bool IsDedicatedServer => Application.isBatchMode || CommandLine.Has("-server");

        public ConnectionSettings Settings => settings;
        public string LastEndpoint { get; private set; }
        public bool IsOffline { get; private set; }
        public int MaxPlayers => settings != null && settings.maxPlayers > 0 ? settings.maxPlayers : 6;

        void Awake()
        {
            Instance = this;
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            offline = gameObject.AddComponent<OfflineTransport>();
            manager.NetworkConfig.ConnectionApproval = true;
            manager.ConnectionApprovalCallback = Approve;
        }

        void Start()
        {
            if (IsDedicatedServer) StartServer();
            else RoomDirectory.Ensure(settings);
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool isHost = request.ClientNetworkId == NetworkManager.ServerClientId;
            int remote = manager.ConnectedClientsIds.Count - (manager.IsHost ? 1 : 0);
            response.Approved = isHost || remote < MaxPlayers;
            response.CreatePlayerObject = true;
            if (!response.Approved) response.Reason = "Сервер заполнен";
        }

        public bool StartServer()
        {
            Application.targetFrameRate = 30;
            ushort port = CommandLine.GetUShort("-port", settings.serverPort);
            Use(transport, false);
            transport.SetConnectionData("127.0.0.1", port, settings.listenAddress);
            LastEndpoint = $"server :{port}";
            Debug.Log($"Starting dedicated server on {settings.listenAddress}:{port}, websockets={settings.useWebSockets}");
            bool started = manager.StartServer();
            string statusPath = CommandLine.Get("-status");
            if (started && !string.IsNullOrEmpty(statusPath))
            {
                int.TryParse(CommandLine.Get("-room", "1"), out int room);
                ServerStatusWriter.Begin(statusPath, room, MaxPlayers);
            }
            return started;
        }

        public bool StartHost()
        {
            Use(transport, false);
            transport.SetConnectionData("127.0.0.1", settings.serverPort, settings.listenAddress);
            LastEndpoint = $"host :{settings.serverPort}";
            return manager.StartHost();
        }

        public bool StartOffline()
        {
            Use(offline, false);
            IsOffline = true;
            LastEndpoint = "offline";
            return manager.StartHost();
        }

        public bool StartClient(RoomEntry room)
        {
            if (room == null) return false;
            Use(transport, room.Secure);
            if (room.Secure) transport.SetClientSecrets(room.Host);
            transport.SetConnectionData(room.Host, room.Port);
            LastEndpoint = $"{(room.Secure ? "wss" : "ws")}://{room.Host}:{room.Port}";
            Debug.Log($"Connecting to room {room.Index} at {LastEndpoint}");
            return manager.StartClient();
        }

        public bool StartClient(string overrideAddress = null)
        {
            var endpoint = ServerEndpoint.ResolveForClient(settings, overrideAddress);
            Use(transport, endpoint.Secure);
            if (endpoint.Secure) transport.SetClientSecrets(endpoint.Host);
            transport.SetConnectionData(endpoint.Host, endpoint.Port);
            LastEndpoint = endpoint.ToString();
            Debug.Log($"Connecting to {endpoint}");
            return manager.StartClient();
        }

        public void Stop()
        {
            if (manager != null && manager.IsListening) manager.Shutdown();
            IsOffline = false;
        }

        void Use(NetworkTransport active, bool secure)
        {
            IsOffline = false;
            manager.NetworkConfig.NetworkTransport = active;
            transport.UseWebSockets = settings.useWebSockets;
            transport.UseEncryption = secure;
        }
    }
}
