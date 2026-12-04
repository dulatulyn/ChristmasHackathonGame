using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Christmas.Core;
using Christmas.GameMode;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Christmas.EditorTools.Map
{
    public static class ChristmasTownBuilder
    {
        const string PrefabFolder = "Assets/_Game/Prefabs/Map";
        const string PrefabPath = PrefabFolder + "/ChristmasTown.prefab";
        const string MaterialFolder = "Assets/_Game/Art/Materials/Map";
        const string TextureFolder = "Assets/_Game/Art/Textures/Map";
        const string SurfaceFolder = "Assets/_Game/Art/Textures/Surfaces";
        const string DecalFolder = "Assets/_Game/Art/Textures/Decals";
        const string Megakit = "Assets/ThirdParty/Props/quaternius-medieval-village-megakit/";
        const string FantasyProps = "Assets/ThirdParty/Props/quaternius-fantasy-props-megakit/";
        const string KayKit = "Assets/ThirdParty/Props/kaykit-holiday-bits/";
        const string Kenney = "Assets/ThirdParty/Props/kenney-holiday-kit/";
        const string FxGlowPath = "Assets/_Game/Art/Materials/M_FxGlow.mat";
        const string DetailLayerName = "Detail";
        const float Walk = 4.5f;
        const float Deck = 3.8f;
        const float Rail = 1f;
        const float Storey = 3.12f;
        const float SpawnZ = 59.5f;
        const float ZoneZ = 49.5f;

        static readonly Color LanternColor = new(1f, 0.72f, 0.42f);

        static readonly Vector3[] HalfGiftSpawns =
        {
            new(-35f, 0f, -25f),
            new(-35f, 0f, -12.5f),
            new(-6.5f, 0f, -22.5f),
            new(11.5f, Walk, -23f),
            new(19.5f, 0f, -33.5f),
            new(33f, 0f, -10.5f),
        };

        static readonly Vector3[] CenterGiftSpawns =
        {
            new(-12f, 0f, 0f),
            new(12f, 0f, 0f),
            new(-21.5f, Walk, 0f),
        };

        enum Style
        {
            Brick,
            Stone,
            Plaster,
        }

        [MenuItem("Christmas/Map/Build Christmas Town Greybox")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Christmas Town: exit Play Mode before building the map.");
                return;
            }

            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(TextureFolder);

            var palette = Palette.Load();
            if (palette == null) return;

            var town = new Town(palette, DetailLayer());
            try
            {
                town.Build();
                palette.Save();
                string optimized = MapOptimizer.Apply(town.Root);
                PrefabUtility.SaveAsPrefabAsset(town.Root, PrefabPath);
                Debug.Log($"Christmas Town saved to {PrefabPath}: {town.Root.GetComponentsInChildren<Transform>().Length} objects, {town.Root.GetComponentsInChildren<Light>().Length} lights, {Previewer.Triangles(town.Root, null)} triangles. {optimized}");
            }
            finally
            {
                Object.DestroyImmediate(town.Root);
            }
        }

        [MenuItem("Christmas/Map/Render Previews")]
        public static void RenderPreviews()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Christmas Town: exit Play Mode before rendering previews.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"Christmas Town: build the map first, {PrefabPath} is missing.");
                return;
            }

            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "research", "map-previews"));
            Directory.CreateDirectory(folder);
            Previewer.Render(prefab, folder);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static int DetailLayer()
        {
            int layer = LayerMask.NameToLayer(DetailLayerName);
            if (layer >= 0) return layer;
            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = manager.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var entry = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(entry.stringValue)) continue;
                entry.stringValue = DetailLayerName;
                manager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            return 0;
        }

        static Vector3 Flip(Vector3 v) => new(v.x, v.y, -v.z);

        static float Hash(Vector3 v) => Mathf.Abs(Mathf.Sin(Vector3.Dot(v, new Vector3(12.9898f, 78.233f, 37.719f))) * 43758.5453f) % 1f;

        sealed class Palette
        {
            public Material Ground, Plaza, TrackBed, Stone, StoneDark, BrickWall, StoneWall, PlasterWall, Roof, Timber, SignRed, CandyRed, CandyWhite;
            public Material KitRedBrick, KitStone, KitBrick, KitPlaster, KitRock, KitRoof, KitWood, KitMetal, PropFurniture, PropMetal, PropCloth, Holiday, KenneyAtlas;
            public Material GlassLit, GlassDim, HolidayGlow, Lamp, Star, BulbGold, BulbWarm, BulbRed, BulbGreen, CityWindow;
            public Material Clock, Metal, Rail, Gold, Bronze, TeamRed, TeamBlue, GlowPool, Zone;
            readonly List<Material> all = new();
            readonly Dictionary<string, Material> decals = new();

            public static Palette Load()
            {
                if (Shader.Find("Christmas/SnowLit") == null)
                {
                    Debug.LogError("Christmas Town: Christmas/SnowLit shader not found.");
                    return null;
                }

                var kitRock = Kit("T_RockTrim_BaseColor.png");
                var kitRockN = Kit("T_RockTrim_Normal.png", true);
                var kitWood = Kit("T_WoodTrim_BaseColor.png");
                var kitWoodN = Kit("T_WoodTrim_Normal.png", true);
                var furniture = Props("T_Trim_Furniture_BaseColor.png");
                var furnitureN = Props("T_Trim_Furniture_Normal.png", true);
                var metal = Props("T_Trim_Metal_BaseColor.png");
                var metalN = Props("T_Trim_Metal_Normal.png", true);
                var clothN = Props("T_Trim_Cloth_Normal.png", true);
                var holiday = Configure(KayKit + "holiday_bits_texture.png", 1024, true, false);
                var colormap = Configure(Kenney + "Textures/colormap.png", 256, true, false);
                var clock = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DecalFolder}/clock_face_lit.png");

                var p = new Palette();
                p.Ground = p.Make("M_Map_Ground", Color.white, 0f, Albedo("cobble_snow"), Normal("cobble_snow"), true, 3.2f, smoothness: 0.4f, sharpness: 4f);
                p.Plaza = p.Make("M_Map_Plaza", new Color(0.9f, 0.92f, 1f), 0f, Albedo("paving_square"), Normal("paving_square"), true, 2.6f, smoothness: 0.55f, sharpness: 4f);
                p.TrackBed = p.Make("M_Map_TrackBed", new Color(0.62f, 0.62f, 0.68f), 0f, Albedo("cobble_clean"), Normal("cobble_clean"), true, 1.8f, smoothness: 0.45f, sharpness: 4f);
                p.Stone = p.Make("M_Map_Stone", Color.white, 0.42f, Albedo("stone_ashlar"), Normal("stone_ashlar"), true, 2.6f);
                p.StoneDark = p.Make("M_Map_StoneDark", Color.white, 0.42f, Albedo("stone_dark"), Normal("stone_dark"), true, 2f);
                p.BrickWall = p.Make("M_Map_BrickWall", Color.white, 0.42f, Albedo("brick_red"), Normal("brick_red"), true, 2.2f);
                p.StoneWall = p.Make("M_Map_StoneWall", Color.white, 0.42f, Albedo("stone_dark"), Normal("stone_dark"), true, 2.6f);
                p.PlasterWall = p.Make("M_Map_PlasterWall", new Color(0.95f, 0.9f, 0.82f), 0.42f, Albedo("plaster"), Normal("plaster"), true, 3f);
                p.Roof = p.Make("M_Map_Roof", Color.white, 0.62f, Albedo("roof_slate_snow"), Normal("roof_slate_snow"), true, 2.5f);
                p.Timber = p.Make("M_Map_Timber", Color.white, 0.4f, Albedo("wood_planks"), Normal("wood_planks"), true, 2f);
                p.SignRed = p.Make("M_Map_SignRed", new Color(0.62f, 0.08f, 0.1f), 0.45f);
                p.CandyRed = p.Make("M_Map_CandyRed", new Color(0.85f, 0.1f, 0.12f), 0.3f, smoothness: 0.6f, emission: new Color(0.08f, 0f, 0f));
                p.CandyWhite = p.Make("M_Map_CandyWhite", new Color(0.95f, 0.93f, 0.9f), 0.3f, smoothness: 0.6f, emission: new Color(0.05f, 0.05f, 0.05f));

                p.KitRedBrick = p.Make("M_Kit_RedBrick", Color.white, 0.42f, Albedo("brick_red"), Normal("brick_red"));
                p.KitStone = p.Make("M_Kit_Stone", Color.white, 0.42f, Albedo("stone_dark"), Normal("stone_dark"));
                p.KitBrick = p.Make("M_Kit_Brick", Color.white, 0.42f, Albedo("stone_ashlar"), Normal("stone_ashlar"));
                p.KitPlaster = p.Make("M_Kit_Plaster", new Color(0.95f, 0.9f, 0.82f), 0.42f, Albedo("plaster"), Normal("plaster"));
                p.KitRock = p.Make("M_Kit_Rock", new Color(0.72f, 0.72f, 0.78f), 0.42f, kitRock, kitRockN);
                p.KitRoof = p.Make("M_Kit_Roof", new Color(0.85f, 0.85f, 0.9f), 0.62f, Albedo("roof_slate"), Normal("roof_slate"));
                p.KitWood = p.Make("M_Kit_Wood", new Color(0.62f, 0.5f, 0.44f), 0.4f, kitWood, kitWoodN);
                p.KitMetal = p.Make("M_Kit_Metal", new Color(0.2f, 0.2f, 0.24f), 0.35f, smoothness: 0.55f);
                p.PropFurniture = p.Make("M_Prop_Furniture", new Color(0.85f, 0.78f, 0.74f), 0.35f, furniture, furnitureN);
                p.PropMetal = p.Make("M_Prop_Metal", new Color(0.7f, 0.7f, 0.75f), 0.3f, metal, metalN, smoothness: 0.5f);
                p.PropCloth = p.Make("M_Prop_Cloth", Color.white, 0.5f, Albedo("awning_red_white"), clothN, emission: new Color(0.08f, 0.06f, 0.05f));
                p.Holiday = p.Make("M_Prop_Holiday", Color.white, 0.3f, holiday, null, smoothness: 0.35f);
                p.KenneyAtlas = p.Make("M_Prop_Kenney", Color.white, 0.3f, colormap, null);

                p.GlassLit = p.Make("M_Map_GlassLit", new Color(1f, 0.82f, 0.55f), 0f, smoothness: 0.85f, emission: new Color(2.3f, 1.45f, 0.62f));
                p.GlassDim = p.Make("M_Map_GlassDim", new Color(0.22f, 0.24f, 0.34f), 0f, smoothness: 0.85f, emission: new Color(0.45f, 0.3f, 0.16f));
                p.HolidayGlow = p.Make("M_Prop_HolidayGlow", Color.white, 0f, holiday, null, emission: new Color(2.2f, 1.9f, 1.5f), emissionMap: holiday);
                p.Lamp = p.Make("M_Map_Lamp", new Color(1f, 0.85f, 0.55f), 0f, emission: new Color(3f, 1.95f, 0.85f));
                p.Star = p.Make("M_Map_Star", new Color(1f, 0.85f, 0.4f), 0f, emission: new Color(3.2f, 2.4f, 0.9f));
                p.BulbGold = p.Make("M_Map_BulbGold", new Color(1f, 0.8f, 0.4f), 0f, emission: new Color(3f, 2f, 0.7f));
                p.BulbWarm = p.Make("M_Map_BulbWarm", new Color(1f, 0.95f, 0.85f), 0f, emission: new Color(2.6f, 2.3f, 1.7f));
                p.BulbRed = p.Make("M_Map_BulbRed", new Color(1f, 0.25f, 0.2f), 0f, emission: new Color(2.8f, 0.4f, 0.22f));
                p.BulbGreen = p.Make("M_Map_BulbGreen", new Color(0.3f, 1f, 0.4f), 0f, emission: new Color(0.4f, 2f, 0.5f));
                var cityWindows = WindowGrid();
                p.CityWindow = p.Make("M_Map_CityWindow", Color.white, 0.4f, cityWindows, emission: new Color(1.9f, 1.25f, 0.6f), emissionMap: cityWindows);
                p.Clock = p.Make("M_Map_Clock", Color.white, 0f, clock, emission: new Color(1.5f, 1.25f, 0.85f), emissionMap: clock);
                p.Metal = p.Make("M_Map_Metal", Color.white, 0.35f, Albedo("iron"), Normal("iron"), true, 1.5f, smoothness: 0.55f);
                p.Rail = p.Make("M_Map_Rail", new Color(0.62f, 0.64f, 0.7f), 0f, smoothness: 0.85f);
                p.Gold = p.Make("M_Map_Gold", new Color(1f, 0.78f, 0.35f), 0.2f, smoothness: 0.75f, emission: new Color(0.25f, 0.16f, 0.03f));
                p.Bronze = p.Make("M_Map_Bronze", new Color(0.32f, 0.48f, 0.42f), 0.55f, smoothness: 0.55f);
                p.TeamRed = p.Make("M_Map_TeamRed", TeamExtensions.RedColor, 0.35f, emission: TeamExtensions.RedColor * 0.35f);
                p.TeamBlue = p.Make("M_Map_TeamBlue", TeamExtensions.BlueColor, 0.35f, emission: TeamExtensions.BlueColor * 0.35f);
                p.GlowPool = p.Unlit("M_Map_GlowPool", GlowTexture(), new Color(1f, 0.6f, 0.28f, 0.42f), true);
                p.Zone = AssetDatabase.LoadAssetAtPath<Material>(FxGlowPath);
                return p;
            }

            public void Save()
            {
                foreach (var material in all) AssetDatabase.SaveAssetIfDirty(material);
            }

            public Material Remap(string source, Material wall, bool lit)
            {
                string name = source.Replace(" (Instance)", "");
                return name switch
                {
                    "MI_UnevenBrick" => wall ?? KitStone,
                    "MI_Brick" => KitBrick,
                    "MI_RedBrick" => KitRedBrick,
                    "MI_Plaster" => KitPlaster,
                    "MI_RockTrim" => KitRock,
                    "MI_RoundTiles" => KitRoof,
                    "MI_WoodTrim" => KitWood,
                    "MI_WoodTrim_Wear" => KitWood,
                    "MI_WindowGlass" => lit ? GlassLit : GlassDim,
                    "MI_MetalOrnaments" => KitMetal,
                    "MI_Trim_Furniture" => PropFurniture,
                    "MI_Trim_Metal" => PropMetal,
                    "MI_Banner" => PropCloth,
                    "holiday" => Holiday,
                    "holiday_glow" => HolidayGlow,
                    "colormap" => KenneyAtlas,
                    _ => KitPlaster,
                };
            }

            public Material Decal(string name)
            {
                if (decals.TryGetValue(name, out var material)) return material;
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DecalFolder}/{name}.png");
                if (texture == null) Debug.LogWarning($"Christmas Town: decal missing {name}");
                if (name.StartsWith("neon_")) material = Unlit($"M_Decal_{name}", texture, new Color(2.6f, 2.6f, 2.6f, 1f), true);
                else if (name.StartsWith("emblem_")) material = Unlit($"M_Decal_{name}", texture, new Color(1.5f, 1.5f, 1.5f, 0.92f), false);
                else if (name.StartsWith("win_")) material = Make($"M_Decal_{name}", Color.white, 0f, texture, smoothness: 0.75f, emission: name == "win_dark" ? new Color(0.3f, 0.24f, 0.2f) : new Color(1.6f, 1.3f, 0.95f), emissionMap: texture);
                else material = Cutout($"M_Decal_{name}", texture, DecalGlow(name));
                decals[name] = material;
                return material;
            }

            static Color DecalGlow(string name)
            {
                if (name.StartsWith("shopwin_")) return new Color(1.5f, 1.25f, 0.95f);
                if (name.StartsWith("sign_")) return new Color(0.85f, 0.75f, 0.6f);
                if (name == "garland_lights") return new Color(1.4f, 1.2f, 0.9f);
                if (name.StartsWith("garland_") || name.StartsWith("bunting_") || name.StartsWith("awning_")) return new Color(0.4f, 0.34f, 0.28f);
                if (name.StartsWith("banner_")) return new Color(0.35f, 0.28f, 0.26f);
                if (name.StartsWith("poster_")) return new Color(0.5f, 0.45f, 0.4f);
                if (name.StartsWith("door_")) return new Color(0.4f, 0.34f, 0.28f);
                return new Color(0.2f, 0.2f, 0.22f);
            }

            Material Load(string name, string shaderName)
            {
                string path = $"{MaterialFolder}/{name}.mat";
                var shader = Shader.Find(shaderName);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                all.Add(material);
                return material;
            }

            Material Make(string name, Color color, float snow, Texture2D map = null, Texture2D normal = null, bool triplanar = false, float tile = 2f, float smoothness = 0.2f, float sharpness = 10f, Color? emission = null, Texture2D emissionMap = null)
            {
                var material = Load(name, "Christmas/SnowLit");
                material.SetColor("_BaseColor", color);
                material.SetTexture("_BaseMap", map);
                material.SetFloat("_Triplanar", triplanar ? 1f : 0f);
                material.SetFloat("_TileSize", tile);
                material.SetFloat("_SnowAmount", snow);
                material.SetFloat("_SnowSharpness", sharpness);
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", 0.8f);
                material.SetFloat("_Smoothness", smoothness);
                material.SetColor("_EmissionColor", emission ?? Color.black);
                material.SetTexture("_EmissionMap", emissionMap);
                return material;
            }

            Material Cutout(string name, Texture2D texture, Color emission)
            {
                var material = Load(name, "Universal Render Pipeline/Simple Lit");
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.45f);
                material.SetFloat("_Cull", 0f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
                material.SetTexture("_EmissionMap", texture);
                material.SetColor("_EmissionColor", emission);
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                return material;
            }

            Material Unlit(string name, Texture2D texture, Color color, bool additive)
            {
                var material = Load(name, "Universal Render Pipeline/Unlit");
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_Blend", additive ? 2f : 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_Cull", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetTexture("_BaseMap", texture);
                material.SetColor("_BaseColor", color);
                return material;
            }

            static Texture2D Albedo(string surface) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{SurfaceFolder}/{surface}/{surface}_albedo.jpg");

            static Texture2D Normal(string surface) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{SurfaceFolder}/{surface}/{surface}_normal.png");

            static Texture2D Kit(string file, bool normal = false) => Configure(Megakit + "Textures/" + file, 1024, true, normal);

            static Texture2D Props(string file, bool normal = false) => Configure(FantasyProps + "Textures/" + file, 1024, true, normal);

            static Texture2D Configure(string path, int maxSize, bool repeat, bool normal)
            {
                if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return null;
                var wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.maxTextureSize != maxSize || importer.wrapMode != wrap || importer.textureType != type || importer.anisoLevel != 4)
                {
                    importer.maxTextureSize = maxSize;
                    importer.wrapMode = wrap;
                    importer.textureType = type;
                    importer.anisoLevel = 4;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            static Texture2D WindowGrid()
            {
                string path = $"{TextureFolder}/T_Map_CityWindows.png";
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                {
                    const int width = 256;
                    const int height = 512;
                    const int columns = 4;
                    const int rows = 8;
                    var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                    var wall = new Color(0.06f, 0.05f, 0.06f);
                    for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++)
                            texture.SetPixel(x, y, wall);
                    var random = new System.Random(7);
                    int cellW = width / columns;
                    int cellH = height / rows;
                    for (int r = 0; r < rows; r++)
                    {
                        for (int c = 0; c < columns; c++)
                        {
                            bool lit = random.NextDouble() < 0.55;
                            float warmth = (float)random.NextDouble();
                            var color = lit ? Color.Lerp(new Color(1f, 0.62f, 0.28f), new Color(1f, 0.86f, 0.55f), warmth) : new Color(0.08f, 0.09f, 0.14f);
                            int x0 = c * cellW + cellW / 4;
                            int y0 = r * cellH + cellH / 5;
                            for (int y = y0; y < y0 + cellH * 3 / 5; y++)
                                for (int x = x0; x < x0 + cellW / 2; x++)
                                    texture.SetPixel(x, y, color);
                        }
                    }
                    texture.Apply();
                    File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                    AssetDatabase.ImportAsset(path);
                }
                return Configure(path, 512, true, false);
            }

            static Texture2D GlowTexture()
            {
                string path = $"{TextureFolder}/T_Map_GlowRadial.png";
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                {
                    const int size = 128;
                    var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                        {
                            float dx = (x + 0.5f) / size * 2f - 1f;
                            float dy = (y + 0.5f) / size * 2f - 1f;
                            float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                            texture.SetPixel(x, y, new Color(1f, 1f, 1f, falloff * falloff));
                        }
                    }
                    texture.Apply();
                    File.WriteAllBytes(Path.GetFullPath(path), texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                    AssetDatabase.ImportAsset(path);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
        }

        sealed class ModelInfo
        {
            public Mesh Mesh;
            public string[] Materials;
            public Matrix4x4 Local;
            public Quaternion Rotation;
        }

        sealed class Town
        {
            const StaticEditorFlags LargeFlags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            const StaticEditorFlags SmallFlags = StaticEditorFlags.OccludeeStatic;

            static readonly string[] Doors = { "door_wreath_green", "door_wreath_red", "door_wreath_oak" };
            static readonly string[] LitWindows = { "win_curtains", "win_family", "win_tree", "win_fireplace", "win_cat", "win_arched" };
            static readonly string[] Posters = { "poster_snowman", "poster_nutcracker", "poster_skating", "poster_ded_moroz", "poster_mouse_king", "poster_miner_karaganda" };
            static readonly string[] ShopWindows = { "shopwin_toys", "shopwin_sweets", "shopwin_gifts", "shopwin_bakery", "shopwin_ornaments" };

            static readonly string[] PresentModels =
            {
                "present_A_red", "present_B_green", "present_C_blue", "present_D_yellow", "present_E_white", "present_F_red", "present_sphere_A_green",
            };

            readonly Palette p;
            readonly int detailLayer;
            readonly List<GameObject> half = new();
            readonly Dictionary<string, ModelInfo> models = new();
            bool recording;
            Transform ground, buildings, walkways, stairs, cover, decor, lights, bounds, gameplay;

            public GameObject Root { get; private set; }

            public Town(Palette palette, int detail)
            {
                p = palette;
                detailLayer = detail;
            }

            public void Build()
            {
                Root = new GameObject("ChristmasTown");
                ground = Group("Ground");
                buildings = Group("Buildings");
                walkways = Group("Walkways");
                stairs = Group("Stairs");
                cover = Group("Cover");
                decor = Group("Decor");
                lights = Group("Lights");
                bounds = Group("Bounds");
                gameplay = Group("Gameplay");

                BuildCenter();
                recording = true;
                BuildHalf();
                recording = false;
                MirrorHalf();
                BuildTeams();
                BuildGiftSpawns();
            }

            Transform Group(string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(Root.transform, false);
                return go.transform;
            }

            void BuildCenter()
            {
                Block(ground, "GroundSlab", -80f, 80f, -1f, 0f, -96f, 96f, p.Ground);
                PlazaFloor();
                Boundaries();
                Statue();
                ClockTowerCore();
                KaragandaSigns();
                MarketTree();
                foreach (var gift in CenterGiftSpawns) Glow(gift + Vector3.up * 0.05f, 3.5f);
            }

            void BuildHalf()
            {
                CityRing();
                OuterRows();
                BaseArea();
                WestBlock();
                EastBlock();
                Avenue();
                WestStreet();
                MarketStreet();
                Ring();
                ClockTowerBase();
                PlazaHalf();
                MarketSquare();
                Garlands();
                StreetLights();
                SnowPiles();
            }

            void MirrorHalf()
            {
                foreach (var source in half)
                {
                    var t = source.transform;
                    var copy = Object.Instantiate(source, t.parent);
                    copy.name = source.name;
                    var rotation = Quaternion.LookRotation(Flip(t.rotation * Vector3.forward), Flip(t.rotation * Vector3.up));
                    copy.transform.SetPositionAndRotation(Flip(t.position), rotation);
                    copy.transform.localScale = t.localScale;
                }
            }

            void Finish(GameObject go, bool detail)
            {
                if (detail)
                {
                    go.layer = detailLayer;
                    GameObjectUtility.SetStaticEditorFlags(go, SmallFlags);
                    var renderer = go.GetComponent<Renderer>();
                    if (renderer != null) renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                else GameObjectUtility.SetStaticEditorFlags(go, LargeFlags);
                if (recording) half.Add(go);
            }

            GameObject Make(PrimitiveType type, Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale, Material material, bool collide, bool detail = false)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(position, rotation);
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = material;
                var collider = go.GetComponent<Collider>();
                if (!collide || type == PrimitiveType.Cylinder) Object.DestroyImmediate(collider);
                if (collide && type == PrimitiveType.Cylinder)
                {
                    var mesh = go.AddComponent<MeshCollider>();
                    mesh.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                    mesh.convex = true;
                }
                Finish(go, detail);
                return go;
            }

            GameObject Block(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1, Material material, bool collide = true, bool detail = false)
            {
                var center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
                return Make(PrimitiveType.Cube, parent, name, center, Quaternion.identity, new Vector3(x1 - x0, y1 - y0, z1 - z0), material, collide, detail);
            }

            GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collide = true, bool detail = false) =>
                Make(PrimitiveType.Cube, parent, name, center, Quaternion.identity, size, material, collide, detail);

            GameObject Cylinder(Transform parent, string name, Vector3 bottom, float radius, float height, Material material, bool collide, bool detail = false) =>
                Make(PrimitiveType.Cylinder, parent, name, bottom + Vector3.up * (height * 0.5f), Quaternion.identity, new Vector3(radius * 2f, height * 0.5f, radius * 2f), material, collide, detail);

            GameObject Part(Transform parent, string name, Vector3 origin, Quaternion rotation, Vector3 local, Vector3 size, Material material, bool collide, bool detail = false) =>
                Make(PrimitiveType.Cube, parent, name, origin + rotation * local, rotation, size, material, collide, detail);

            GameObject Quad(string name, Vector3 center, Vector3 outward, float width, float height, Material material, bool detail = false)
            {
                var go = Make(PrimitiveType.Quad, decor, name, center, Quaternion.LookRotation(-outward, Vector3.up), new Vector3(width, height, 1f), material, false, detail);
                go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }

            void Glow(Vector3 center, float size) =>
                Make(PrimitiveType.Quad, decor, "GlowPool", center, Quaternion.Euler(90f, 0f, 0f), new Vector3(size, size, 1f), p.GlowPool, false, true);

            void Solid(Transform parent, string name, Vector3 center, Quaternion rotation, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(center, rotation);
                go.AddComponent<BoxCollider>().size = size;
                GameObjectUtility.SetStaticEditorFlags(go, LargeFlags);
                if (recording) half.Add(go);
            }

            ModelInfo Model(string path)
            {
                if (models.TryGetValue(path, out var info)) return info;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var filter = asset != null ? asset.GetComponentInChildren<MeshFilter>() : null;
                if (filter == null)
                {
                    Debug.LogWarning($"Christmas Town: model missing {path}");
                    models[path] = null;
                    return null;
                }
                info = new ModelInfo
                {
                    Mesh = filter.sharedMesh,
                    Materials = filter.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m != null ? m.name : "").ToArray(),
                    Local = asset.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix,
                    Rotation = Quaternion.Inverse(asset.transform.rotation) * filter.transform.rotation,
                };
                models[path] = info;
                return info;
            }

            GameObject Place(string path, Transform parent, Vector3 position, Quaternion rotation, Vector3 scale, bool detail, Material wall = null, bool lit = true)
            {
                var info = Model(path);
                if (info == null) return null;
                var matrix = Matrix4x4.TRS(position, rotation, scale) * info.Local;
                var go = new GameObject(Path.GetFileNameWithoutExtension(path));
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(matrix.GetColumn(3), rotation * info.Rotation);
                go.transform.localScale = new Vector3(matrix.GetColumn(0).magnitude, matrix.GetColumn(1).magnitude, matrix.GetColumn(2).magnitude);
                go.AddComponent<MeshFilter>().sharedMesh = info.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = info.Materials.Select(n => p.Remap(n, wall, lit)).ToArray();
                Finish(go, detail);
                return go;
            }

            void Ramp(string name, Vector3 low, Vector3 high, float width)
            {
                Vector3 rise = high - low;
                Vector3 forward = rise.normalized;
                Vector3 flat = new Vector3(rise.x, 0f, rise.z).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, flat);
                Vector3 normal = Vector3.Cross(forward, right);
                float thickness = rise.y * Vector3.Dot(forward, flat) + 0.3f;
                Vector3 start = low - forward * 1.2f;
                Vector3 center = (start + high) * 0.5f - normal * (thickness * 0.5f);
                var size = new Vector3(width, thickness, Vector3.Distance(start, high));
                Make(PrimitiveType.Cube, stairs, name, center, Quaternion.LookRotation(forward, normal), size, p.StoneDark, true);

                float run = new Vector3(rise.x, 0f, rise.z).magnitude;
                int steps = Mathf.CeilToInt(rise.y / 0.3f);
                var facing = Quaternion.LookRotation(flat, Vector3.up);
                for (int i = 0; i < steps; i++)
                {
                    float y0 = rise.y * i / steps;
                    float y1 = rise.y * (i + 1) / steps;
                    float d = run * (i + 0.5f) / steps;
                    var stepCenter = low + flat * d + Vector3.up * ((y0 + y1) * 0.5f - 0.02f);
                    Make(PrimitiveType.Cube, stairs, name + "_Step", stepCenter, facing, new Vector3(width + 0.1f, y1 - y0 + 0.08f, run / steps + 0.02f), p.Stone, false);
                }
            }

            void Parapet(string name, float x0, float x1, float z0, float z1) =>
                Block(walkways, name, x0, x1, Walk, Walk + Rail, z0, z1, p.StoneDark);

            void BraceAlongX(float x0, float x1, float z, float y) =>
                Make(PrimitiveType.Cube, walkways, "ArchBrace", new Vector3((x0 + x1) * 0.5f, y, z), Quaternion.Euler(45f, 0f, 0f), new Vector3(x1 - x0, 1.1f, 1.1f), p.Stone, false);

            void BraceAlongZ(float z0, float z1, float x, float y) =>
                Make(PrimitiveType.Cube, walkways, "ArchBrace", new Vector3(x, y, (z0 + z1) * 0.5f), Quaternion.Euler(0f, 0f, 45f), new Vector3(1.1f, 1.1f, z1 - z0), p.Stone, false);

            void House(string name, float x0, float x1, float z0, float z1, int floors, Style style, int north = -1, int south = -1, int east = -1, int west = -1, bool kitRoof = true)
            {
                float height = floors * Storey;
                var core = style == Style.Plaster ? p.PlasterWall : style == Style.Stone ? p.StoneWall : p.BrickWall;
                Block(buildings, name, x0, x1, 0f, height, z0, z1, core);
                foreach (var corner in new[] { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x0, z1), new Vector2(x1, z1) })
                    Box(buildings, name + "_Corner", new Vector3(corner.x, height * 0.5f, corner.y), new Vector3(0.62f, height, 0.62f), p.StoneDark, false);
                if (north >= 0) Facade(new Vector3(x0, 0f, z1), Vector3.right, Vector3.forward, x1 - x0, north, floors, style);
                if (south >= 0) Facade(new Vector3(x0, 0f, z0), Vector3.right, Vector3.back, x1 - x0, south, floors, style);
                if (east >= 0) Facade(new Vector3(x1, 0f, z0), Vector3.forward, Vector3.right, z1 - z0, east, floors, style);
                if (west >= 0) Facade(new Vector3(x0, 0f, z0), Vector3.forward, Vector3.left, z1 - z0, west, floors, style);
                if (kitRoof) KitRoof(x0, x1, z0, z1, height);
                else PrismRoof(name, x0, x1, z0, z1, height);
            }

            void Facade(Vector3 start, Vector3 along, Vector3 outward, float length, int fromFloor, int floors, Style style)
            {
                int columns = Mathf.Max(1, Mathf.RoundToInt(length / 2.2f));
                float width = length / columns;
                var rotation = Quaternion.LookRotation(outward, Vector3.up);
                var scale = new Vector3(width / 2f, 1f, 1f);
                string prefix = Megakit + (style == Style.Plaster ? "Wall_Plaster_" : "Wall_UnevenBrick_");
                var wall = style == Style.Brick ? p.KitRedBrick : null;
                for (int floor = fromFloor; floor < floors; floor++)
                {
                    for (int c = 0; c < columns; c++)
                    {
                        var position = start + along * ((c + 0.5f) * width) + Vector3.up * (floor * Storey) + outward * 0.05f;
                        float h = Hash(position);
                        bool lit = Hash(position + Vector3.one * 3.1f) < 0.72f;
                        if (floor == 0 && h < 0.3f)
                        {
                            Place(prefix + "Door_Round.fbx", buildings, position, rotation, scale, false, wall);
                            Quad("Door", position + rotation * new Vector3(0f, 1.2f, -0.03f), outward, 1.2f * scale.x, 2.4f, p.Decal(Doors[(int)(h * 100f) % Doors.Length]));
                            continue;
                        }
                        if (floor > 0 && h > 0.86f)
                        {
                            Place(style == Style.Plaster ? Megakit + "Wall_Plaster_WoodGrid.fbx" : prefix + "Straight.fbx", buildings, position, rotation, scale, false, wall);
                            continue;
                        }
                        bool wide = h < 0.62f || width > 2.3f;
                        Place(prefix + (wide ? "Window_Wide_Round.fbx" : "Window_Thin_Round.fbx"), buildings, position, rotation, scale, false, wall);
                        if (floor == 0) Place(Megakit + (wide ? "Window_Wide_Round1.fbx" : "Window_Thin_Round1.fbx"), buildings, position, rotation, scale, false, null, lit);
                        else Quad("WindowPane", position + rotation * new Vector3(0f, 1.85f, -0.03f), outward, (wide ? 1.3f : 0.85f) * scale.x, 1.75f, p.Decal(lit ? LitWindows[(int)(h * 1000f) % LitWindows.Length] : "win_dark"));
                    }
                }
            }

            void KitRoof(float x0, float x1, float z0, float z1, float height)
            {
                bool alongZ = z1 - z0 >= x1 - x0;
                float span = alongZ ? x1 - x0 : z1 - z0;
                float length = alongZ ? z1 - z0 : x1 - x0;
                var options = new[] { (6f, 6f, "Roof_RoundTiles_6x6"), (6f, 10f, "Roof_RoundTiles_6x10"), (8f, 8f, "Roof_RoundTiles_8x8"), (8f, 12f, "Roof_RoundTiles_8x12") };
                var best = options.OrderBy(o => Mathf.Abs(Mathf.Log(span / o.Item1)) + Mathf.Abs(Mathf.Log(length / o.Item2))).First();
                float sx = span / best.Item1;
                float sz = length / best.Item2;
                float sy = Mathf.Clamp(sx, 0.55f, 1.05f);
                var rotation = alongZ ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                var center = new Vector3((x0 + x1) * 0.5f, height, (z0 + z1) * 0.5f);
                Place(Megakit + best.Item3 + ".fbx", buildings, center, rotation, new Vector3(sx, sy, sz), false);
                string gable = Megakit + (best.Item1 > 7f ? "Roof_Front_Brick8.fbx" : "Roof_Front_Brick6.fbx");
                foreach (float side in new[] { -1f, 1f })
                {
                    var outward = rotation * new Vector3(0f, 0f, side);
                    Place(gable, buildings, center + outward * (length * 0.5f - 0.05f), Quaternion.LookRotation(outward, Vector3.up), new Vector3(sx, sy, 1f), false);
                }
                float roofHeight = (best.Item1 > 7f ? 6f : 4.89f) * sy;
                float along = (Hash(center) - 0.5f) * length * 0.5f;
                Place(Megakit + "Prop_Chimney.fbx", buildings, center + rotation * new Vector3(span * 0.24f, roofHeight * 0.3f, along), rotation, Vector3.one, false);
            }

            void PrismRoof(string name, float x0, float x1, float z0, float z1, float height)
            {
                bool ridgeAlongX = x1 - x0 >= z1 - z0;
                float span = (ridgeAlongX ? z1 - z0 : x1 - x0) + 0.5f;
                float length = (ridgeAlongX ? x1 - x0 : z1 - z0) - 0.1f;
                float side = span / Mathf.Sqrt(2f);
                var center = new Vector3((x0 + x1) * 0.5f, height, (z0 + z1) * 0.5f);
                var rotation = ridgeAlongX ? Quaternion.Euler(45f, 0f, 0f) : Quaternion.Euler(0f, 0f, 45f);
                var scale = ridgeAlongX ? new Vector3(length, side, side) : new Vector3(side, side, length);
                Make(PrimitiveType.Cube, buildings, name + "_Roof", center, rotation, scale, p.Roof, false);
                var chimney = ridgeAlongX
                    ? new Vector3(Mathf.Lerp(x0, x1, Mathf.Lerp(0.2f, 0.8f, Hash(center))), height, Mathf.Lerp(z0, z1, 0.32f))
                    : new Vector3(Mathf.Lerp(x0, x1, 0.32f), height, Mathf.Lerp(z0, z1, Mathf.Lerp(0.2f, 0.8f, Hash(center))));
                Box(buildings, name + "_Chimney", chimney + Vector3.up * (span * 0.3f), new Vector3(0.9f, span * 0.6f + 1.4f, 0.9f), p.StoneWall, false);
            }

            void CityFacade(float x0, float x1, float z0, float z1, float height, Vector3 facing, Material wall)
            {
                Block(buildings, "City", x0, x1, 0f, height, z0, z1, wall, false);
                PrismRoof("City", x0, x1, z0, z1, height);
                bool alongX = Mathf.Abs(facing.z) > 0.5f;
                float length = alongX ? x1 - x0 : z1 - z0;
                var center = new Vector3((x0 + x1) * 0.5f, height * 0.5f + 1f, (z0 + z1) * 0.5f);
                var face = center + facing * ((alongX ? z1 - z0 : x1 - x0) * 0.5f + 0.03f);
                Quad("CityWindows", face, facing, length - 0.8f, height - 2.4f, p.CityWindow);
            }

            void Lamp(Vector3 bottom, bool realLight)
            {
                Place(KayKit + "lantern.fbx", decor, bottom, Quaternion.identity, Vector3.one, true);
                Solid(cover, "LampCollider", bottom + Vector3.up * 1.95f, Quaternion.identity, new Vector3(0.35f, 3.9f, 0.35f));
                Glow(bottom + Vector3.up * 0.05f, 7.5f);
                if (!realLight) return;
                var go = new GameObject("LanternLight");
                go.transform.SetParent(lights, false);
                go.transform.position = bottom + Vector3.up * 3.3f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = LanternColor;
                light.intensity = 2.6f;
                light.range = 8.5f;
                light.shadows = LightShadows.None;
                if (recording) half.Add(go);
            }

            void Bulb(Vector3 position, int index)
            {
                var material = (index % 6) switch
                {
                    1 => p.BulbRed,
                    3 => p.BulbGreen,
                    4 => p.BulbWarm,
                    _ => p.BulbGold,
                };
                Make(PrimitiveType.Cube, decor, "Bulb", position, Quaternion.Euler(45f, 45f, 0f), Vector3.one * 0.17f, material, false, true);
            }

            void Garland(Vector3 a, Vector3 b, float sag, float spacing = 0.6f)
            {
                int count = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / spacing));
                for (int i = 0; i <= count; i++)
                {
                    float t = (float)i / count;
                    Bulb(Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)), i);
                }
            }

            void Shopfront(Vector3 start, Vector3 along, Vector3 outward, float length)
            {
                int bays = Mathf.Max(1, Mathf.RoundToInt(length / 3.4f));
                float width = length / bays;
                var rotation = Quaternion.LookRotation(outward, Vector3.up);
                for (int i = 0; i < bays; i++)
                {
                    var position = start + along * ((i + 0.5f) * width);
                    float glass = width - 0.8f;
                    Make(PrimitiveType.Cube, buildings, "ShopFrame", position + Vector3.up * 1.5f + outward * 0.07f, rotation, new Vector3(width - 0.4f, 2.2f, 0.14f), p.Timber, false);
                    Quad("ShopWindow", position + Vector3.up * 1.5f + outward * 0.15f, outward, glass, Mathf.Min(1.8f, glass * 0.5f), p.Decal(ShopWindows[(int)(Hash(position) * 100f) % ShopWindows.Length]));
                    Quad("ShopAwning", position + Vector3.up * 2.85f + outward * 0.17f, outward, width - 0.2f, 0.55f, p.Decal("awning_scallop_red"));
                }
            }

            void GarlandStrip(Vector3 a, Vector3 b, Vector3 outward, string texture)
            {
                int pieces = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 4f));
                var step = (b - a) / pieces;
                for (int i = 0; i < pieces; i++)
                    Quad("GarlandStrip", a + step * (i + 0.5f) + outward * 0.05f, outward, step.magnitude + 0.04f, step.magnitude * 0.25f, p.Decal(texture));
            }

            void SnowPatch(Vector3 position, float size) =>
                Make(PrimitiveType.Quad, decor, "SnowPatch", position + Vector3.up * 0.045f, Quaternion.Euler(90f, Hash(position) * 360f, 0f), new Vector3(size, size, 1f), p.Decal("decal_snow_patch"), false, true);

            void Present(Vector3 bottom, float yaw, float scale, int variant) =>
                Place(KayKit + PresentModels[Mathf.Abs(variant) % PresentModels.Length] + ".fbx", decor, bottom, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, true);

            void Crates(Vector3 bottom, bool tall, float yaw)
            {
                var rotation = Quaternion.Euler(0f, yaw, 0f);
                if (tall)
                {
                    Solid(cover, "CrateCollider", bottom + rotation * new Vector3(0f, 0.6f, 0f), rotation, new Vector3(2f, 1.2f, 2f));
                    Solid(cover, "CrateCollider", bottom + rotation * new Vector3(0.1f, 1.8f, 0.05f), rotation * Quaternion.Euler(0f, 18f, 0f), new Vector3(1.5f, 1.2f, 1.5f));
                    foreach (var offset in new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f) })
                        Place(Megakit + "Prop_Crate.fbx", decor, bottom + rotation * offset, rotation * Quaternion.Euler(0f, Hash(bottom + offset) * 20f - 10f, 0f), new Vector3(0.92f, 1.12f, 0.92f), true);
                    Place(Megakit + "Prop_Crate.fbx", decor, bottom + rotation * new Vector3(0.1f, 1.2f, 0.05f), rotation * Quaternion.Euler(0f, 18f, 0f), new Vector3(1.38f, 1.12f, 1.38f), true);
                }
                else
                {
                    Solid(cover, "CrateCollider", bottom + rotation * new Vector3(0f, 0.55f, 0f), rotation, new Vector3(2.4f, 1.1f, 1.15f));
                    Place(Megakit + "Prop_Crate.fbx", decor, bottom + rotation * new Vector3(-0.62f, 0f, 0f), rotation, new Vector3(1.05f, 1.04f, 1.05f), true);
                    Place(Megakit + "Prop_Crate.fbx", decor, bottom + rotation * new Vector3(0.62f, 0f, 0f), rotation * Quaternion.Euler(0f, 8f, 0f), new Vector3(1f, 0.95f, 1f), true);
                }
            }

            void Barrel(Vector3 bottom)
            {
                Solid(cover, "BarrelCollider", bottom + Vector3.up * 0.55f, Quaternion.identity, new Vector3(0.85f, 1.1f, 0.85f));
                Place(FantasyProps + "Barrel.fbx", decor, bottom, Quaternion.Euler(0f, Hash(bottom) * 360f, 0f), Vector3.one * 1.22f, true);
            }

            void Snowman(Vector3 bottom, float yaw, bool tall)
            {
                Solid(cover, "SnowmanCollider", bottom + Vector3.up * 0.95f, Quaternion.identity, new Vector3(1.3f, 1.9f, 1.3f));
                Place(KayKit + (tall ? "snowman_B.fbx" : "snowman_A.fbx"), decor, bottom, Quaternion.Euler(0f, yaw, 0f), Vector3.one, true);
            }

            void SmallTree(Vector3 bottom, float scale, bool solid)
            {
                if (solid) Solid(cover, "TreeCollider", bottom + Vector3.up * 1.4f * scale, Quaternion.identity, new Vector3(1.1f * scale, 2.8f * scale, 1.1f * scale));
                Place(Kenney + "tree-decorated-snow.fbx", decor, bottom, Quaternion.Euler(0f, Hash(bottom) * 360f, 0f), Vector3.one * scale, true);
                Glow(bottom + Vector3.up * 0.05f, 4f * scale);
            }

            void Stall(string name, Vector3 position, float yaw)
            {
                var r = Quaternion.Euler(0f, yaw, 0f);
                Solid(cover, name + "_Counter", position + r * new Vector3(0f, 0.55f, 0.35f), r, new Vector3(2.8f, 1.1f, 0.9f));
                Solid(cover, name + "_Back", position + r * new Vector3(0f, 1.3f, -0.6f), r, new Vector3(2.8f, 2.6f, 0.2f));
                Solid(cover, name + "_Side", position + r * new Vector3(-1.4f, 1.3f, -0.1f), r, new Vector3(0.15f, 2.6f, 1.1f));
                Solid(cover, name + "_Side", position + r * new Vector3(1.4f, 1.3f, -0.1f), r, new Vector3(0.15f, 2.6f, 1.1f));
                Place(FantasyProps + "Stall_Empty.fbx", cover, position, r, new Vector3(1.55f, 1.3f, 1.55f), false);
                for (int i = 0; i < 3; i++)
                    Present(position + r * new Vector3(-0.85f + i * 0.85f, 1.12f, 0.35f), 15f * i, 0.55f, i + name.Length);
                Part(decor, name + "_Lantern", position, r, new Vector3(0f, 2.55f, 0.75f), new Vector3(0.24f, 0.32f, 0.24f), p.Lamp, false, true);
                Glow(position + r * new Vector3(0f, 0.05f, 1.3f), 4.5f);
            }

            void Kiosk(string name, Vector3 position, float yaw, string sign)
            {
                var r = Quaternion.Euler(0f, yaw, 0f);
                Part(cover, name, position, r, new Vector3(0f, 1.3f, 0f), new Vector3(2.8f, 2.6f, 2.8f), p.Timber, true);
                var scale = new Vector3(1.45f, 0.86f, 1f);
                Place(Megakit + "Wall_Plaster_Window_Wide_Round.fbx", buildings, position + r * new Vector3(0f, 0f, 1.45f), r, scale, false);
                Place(Megakit + "Window_Wide_Round1.fbx", buildings, position + r * new Vector3(0f, 0f, 1.45f), r, scale, false, null, true);
                Place(Megakit + "Wall_Plaster_WoodGrid.fbx", buildings, position + r * new Vector3(1.45f, 0f, 0f), r * Quaternion.Euler(0f, 90f, 0f), scale, false);
                Place(Megakit + "Wall_Plaster_WoodGrid.fbx", buildings, position + r * new Vector3(-1.45f, 0f, 0f), r * Quaternion.Euler(0f, -90f, 0f), scale, false);
                Place(Megakit + "Wall_Plaster_Straight.fbx", buildings, position + r * new Vector3(0f, 0f, -1.45f), r * Quaternion.Euler(0f, 180f, 0f), scale, false);
                Place(Megakit + "Roof_RoundTiles_6x6.fbx", buildings, position + Vector3.up * 2.68f, r, Vector3.one * 0.5f, false);
                Place(Megakit + "Roof_Front_Brick6.fbx", buildings, position + r * new Vector3(0f, 2.68f, 1.45f), r, Vector3.one * 0.5f, false);
                Place(Megakit + "Roof_Front_Brick6.fbx", buildings, position + r * new Vector3(0f, 2.68f, -1.45f), r * Quaternion.Euler(0f, 180f, 0f), Vector3.one * 0.5f, false);
                Quad(name + "_Sign", position + r * new Vector3(0f, 3.45f, 1.72f), r * Vector3.forward, 1.1f, 1.1f, p.Decal(sign));
                Part(decor, name + "_Lantern", position, r, new Vector3(-1.55f, 2.35f, 1.6f), new Vector3(0.25f, 0.35f, 0.25f), p.Lamp, false, true);
                Part(decor, name + "_Lantern", position, r, new Vector3(1.55f, 2.35f, 1.6f), new Vector3(0.25f, 0.35f, 0.25f), p.Lamp, false, true);
                Glow(position + r * new Vector3(0f, 0.05f, 2.1f), 5f);
            }

            void PosterColumn(Vector3 bottom, int variant)
            {
                Make(PrimitiveType.Cube, cover, "PosterColumn", bottom + Vector3.up * 1.5f, Quaternion.Euler(0f, 45f, 0f), new Vector3(1.3f, 3f, 1.3f), p.StoneWall, true);
                Make(PrimitiveType.Cube, decor, "PosterColumnCap", bottom + Vector3.up * 3.15f, Quaternion.Euler(0f, 45f, 0f), new Vector3(1.6f, 0.3f, 1.6f), p.Roof, false);
                Make(PrimitiveType.Cube, decor, "PosterColumnBase", bottom + Vector3.up * 0.15f, Quaternion.Euler(0f, 45f, 0f), new Vector3(1.5f, 0.3f, 1.5f), p.StoneDark, false);
                for (int i = 0; i < 4; i++)
                {
                    var outward = Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
                    Quad("Poster", bottom + Vector3.up * 1.65f + outward * 0.67f, outward, 1.05f, 1.9f, p.Decal(Posters[(variant + i) % Posters.Length]));
                }
            }

            void PlazaFloor()
            {
                Cylinder(ground, "PlazaDisc", Vector3.zero, 17.5f, 0.03f, p.Plaza, false);
                Cylinder(ground, "TrackBed", Vector3.zero, 12.4f, 0.04f, p.TrackBed, false);
                Cylinder(ground, "PlazaInner", Vector3.zero, 9.4f, 0.05f, p.Plaza, false);
                foreach (float radius in new[] { 10.2f, 11.6f })
                {
                    const int segments = 72;
                    float length = 2f * Mathf.PI * radius / segments * 1.04f;
                    for (int i = 0; i < segments; i++)
                    {
                        float angle = (i + 0.5f) * 360f / segments;
                        var direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                        var rotation = Quaternion.LookRotation(Vector3.Cross(Vector3.up, direction), Vector3.up);
                        var go = Make(PrimitiveType.Cube, ground, "TramRail", direction * radius + Vector3.up * 0.065f, rotation, new Vector3(0.14f, 0.05f, length), p.Rail, false);
                        go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
            }

            void Boundaries()
            {
                Wall("BoundWest", new Vector3(-46f, 20f, 0f), new Vector3(2f, 42f, 134f));
                Wall("BoundEast", new Vector3(46f, 20f, 0f), new Vector3(2f, 42f, 134f));
                Wall("BoundSouth", new Vector3(0f, 20f, -66f), new Vector3(94f, 42f, 2f));
                Wall("BoundNorth", new Vector3(0f, 20f, 66f), new Vector3(94f, 42f, 2f));
            }

            void Wall(string name, Vector3 center, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(bounds, false);
                go.transform.position = center;
                go.AddComponent<BoxCollider>().size = size;
                go.isStatic = true;
            }

            void Statue()
            {
                Cylinder(cover, "StatueTier", Vector3.zero, 6f, 0.3f, p.Stone, true);
                Cylinder(cover, "StatueTier", Vector3.zero, 5.2f, 0.6f, p.Stone, true);
                Cylinder(cover, "StatueTier", Vector3.zero, 4.4f, 0.9f, p.Stone, true);
                Block(cover, "StatuePlinth", -1.8f, 1.8f, 0.9f, 3.4f, -1.8f, 1.8f, p.StoneWall);
                Block(cover, "StatuePlinthCap", -2.05f, 2.05f, 3.4f, 3.7f, -2.05f, 2.05f, p.StoneDark);
                Block(cover, "StatuePlinthFoot", -2.05f, 2.05f, 0.9f, 1.2f, -2.05f, 2.05f, p.StoneDark);
                Cylinder(cover, "StatueRobe", new Vector3(0f, 3.7f, 0f), 1.05f, 1.7f, p.Bronze, true);
                Cylinder(cover, "StatueBody", new Vector3(0f, 5.4f, 0f), 0.78f, 1.25f, p.Bronze, true);
                Make(PrimitiveType.Sphere, decor, "StatueHead", new Vector3(0f, 6.95f, 0f), Quaternion.identity, Vector3.one, p.Bronze, false);
                Make(PrimitiveType.Sphere, decor, "StatueBeard", new Vector3(0.32f, 6.55f, 0f), Quaternion.identity, new Vector3(0.55f, 0.9f, 0.8f), p.Bronze, false);
                Cylinder(decor, "StatueHat", new Vector3(0f, 7.3f, 0f), 0.56f, 0.3f, p.Bronze, false);
                Make(PrimitiveType.Sphere, decor, "StatueHatTop", new Vector3(0f, 7.72f, 0f), Quaternion.identity, new Vector3(0.95f, 0.75f, 0.95f), p.Bronze, false);
                Make(PrimitiveType.Cube, decor, "StatueArm", new Vector3(0.9f, 6.1f, 0f), Quaternion.Euler(0f, 0f, 20f), new Vector3(0.9f, 0.26f, 0.26f), p.Bronze, false);
                Cylinder(decor, "StatueStaff", new Vector3(1.3f, 3.7f, 0f), 0.07f, 4.7f, p.Gold, false);
                Make(PrimitiveType.Cube, decor, "StatueStar", new Vector3(1.3f, 8.65f, 0f), Quaternion.Euler(0f, 0f, 45f), Vector3.one * 0.55f, p.Star, false);
                Make(PrimitiveType.Cube, decor, "StatueStar", new Vector3(1.3f, 8.65f, 0f), Quaternion.Euler(45f, 90f, 0f), Vector3.one * 0.55f, p.Star, false);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * 45f + 22.5f;
                    var direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    Place(KayKit + "lantern_decorated.fbx", decor, direction * 3.1f + Vector3.up * 0.9f, Quaternion.Euler(0f, angle, 0f), Vector3.one * 0.32f, true);
                }
                Glow(new Vector3(0f, 0.97f, 0f), 12f);
            }

            void KaragandaSigns()
            {
                Quad("NeonKaraganda", new Vector3(-23.7f, 7.9f, 0f), Vector3.right, 6.2f, 3.1f, p.Decal("neon_karaganda"));
                foreach (float z in new[] { -3.15f, 3.15f })
                    Box(decor, "KaragandaPost", new Vector3(22f, 7.1f, z), new Vector3(0.2f, 5.2f, 0.2f), p.Metal, false);
                Box(decor, "KaragandaBoard", new Vector3(22f, 8.2f, 0f), new Vector3(0.12f, 3.2f, 6.3f), p.Metal, false);
                Quad("NeonKaragandaScript", new Vector3(21.9f, 8.2f, 0f), Vector3.left, 6.2f, 3.1f, p.Decal("neon_karaganda_script"));
                Quad("NeonKaragandaScript", new Vector3(22.1f, 8.2f, 0f), Vector3.right, 6.2f, 3.1f, p.Decal("neon_karaganda_script"));
            }

            void ClockTowerCore()
            {
                Block(buildings, "ClockTower", -33f, -25f, 9f, 21.5f, -4f, 4f, p.StoneWall);
                for (int i = 0; i < 4; i++)
                {
                    var outward = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
                    var along = Quaternion.Euler(0f, i * 90f + 90f, 0f) * Vector3.forward;
                    TowerFacade(new Vector3(-29f, 9f, 0f) + outward * 4f - along * 4f, along, outward);
                }
                foreach (var corner in new[] { new Vector2(-33f, -4f), new Vector2(-25f, -4f), new Vector2(-33f, 4f), new Vector2(-25f, 4f) })
                    Box(buildings, "ClockTowerCorner", new Vector3(corner.x, 15.25f, corner.y), new Vector3(0.75f, 12.5f, 0.75f), p.StoneDark, false);
                Block(buildings, "ClockTowerCornice", -33.4f, -24.6f, 21.3f, 21.9f, -4.4f, 4.4f, p.StoneDark, false);
                Place(Megakit + "Roof_Tower_RoundTiles.fbx", buildings, new Vector3(-29f, 21.9f, 0f), Quaternion.identity, Vector3.one * 1.62f, false);
                ClockFace(new Vector3(-24.55f, 17.2f, 0f), Quaternion.Euler(0f, 0f, -90f));
                Garland(new Vector3(-24.45f, 21.95f, -4.3f), new Vector3(-24.45f, 21.95f, 4.3f), 0.9f, 0.5f);
            }

            void TowerFacade(Vector3 start, Vector3 along, Vector3 outward)
            {
                var rotation = Quaternion.LookRotation(outward, Vector3.up);
                for (int floor = 0; floor < 4; floor++)
                {
                    for (int c = 0; c < 4; c++)
                    {
                        var position = start + along * (c * 2f + 1f) + Vector3.up * (floor * Storey) + outward * 0.05f;
                        bool middle = c == 1 || c == 2;
                        bool window = middle && (floor == 0 || floor == 3);
                        Place(Megakit + (window ? "Wall_UnevenBrick_Window_Thin_Round.fbx" : "Wall_UnevenBrick_Straight.fbx"), buildings, position, rotation, Vector3.one, false);
                        if (window) Place(Megakit + "Window_Thin_Round1.fbx", buildings, position, rotation, Vector3.one, false, null, true);
                    }
                }
            }

            void ClockFace(Vector3 center, Quaternion rotation)
            {
                var rim = Make(PrimitiveType.Cylinder, decor, "ClockRim", center, rotation, new Vector3(5.6f, 0.08f, 5.6f), p.Gold, false);
                rim.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var face = Make(PrimitiveType.Cylinder, decor, "ClockFace", center + rotation * Vector3.up * 0.09f, rotation, new Vector3(4.9f, 0.06f, 4.9f), p.Clock, false);
                face.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            void MarketTree()
            {
                var bottom = new Vector3(34.5f, 0f, 0f);
                var collider = new GameObject("TreeCollider");
                collider.transform.SetParent(cover, false);
                collider.transform.position = bottom + Vector3.up * 3f;
                var capsule = collider.AddComponent<CapsuleCollider>();
                capsule.radius = 2.6f;
                capsule.height = 6f;
                GameObjectUtility.SetStaticEditorFlags(collider, LargeFlags);
                Place(KayKit + "christmas_tree_decorated.fbx", decor, bottom, Quaternion.Euler(0f, 20f, 0f), Vector3.one * 2.75f, false);
                Make(PrimitiveType.Cube, decor, "TreeStar", bottom + Vector3.up * 12.1f, Quaternion.Euler(0f, 0f, 45f), Vector3.one * 0.9f, p.Star, false);
                Make(PrimitiveType.Cube, decor, "TreeStar", bottom + Vector3.up * 12.1f, Quaternion.Euler(45f, 90f, 0f), Vector3.one * 0.9f, p.Star, false);
                Glow(bottom + Vector3.up * 0.06f, 12f);
                var lightObject = new GameObject("TreeLight");
                lightObject.transform.SetParent(lights, false);
                lightObject.transform.position = bottom + Vector3.up * 4f;
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = LanternColor;
                light.intensity = 3f;
                light.range = 9f;
                light.shadows = LightShadows.None;
            }

            void CityRing()
            {
                var walls = new[] { p.BrickWall, p.StoneWall, p.PlasterWall };
                float z = -88f;
                int i = 0;
                while (z < 0f)
                {
                    float depth = 7f + Hash(new Vector3(i, 1f, z)) * 6f;
                    float z1 = Mathf.Min(0f, z + depth);
                    float near = 13f + Hash(new Vector3(i, 2f, z)) * 9f;
                    float far = 17f + Hash(new Vector3(i, 3f, z)) * 10f;
                    CityFacade(-56f, -46f, z, z1, near, Vector3.right, walls[i % 3]);
                    CityFacade(46f, 56f, z, z1, near + 1.5f, Vector3.left, walls[(i + 1) % 3]);
                    CityFacade(-68f, -57f, z, z1, far, Vector3.right, walls[(i + 2) % 3]);
                    CityFacade(57f, 68f, z, z1, far, Vector3.left, walls[i % 3]);
                    z = z1;
                    i++;
                }
                float x = -46f;
                i = 0;
                while (x < 46f)
                {
                    float width = 7f + Hash(new Vector3(x, 4f, i)) * 7f;
                    float x1 = Mathf.Min(46f, x + width);
                    CityFacade(x, x1, -76f, -66f, 13f + Hash(new Vector3(x, 5f, i)) * 9f, Vector3.forward, walls[i % 3]);
                    CityFacade(x, x1, -88f, -77f, 18f + Hash(new Vector3(x, 6f, i)) * 10f, Vector3.forward, walls[(i + 1) % 3]);
                    x = x1;
                    i++;
                }
            }

            void OuterRows()
            {
                House("WestRow", -45f, -40f, -62f, -50f, 4, Style.Brick, east: 0);
                House("WestRow", -45f, -40f, -50f, -42f, 3, Style.Plaster, east: 0);
                House("WestRow", -45f, -40f, -42f, -31f, 4, Style.Stone, east: 0);
                House("WestRow", -45f, -40f, -31f, -20f, 3, Style.Brick, east: 0);
                House("WestRow", -45f, -40f, -20f, -8f, 3, Style.Plaster, east: 0);
                House("WestRow", -45f, -40f, -8f, 0f, 3, Style.Brick, kitRoof: false);
                House("EastRow", 40f, 45f, -62f, -52f, 3, Style.Plaster, west: 0);
                House("EastRow", 40f, 45f, -52f, -42f, 4, Style.Brick, west: 0);
                House("EastRow", 40f, 45f, -42f, -33f, 3, Style.Stone, west: 0);
                House("EastRow", 40f, 45f, -33f, -20f, 4, Style.Brick, west: 0);
                House("EastRow", 40f, 45f, -20f, -9f, 3, Style.Brick, west: 0);
                House("EastRow", 40f, 45f, -9f, 0f, 3, Style.Plaster, west: 0);
                House("BackRow", -45f, -25f, -65f, -62f, 4, Style.Brick, north: 2, kitRoof: false);
                House("BackRow", -25f, -9.5f, -65f, -62f, 4, Style.Stone, north: 2, kitRoof: false);
                House("BackRow", -9.5f, 9.5f, -65f, -62f, 5, Style.Stone, north: 2, kitRoof: false);
                House("BackRow", 9.5f, 25f, -65f, -62f, 4, Style.Plaster, north: 2, kitRoof: false);
                House("BackRow", 25f, 45f, -65f, -62f, 4, Style.Brick, north: 2, kitRoof: false);
            }

            void BaseArea()
            {
                Block(buildings, "SpawnHallWall", -9.5f, -8.5f, 0f, 4.2f, -62f, -54f, p.StoneWall);
                Block(buildings, "SpawnHallWall", 8.5f, 9.5f, 0f, 4.2f, -62f, -54f, p.StoneWall);
                Block(buildings, "SpawnHallRoof", -10f, 10f, 4.2f, 4.8f, -62f, -53.6f, p.Stone);
                Block(buildings, "SpawnHallBeam", -10f, 10f, 3.6f, 4.2f, -54.2f, -53.6f, p.Timber);
                Block(ground, "SpawnHallFloor", -8.5f, 8.5f, 0f, 0.02f, -62f, -54f, p.Plaza, false);
                foreach (float x in new[] { -5f, 5f })
                {
                    Box(decor, "HallLantern", new Vector3(x, 3f, -61.75f), new Vector3(0.4f, 0.55f, 0.4f), p.Lamp, false, true);
                    Glow(new Vector3(x, 0.05f, -60.5f), 5f);
                }

                House("BaseHouse", -40f, -25f, -62f, -55f, 3, Style.Brick, north: 0);
                House("BaseHouse", -25f, -9.5f, -62f, -55f, 2, Style.Plaster, north: 0);
                House("BaseHouse", 9.5f, 25f, -62f, -55f, 2, Style.Stone, north: 0);
                House("BaseHouse", 25f, 40f, -62f, -55f, 3, Style.Brick, north: 0);

                Ramp("RampTerraceWest", new Vector3(-11.5f, 0f, -50f), new Vector3(-11.5f, Walk, -42f), 4f);
                Ramp("RampTerraceEast", new Vector3(11.5f, 0f, -50f), new Vector3(11.5f, Walk, -42f), 4f);

                Block(cover, "LowWall", -19f, -15f, 0f, 1.1f, -51.5f, -50.7f, p.StoneWall);
                Block(cover, "LowWall", 15f, 19f, 0f, 1.1f, -51.5f, -50.7f, p.StoneWall);
                Crates(new Vector3(-25f, 0f, -47.6f), true, 0f);
                Crates(new Vector3(25f, 0f, -47.6f), true, 0f);
                Crates(new Vector3(-19f, 0f, -53.5f), true, 90f);
                Crates(new Vector3(19f, 0f, -53.5f), true, 90f);
                Barrel(new Vector3(-7.2f, 0f, -52.9f));
                Barrel(new Vector3(-6.3f, 0f, -53.3f));
                Barrel(new Vector3(7.2f, 0f, -52.9f));
                Barrel(new Vector3(6.3f, 0f, -53.3f));
                SmallTree(new Vector3(-36f, 0f, -50.5f), 2.3f, true);
                SmallTree(new Vector3(36f, 0f, -50.5f), 2.3f, true);
                Snowman(new Vector3(-30.5f, 0f, -45.5f), 160f, false);
                Snowman(new Vector3(30.5f, 0f, -45.5f), 200f, true);

                Block(buildings, "GatePillar", -40f, -39f, 0f, 5.6f, -42.6f, -41.4f, p.StoneWall);
                Block(buildings, "GatePillar", -31f, -30f, 0f, 5.6f, -42.6f, -41.4f, p.StoneWall);
                Block(buildings, "GateLintel", -40f, -30f, 5.6f, 6.4f, -42.6f, -41.4f, p.StoneDark);
                Place(Kenney + "wreath-decorated.fbx", decor, new Vector3(-34.9f, 6.45f, -42.75f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 2.2f, true);
                foreach (float x in new[] { 26.5f, 39.5f })
                {
                    for (int i = 0; i < 11; i++)
                        Cylinder(buildings, "CandyPillar", new Vector3(x, i * 0.51f, -42f), 0.48f, 0.51f, i % 2 == 0 ? p.CandyRed : p.CandyWhite, true);
                }
                Block(buildings, "MarketGateLintel", 26f, 40f, 5.6f, 6.4f, -42.5f, -41.5f, p.SignRed);
                Block(decor, "MarketSign", 29.4f, 36.6f, 6.4f, 10f, -42.15f, -41.85f, p.Timber, false);
                Quad("MarketBoard", new Vector3(33f, 8.2f, -42.18f), Vector3.back, 7f, 3.5f, p.Decal("sign_market_board"));
                Quad("MarketBoard", new Vector3(33f, 8.2f, -41.82f), Vector3.forward, 7f, 3.5f, p.Decal("sign_market_board"));
                Quad("NeonStar", new Vector3(-22f, 7.4f, -42.45f), Vector3.back, 2.6f, 2.6f, p.Decal("neon_star"));
                Quad("NeonGift", new Vector3(20f, 7.4f, -42.45f), Vector3.back, 2.6f, 2.6f, p.Decal("neon_gift"));
            }

            void WestBlock()
            {
                House("WestHouse", -30f, -14f, -42f, -31f, 3, Style.Brick, north: 0, south: 0, west: 0, east: 1);
                House("WestHouse", -30f, -14f, -26f, -20f, 3, Style.Plaster, south: 0, west: 0, north: 1, east: 1);
                Terrace(-14f, -9f, -42f, -31f, -26f, -20f, Vector3.right, -9f);
                Barrel(new Vector3(-28.6f, 0f, -30.3f));
                Barrel(new Vector3(-27.6f, 0f, -30.4f));
                Crates(new Vector3(-16.2f, 0f, -26.8f), false, 0f);
            }

            void EastBlock()
            {
                House("EastHouse", 14f, 26f, -42f, -36f, 3, Style.Stone, north: 0, south: 0, east: 0, west: 1);
                House("EastHouse", 14f, 26f, -31f, -20f, 2, Style.Brick, south: 0, east: 0, north: 1, west: 1);
                Terrace(9f, 14f, -42f, -36f, -31f, -20f, Vector3.left, 9f);
                Barrel(new Vector3(24.6f, 0f, -35.3f));
                Crates(new Vector3(17f, 0f, -35.35f), false, 0f);
            }

            void Terrace(float x0, float x1, float southStart, float archStart, float archEnd, float northEnd, Vector3 avenue, float faceX)
            {
                Block(walkways, "Terrace", x0, x1, 0f, Walk, southStart, archStart, p.Stone);
                Block(walkways, "Terrace", x0, x1, 0f, Walk, archEnd, northEnd, p.Stone);
                Block(walkways, "TerraceBridge", x0, x1, Deck, Walk, archStart, archEnd, p.Stone);
                float inner = avenue.x > 0f ? x1 - 0.3f : x0;
                float outer = avenue.x > 0f ? x0 : x1 - 0.3f;
                Parapet("TerraceParapet", inner, inner + 0.3f, southStart, northEnd);
                Parapet("TerraceParapet", outer, outer + 0.3f, archStart, archEnd);
                BraceAlongX(x0, x1, archStart, Deck);
                BraceAlongX(x0, x1, archEnd, Deck);
                Shopfront(new Vector3(faceX, 0f, southStart), Vector3.forward, avenue, archStart - southStart);
                Shopfront(new Vector3(faceX, 0f, archEnd), Vector3.forward, avenue, northEnd - archEnd);
                GarlandStrip(new Vector3(faceX, 3.95f, southStart), new Vector3(faceX, 3.95f, northEnd), avenue, "garland_pine");
                GarlandStrip(new Vector3(faceX, Walk + 0.5f, southStart + 0.5f), new Vector3(faceX, Walk + 0.5f, northEnd), avenue, "garland_lights");
            }

            void Avenue()
            {
                Kiosk("CoffeeKiosk", new Vector3(0f, 0f, -31.5f), 180f, "sign_coffee");
                Kiosk("ToyBooth", new Vector3(-7.5f, 0f, -37f), 90f, "sign_toyshop");
                Crates(new Vector3(7.8f, 0f, -37.5f), true, 0f);
                Crates(new Vector3(-5.3f, 0f, -24.5f), true, 0f);
                Crates(new Vector3(4f, 0f, -30.5f), true, 0f);
                Block(cover, "Planter", 4f, 7f, 0f, 1f, -25.6f, -24.4f, p.StoneDark);
                SmallTree(new Vector3(4.8f, 1f, -25f), 0.9f, false);
                SmallTree(new Vector3(6.2f, 1f, -25f), 0.8f, false);
                Snowman(new Vector3(7.5f, 0f, -30f), 200f, true);
            }

            void WestStreet()
            {
                Solid(cover, "SleighCollider", new Vector3(-36.5f, 0.85f, -33.2f), Quaternion.identity, new Vector3(2.4f, 1.7f, 4.2f));
                Solid(cover, "SleighCollider", new Vector3(-36.5f, 1.9f, -31.6f), Quaternion.identity, new Vector3(2.4f, 0.8f, 0.6f));
                Place(Kenney + "sled.fbx", decor, new Vector3(-36.5f, 0f, -33.2f), Quaternion.identity, new Vector3(4f, 4.4f, 4.3f), false);
                Present(new Vector3(-37.1f, 1.25f, -33.8f), 20f, 0.9f, 0);
                Present(new Vector3(-36f, 1.25f, -32.8f), -15f, 0.8f, 3);
                Present(new Vector3(-36.4f, 1.25f, -34.6f), 40f, 0.7f, 4);
                Crates(new Vector3(-33.4f, 0f, -38.6f), true, 0f);
                Crates(new Vector3(-38.6f, 0f, -21.8f), true, 90f);
                Barrel(new Vector3(-38.6f, 0f, -26.2f));
                Barrel(new Vector3(-38.7f, 0f, -25.1f));
                Ramp("RampPocketWest", new Vector3(-31.5f, 0f, -18f), new Vector3(-24f, Walk, -18f), 3f);
                Crates(new Vector3(-28.5f, 0f, -11.2f), false, 90f);
                Crates(new Vector3(-31.8f, 0f, -12f), true, 0f);
                Barrel(new Vector3(-39.1f, 0f, -10.2f));
                Snowman(new Vector3(-26f, 0f, -9.6f), 120f, false);
            }

            void MarketStreet()
            {
                Stall("MarketStall", new Vector3(38.4f, 0f, -36.5f), -90f);
                Stall("MarketStall", new Vector3(38.4f, 0f, -31f), -90f);
                Stall("MarketStall", new Vector3(38.4f, 0f, -25.5f), -90f);
                Kiosk("CocoaKiosk", new Vector3(28.5f, 0f, -27.5f), 90f, "sign_hot_chocolate");
                Crates(new Vector3(27f, 0f, -40f), true, 0f);
                Crates(new Vector3(30.6f, 0f, -22.5f), true, 0f);
                Ramp("RampMarket", new Vector3(31.5f, 0f, -18f), new Vector3(24f, Walk, -18f), 3f);
            }

            void Ring()
            {
                Block(walkways, "RingSouth", -24f, -9f, 0f, Walk, -20f, -16f, p.Stone);
                Block(walkways, "RingSouth", 9f, 24f, 0f, Walk, -20f, -16f, p.Stone);
                Block(walkways, "RingSouthBridge", -9f, 9f, Deck, Walk, -20f, -16f, p.Stone);
                Block(walkways, "RingSouthPillar", -1.5f, 1.5f, 0f, Deck, -20f, -16f, p.StoneWall);
                foreach (float x in new[] { -9f, -1.5f, 1.5f, 9f }) BraceAlongZ(-20f, -16f, x, Deck);
                Parapet("RingParapet", -20f, 20f, -16.3f, -16f);
                Parapet("RingParapet", -9f, 9f, -20f, -19.7f);

                Block(walkways, "RingWest", -24f, -20f, 0f, Walk, -16f, -14f, p.Stone);
                Block(walkways, "RingWestBridge", -24f, -20f, Deck, Walk, -14f, -10f, p.Stone);
                Block(walkways, "RingWest", -24f, -20f, 0f, Walk, -10f, 0f, p.Stone);
                BraceAlongX(-24f, -20f, -14f, Deck);
                BraceAlongX(-24f, -20f, -10f, Deck);
                Parapet("RingParapet", -20.3f, -20f, -16f, -2f);
                Parapet("RingParapet", -24f, -23.7f, -16.5f, -8f);

                Block(walkways, "RingEast", 20f, 24f, 0f, Walk, -16f, -14f, p.Stone);
                Block(walkways, "RingEastBridge", 20f, 24f, Deck, Walk, -14f, -10f, p.Stone);
                Block(walkways, "RingEast", 20f, 24f, 0f, Walk, -10f, 0f, p.Stone);
                BraceAlongX(20f, 24f, -14f, Deck);
                BraceAlongX(20f, 24f, -10f, Deck);
                Parapet("RingParapet", 20f, 20.3f, -16f, -2f);
                Parapet("RingParapet", 23.7f, 24f, -16.5f, 0f);

                Ramp("RampPlazaWest", new Vector3(-18.5f, 0f, -9.5f), new Vector3(-18.5f, Walk, -2f), 3f);
                Block(walkways, "LandingWest", -20f, -17f, 0f, Walk, -2f, 0f, p.Stone);
                Parapet("LandingParapet", -17.3f, -17f, -2f, 0f);
                Ramp("RampPlazaEast", new Vector3(18.5f, 0f, -9.5f), new Vector3(18.5f, Walk, -2f), 3f);
                Block(walkways, "LandingEast", 17f, 20f, 0f, Walk, -2f, 0f, p.Stone);
                Parapet("LandingParapet", 17f, 17.3f, -2f, 0f);

                Shopfront(new Vector3(-20f, 0f, -16f), Vector3.right, Vector3.forward, 11f);
                Shopfront(new Vector3(9f, 0f, -16f), Vector3.right, Vector3.forward, 11f);
                Shopfront(new Vector3(24f, 0f, -10f), Vector3.forward, Vector3.right, 10f);
                GarlandStrip(new Vector3(-20f, 3.95f, -16f), new Vector3(20f, 3.95f, -16f), Vector3.forward, "garland_pine");
                GarlandStrip(new Vector3(-20f, Walk + 0.5f, -16f), new Vector3(20f, Walk + 0.5f, -16f), Vector3.forward, "garland_lights");
                GarlandStrip(new Vector3(-9f, 4.05f, -20f), new Vector3(9f, 4.05f, -20f), Vector3.back, "garland_pine");
                GarlandStrip(new Vector3(-9f, Walk + 0.5f, -20f), new Vector3(9f, Walk + 0.5f, -20f), Vector3.back, "garland_lights");
                GarlandStrip(new Vector3(-20f, 3.95f, -16f), new Vector3(-20f, 3.95f, -9.5f), Vector3.right, "garland_pine");
                GarlandStrip(new Vector3(20f, 3.95f, -16f), new Vector3(20f, 3.95f, -9.5f), Vector3.left, "garland_pine");
                GarlandStrip(new Vector3(-20f, Walk + 0.5f, -16f), new Vector3(-20f, Walk + 0.5f, -2f), Vector3.right, "garland_lights");
                GarlandStrip(new Vector3(20f, Walk + 0.5f, -16f), new Vector3(20f, Walk + 0.5f, -2f), Vector3.left, "garland_lights");
                Quad("ArrowSign", new Vector3(0f, 2.6f, -20.04f), Vector3.back, 2.4f, 1.2f, p.Decal("sign_arrows"));
                Quad("ArrowSign", new Vector3(0f, 2.6f, -15.96f), Vector3.forward, 2.4f, 1.2f, p.Decal("sign_arrows"));
                Lamp(new Vector3(-22f, Walk, -18f), false);
                Lamp(new Vector3(22f, Walk, -18f), false);
                Lamp(new Vector3(-11.5f, Walk, -36f), false);
                Lamp(new Vector3(11.5f, Walk, -39.5f), false);
            }

            void ClockTowerBase()
            {
                Block(buildings, "TownHall", -40f, -39f, 0f, 9.36f, -8f, 0f, p.StoneWall);
                Block(buildings, "TownHall", -31f, -24f, 0f, 9.36f, -8f, 0f, p.StoneWall);
                Block(buildings, "TownHallOverTunnel", -39f, -31f, Walk, 9.36f, -8f, 0f, p.StoneWall);
                Block(buildings, "TunnelPillar", -36f, -34f, 0f, Walk, -1.5f, 0f, p.StoneDark);
                Block(buildings, "TownHallCornice", -40.3f, -23.7f, 9.1f, 9.7f, -8.3f, 0f, p.StoneDark, false);
                Block(buildings, "TunnelLintel", -39.6f, -30.4f, Walk - 0.3f, Walk + 0.6f, -8.4f, -7.9f, p.StoneDark, false);
                BraceAlongZ(-8f, 0f, -39f, Walk);
                BraceAlongZ(-8f, 0f, -31f, Walk);
                Box(decor, "TunnelLantern", new Vector3(-35f, 3.9f, -4.5f), new Vector3(0.45f, 0.6f, 0.45f), p.Lamp, false, true);
                Glow(new Vector3(-35f, 0.05f, -4.5f), 6f);
                Facade(new Vector3(-31f, 0f, -8f), Vector3.right, Vector3.back, 7f, 0, 3, Style.Stone);
                Facade(new Vector3(-40f, 0f, -8f), Vector3.right, Vector3.back, 9f, 2, 3, Style.Stone);
                Facade(new Vector3(-24f, 0f, -8f), Vector3.forward, Vector3.right, 8f, 2, 3, Style.Stone);
                Quad("TownBanner", new Vector3(-36f, 7f, -8.42f), Vector3.back, 1.8f, 3.6f, p.Decal("banner_snowflake_a"));
                Quad("TownBanner", new Vector3(-27.5f, 7f, -8.42f), Vector3.back, 1.8f, 3.6f, p.Decal("banner_snowflake_b"));
                Quad("TowerBanner", new Vector3(-24.5f, 12.4f, -2.85f), Vector3.right, 1.6f, 5.2f, p.Decal("banner_tower"));
                ClockFace(new Vector3(-29f, 17.2f, -4.45f), Quaternion.Euler(-90f, 0f, 0f));
            }

            void PlazaHalf()
            {
                Kiosk("PlazaKiosk", new Vector3(-11.5f, 0f, -10.5f), 90f, "sign_coffee");
                Stall("PlazaStall", new Vector3(11.5f, 0f, -10.5f), -90f);
                PosterColumn(new Vector3(-3.2f, 0f, -12.8f), 0);
                PosterColumn(new Vector3(2.3f, 0f, -12.8f), 2);
                PosterColumn(new Vector3(5.8f, 0f, -12.8f), 4);
                Solid(cover, "StatueGiftCollider", new Vector3(2.4f, 1.45f, -2.4f), Quaternion.identity, new Vector3(1.1f, 1.1f, 1.1f));
                Solid(cover, "StatueGiftCollider", new Vector3(-2.4f, 1.4f, -2.4f), Quaternion.identity, new Vector3(1f, 1f, 1f));
                Present(new Vector3(2.4f, 0.9f, -2.4f), 20f, 1.15f, 3);
                Present(new Vector3(-2.4f, 0.9f, -2.4f), -10f, 1.05f, 1);
                Present(new Vector3(3.5f, 0.6f, -3.3f), 40f, 1f, 0);
                Present(new Vector3(-3.6f, 0.6f, -3.2f), 5f, 1f, 2);
                Present(new Vector3(0.4f, 0.9f, -3.3f), 30f, 1.1f, 4);
                Present(new Vector3(-1.2f, 0.9f, -3.5f), 70f, 0.9f, 5);
                Present(new Vector3(4.6f, 0.3f, -2.2f), 10f, 0.9f, 6);
                Present(new Vector3(-4.7f, 0.3f, -1.8f), 50f, 0.85f, 3);
                Place(FantasyProps + "Bench.fbx", decor, new Vector3(-8.5f, 0f, -5.5f), Quaternion.Euler(0f, 60f, 0f), Vector3.one * 1.2f, true);
                Place(FantasyProps + "Bench.fbx", decor, new Vector3(8.5f, 0f, -5.5f), Quaternion.Euler(0f, -60f, 0f), Vector3.one * 1.2f, true);
            }

            void MarketSquare()
            {
                Stall("SquareStall", new Vector3(38.4f, 0f, -13f), -90f);
                Crates(new Vector3(28.6f, 0f, -6.8f), false, 90f);
                Solid(cover, "TreeGiftCollider", new Vector3(32f, 0.45f, -2.6f), Quaternion.identity, new Vector3(1f, 0.9f, 1f));
                Present(new Vector3(32f, 0f, -2.6f), 10f, 1.4f, 3);
                Present(new Vector3(35.8f, 0f, -3.1f), -25f, 1.5f, 5);
                Present(new Vector3(33.9f, 0f, -3.6f), 40f, 1.2f, 2);
                Present(new Vector3(37.2f, 0f, -1.6f), 60f, 1.3f, 0);
                Place(Kenney + "reindeer.fbx", decor, new Vector3(29.5f, 0f, -3.5f), Quaternion.Euler(0f, 210f, 0f), Vector3.one * 1.8f, true);
            }

            void Garlands()
            {
                Garland(new Vector3(-10f, 3.55f, -53.45f), new Vector3(10f, 3.55f, -53.45f), 0.5f);
                Garland(new Vector3(-40f, 5.5f, -41.3f), new Vector3(-30f, 5.5f, -41.3f), 0.6f);
                Garland(new Vector3(26f, 5.5f, -41.3f), new Vector3(40f, 5.5f, -41.3f), 0.7f);
                Garland(new Vector3(-14f, 8.6f, -37f), new Vector3(14f, 8.6f, -37f), 1.6f);
                Garland(new Vector3(-14f, 8.2f, -22.5f), new Vector3(14f, 5.8f, -22.5f), 1f);
                Garland(new Vector3(-40f, 8f, -37f), new Vector3(-30f, 8f, -37f), 0.8f);
                Garland(new Vector3(-40f, 7.6f, -23f), new Vector3(-30f, 7.6f, -23f), 0.8f);
                Garland(new Vector3(26f, 8.2f, -38f), new Vector3(40f, 8.2f, -38f), 0.9f);
                Garland(new Vector3(26f, 5.8f, -28.5f), new Vector3(40f, 8.2f, -28.5f), 0.9f);
                Garland(new Vector3(26f, 5.8f, -22.5f), new Vector3(40f, 8.2f, -22.5f), 0.9f);
                Garland(new Vector3(-9f, 3.7f, -15.9f), new Vector3(-1.5f, 3.7f, -15.9f), 0.4f);
                Garland(new Vector3(1.5f, 3.7f, -15.9f), new Vector3(9f, 3.7f, -15.9f), 0.4f);
                Garland(new Vector3(-19.9f, 3.7f, -14f), new Vector3(-19.9f, 3.7f, -10f), 0.3f);
                Garland(new Vector3(19.9f, 3.7f, -14f), new Vector3(19.9f, 3.7f, -10f), 0.3f);
                GarlandStrip(new Vector3(-40f, 7.2f, -34f), new Vector3(-30f, 7.2f, -34f), Vector3.back, "bunting_flags");
                GarlandStrip(new Vector3(26f, 7.2f, -25f), new Vector3(40f, 7.2f, -25f), Vector3.back, "bunting_flags");
                GarlandStrip(new Vector3(-9f, 7.4f, -34f), new Vector3(9f, 7.4f, -34f), Vector3.back, "bunting_flags");
                Quad("NeonReindeer", new Vector3(26.45f, 6.8f, -39f), Vector3.right, 3.2f, 3.2f, p.Decal("neon_reindeer"));
                Quad("NeonSnowflake", new Vector3(-39.55f, 7.6f, -36.5f), Vector3.right, 2.6f, 2.6f, p.Decal("neon_snowflake"));
                Quad("NeonTree", new Vector3(39.55f, 8f, -28f), Vector3.left, 2.6f, 2.6f, p.Decal("neon_tree"));
                var star = new Vector3(1.3f, 8.4f, 0f);
                Garland(new Vector3(-24f, 9f, -7f), star, 1.6f);
                Garland(new Vector3(-20.5f, 5.8f, -16.5f), star, 1.4f);
                Garland(new Vector3(20.5f, 5.8f, -16.5f), star, 1.4f);
                Garland(new Vector3(-30f, 7.5f, -20f), new Vector3(-40f, 8f, -14f), 0.8f);
                Garland(new Vector3(26f, 5.8f, -20f), new Vector3(40f, 8f, -15f), 0.8f);
            }

            void StreetLights()
            {
                var lamps = new (Vector3 position, bool light)[]
                {
                    (new Vector3(-7f, 0f, -43.3f), true), (new Vector3(7f, 0f, -43.3f), true),
                    (new Vector3(-21f, 0f, -43.3f), false), (new Vector3(21f, 0f, -43.3f), false),
                    (new Vector3(-33f, 0f, -54.3f), false), (new Vector3(33f, 0f, -54.3f), false),
                    (new Vector3(-30.7f, 0f, -35f), true), (new Vector3(-39.3f, 0f, -28.5f), false), (new Vector3(-39.3f, 0f, -15.5f), true),
                    (new Vector3(-8.3f, 0f, -40.5f), false), (new Vector3(8.3f, 0f, -40.5f), false),
                    (new Vector3(-8.3f, 0f, -23.5f), true), (new Vector3(8.3f, 0f, -23.5f), true),
                    (new Vector3(26.7f, 0f, -37.5f), true), (new Vector3(26.7f, 0f, -23.5f), false), (new Vector3(39.3f, 0f, -6f), false),
                    (new Vector3(-15.5f, 0f, -14.3f), true), (new Vector3(15.5f, 0f, -14.3f), true),
                    (new Vector3(-14.5f, 0f, -5f), true), (new Vector3(14.5f, 0f, -5f), true),
                };
                foreach (var lamp in lamps) Lamp(lamp.position, lamp.light);
            }

            void SnowPiles()
            {
                var spots = new[]
                {
                    new Vector3(-39f, 0f, -47f), new Vector3(-39.2f, 0f, -29.5f), new Vector3(-31f, 0f, -24f), new Vector3(-39.2f, 0f, -18f),
                    new Vector3(-15.5f, 0f, -43.5f), new Vector3(15.5f, 0f, -43.5f), new Vector3(-8.4f, 0f, -33.6f), new Vector3(8.4f, 0f, -28f),
                    new Vector3(39.4f, 0f, -40f), new Vector3(26.6f, 0f, -29.5f), new Vector3(39.5f, 0f, -18f), new Vector3(24.6f, 0f, -15f),
                    new Vector3(-24.6f, 0f, -15f), new Vector3(-19.4f, 0f, -15.4f), new Vector3(19.4f, 0f, -15.4f), new Vector3(-10f, 0f, -54.3f),
                    new Vector3(10f, 0f, -54.3f), new Vector3(-39.3f, 0f, -54.6f), new Vector3(39.3f, 0f, -54.6f), new Vector3(-33f, 0f, -19.5f),
                };
                foreach (var spot in spots)
                {
                    float h = Hash(spot);
                    bool pile = h < 0.5f;
                    Place(Kenney + (pile ? "snow-pile.fbx" : "snow-flat-large.fbx"), decor, spot, Quaternion.Euler(0f, h * 360f, 0f), Vector3.one * (pile ? 2.2f + h : 1.1f + h * 0.5f), true);
                    SnowPatch(spot + new Vector3(h - 0.5f, 0f, 0.6f - h), 3.2f + h * 1.5f);
                }
                foreach (var spot in new[] { new Vector3(-35f, 0f, -44f), new Vector3(33f, 0f, -44f), new Vector3(-3f, 0f, -42f), new Vector3(-35f, 0f, -18.5f), new Vector3(35f, 0f, -21f), new Vector3(-16f, 0f, -28.5f), new Vector3(20f, 0f, -33.5f), new Vector3(-27f, 0f, -45f) })
                    SnowPatch(spot, 4f + Hash(spot) * 2f);
            }

            void BuildTeams()
            {
                foreach (var team in new[] { Team.Red, Team.Blue })
                {
                    float side = team == Team.Red ? -1f : 1f;
                    var facing = Quaternion.LookRotation(new Vector3(0f, 0f, -side));
                    for (int i = 0; i < 3; i++)
                    {
                        var spawn = new GameObject($"TeamSpawn_{team}_{i + 1}");
                        spawn.transform.SetParent(gameplay, false);
                        spawn.transform.SetPositionAndRotation(new Vector3((i - 1) * 4f, 0.1f, SpawnZ * side), facing);
                        spawn.AddComponent<TeamSpawnPoint>().team = team;
                    }

                    var zoneObject = new GameObject($"GiftZone_{team}");
                    zoneObject.transform.SetParent(gameplay, false);
                    zoneObject.transform.position = new Vector3(0f, 0f, ZoneZ * side);
                    var zone = zoneObject.AddComponent<GiftZone>();
                    zone.team = team;
                    zone.radius = 4.5f;
                    var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = "ZoneVisual";
                    Object.DestroyImmediate(ring.GetComponent<Collider>());
                    ring.transform.SetParent(zoneObject.transform, false);
                    ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                    ring.transform.localScale = new Vector3(9f, 0.02f, 9f);
                    ring.GetComponent<Renderer>().sharedMaterial = p.Zone;
                    ring.AddComponent<TeamTint>().team = team;

                    var accent = team == Team.Red ? p.TeamRed : p.TeamBlue;
                    var outward = new Vector3(0f, 0f, -side);
                    Block(buildings, $"TeamGift_{team}", -1.5f, 1.5f, 4.8f, 7.8f, 58f * side - 1.5f, 58f * side + 1.5f, accent);
                    Box(decor, "TeamGiftRibbon", new Vector3(0f, 6.3f, 58f * side), new Vector3(3.05f, 3.05f, 0.45f), p.Gold, false);
                    Box(decor, "TeamGiftRibbon", new Vector3(0f, 6.3f, 58f * side), new Vector3(0.45f, 3.05f, 3.05f), p.Gold, false);
                    var banner = p.Decal(team == Team.Red ? "banner_team_red" : "banner_team_blue");
                    foreach (float x in new[] { -9f, 9f })
                        Quad($"TeamBanner_{team}", new Vector3(x, 2.1f, (54f - 0.03f) * side), outward, 0.85f, 3f, accent);
                    foreach (float x in new[] { -6f, 6f })
                        Quad($"TeamBanner_{team}", new Vector3(x, 9.8f, (62f - 0.45f) * side), outward, 3.4f, 3.4f, banner);
                    Quad("NeonHappyNewYear", new Vector3(0f, 9.8f, (62f - 0.5f) * side), outward, 5.2f, 2.6f, p.Decal("neon_happy_new_year"));
                    Make(PrimitiveType.Quad, decor, $"ZoneEmblem_{team}", new Vector3(0f, 0.07f, ZoneZ * side), Quaternion.Euler(90f, 0f, 0f), new Vector3(7.6f, 7.6f, 1f), p.Decal(team == Team.Red ? "emblem_red" : "emblem_blue"), false);
                }
            }

            void BuildGiftSpawns()
            {
                var points = new List<Vector3>();
                foreach (var point in HalfGiftSpawns)
                {
                    points.Add(point);
                    points.Add(Flip(point));
                }
                points.AddRange(CenterGiftSpawns);
                for (int i = 0; i < points.Count; i++)
                {
                    var spawn = new GameObject($"GiftSpawn_{i + 1:00}");
                    spawn.transform.SetParent(gameplay, false);
                    spawn.transform.position = points[i];
                    spawn.AddComponent<GiftSpawnPoint>();
                }
                foreach (var point in HalfGiftSpawns)
                {
                    Glow(point + Vector3.up * 0.05f, 3.5f);
                    Glow(Flip(point) + Vector3.up * 0.05f, 3.5f);
                }
            }
        }

        static class Previewer
        {
            static readonly Vector3 Offset = new(0f, 3000f, 0f);
            const float DetailCull = 48f;

            public static int Triangles(GameObject root, Camera camera)
            {
                int total = 0;
                var planes = camera != null ? UnityEngine.GeometryUtility.CalculateFrustumPlanes(camera) : null;
                int detail = LayerMask.NameToLayer(DetailLayerName);
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = filter.GetComponent<Renderer>();
                    if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;
                    if (camera != null)
                    {
                        if (!UnityEngine.GeometryUtility.TestPlanesAABB(planes, renderer.bounds)) continue;
                        if (filter.gameObject.layer == detail && Vector3.Distance(camera.transform.position, renderer.bounds.center) > DetailCull) continue;
                    }
                    var mesh = filter.sharedMesh;
                    for (int s = 0; s < mesh.subMeshCount; s++) total += (int)mesh.GetIndexCount(s) / 3;
                }
                return total;
            }

            public static void Render(GameObject prefab, string folder)
            {
                var temporaries = new List<Object>();
                var previousSun = RenderSettings.sun;
                bool previousFog = RenderSettings.fog;
                var report = new StringBuilder("Christmas Town preview triangle counts (frustum, Detail culled at 48 m):\n");
                try
                {
                    var map = Object.Instantiate(prefab, Offset, Quaternion.identity);
                    map.name = "ChristmasTown_Preview";
                    temporaries.Add(map);
                    AddMarkers(map, temporaries);

                    var lightObject = new GameObject("PreviewLight");
                    temporaries.Add(lightObject);
                    var light = lightObject.AddComponent<Light>();
                    light.type = LightType.Directional;
                    light.color = new Color(0.55f, 0.62f, 0.9f);
                    light.intensity = 0.55f;
                    light.shadows = LightShadows.Soft;
                    lightObject.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
                    RenderSettings.sun = light;
                    RenderSettings.fog = false;

                    var cameraObject = new GameObject("PreviewCamera");
                    temporaries.Add(cameraObject);
                    var camera = cameraObject.AddComponent<Camera>();
                    camera.enabled = false;
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = new Color(0.03f, 0.05f, 0.13f);
                    camera.nearClipPlane = 0.1f;
                    camera.farClipPlane = 600f;
                    camera.allowHDR = true;
                    camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

                    Orthographic(camera, Path.Combine(folder, "topdown.png"));
                    Perspective(camera, map, report, new Vector3(0f, 40f, -77f), new Vector3(0f, 0f, -12f), 62f, Path.Combine(folder, "red_base_overview.png"));
                    Perspective(camera, map, report, new Vector3(0f, 1.7f, -ZoneZ), new Vector3(0f, 1.7f, 0f), 75f, Path.Combine(folder, "red_zone_eye.png"));
                    Perspective(camera, map, report, new Vector3(-22f, 8.5f, -17f), new Vector3(6f, 0f, 4f), 65f, Path.Combine(folder, "plaza_from_ring.png"));
                    Perspective(camera, map, report, new Vector3(14f, 1.7f, -6f), new Vector3(-30f, 10f, 0f), 70f, Path.Combine(folder, "clock_tower.png"));
                    Perspective(camera, map, report, new Vector3(-35f, 1.7f, -45f), new Vector3(-35f, 2.5f, 0f), 75f, Path.Combine(folder, "west_street_eye.png"));
                    Perspective(camera, map, report, new Vector3(33f, 1.7f, -45f), new Vector3(33f, 2.5f, 0f), 75f, Path.Combine(folder, "market_street_eye.png"));
                    Perspective(camera, map, report, new Vector3(-5f, 1.7f, -14f), new Vector3(30f, 3f, 2f), 75f, Path.Combine(folder, "plaza_eye.png"));
                    Perspective(camera, map, report, new Vector3(-10f, 1.7f, 20f), new Vector3(-40f, 4f, 14f), 75f, Path.Combine(folder, "tower_arch_west.png"));
                    Perspective(camera, map, report, new Vector3(60f, 45f, 0f), new Vector3(0f, 0f, 0f), 55f, Path.Combine(folder, "side_overview.png"));

                    report.AppendLine($"Whole map: {Triangles(map, null)} triangles");
                    LogSightlines(report);
                    ApplyLayoutColors(map, temporaries);
                    Orthographic(camera, Path.Combine(folder, "topdown_layout.png"));
                    Debug.Log(report.ToString());
                    Debug.Log($"Christmas Town previews written to {folder}");
                }
                finally
                {
                    RenderSettings.sun = previousSun;
                    RenderSettings.fog = previousFog;
                    for (int i = temporaries.Count - 1; i >= 0; i--)
                        if (temporaries[i] != null) Object.DestroyImmediate(temporaries[i]);
                }
            }

            static void Orthographic(Camera camera, string path)
            {
                camera.orthographic = true;
                camera.orthographicSize = 68f;
                camera.transform.SetPositionAndRotation(Offset + new Vector3(0f, 150f, 0f), Quaternion.Euler(90f, 0f, 0f));
                Shoot(camera, 1000, 1440, path);
            }

            static void Perspective(Camera camera, GameObject map, StringBuilder report, Vector3 position, Vector3 target, float fov, string path)
            {
                camera.orthographic = false;
                camera.fieldOfView = fov;
                camera.aspect = 16f / 9f;
                camera.transform.SetPositionAndRotation(Offset + position, Quaternion.LookRotation(target - position));
                report.AppendLine($"{Path.GetFileNameWithoutExtension(path)}: {Triangles(map, camera)}");
                Shoot(camera, 1600, 900, path);
            }

            static void Shoot(Camera camera, int width, int height, string path)
            {
                var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
                camera.targetTexture = target;
                camera.aspect = (float)width / height;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                else camera.Render();
                camera.targetTexture = null;

                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                RenderTexture.active = previous;
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                RenderTexture.ReleaseTemporary(target);
            }

            static Material Flat(Color color, List<Object> temporaries)
            {
                var material = new Material(Shader.Find("Christmas/SnowLit"));
                material.SetColor("_BaseColor", color);
                material.SetColor("_EmissionColor", color * 0.6f);
                material.SetFloat("_SnowAmount", 0f);
                temporaries.Add(material);
                return material;
            }

            static void AddMarkers(GameObject map, List<Object> temporaries)
            {
                var gold = Flat(new Color(1f, 0.85f, 0.2f), temporaries);
                foreach (var point in map.GetComponentsInChildren<GiftSpawnPoint>())
                    Marker(PrimitiveType.Cube, point.transform, new Vector3(0f, 0.4f, 0f), Vector3.one * 0.8f, gold);
                foreach (var point in map.GetComponentsInChildren<TeamSpawnPoint>())
                {
                    var material = Flat(point.team.ToColor(), temporaries);
                    Marker(PrimitiveType.Capsule, point.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.8f, 0.9f, 0.8f), material);
                    Marker(PrimitiveType.Cube, point.transform, new Vector3(0f, 1.5f, 0.6f), new Vector3(0.3f, 0.3f, 0.8f), material);
                }
                foreach (var zone in map.GetComponentsInChildren<GiftZone>())
                {
                    var material = Flat(zone.team.ToColor(), temporaries);
                    foreach (var renderer in zone.GetComponentsInChildren<Renderer>()) renderer.sharedMaterial = material;
                }
            }

            static void Marker(PrimitiveType type, Transform parent, Vector3 local, Vector3 scale, Material material)
            {
                var go = GameObject.CreatePrimitive(type);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(parent, false);
                go.transform.localPosition = local;
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = material;
            }

            static void ApplyLayoutColors(GameObject map, List<Object> temporaries)
            {
                var materials = new Dictionary<string, Material>
                {
                    ["Ground"] = Flat(new Color(0.8f, 0.82f, 0.88f), temporaries),
                    ["Buildings"] = Flat(new Color(0.42f, 0.2f, 0.22f), temporaries),
                    ["Walkways"] = Flat(new Color(0.2f, 0.75f, 0.95f), temporaries),
                    ["Stairs"] = Flat(new Color(0.45f, 0.95f, 0.35f), temporaries),
                    ["CoverLow"] = Flat(new Color(1f, 0.88f, 0.2f), temporaries),
                    ["CoverHigh"] = Flat(new Color(1f, 0.45f, 0.12f), temporaries),
                };
                foreach (Transform group in map.transform)
                {
                    if (group.name == "Gameplay") continue;
                    foreach (var renderer in group.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
                }
                foreach (var collider in map.GetComponentsInChildren<Collider>())
                {
                    var group = collider.transform;
                    while (group.parent != null && group.parent != map.transform) group = group.parent;
                    string key = group.name;
                    if (key == "Bounds" || key == "Gameplay") continue;
                    if (key == "Cover" || key == "Decor") key = collider.bounds.max.y - Offset.y < 1.5f ? "CoverLow" : "CoverHigh";
                    if (!materials.TryGetValue(key, out var material)) continue;
                    var renderer = collider.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        renderer.enabled = true;
                        renderer.sharedMaterial = material;
                        continue;
                    }
                    if (collider is not BoxCollider box) continue;
                    var proxy = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(proxy.GetComponent<Collider>());
                    proxy.transform.SetParent(collider.transform, false);
                    proxy.transform.localPosition = box.center;
                    proxy.transform.localScale = box.size;
                    proxy.GetComponent<Renderer>().sharedMaterial = material;
                }
            }

            static void LogSightlines(StringBuilder report)
            {
                Physics.SyncTransforms();
                report.AppendLine("Sightlines at eye level:");
                float best = 0f;
                for (float x = -39.5f; x <= 39.5f; x += 0.5f)
                {
                    var origin = Offset + new Vector3(x, 1.7f, -54.5f);
                    float length = Physics.Raycast(origin, Vector3.forward, out var hit, 109f) ? hit.distance : 109f;
                    best = Mathf.Max(best, length);
                    if (length > 60f) report.AppendLine($"z-line x={x:0.0}: {length:0}m");
                }
                report.AppendLine($"Longest along Z: {best:0} m");
                best = 0f;
                for (float z = -60f; z <= 60f; z += 1f)
                {
                    var origin = Offset + new Vector3(-39.8f, 1.7f, z);
                    float length = Physics.Raycast(origin, Vector3.right, out var hit, 79.6f) ? hit.distance : 79.6f;
                    best = Mathf.Max(best, length);
                    if (length > 45f) report.AppendLine($"x-line z={z:0}: {length:0}m");
                }
                report.AppendLine($"Longest along X: {best:0} m");
            }
        }
    }
}
