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

        static readonly (string key, string clip, bool loop, float duration, EmoteStyle style, string ru, string kk, string en)[] Table =
        {
            ("dance", "Dance_Loop", true, 6f, EmoteStyle.Spin, "Танец", "Би", "Dance"),
            ("yes", "Yes", false, 2.5f, EmoteStyle.Bow, "Да!", "Иә!", "Yes!"),
            ("no", "Idle_No_Loop", false, 2.5f, EmoteStyle.Shake, "Нет-нет", "Жоқ-жоқ", "Nope"),
            ("arms", "Idle_FoldArms_Loop", true, 5f, EmoteStyle.Wobble, "Жду", "Күтемін", "Waiting"),
            ("phone", "Idle_TalkingPhone_Loop", true, 5f, EmoteStyle.Wobble, "Алло?", "Алло?", "Hello?"),
            ("talk", "Idle_Talking_Loop", true, 5f, EmoteStyle.Bow, "Болтовня", "Әңгіме", "Chatter"),
            ("sit", "Sitting_Idle_Loop", true, 8f, EmoteStyle.Flop, "Присесть", "Отыру", "Sit"),
            ("swim", "Swim_Fwd_Loop", true, 5f, EmoteStyle.Wobble, "Пловец", "Жүзгіш", "Swimmer"),
            ("drive", "Driving_Loop", true, 5f, EmoteStyle.Shake, "Водитель", "Жүргізуші", "Driver"),
            ("zombie", "Zombie_Idle_Loop", true, 5f, EmoteStyle.Wobble, "Зомби", "Зомби", "Zombie"),
            ("box", "Punch_Cross", false, 1.2f, EmoteStyle.Hop, "Бокс", "Бокс", "Boxing"),
            ("sword", "Sword_Heavy_Combo", false, 4.3f, EmoteStyle.Spin, "Мастер меча", "Қылыш шебері", "Sword master"),
            ("plant", "Farm_PlantSeed", false, 2.8f, EmoteStyle.Bow, "Садовод", "Бағбан", "Gardener"),
            ("water", "Farm_Watering", false, 3.8f, EmoteStyle.Bow, "Поливка", "Суару", "Watering"),
            ("chop", "TreeChopping_Loop", true, 4f, EmoteStyle.Hop, "Дровосек", "Ағаш кесуші", "Lumberjack"),
            ("torch", "Idle_Torch_Loop", true, 5f, EmoteStyle.Wobble, "Факел", "Алау", "Torch"),
            ("eat", "Consume", false, 1.3f, EmoteStyle.Hop, "Перекус", "Тамақ", "Snack"),
            ("call", "Idle_Rail_Call", false, 2.5f, EmoteStyle.Hop, "Эй, сюда!", "Ей, мұнда!", "Over here!"),
            ("dead", "Death01", false, 4f, EmoteStyle.Flop, "Притвориться", "Өлген болып", "Play dead"),
            ("throw", "OverhandThrow", false, 1.3f, EmoteStyle.Spin, "Снежок!", "Қар кесегі!", "Snowball!"),
            ("ninja", "NinjaJump_Idle_Loop", true, 5f, EmoteStyle.Hop, "Ниндзя", "Ниндзя", "Ninja"),
            ("magic", "Spell_Simple_Idle_Loop", true, 5f, EmoteStyle.Spin, "Магия", "Сиқыр", "Magic"),
        };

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
            foreach (var row in Table)
            {
                clips.TryGetValue(row.clip, out var clip);
                entries.Add(new EmoteEntry
                {
                    key = row.key,
                    name = new LocalizedText(row.ru, row.kk, row.en),
                    clip = clip,
                    loop = row.loop,
                    duration = row.duration,
                    style = row.style,
                });
                if (clip == null) Debug.LogWarning($"Emote clip missing: {row.clip}");
            }
            library.emotes = entries.ToArray();
            clips.TryGetValue("ClimbUp_1m", out library.climb);
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"Emote library: {library.emotes.Length} emotes, climb {(library.climb != null)}");
        }
    }
}
