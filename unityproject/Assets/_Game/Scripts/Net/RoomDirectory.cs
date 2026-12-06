using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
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
        public string name;
        public string mode;
        public string owner;
        public bool online;
        public bool quick;
    }

    [Serializable]
    class RoomList
    {
        public RoomStatus[] rooms;
        public int max;
    }

    [Serializable]
    class CreateRequest
    {
        public string name;
        public string mode;
        public bool bots;
        public bool quick;
        public string owner;
    }

    [Serializable]
    class CreateResponse
    {
        public int room;
        public string error;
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
        public bool Deathmatch => Status != null && Status.mode == "dm";
        public string Mode => Status != null && !string.IsNullOrEmpty(Status.mode) ? Status.mode : "gifts";
        public bool Quick => Status != null && Status.quick;
    }

    public class RoomDirectory : MonoBehaviour
    {
        public static RoomDirectory Instance { get; private set; }

        public readonly List<RoomEntry> Rooms = new();
        public bool Refreshing { get; private set; }
        public bool Loaded { get; private set; }
        public bool Creating { get; private set; }
        public int MaxRooms { get; private set; } = 6;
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

        public RoomEntry PickBest(bool preferGifts = true)
        {
            RoomEntry best = null;
            foreach (var room in Rooms)
            {
                if (room.Local || !room.Online || room.Full) continue;
                if (best == null) { best = room; continue; }
                bool better = room.Mode == "snow" && best.Mode != "snow" || room.Mode == best.Mode && room.Humans > best.Humans;
                if (better) best = room;
            }
            return best;
        }

        public void Create(string name, string mode, bool bots, bool quick, string owner, Action<RoomEntry, string> done)
        {
            if (Creating || settings == null) return;
            StartCoroutine(CreateRoutine(name, mode, bots, quick, owner, done));
        }

        IEnumerator CreateRoutine(string name, string mode, bool bots, bool quick, string owner, Action<RoomEntry, string> done)
        {
            Creating = true;
            string baseUrl = BaseUrl(out _, out _);
            if (string.IsNullOrEmpty(baseUrl))
            {
                Creating = false;
                done?.Invoke(null, "failed");
                yield break;
            }

            var body = JsonUtility.ToJson(new CreateRequest { name = name, mode = mode, bots = bots, quick = quick, owner = owner });
            using var request = new UnityWebRequest($"{baseUrl}/api/rooms", "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 10;
            yield return request.SendWebRequest();

            CreateResponse response = null;
            try
            {
                response = JsonUtility.FromJson<CreateResponse>(request.downloadHandler.text);
            }
            catch (Exception)
            {
            }

            if (response == null || response.room <= 0)
            {
                Creating = false;
                done?.Invoke(null, response != null && response.error == "busy" ? "rooms_busy" : "create_failed");
                yield break;
            }

            float until = Time.unscaledTime + 25f;
            while (Time.unscaledTime < until)
            {
                yield return new WaitForSecondsRealtime(1f);
                yield return RefreshRoutine();
                var room = Find(response.room);
                if (room != null && room.Online)
                {
                    Creating = false;
                    done?.Invoke(room, null);
                    yield break;
                }
            }
            Creating = false;
            done?.Invoke(null, "create_failed");
        }

        IEnumerator RefreshRoutine()
        {
            while (Refreshing) yield return null;
            Refreshing = true;
            var entries = new List<RoomEntry>();
            if (Application.isEditor)
                entries.Add(new RoomEntry { Index = 0, Host = "127.0.0.1", Port = settings.serverPort, Local = true });

            string baseUrl = BaseUrl(out string host, out bool secure);
            if (!string.IsNullOrEmpty(baseUrl))
            {
                using var request = UnityWebRequest.Get($"{baseUrl}/api/rooms?t={DateTime.UtcNow.Ticks}");
                request.timeout = 6;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    RoomList list = null;
                    try
                    {
                        list = JsonUtility.FromJson<RoomList>(request.downloadHandler.text);
                    }
                    catch (Exception)
                    {
                    }
                    if (list != null && list.rooms != null)
                    {
                        if (list.max > 0) MaxRooms = list.max;
                        foreach (var status in list.rooms)
                        {
                            if (status == null || status.room <= 0) continue;
                            ushort port = (ushort)((secure ? settings.secureRoomBasePort : settings.roomBasePort) + status.room - 1);
                            entries.Add(new RoomEntry { Index = status.room, Host = host, Port = port, Secure = secure, Online = status.online, Status = status });
                        }
                    }
                }
            }

            Rooms.Clear();
            Rooms.AddRange(entries);
            Refreshing = false;
            Loaded = true;
            Updated?.Invoke();
        }

        string BaseUrl(out string host, out bool secure)
        {
            host = null;
            secure = false;
            if (Application.platform == RuntimePlatform.WebGLPlayer && Uri.TryCreate(Application.absoluteURL, UriKind.Absolute, out var page) && !page.IsFile)
            {
                host = page.Host;
                secure = page.Scheme == Uri.UriSchemeHttps;
                return $"{page.Scheme}://{page.Authority}";
            }
            if (!string.IsNullOrWhiteSpace(settings.publicHost))
            {
                host = settings.publicHost.Trim();
                secure = true;
                return $"https://{host}";
            }
            return null;
        }
    }
}
