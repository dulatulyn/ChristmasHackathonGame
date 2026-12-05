using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class Subtitles : MonoBehaviour
    {
        class Entry
        {
            public string Speaker;
            public string Text;
            public Color Color;
            public float Until;
        }

        static Subtitles instance;
        static readonly Queue<Entry> Pending = new();

        RectTransform root;
        CanvasGroup group;
        Text label;
        Entry current;

        public static void Show(string speaker, string text, float duration, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            var entry = new Entry { Speaker = speaker, Text = text, Color = color, Until = duration };
            if (instance != null && instance.current != null && Time.time < instance.current.Until)
            {
                if (Pending.Count < 3) Pending.Enqueue(entry);
                return;
            }
            if (instance != null) instance.Begin(entry);
            else if (Pending.Count < 3) Pending.Enqueue(entry);
        }

        public static void Attach(Transform parent)
        {
            if (instance != null) return;
            var go = new GameObject("Subtitles", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            instance = go.AddComponent<Subtitles>();
            instance.Build();
        }

        void Build()
        {
            root = (RectTransform)transform;
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.anchoredPosition = new Vector2(0f, 250f);
            root.sizeDelta = new Vector2(1100f, 70f);
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            UiKit.Image(root, "Back", UiKit.Rounded, new Color(0.03f, 0.04f, 0.1f, 0.62f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 64f), true);
            label = UiKit.Label(root, "Text", "", 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1060f, 58f), false, 1.5f);
            label.supportRichText = true;
        }

        void Begin(Entry entry)
        {
            current = entry;
            current.Until = Time.time + entry.Until;
            string hex = ColorUtility.ToHtmlStringRGB(Color.Lerp(entry.Color, Color.white, 0.35f));
            label.text = string.IsNullOrEmpty(entry.Speaker) ? $"<color=#{hex}><b>{entry.Text}</b></color>" : $"<color=#{hex}><b>{entry.Speaker}:</b></color> {entry.Text}";
        }

        void Update()
        {
            if ((current == null || Time.time >= current.Until) && Pending.Count > 0) Begin(Pending.Dequeue());
            bool visible = current != null && Time.time < current.Until;
            group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, Time.deltaTime * 5f);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
