using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public static class UiKit
    {
        public static readonly Color Navy = new(0.06f, 0.08f, 0.2f, 0.86f);
        public static readonly Color NavyDeep = new(0.03f, 0.04f, 0.12f, 0.92f);
        public static readonly Color Gold = new(1f, 0.82f, 0.36f);
        public static readonly Color Cream = new(0.98f, 0.95f, 0.88f);
        public static readonly Color Candy = new(0.86f, 0.13f, 0.2f);
        public static readonly Color Pine = new(0.13f, 0.55f, 0.32f);
        public static readonly Color Ice = new(0.62f, 0.86f, 1f);
        public static readonly Color Ink = new(0.08f, 0.06f, 0.12f);

        static Sprite rounded;
        static Sprite circle;
        static Sprite ring;
        static Sprite candyStripe;
        static Sprite snowflake;
        static Font display;
        static readonly Dictionary<string, Sprite> Icons = new();

        public static Sprite Rounded => rounded != null ? rounded : rounded = BuildRounded(64, 18);
        public static Sprite Circle => circle != null ? circle : circle = BuildCircle(128, 1f, 0f);
        public static Sprite Ring => ring != null ? ring : ring = BuildCircle(128, 1f, 0.82f);
        public static Sprite CandyStripe => candyStripe != null ? candyStripe : candyStripe = BuildStripes(64);
        public static Sprite Snowflake => snowflake != null ? snowflake : snowflake = BuildSnowflake(96);

        public static Font Display
        {
            get
            {
                if (display != null) return display;
                display = Resources.Load<Font>("Fonts/Display");
                if (display == null) display = GameFonts.Bold;
                return display;
            }
        }

        public static Sprite Icon(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (Icons.TryGetValue(name, out var cached)) return cached;
            var texture = Resources.Load<Texture2D>($"Icons/{name}");
            var sprite = texture != null ? Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f) : null;
            Icons[name] = sprite;
            return sprite;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var rect = Rect(name, parent, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, bool sliced = false)
        {
            var rect = Rect(name, parent, anchor, pivot, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            if (sliced)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 2f;
            }
            return image;
        }

        public static Image Fill(Image image, UnityEngine.UI.Image.FillMethod method, int origin, bool clockwise = true)
        {
            image.type = UnityEngine.UI.Image.Type.Filled;
            image.fillMethod = method;
            image.fillOrigin = origin;
            image.fillClockwise = clockwise;
            return image;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 box, bool display = false, float outline = 2f)
        {
            var rect = Rect(name, parent, anchor, pivot, position, box);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = display ? Display : GameFonts.Bold;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            if (outline > 0f)
            {
                var shadow = rect.gameObject.AddComponent<Outline>();
                shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
                shadow.effectDistance = new Vector2(outline, -outline);
            }
            return label;
        }

        static Sprite BuildRounded(int size, int radius)
        {
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius), 0f);
                    float dy = Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius), 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            return Finish(texture, pixels, new Vector4(radius, radius, radius, radius));
        }

        static Sprite BuildCircle(int size, float outer, float inner)
        {
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - half) * (x + 0.5f - half) + (y + 0.5f - half) * (y + 0.5f - half)) / half;
                    float a = Mathf.Clamp01((outer - d) * half) * (inner > 0f ? Mathf.Clamp01((d - inner) * half) : 1f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            return Finish(texture, pixels, Vector4.zero);
        }

        static Sprite BuildStripes(int size)
        {
            var texture = NewTexture(size);
            texture.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool red = ((x + y) / (size / 4)) % 2 == 0;
                    pixels[y * size + x] = red ? new Color32(220, 34, 52, 255) : new Color32(250, 244, 230, 255);
                }
            }
            return Finish(texture, pixels, Vector4.zero);
        }

        static Sprite BuildSnowflake(int size)
        {
            var texture = NewTexture(size);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f - half;
                    float py = y + 0.5f - half;
                    float r = Mathf.Sqrt(px * px + py * py) / half;
                    float angle = Mathf.Atan2(py, px);
                    float arm = Mathf.Abs(Mathf.Sin(angle * 3f));
                    float spoke = Mathf.Clamp01(1f - arm * half * r * 0.25f);
                    float branch = Mathf.Clamp01(1f - Mathf.Abs(Mathf.Sin(angle * 3f + 0.6f)) * half * 0.25f) * (r > 0.45f && r < 0.75f ? 1f : 0f);
                    float a = Mathf.Max(spoke, branch * 0.8f) * Mathf.Clamp01((0.95f - r) * 8f);
                    a = Mathf.Max(a, Mathf.Clamp01((0.18f - r) * 10f));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            }
            return Finish(texture, pixels, Vector4.zero);
        }

        static Texture2D NewTexture(int size) => new(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        static Sprite Finish(Texture2D texture, Color32[] pixels, Vector4 border)
        {
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
