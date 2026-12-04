using System;
using System.IO;
using Christmas.GameMode;
using UnityEngine;

namespace Christmas.Net
{
    public class ServerStatusWriter : MonoBehaviour
    {
        string path;
        int room;
        int max;
        float next;

        public static void Begin(string path, int room, int max)
        {
            var go = new GameObject("ServerStatus");
            DontDestroyOnLoad(go);
            var writer = go.AddComponent<ServerStatusWriter>();
            writer.path = path;
            writer.room = room;
            writer.max = max;
            Debug.Log($"Room {room} status -> {path}");
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 2f;
            Write();
        }

        void Write()
        {
            var status = new RoomStatus { room = room, max = max, phase = "Warmup", updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
            foreach (var session in PlayerSession.All)
            {
                if (session == null) continue;
                if (session.IsBot.Value) status.bots++;
                else status.humans++;
            }
            var match = MatchManager.Instance;
            if (match != null && match.IsSpawned)
            {
                status.phase = match.Phase.Value.ToString();
                status.round = match.Round.Value;
                status.red = match.RedRounds.Value;
                status.blue = match.BlueRounds.Value;
                status.noBots = !match.BotsEnabled.Value;
                status.lobby = match.LobbyOwner.Value.ToString();
            }

            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(status));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Status write failed: {exception.Message}");
            }
        }

        void OnApplicationQuit()
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
            }
        }
    }
}
