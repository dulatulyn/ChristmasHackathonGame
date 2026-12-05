using System.Collections.Generic;
using System.Runtime.InteropServices;
using Christmas.Core;
using Christmas.UI;
using UnityEngine;

namespace Christmas.Net
{
    public class VoiceChat : MonoBehaviour
    {
        const int ChunkSize = 640;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void VoiceInit();
        [DllImport("__Internal")] static extern void VoiceRequest();
        [DllImport("__Internal")] static extern int VoiceState();
        [DllImport("__Internal")] static extern void VoiceSetActive(int active);
        [DllImport("__Internal")] static extern int VoiceRead(byte[] buffer, int max);
        [DllImport("__Internal")] static extern void VoicePlay(int speaker, byte[] data, int length, float volume);
        static bool Supported => true;
#else
        static void VoiceInit() { }
        static void VoiceRequest() { }
        static int VoiceState() => 0;
        static void VoiceSetActive(int active) { }
        static int VoiceRead(byte[] buffer, int max) => 0;
        static void VoicePlay(int speaker, byte[] data, int length, float volume) { }
        static bool Supported => false;
#endif

        static VoiceChat instance;
        static readonly Dictionary<ulong, float> LastHeard = new();

        readonly byte[] readBuffer = new byte[4096];
        readonly List<byte> pending = new();
        bool transmitting;
        bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode || instance != null) return;
            var go = new GameObject("VoiceChat");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<VoiceChat>();
        }

        public static string Status()
        {
            if (instance == null) return "";
            if (instance.transmitting)
            {
                if (!Supported) return "";
                return VoiceState() == 3 ? UiText.Get("mic_denied") : "● " + UiText.Get("voice_hint").Replace("C — ", "");
            }
            return "";
        }

        public static void Receive(ulong speaker, byte[] data)
        {
            if (data == null || data.Length == 0) return;
            LastHeard[speaker] = Time.unscaledTime;
            VoicePlay((int)speaker, data, data.Length, Mathf.Clamp01(Audio.GameAudio.Volume * 1.3f));
        }

        void Update()
        {
            bool want = Supported && GameInput.VoiceHeld && PlayerSession.Local != null && Heroes.HeroAvatar.Local != null;
            if (want && !initialized)
            {
                initialized = true;
                VoiceInit();
                VoiceRequest();
            }

            if (want != transmitting)
            {
                transmitting = want;
                VoiceSetActive(want ? 1 : 0);
                if (!want) Flush(true);
            }

            if (transmitting && VoiceState() == 2)
            {
                int count = VoiceRead(readBuffer, readBuffer.Length);
                for (int i = 0; i < count; i++) pending.Add(readBuffer[i]);
                Flush(false);
                if (PlayerSession.Local != null) LastHeard[PlayerSession.Local.OwnerClientId] = Time.unscaledTime;
            }

            Nameplates.Talking.Clear();
            foreach (var pair in LastHeard)
            {
                if (Time.unscaledTime - pair.Value < 0.35f) Nameplates.Talking.Add(pair.Key);
            }
        }

        void Flush(bool all)
        {
            var session = PlayerSession.Local;
            while (pending.Count >= ChunkSize || (all && pending.Count > 0))
            {
                int size = Mathf.Min(ChunkSize, pending.Count);
                var chunk = pending.GetRange(0, size).ToArray();
                pending.RemoveRange(0, size);
                if (session != null && session.IsSpawned) session.VoiceToServerRpc(chunk);
            }
        }
    }
}
