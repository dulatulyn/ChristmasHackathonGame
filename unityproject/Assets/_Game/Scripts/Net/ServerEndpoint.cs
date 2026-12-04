using System;
using Christmas.Core;
using UnityEngine;

namespace Christmas.Net
{
    public readonly struct ServerEndpoint
    {
        public readonly string Host;
        public readonly ushort Port;
        public readonly bool Secure;

        public ServerEndpoint(string host, ushort port, bool secure)
        {
            Host = host;
            Port = port;
            Secure = secure;
        }

        public override string ToString() => $"{(Secure ? "wss" : "ws")}://{Host}:{Port}";

        public static ServerEndpoint ResolveForClient(ConnectionSettings settings, string overrideAddress)
        {
            string host = settings.serverHost;
            ushort port = settings.serverPort;
            bool secure = false;

            if (Application.platform == RuntimePlatform.WebGLPlayer && TryParseUrl(Application.absoluteURL, out var page))
            {
                if (!string.IsNullOrEmpty(page.Host)) host = page.Host;
                if (page.Scheme == Uri.UriSchemeHttps && settings.useSecureProxyOnHttps)
                {
                    secure = true;
                    port = settings.secureProxyPort;
                }

                string fromQuery = GetQueryValue(page, "server");
                if (!string.IsNullOrEmpty(fromQuery)) overrideAddress = fromQuery;
            }

            string fromArgs = CommandLine.Get("-connect");
            if (string.IsNullOrEmpty(overrideAddress) && !string.IsNullOrEmpty(fromArgs)) overrideAddress = fromArgs;

            if (!string.IsNullOrWhiteSpace(overrideAddress)) ApplyOverride(overrideAddress.Trim(), ref host, ref port);

            return new ServerEndpoint(host, port, secure);
        }

        static void ApplyOverride(string address, ref string host, ref ushort port)
        {
            int colon = address.LastIndexOf(':');
            if (colon > 0 && ushort.TryParse(address[(colon + 1)..], out var parsedPort))
            {
                host = address[..colon];
                port = parsedPort;
            }
            else
            {
                host = address;
            }
        }

        public static string GetPageParam(string key)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer) return CommandLine.Get("-" + key);
            return TryParseUrl(Application.absoluteURL, out var page) ? GetQueryValue(page, key) : null;
        }

        static bool TryParseUrl(string url, out Uri uri)
        {
            uri = null;
            return !string.IsNullOrEmpty(url) && Uri.TryCreate(url, UriKind.Absolute, out uri);
        }

        static string GetQueryValue(Uri uri, string key)
        {
            string query = uri.Query.TrimStart('?');
            foreach (string pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                if (Uri.UnescapeDataString(pair[..eq]) == key) return Uri.UnescapeDataString(pair[(eq + 1)..]);
            }
            return null;
        }
    }
}
