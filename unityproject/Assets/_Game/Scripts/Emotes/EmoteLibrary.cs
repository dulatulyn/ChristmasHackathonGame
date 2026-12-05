using System;
using Christmas.Core;
using UnityEngine;

namespace Christmas.Emotes
{
    public enum EmoteStyle : byte
    {
        Spin,
        Hop,
        Wobble,
        Bow,
        Shake,
        Flop,
    }

    [Serializable]
    public class EmoteEntry
    {
        public string key;
        public LocalizedText name;
        public AnimationClip clip;
        public bool loop;
        public float duration = 3f;
        public EmoteStyle style;
    }

    [CreateAssetMenu(menuName = "Christmas/Emote Library", fileName = "EmoteLibrary")]
    public class EmoteLibrary : ScriptableObject
    {
        public EmoteEntry[] emotes = Array.Empty<EmoteEntry>();
        public AnimationClip climb;

        static EmoteLibrary instance;

        public static EmoteLibrary Instance => instance != null ? instance : instance = Resources.Load<EmoteLibrary>("EmoteLibrary");
    }
}
