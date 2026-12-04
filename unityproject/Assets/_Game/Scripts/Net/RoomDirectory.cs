using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Christmas.Net
{
    [Serializable]
    public class RoomStatus
    {
        public int room;
        public int humans;
        public int bots;
        public int max;
        public string phase;
        public int round;
        public int red;
        public int blue;
        public long updated;
        public bool noBots;
        public string lobby;
    }

    public class RoomEntry
    {
        public int Index;
        public string Host;
        public ushort Port;
        public bool Secure;
        public bool Local;
        public bool Online;
        public RoomStatus Status;

        public int Humans => Status != null ? Status.humans : 0;
        public bool Full => Status != null && Status.max > 0 && Status.humans >= Status.max;
        public bool Joinable => (Online || Local) && !Full;
        public bool Empty => Online && Status != null && Status.humans == 0;
    }

    public class RoomDirectory : MonoBehaviour
    {
        const long StaleSeconds = 45;

        public static RoomDirectory Instance { get; private set; }

        public readonly List<RoomEntry> Rooms = new();
        public bool Refreshing { get; private set; }
        public bool Loaded { get; private set; }
        public event Action Updated;

        ConnectionSettings settings;

        public static RoomDirectory Ensure(ConnectionSettings settings)
        {
            if (Instance == null)
            {
                var go = new GameObject("RoomDirectory");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<RoomDirectory>();
            }
            Instance.settings = settings;
            return Instance;
        }

        public void Refresh()
        {
            if (Refreshing || settings == null) return;
            StartCoroutine(RefreshRoutine());
        }

        public RoomEntry Find(int index) => Rooms.Find(r => r.Index == index);

        public RoomEntry PickEmpty() => Rooms.Find(r => !r.Local && r.Empty);

        public RoomEntry PickBest()
        {
            RoomEntry best = null;
            foreach (var room in Rooms)
            {
                if (room.Local || !room.Online || room.Full) continue;
                if (best == null || room.Humans > best.Humans) best = room;
            }
            return best;
        }

        IEnumerator RefreshRoutine()
        {
            Refreshing = true;
            var entries = BuildEntries(out string baseUrl);
            var pending = new List<(RoomEntry entry, UnityWebRequest request)>();
            if (!string.IsNullOrEmpty(baseUrl))
            {
                long stamp = DateTime.UtcNow.Ticks;
                foreach (var entry in entries)
                {
                    if (entry.Local) continue;
                    var request = UnityWebRequest.Get($"{baseUrl}/{settings.statusFolder}/room{entry.Index}.json?t={stamp}");
                    request.timeout = 5;
                    request.SendWebRequest();
                    pending.Add((entry, request));
                }
            }

            foreach (var (entry, request) in pending)
            {
                while (!request.isDone) yield return null;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        entry.Status = JsonUtility.FromJson<RoomStatus>(request.downloadHandler.text);
                    }
                    catch (Exception)
                    {
                        entry.Status = null;
                    }
                    long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    entry.Online = entry.Status != null && Math.Abs(now - entry.Status.updated) < StaleSeconds;
                }
                request.Dispose();
            }

            Rooms.Clear();
            Rooms.AddRange(entries);
            Refreshing = false;
            Loaded = true;
            Updated?.Invoke();
        }

        List<RoomEntry> BuildEntries(out string baseUrl)
        {
            var list = new List<RoomEntry>();
            baseUrl = null;
            string host = null;
            bool secure = false;

            if (Application.platform == RuntimePlatform.WebGLPlayer && Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var page) && !page.IsFile)
            {
                host = page.Host;
                secure = page.Scheme == Uri.UriSchemeHttps;
                baseUrl = $"{page.Scheme}://{page.Authority}";
            }
            else if (!string.IsNullOrWhiteSpace(settings.publicHost))
            {
                host = settings.publicHost.Trim();
                secure = true;
                baseUrl = $"https://{host}";
            }

            if (Application.isEditor)
                list.Add(new RoomEntry { Index = 0, Host = "127.0.0.1", Port = settings.serverPort, Local = true });

            if (host != null)
            {
                for (int i = 1; i <= settings.roomCount; i++)
                {
                    ushort port = (ushort)((secure ? settings.secureRoomBasePort : settings.roomBasePort) + i - 1);
                    list.Add(new RoomEntry { Index = i, Host = host, Port = port, Secure = secure });
                }
            }
            return list;
        }
    }
}
