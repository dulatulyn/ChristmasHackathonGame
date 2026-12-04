using UnityEngine;

namespace Christmas.Net
{
    [CreateAssetMenu(menuName = "Christmas/Connection Settings", fileName = "ConnectionSettings")]
    public class ConnectionSettings : ScriptableObject
    {
        public string serverHost = "127.0.0.1";
        public ushort serverPort = 7777;
        public string listenAddress = "0.0.0.0";
        public bool useWebSockets = true;

        [Header("Browser on HTTPS")]
        public bool useSecureProxyOnHttps = true;
        public ushort secureProxyPort = 7778;
    }
}
