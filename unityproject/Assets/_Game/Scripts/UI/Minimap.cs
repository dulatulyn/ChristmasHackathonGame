using System.Collections.Generic;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using UnityEngine;
using UnityEngine.UI;

namespace Christmas.UI
{
    public class Minimap : MonoBehaviour
    {
        class Marker
        {
            public RectTransform Small;
            public Image SmallImage;
            public RectTransform Big;
            public Image BigImage;
        }

        const float MinX = -47f;
        const float MaxX = 47f;
        const float MinZ = -67f;
        const float MaxZ = 67f;
        const int TextureWidth = 188;
        const int TextureHeight = 268;
        const float SmallSize = 230f;
        const float SmallRange = 34f;
        const float SpotRange = 48f;
        const float SpotMemory = 1.6f;

        static readonly RaycastHit[] Hits = new RaycastHit[1];

        RectTransform smallRoot;
        RectTransform smallMap;
        RawImage smallImage;
        RectTransform bigRoot;
        RectTransform bigMap;
        CanvasGroup bigGroup;
        Texture2D texture;
        bool bigOpen;
        float zoom = 1f;
        float nextSpot;
        readonly Dictionary<Object, float> spottedUntil = new();
        readonly Dictionary<Object, Marker> markers = new();
        readonly List<Object> stale = new();
        Marker horseMarker;
        Marker[] zoneMarkers;

        public void Build(RectTransform hudRoot)
        {
            var frame = UiKit.Image(hudRoot, "MinimapFrame", UiKit.Circle, UiKit.Gold, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(SmallSize + 12f, SmallSize + 12f));
            smallRoot = UiKit.Rect("Minimap", frame.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(SmallSize, SmallSize));
            smallRoot.gameObject.AddComponent<Image>().sprite = UiKit.Circle;
            smallRoot.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            smallRoot.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.14f, 0.92f);
            smallMap = UiKit.Rect("Map", smallRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
            smallImage = smallMap.gameObject.AddComponent<RawImage>();
            smallImage.raycastTarget = false;
            UiKit.Image(frame.transform, "Self", UiKit.Circle, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 12f));
            UiKit.Image(frame.transform, "SelfNose", UiKit.Rounded, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 3f), new Vector2(4f, 12f));
            var key = UiKit.Panel(frame.transform, "Key", UiKit.PineDeep, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-18f, 18f), new Vector2(34f, 28f), false, UiKit.Gold, 2f);
            UiKit.Label(key, "M", "M", 15, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30f, 24f), true, 0f);

            bigRoot = UiKit.Rect("BigMap", hudRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 860f));
            bigGroup = bigRoot.gameObject.AddComponent<CanvasGroup>();
            bigGroup.alpha = 0f;
            bigGroup.blocksRaycasts = false;
            UiKit.Panel(bigRoot, "Back", new Color(0.05f, 0.07f, 0.14f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(620f, 860f), true, UiKit.Gold, 5f);
            LocalizedLabel.Bind(UiKit.Label(bigRoot, "Title", "", 26, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(560f, 36f), true, 1f), "map_title");
            bigMap = UiKit.Rect("Map", bigRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(560f, 560f * (MaxZ - MinZ) / (MaxX - MinX)));
            var bigImage = bigMap.gameObject.AddComponent<RawImage>();
            bigImage.raycastTarget = false;

            texture = BakeTexture();
            smallImage.texture = texture;
            bigImage.texture = texture;
            smallMap.sizeDelta = new Vector2(MaxX - MinX, MaxZ - MinZ) * Scale;

            zoneMarkers = new Marker[2];
            for (int i = 0; i < 2; i++) zoneMarkers[i] = NewMarker(UiKit.Ring, 0f, true);
            horseMarker = NewMarker(UiKit.Circle, 15f, false);
        }

        float Scale => SmallSize / (SmallRange * 2f) * zoom;

        Texture2D BakeTexture()
        {
            var result = new Texture2D(TextureWidth, TextureHeight, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var heights = new float[TextureWidth * TextureHeight];
            for (int y = 0; y < TextureHeight; y++)
            {
                for (int x = 0; x < TextureWidth; x++)
                {
                    float wx = Mathf.Lerp(MinX, MaxX, (x + 0.5f) / TextureWidth);
                    float wz = Mathf.Lerp(MinZ, MaxZ, (y + 0.5f) / TextureHeight);
                    heights[y * TextureWidth + x] = Physics.Raycast(new Vector3(wx, 40f, wz), Vector3.down, out var hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : -5f;
                }
            }
            var pixels = new Color32[heights.Length];
            for (int y = 0; y < TextureHeight; y++)
            {
                for (int x = 0; x < TextureWidth; x++)
                {
                    float h = heights[y * TextureWidth + x];
                    float right = x + 1 < TextureWidth ? heights[y * TextureWidth + x + 1] : h;
                    float up = y + 1 < TextureHeight ? heights[(y + 1) * TextureWidth + x] : h;
                    bool edge = Mathf.Abs(right - h) > 0.6f || Mathf.Abs(up - h) > 0.6f;
                    Color color;
                    if (h < -1f) color = new Color(0.04f, 0.05f, 0.1f);
                    else if (h > 5.5f) color = new Color(0.13f, 0.15f, 0.27f);
                    else if (h > 0.6f) color = Color.Lerp(new Color(0.5f, 0.56f, 0.7f), new Color(0.66f, 0.72f, 0.86f), Mathf.InverseLerp(0.6f, 5.5f, h));
                    else color = new Color(0.36f, 0.41f, 0.55f);
                    if (edge) color = Color.Lerp(color, new Color(0.9f, 0.93f, 1f), 0.55f);
                    pixels[y * TextureWidth + x] = color;
                }
            }
            result.SetPixels32(pixels);
            result.Apply(false, true);
            return result;
        }

        Marker NewMarker(Sprite sprite, float size, bool rotateWithMap)
        {
            var marker = new Marker();
            marker.SmallImage = UiKit.Image(smallMap, "Marker", sprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            marker.Small = marker.SmallImage.rectTransform;
            marker.BigImage = UiKit.Image(bigMap, "Marker", sprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 1.3f, size * 1.3f));
            marker.Big = marker.BigImage.rectTransform;
            return marker;
        }

        Vector2 MapPoint(Vector3 world, RectTransform map) =>
            new((world.x - (MinX + MaxX) * 0.5f) / (MaxX - MinX) * map.rect.width, (world.z - (MinZ + MaxZ) * 0.5f) / (MaxZ - MinZ) * map.rect.height);

        void Place(Marker marker, Vector3 world, Color color, bool visible, float size)
        {
            marker.Small.gameObject.SetActive(visible);
            marker.Big.gameObject.SetActive(visible);
            if (!visible) return;
            marker.SmallImage.color = color;
            marker.BigImage.color = color;
            marker.Small.anchoredPosition = MapPoint(world, smallMap);
            marker.Big.anchoredPosition = MapPoint(world, bigMap);
            marker.Small.sizeDelta = Vector2.one * size;
            marker.Big.sizeDelta = Vector2.one * size * 1.2f;
        }

        void Update()
        {
            if (smallRoot == null) return;
            var local = HeroAvatar.Local;
            var cam = ThirdPersonCamera.Instance;
            bool hidden = local == null || GameMode.MatchManager.IsSnowball;
            smallRoot.parent.gameObject.SetActive(!hidden);
            if (hidden)
            {
                bigGroup.alpha = 0f;
                return;
            }

            if (GameInput.MapPressed) bigOpen = !bigOpen;
            if (UnityEngine.InputSystem.Keyboard.current != null)
            {
                if (UnityEngine.InputSystem.Keyboard.current.equalsKey.wasPressedThisFrame || UnityEngine.InputSystem.Keyboard.current.numpadPlusKey.wasPressedThisFrame) zoom = Mathf.Min(2f, zoom + 0.25f);
                if (UnityEngine.InputSystem.Keyboard.current.minusKey.wasPressedThisFrame || UnityEngine.InputSystem.Keyboard.current.numpadMinusKey.wasPressedThisFrame) zoom = Mathf.Max(0.5f, zoom - 0.25f);
            }
            bigGroup.alpha = Mathf.MoveTowards(bigGroup.alpha, bigOpen ? 1f : 0f, Time.unscaledDeltaTime * 8f);

            smallMap.sizeDelta = new Vector2(MaxX - MinX, MaxZ - MinZ) * Scale;
            float yaw = cam != null ? cam.Yaw : local.transform.eulerAngles.y;
            smallMap.localRotation = Quaternion.Euler(0f, 0f, yaw);
            Vector2 offset = MapPoint(local.transform.position, smallMap);
            smallMap.anchoredPosition = -(Vector2)(smallMap.localRotation * offset);

            if (Time.time >= nextSpot)
            {
                nextSpot = Time.time + 0.2f;
                Spot(local);
            }
            Draw(local);
        }

        void Spot(HeroAvatar local)
        {
            var spotters = new List<HeroAvatar>();
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar != null && avatar.Health.IsAlive && (avatar == local || avatar.IsAllyOf(local))) spotters.Add(avatar);
            }
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar == null || !local.IsEnemyOf(avatar) || !avatar.Health.IsAlive) continue;
                if (Seen(spotters, avatar.transform.position + Vector3.up * 1.2f, avatar)) spottedUntil[avatar] = Time.time + SpotMemory;
            }
            foreach (var gift in Gift.All)
            {
                if (gift == null || gift.State.Value != GiftState.Free) continue;
                if (Seen(spotters, gift.transform.position + Vector3.up * 0.3f, null)) spottedUntil[gift] = Time.time + SpotMemory * 4f;
            }
        }

        static bool Seen(List<HeroAvatar> spotters, Vector3 target, HeroAvatar targetAvatar)
        {
            foreach (var spotter in spotters)
            {
                Vector3 eye = spotter.transform.position + Vector3.up * 1.6f;
                Vector3 offset = target - eye;
                float distance = offset.magnitude;
                if (distance > SpotRange) continue;
                Vector3 flat = new Vector3(offset.x, 0f, offset.z);
                if (distance > 4f && Vector3.Angle(spotter.transform.forward, flat) > 75f) continue;
                int count = Physics.RaycastNonAlloc(eye, offset / distance, Hits, distance - 0.4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (count == 0) return true;
                var blocker = Hits[0].collider.GetComponentInParent<HeroAvatar>();
                if (blocker != null) return true;
            }
            return false;
        }

        void Draw(HeroAvatar local)
        {
            var seen = new HashSet<Object>();
            foreach (var avatar in HeroAvatar.All)
            {
                if (avatar == null || avatar == local) continue;
                bool ally = avatar.IsAllyOf(local);
                bool visible = avatar.Health.IsAlive && (ally || (spottedUntil.TryGetValue(avatar, out float until) && Time.time < until));
                var marker = Get(avatar, UiKit.Circle);
                Color color = ally ? new Color(0.45f, 0.95f, 0.55f) : new Color(1f, 0.3f, 0.3f);
                Place(marker, avatar.transform.position, color, visible, ally ? 12f : 14f);
                seen.Add(avatar);
            }
            foreach (var gift in Gift.All)
            {
                if (gift == null) continue;
                bool carried = gift.State.Value == GiftState.Carried;
                bool free = gift.State.Value == GiftState.Free;
                bool visible = free && spottedUntil.TryGetValue(gift, out float until) && Time.time < until;
                var marker = Get(gift, UiKit.Rounded);
                Place(marker, gift.transform.position, UiKit.Gold, visible && !carried, 10f);
                seen.Add(gift);
            }

            foreach (var pair in markers)
            {
                if (!seen.Contains(pair.Key)) stale.Add(pair.Key);
            }
            foreach (var key in stale)
            {
                var marker = markers[key];
                if (marker.Small != null) Destroy(marker.Small.gameObject);
                if (marker.Big != null) Destroy(marker.Big.gameObject);
                markers.Remove(key);
            }
            stale.Clear();

            bool dm = MatchManager.IsDeathmatch;
            var red = GiftZone.For(Team.Red);
            var blue = GiftZone.For(Team.Blue);
            if (red != null) Place(zoneMarkers[0], red.transform.position, Team.Red.ToColor(), !dm, 26f);
            if (blue != null) Place(zoneMarkers[1], blue.transform.position, Team.Blue.ToColor(), !dm, 26f);

            var match = MatchManager.Instance;
            bool horse = match != null && match.IsSpawned && match.HorseActive.Value;
            Place(horseMarker, horse ? match.HorsePosition.Value : Vector3.zero, new Color(0.95f, 0.7f, 0.35f), horse, 14f);

            var self = Get(local, UiKit.Circle);
            Place(self, local.transform.position, Color.white, true, 0f);
            self.Small.gameObject.SetActive(false);
            self.Big.sizeDelta = Vector2.one * 16f;
            self.BigImage.color = Color.white;
        }

        Marker Get(Object key, Sprite sprite)
        {
            if (markers.TryGetValue(key, out var marker)) return marker;
            marker = NewMarker(sprite, 12f, false);
            markers[key] = marker;
            return marker;
        }
    }
}
