using System.Collections.Generic;
using Christmas.Core;
using Christmas.Emotes;
using UnityEditor;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class EmoteLibraryBuilder
    {
        const string AssetPath = "Assets/_Game/Resources/EmoteLibrary.asset";
        static readonly string[] Sources = { "Assets/ThirdParty/Quaternius/UAL1_Standard.fbx", "Assets/ThirdParty/Quaternius/UAL2_Standard.fbx" };

        static readonly (string key, string ru, string kk, string en, EmoteStyle style)[] Dances =
        {
            ("dance_gangnam", "Гангнам стайл", "Гангнам стайл", "Gangnam Style", EmoteStyle.Hop),
            ("dance_macarena", "Макарена", "Макарена", "Macarena", EmoteStyle.Wobble),
            ("dance_ymca", "YMCA", "YMCA", "YMCA", EmoteStyle.Hop),
            ("dance_chicken", "Цыплёнок", "Балапан", "Chicken Dance", EmoteStyle.Shake),
            ("dance_twist", "Твист", "Твист", "Twist", EmoteStyle.Wobble),
            ("dance_robot", "Робот", "Робот", "Robot", EmoteStyle.Shake),
            ("dance_thriller", "Триллер", "Триллер", "Thriller", EmoteStyle.Wobble),
            ("dance_moonwalk", "Лунная походка", "Ай жүрісі", "Moonwalk", EmoteStyle.Spin),
            ("dance_runningman", "Раннинг мэн", "Раннинг мэн", "Running Man", EmoteStyle.Hop),
            ("dance_shuffle", "Шаффл", "Шаффл", "Shuffle", EmoteStyle.Hop),
            ("dance_samba", "Самба", "Самба", "Samba", EmoteStyle.Wobble),
            ("dance_salsa", "Сальса", "Сальса", "Salsa", EmoteStyle.Spin),
            ("dance_charleston", "Чарльстон", "Чарльстон", "Charleston", EmoteStyle.Hop),
            ("dance_belly", "Танец живота", "Іш биі", "Belly Dance", EmoteStyle.Wobble),
            ("dance_house", "Хаус", "Хаус", "House", EmoteStyle.Hop),
            ("dance_tut", "Тат", "Тат", "Tutting", EmoteStyle.Shake),
            ("dance_wave", "Волна", "Толқын", "Wave", EmoteStyle.Wobble),
            ("dance_northernsoul", "Соул-вертушка", "Соул айналымы", "Soul Spin", EmoteStyle.Spin),
            ("dance_sillytwist", "Дурачок", "Ойнақы би", "Silly Twist", EmoteStyle.Shake),
            ("dance_shoppingcart", "Тележка", "Арба", "Shopping Cart", EmoteStyle.Hop),
            ("dance_runningman2", "Бегунок", "Жүгіруші", "Runner", EmoteStyle.Hop),
            ("dance_rockette", "Канкан", "Канкан", "High Kicks", EmoteStyle.Bow),
            ("dance_snake", "Змейка", "Жылан", "Snake", EmoteStyle.Wobble),
            ("dance_bboy", "Брейк", "Брейк", "B-Boy", EmoteStyle.Spin),
        };

        const string MixamoFolder = "Assets/ThirdParty/Mixamo";

        static AnimationClip MixamoClip(string key)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath($"{MixamoFolder}/{key}.fbx"))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__")) return clip;
            }
            return null;
        }

        [MenuItem("Christmas/Emotes/Build Emote Library")]
        public static void Build()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var source in Sources)
            {
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(source))
                {
                    if (asset is AnimationClip clip && !clip.name.StartsWith("__")) clips[clip.name] = clip;
                }
            }

            var library = AssetDatabase.LoadAssetAtPath<EmoteLibrary>(AssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<EmoteLibrary>();
                AssetDatabase.CreateAsset(library, AssetPath);
            }

            var entries = new List<EmoteEntry>();
            foreach (var row in Dances)
            {
                var clip = MixamoClip(row.key);
                if (clip == null)
                {
                    Debug.LogWarning($"Mixamo dance missing: {row.key}");
                    continue;
                }
                entries.Add(new EmoteEntry
                {
                    key = row.key,
                    name = new LocalizedText(row.ru, row.kk, row.en),
                    clip = clip,
                    loop = true,
                    duration = Mathf.Clamp(clip.length * 2f, 6f, 12f),
                    style = row.style,
                });
            }
            library.emotes = entries.ToArray();
            library.climb = MixamoClip("move_climb_box");
            if (library.climb == null) clips.TryGetValue("ClimbUp_1m", out library.climb);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"Emote library: {library.emotes.Length} emotes, climb {(library.climb != null)}");
        }
    }
}
