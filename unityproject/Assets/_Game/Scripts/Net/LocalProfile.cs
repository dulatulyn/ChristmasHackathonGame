using UnityEngine;

namespace Christmas.Net
{
    public static class LocalProfile
    {
        const string NicknameKey = "profile.nickname";
        public const int MaxNicknameLength = 16;

        public static string Nickname
        {
            get
            {
                string saved = PlayerPrefs.GetString(NicknameKey, string.Empty);
                if (!string.IsNullOrWhiteSpace(saved)) return saved;
                string generated = $"Игрок{Random.Range(1000, 9999)}";
                PlayerPrefs.SetString(NicknameKey, generated);
                return generated;
            }
            set => PlayerPrefs.SetString(NicknameKey, Sanitize(value));
        }

        public static string Sanitize(string value)
        {
            value = (value ?? string.Empty).Trim();
            if (value.Length > MaxNicknameLength) value = value[..MaxNicknameLength];
            return string.IsNullOrEmpty(value) ? "Игрок" : value;
        }
    }
}
