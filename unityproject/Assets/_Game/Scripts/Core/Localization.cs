using System;
using UnityEngine;

namespace Christmas.Core
{
    public enum Language : byte { Russian, Kazakh, English }

    [Serializable]
    public struct LocalizedText
    {
        public string ru;
        public string kk;
        public string en;

        public LocalizedText(string ru, string kk, string en)
        {
            this.ru = ru;
            this.kk = kk;
            this.en = en;
        }

        public string Get(Language language)
        {
            string text = language switch
            {
                Language.Kazakh => kk,
                Language.English => en,
                _ => ru,
            };
            return string.IsNullOrEmpty(text) ? ru : text;
        }

        public override string ToString() => Get(Localization.Current);
    }

    public static class Localization
    {
        const string PrefKey = "settings.language";
        static Language? current;

        public static event Action<Language> Changed;

        public static Language Current
        {
            get => current ??= (Language)PlayerPrefs.GetInt(PrefKey, (int)Language.Russian);
            set
            {
                if (current == value) return;
                current = value;
                PlayerPrefs.SetInt(PrefKey, (int)value);
                Changed?.Invoke(value);
            }
        }
    }
}
