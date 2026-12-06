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
        float idleLimit;
        float lastHuman;

        public static void Begin(string path, int room, int max)
        {
            var go = new GameObject("ServerStatus");
            DontDestroyOnLoad(go);
            var writer = go.AddComponent<ServerStatusWriter>();
            writer.path = path;
            writer.room = room;
            writer.max = max;
            writer.idleLimit = float.TryParse(Christmas.Core.CommandLine.Get("-idle", "0"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float idle) ? idle : 0f;
            writer.lastHuman = Time.unscaledTime + 60f;
            Debug.Log($"Room {room} status -> {path}");
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 2f;
            Write();
            if (idleLimit > 0f && Time.unscaledTime - lastHuman > idleLimit)
            {
                Debug.Log($"Room {room} idle for {idleLimit}s, shutting down");
                OnApplicationQuit();
                Application.Quit();
            }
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
            if (status.humans > 0) lastHuman = Mathf.Max(lastHuman, Time.unscaledTime);
            var match = MatchManager.Instance;
            if (match != null && match.IsSpawned)
            {
                status.phase = match.Phase.Value.ToString();
                status.round = match.Round.Value;
                status.red = match.RedRounds.Value;
                status.blue = match.BlueRounds.Value;
                status.noBots = !match.BotsEnabled.Value;
                status.lobby = match.LobbyOwner.Value.ToString();
                status.owner = status.lobby;
                status.name = match.RoomName.Value.ToString();
                status.mode = match.Mode.Value == GameModeKind.Deathmatch ? "dm" : match.Mode.Value == GameModeKind.Snowball ? "snow" : "gifts";
                status.quick = match.Quick.Value;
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
