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

        public static NetworkLauncher Instance { get; private set; }
        public static bool IsDedicatedServer => Application.isBatchMode || CommandLine.Has("-server");

        public ConnectionSettings Settings => settings;
        public string LastEndpoint { get; private set; }

        void Awake()
        {
            Instance = this;
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
        }

        void Start()
        {
            if (IsDedicatedServer) StartServer();
        }

        public bool StartServer()
        {
            Application.targetFrameRate = 60;
            ushort port = CommandLine.GetUShort("-port", settings.serverPort);
            Configure(false);
            transport.SetConnectionData("127.0.0.1", port, settings.listenAddress);
            LastEndpoint = $"server :{port}";
            Debug.Log($"Starting dedicated server on {settings.listenAddress}:{port}, websockets={settings.useWebSockets}");
            return manager.StartServer();
        }

        public bool StartHost()
        {
            Configure(false);
            transport.SetConnectionData("127.0.0.1", settings.serverPort, settings.listenAddress);
            LastEndpoint = $"host :{settings.serverPort}";
            return manager.StartHost();
        }

        public bool StartClient(string overrideAddress = null)
        {
            var endpoint = ServerEndpoint.ResolveForClient(settings, overrideAddress);
            Configure(endpoint.Secure);
            if (endpoint.Secure) transport.SetClientSecrets(endpoint.Host);
            transport.SetConnectionData(endpoint.Host, endpoint.Port);
            LastEndpoint = endpoint.ToString();
            Debug.Log($"Connecting to {endpoint}");
            return manager.StartClient();
        }

        public void Stop()
        {
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        void Configure(bool secure)
        {
            transport.UseWebSockets = settings.useWebSockets;
            transport.UseEncryption = secure;
        }
    }
}
