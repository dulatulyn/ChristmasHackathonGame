using Christmas.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    [RequireComponent(typeof(Text))]
    public class LocalizedLabel : MonoBehaviour
    {
        string key;
        bool upper;
        Text label;

        public static Text Bind(Text label, string key, bool upper = false)
        {
            var localized = label.GetComponent<LocalizedLabel>();
            if (localized == null) localized = label.gameObject.AddComponent<LocalizedLabel>();
            localized.label = label;
            localized.key = key;
            localized.upper = upper;
            localized.Apply();
            return label;
        }

        void OnEnable()
        {
            Localization.Changed += OnChanged;
            Apply();
        }

        void OnDisable() => Localization.Changed -= OnChanged;

        void OnChanged(Language language) => Apply();

        void Apply()
        {
            if (label == null) label = GetComponent<Text>();
            if (label == null || string.IsNullOrEmpty(key)) return;
            string text = UiText.Get(key);
            label.text = upper ? text.ToUpperInvariant() : text;
        }
    }
}
