using System.Collections.Generic;
using System.Linq;
using Christmas.Heroes;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class HeroModelBuilder
    {
        const string ThirdParty = "Assets/ThirdParty";
        const string Ual1 = ThirdParty + "/Quaternius/UAL1_Standard.fbx";
        const string Ual2 = ThirdParty + "/Quaternius/UAL2_Standard.fbx";
        const string MannequinF = ThirdParty + "/Quaternius/Mannequin_F.fbx";
        const string KayKitBasic = ThirdParty + "/KayKit/Rig_Medium_MovementBasic.fbx";
        const string KayKitAdvanced = ThirdParty + "/KayKit/Rig_Medium_MovementAdvanced.fbx";
        const string KayKitRanged = ThirdParty + "/KayKit/Rig_Medium_CombatRanged.fbx";
        const string KayKitGeneral = ThirdParty + "/KayKit/Rig_Medium_General.fbx";
        const string XmasTree = ThirdParty + "/100Avatars/100Avatars_096_XmasTree.fbx";
        const string Snowy = ThirdParty + "/100Avatars/100Avatars_097_Snowy.fbx";
        const string SaintClaus = ThirdParty + "/100Avatars/100Avatars_100_SaintClaus.fbx";
        const string HatchSanta = ThirdParty + "/Heroes/DedMoroz/HatchSanta.fbx";
        const string LivingSnowman = ThirdParty + "/Heroes/Snowman/LivingSnowman.fbx";
        const string Snegurochka = ThirdParty + "/Heroes/SnowMaiden/Snegurochka.fbx";
        const string NutcrackerToy = ThirdParty + "/Heroes/Nutcracker/Nutcracker.fbx";

        const string AnimationFolder = "Assets/_Game/Art/Animation";
        const string ControllerPath = AnimationFolder + "/HeroAnimator.controller";
        const string SnowmanControllerPath = AnimationFolder + "/SnowmanAnimator.controller";
        const string MaskPath = AnimationFolder + "/UpperBody.mask";
        const string ModelFolder = "Assets/_Game/Prefabs/Heroes/Models";
        const string ItemFolder = ThirdParty + "/Props/HeroItems";
        const string MaterialFolder = "Assets/_Game/Art/Materials";

        static readonly string[] LoopHints = { "_Loop", "Idle", "Walking", "Running", "Crouching", "Sneaking", "Aiming", "Shooting" };

        [MenuItem("Christmas/Setup/Import Animations And Models")]
        public static void Build()
        {
            GameDataGenerator.EnsureFolder(AnimationFolder);
            GameDataGenerator.EnsureFolder(ModelFolder);

            LimitTextures(ThirdParty + "/Heroes", 1024);
            foreach (var path in new[] { Ual1, Ual2, MannequinF, KayKitBasic, KayKitAdvanced, KayKitRanged, KayKitGeneral, XmasTree, Snowy, SaintClaus, HatchSanta, Snegurochka })
                ConfigureHumanoid(path, path.Contains("Quaternius"));
            ConfigureGeneric(LivingSnowman, "Idle", "Walking");

            var clips = LoadClips(Ual1, Ual2, KayKitBasic, KayKitAdvanced, KayKitRanged, KayKitGeneral);
            Debug.Log($"Loaded {clips.Count} clips");
            var controller = BuildController(clips);
            var snowmanController = Exists(LivingSnowman) ? BuildGenericController(SnowmanControllerPath, LoadClips(LivingSnowman), "Idle", "Walking", "Attack", "Hitted", "Death") : null;

            var placeholders = new Dictionary<HeroId, (string model, float height, Color? tint)>
            {
                [HeroId.Nutcracker] = (Ual1, 1.85f, new Color(0.8f, 0.15f, 0.18f)),
                [HeroId.MouseKing] = (Ual1, 1.75f, new Color(0.5f, 0.42f, 0.55f)),
                [HeroId.SnowMaiden] = Exists(Snegurochka) ? (Snegurochka, 1.72f, (Color?)null) : (MannequinF, 1.7f, new Color(0.6f, 0.82f, 1f)),
                [HeroId.DedMoroz] = (Exists(HatchSanta) ? HatchSanta : SaintClaus, 1.85f, null),
                [HeroId.ChristmasTree] = (XmasTree, 2.1f, null),
                [HeroId.Snowman] = (Exists(LivingSnowman) ? LivingSnowman : Snowy, 1.95f, null),
            };

            foreach (var hero in placeholders)
            {
                var definition = AssetDatabase.LoadAssetAtPath<HeroDefinition>($"Assets/_Game/Data/Heroes/Hero_{hero.Key}.asset");
                if (definition == null) continue;
                var useController = hero.Value.model == LivingSnowman && snowmanController != null ? snowmanController : controller;
                var prefab = BuildModelPrefab(hero.Key, hero.Value.model, hero.Value.height, hero.Value.tint, useController, definition.color);
                if (hero.Key == HeroId.Nutcracker && Exists(NutcrackerToy)) prefab = BuildRigidModelPrefab(hero.Key, NutcrackerToy, 1.85f, "boden", definition.color);
                definition.modelPrefab = prefab;
                definition.modelScale = 1f;
                definition.modelOffset = Vector3.zero;
                EditorUtility.SetDirty(definition);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(ModelFolder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            Debug.Log("Hero models and animator ready");
        }

        static bool Exists(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;

        static Transform FindBone(Transform root, params string[] names)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (var name in names)
                {
                    if (t.name == name) return t;
                }
            }
            return null;
        }

        static void ConfigureGeneric(string path, params string[] loops)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
            {
                clip.name = CleanName(clip.takeName);
                clip.loopTime = System.Array.IndexOf(loops, clip.name) >= 0;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        static AnimatorController BuildGenericController(string path, Dictionary<string, AnimationClip> clips, string idle, string move, string attack, string hit, string deathClip)
        {
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            foreach (var p in new[] { "Speed", "MoveX", "MoveY", "Vertical", "LocoSpeed" }) controller.AddParameter(p, AnimatorControllerParameterType.Float);
            foreach (var p in new[] { "Grounded", "Crouch", "Slide", "Dash", "Dead" }) controller.AddParameter(p, AnimatorControllerParameterType.Bool);
            foreach (var p in new[] { "Shoot", "Reload", "Cast", "Hit" }) controller.AddParameter(p, AnimatorControllerParameterType.Trigger);

            var sm = controller.layers[0].stateMachine;
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            AddChild1D(tree, Pick(clips, idle), 0f);
            AddChild1D(tree, Pick(clips, move), 0.6f);
            locomotion.speedParameterActive = true;
            locomotion.speedParameter = "LocoSpeed";
            sm.defaultState = locomotion;
            var dead = sm.AddState("Dead");
            dead.motion = Pick(clips, deathClip);
            AnyTo(sm, dead, 0.1f, ("Dead", true));
            Back(dead, locomotion, 0.2f, ("Dead", false));

            controller.AddLayer("Actions");
            var layers = controller.layers;
            layers[1].defaultWeight = 1f;
            controller.layers = layers;
            var actions = controller.layers[1].stateMachine;
            var empty = actions.AddState("Empty");
            empty.writeDefaultValues = false;
            actions.defaultState = empty;
            foreach (var (name, clip, trigger) in new[] { ("Attack", attack, "Shoot"), ("CastAttack", attack, "Cast"), ("Hit", hit, "Hit") })
            {
                var state = actions.AddState(name);
                state.motion = Pick(clips, clip);
                state.speed = 1.6f;
                state.writeDefaultValues = false;
                var enter = actions.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
                enter.duration = 0.05f;
                enter.hasExitTime = false;
                var exit = state.AddTransition(empty);
                exit.hasExitTime = true;
                exit.exitTime = 0.85f;
                exit.duration = 0.15f;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void LimitTextures(string folder, int maxSize)
        {
            if (!AssetDatabase.IsValidFolder(folder)) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (importer == null || importer.maxTextureSize <= maxSize) continue;
                importer.maxTextureSize = maxSize;
                importer.SaveAndReimport();
            }
        }

        static void ConfigureHumanoid(string path, bool bakeAxis)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
            {
                Debug.LogWarning($"Missing model {path}");
                return;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.bakeAxisConversion = bakeAxis;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            var defaults = importer.defaultClipAnimations;
            foreach (var clip in defaults)
            {
                clip.name = CleanName(clip.takeName);
                clip.loopTime = LoopHints.Any(h => clip.name.Contains(h)) && !clip.name.Contains("Shoot") || clip.name.EndsWith("_Loop");
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }
            importer.clipAnimations = defaults;
            importer.SaveAndReimport();
        }

        static string CleanName(string take)
        {
            int bar = take.LastIndexOf('|');
            return bar >= 0 ? take[(bar + 1)..] : take;
        }

        static Dictionary<string, AnimationClip> LoadClips(params string[] paths)
        {
            var result = new Dictionary<string, AnimationClip>();
            foreach (var path in paths)
            {
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                {
                    if (clip.name.StartsWith("__preview__")) continue;
                    result.TryAdd(clip.name, clip);
                }
            }
            return result;
        }

        static AnimationClip Pick(Dictionary<string, AnimationClip> clips, params string[] names)
        {
            foreach (var name in names)
            {
                if (clips.TryGetValue(name, out var clip)) return clip;
            }
            Debug.LogWarning($"No clip among: {string.Join(", ", names)}");
            return null;
        }

        static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (var p in new[] { "Speed", "MoveX", "MoveY", "Vertical", "LocoSpeed" }) controller.AddParameter(p, AnimatorControllerParameterType.Float);
            foreach (var p in new[] { "Grounded", "Crouch", "Slide", "Dash", "Dead" }) controller.AddParameter(p, AnimatorControllerParameterType.Bool);
            foreach (var p in new[] { "Shoot", "Reload", "Cast", "Hit" }) controller.AddParameter(p, AnimatorControllerParameterType.Trigger);

            var parameters = controller.parameters;
            foreach (var p in parameters)
            {
                if (p.name == "Grounded") p.defaultBool = true;
                if (p.name == "LocoSpeed") p.defaultFloat = 1.45f;
            }
            controller.parameters = parameters;

            var sm = controller.layers[0].stateMachine;

            var locomotion = controller.CreateBlendTreeInController("Locomotion", out var locoTree, 0);
            locoTree.blendType = BlendTreeType.FreeformDirectional2D;
            locoTree.blendParameter = "MoveX";
            locoTree.blendParameterY = "MoveY";
            AddChild(locoTree, Pick(clips, "Idle_Loop", "Idle_A"), new Vector2(0f, 0f));
            AddChild(locoTree, Pick(clips, "Walk_Loop", "Walking_A"), new Vector2(0f, 0.45f));
            AddChild(locoTree, Pick(clips, "Jog_Fwd_Loop", "Running_A"), new Vector2(0f, 1f));
            AddChild(locoTree, Pick(clips, "Sprint_Loop", "Running_B"), new Vector2(0f, 1.6f));
            AddChild(locoTree, Pick(clips, "Walking_Backwards"), new Vector2(0f, -1f));
            AddChild(locoTree, Pick(clips, "Running_Strafe_Left"), new Vector2(-1f, 0f));
            AddChild(locoTree, Pick(clips, "Running_Strafe_Right"), new Vector2(1f, 0f));
            sm.defaultState = locomotion;
            locomotion.speedParameterActive = true;
            locomotion.speedParameter = "LocoSpeed";

            var crouch = controller.CreateBlendTreeInController("Crouch", out var crouchTree, 0);
            crouchTree.blendType = BlendTreeType.Simple1D;
            crouchTree.blendParameter = "Speed";
            crouchTree.useAutomaticThresholds = false;
            AddChild1D(crouchTree, Pick(clips, "Crouch_Idle_Loop", "Crouching"), 0f);
            AddChild1D(crouchTree, Pick(clips, "Crouch_Fwd_Loop", "Sneaking"), 0.5f);
            crouch.speedParameterActive = true;
            crouch.speedParameter = "LocoSpeed";

            var dash = controller.CreateBlendTreeInController("Dash", out var dashTree, 0);
            dashTree.blendType = BlendTreeType.SimpleDirectional2D;
            dashTree.blendParameter = "MoveX";
            dashTree.blendParameterY = "MoveY";
            AddChild(dashTree, Pick(clips, "Sword_Dash", "Dodge_Forward", "Roll"), new Vector2(0f, 1f));
            AddChild(dashTree, Pick(clips, "Dodge_Backward", "Roll"), new Vector2(0f, -1f));
            AddChild(dashTree, Pick(clips, "Dodge_Left", "Roll"), new Vector2(-1f, 0f));
            AddChild(dashTree, Pick(clips, "Dodge_Right", "Roll"), new Vector2(1f, 0f));

            var air = sm.AddState("Air");
            air.motion = Pick(clips, "Jump_Loop", "Jump_Idle");
            var jumpStart = sm.AddState("JumpStart");
            jumpStart.motion = Pick(clips, "Jump_Start", "NinjaJump_Start", "Jump_Loop");
            jumpStart.speed = 2.2f;
            var startToAir = jumpStart.AddTransition(air);
            startToAir.hasExitTime = true;
            startToAir.exitTime = 0.55f;
            startToAir.duration = 0.12f;
            var land = sm.AddState("Land");
            land.motion = Pick(clips, "Jump_Land", "NinjaJump_Land", "Idle_Loop");
            land.speed = 2.2f;
            var landDone = land.AddTransition(locomotion);
            landDone.hasExitTime = true;
            landDone.exitTime = 0.5f;
            landDone.duration = 0.15f;
            var landMoving = land.AddTransition(locomotion);
            landMoving.hasExitTime = false;
            landMoving.duration = 0.2f;
            landMoving.AddCondition(AnimatorConditionMode.Greater, 0.7f, "Speed");
            var slideStart = sm.AddState("SlideStart");
            slideStart.motion = Pick(clips, "Slide_Start", "Slide_Loop");
            slideStart.speed = 1.6f;
            var slide = sm.AddState("Slide");
            slide.motion = Pick(clips, "Slide_Loop");
            var startToLoop = slideStart.AddTransition(slide);
            startToLoop.hasExitTime = true;
            startToLoop.exitTime = 0.9f;
            startToLoop.duration = 0.1f;
            Back(slideStart, locomotion, 0.15f, ("Slide", false));
            var dead = sm.AddState("Dead");
            dead.motion = Pick(clips, "Death01", "Death_A");

            AnyTo(sm, dead, 0.1f, ("Dead", true));
            Back(dead, locomotion, 0.2f, ("Dead", false));
            AnyTo(sm, slideStart, 0.06f, ("Slide", true), ("Dead", false));
            Back(slide, locomotion, 0.15f, ("Slide", false));
            AnyTo(sm, air, 0.15f, ("Grounded", false), ("Dead", false), ("Dash", false), ("Slide", false));
            var anyToAir = sm.anyStateTransitions[sm.anyStateTransitions.Length - 1];
            anyToAir.AddCondition(AnimatorConditionMode.Less, 1.5f, "Vertical");
            sm.RemoveState(dash);
            Back(air, land, 0.08f, ("Grounded", true));
            Back(jumpStart, locomotion, 0.1f, ("Grounded", true));
            foreach (var from in new[] { locomotion, crouch, land })
            {
                var takeoff = from.AddTransition(jumpStart);
                takeoff.hasExitTime = false;
                takeoff.duration = 0.06f;
                takeoff.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
                takeoff.AddCondition(AnimatorConditionMode.Greater, 1.5f, "Vertical");
                takeoff.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            }
            Back(locomotion, crouch, 0.15f, ("Crouch", true));
            Back(crouch, locomotion, 0.15f, ("Crouch", false));

            BuildUpperBody(controller, clips);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void BuildUpperBody(AnimatorController controller, Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(MaskPath);
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                bool upper = part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head
                    or AvatarMaskBodyPart.LeftArm or AvatarMaskBodyPart.RightArm
                    or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers
                    or AvatarMaskBodyPart.LeftHandIK or AvatarMaskBodyPart.RightHandIK;
                mask.SetHumanoidBodyPartActive(part, upper);
            }
            AssetDatabase.CreateAsset(mask, MaskPath);

            controller.AddLayer("UpperBody");
            var layers = controller.layers;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;

            var sm = controller.layers[1].stateMachine;
            var armed = sm.AddState("Armed");
            armed.motion = Pick(clips, "Pistol_Idle_Loop", "Ranged_2H_Aiming");
            sm.defaultState = armed;

            AddAction(sm, armed, "Shoot", Pick(clips, "Pistol_Shoot", "Ranged_2H_Shoot"), "Shoot", 0.05f, 2f);
            AddAction(sm, armed, "Reload", Pick(clips, "Pistol_Reload", "Ranged_2H_Reload"), "Reload", 0.1f, 1f);
            AddAction(sm, armed, "Cast", Pick(clips, "Spell_Simple_Shoot", "OverhandThrow", "Ranged_Magic_Shoot"), "Cast", 0.08f, 1.3f);
            AddAction(sm, armed, "Hit", Pick(clips, "Hit_Chest", "Hit_A"), "Hit", 0.05f, 1.5f);
        }

        static void AddAction(AnimatorStateMachine sm, AnimatorState armed, string name, AnimationClip clip, string trigger, float blend, float speed)
        {
            var state = sm.AddState(name);
            state.motion = clip;
            state.speed = speed;
            var enter = sm.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.duration = blend;
            enter.hasExitTime = false;
            enter.canTransitionToSelf = true;
            var exit = state.AddTransition(armed);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.15f;
        }

        static void AddChild(BlendTree tree, AnimationClip clip, Vector2 position)
        {
            if (clip != null) tree.AddChild(clip, position);
        }

        static void AddChild1D(BlendTree tree, AnimationClip clip, float threshold)
        {
            if (clip != null) tree.AddChild(clip, threshold);
        }

        static void AnyTo(AnimatorStateMachine sm, AnimatorState target, float duration, params (string param, bool value)[] conditions)
        {
            var t = sm.AddAnyStateTransition(target);
            t.canTransitionToSelf = false;
            t.hasExitTime = false;
            t.duration = duration;
            foreach (var (param, value) in conditions) t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
        }

        static void Back(AnimatorState from, AnimatorState to, float duration, params (string param, bool value)[] conditions)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            foreach (var (param, value) in conditions) t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, param);
        }

        static GameObject BuildModelPrefab(HeroId hero, string modelPath, float targetHeight, Color? tint, AnimatorController controller, Color heroColor)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
            if (source == null || avatar == null)
            {
                Debug.LogWarning($"Cannot build model for {hero}: {modelPath}");
                return null;
            }
            if (!avatar.isValid) Debug.LogWarning($"Avatar for {modelPath} is not valid");

            var root = new GameObject($"Model_{hero}");
            var model = (GameObject)Object.Instantiate(source, root.transform);
            model.name = "Rig";

            var animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = bounds.size.y > 0.01f ? targetHeight / bounds.size.y : 1f;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(0f, -bounds.min.y * scale, 0f);

            int index = 0;
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = tint.HasValue ? TintMaterial($"M_Hero_{hero}", tint.Value) : ToonFrom(mats[i], $"M_Toon_{hero}_{index++}", System.IO.Path.GetDirectoryName(modelPath));
                r.sharedMaterials = mats;
            }

            animator.Rebind();
            var hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : FindBone(model.transform, "R_Hand", "RightHand", "hand_r", "Hand_R");
            if (hand != null) BuildWeapon(hero, hand, heroColor);
            else Debug.LogWarning($"No right hand bone for {hero}");

            if (modelPath == LivingSnowman)
            {
                var drop = model.AddComponent<ArmDrop>();
                drop.leftArm = FindBone(model.transform, "L_Shoulder");
                drop.rightArm = FindBone(model.transform, "R_Shoulder");
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ModelFolder}/Model_{hero}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static GameObject BuildRigidModelPrefab(HeroId hero, string modelPath, float targetHeight, string removeMaterial, Color heroColor)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (AssetImporter.GetAtPath(modelPath) is ModelImporter importer && importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.SaveAndReimport();
                source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            }

            var root = new GameObject($"Model_{hero}");
            var model = (GameObject)Object.Instantiate(source, root.transform);
            model.name = "Toy";
            foreach (var animator in model.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(animator);

            var folder = System.IO.Path.GetDirectoryName(modelPath);
            int index = 0;
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = renderer.GetComponent<MeshFilter>();
                var mats = renderer.sharedMaterials;
                int remove = System.Array.FindIndex(mats, m => m != null && m.name == removeMaterial);
                if (remove >= 0 && filter != null && filter.sharedMesh != null && filter.sharedMesh.subMeshCount == mats.Length)
                {
                    var mesh = Object.Instantiate(filter.sharedMesh);
                    var keep = new List<int[]>();
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        if (s != remove) keep.Add(mesh.GetTriangles(s));
                    mesh.subMeshCount = keep.Count;
                    for (int s = 0; s < keep.Count; s++) mesh.SetTriangles(keep[s], s);
                    mesh.RecalculateBounds();
                    string meshPath = $"{ModelFolder}/Mesh_{hero}.asset";
                    AssetDatabase.DeleteAsset(meshPath);
                    AssetDatabase.CreateAsset(mesh, meshPath);
                    filter.sharedMesh = mesh;
                    var list = new List<Material>(mats);
                    list.RemoveAt(remove);
                    mats = list.ToArray();
                }
                for (int i = 0; i < mats.Length; i++) mats[i] = ToonFrom(mats[i], $"M_Toon_{hero}_{index++}", folder);
                renderer.sharedMaterials = mats;
            }

            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            float scale = bounds.size.y > 0.01f ? targetHeight / bounds.size.y : 1f;
            model.transform.localScale *= scale;
            model.transform.localPosition = new Vector3(-bounds.center.x * scale, -bounds.min.y * scale, -bounds.center.z * scale);

            var socket = new GameObject("HandSocket").transform;
            socket.SetParent(root.transform, false);
            socket.localPosition = new Vector3(0.38f, targetHeight * 0.55f, 0.22f);
            BuildWeapon(hero, socket, heroColor);

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ModelFolder}/Model_{hero}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void BuildWeapon(HeroId hero, Transform hand, Color heroColor)
        {
            var weapon = new GameObject("Weapon").transform;
            weapon.SetParent(hand, false);
            Vector3 lossy = hand.lossyScale;
            weapon.localScale = new Vector3(1f / Mathf.Max(0.0001f, lossy.x), 1f / Mathf.Max(0.0001f, lossy.y), 1f / Mathf.Max(0.0001f, lossy.z));
            weapon.localPosition = Vector3.zero;
            weapon.rotation = Quaternion.LookRotation(hand.root.forward, Vector3.up);
            weapon.gameObject.AddComponent<WeaponHold>();

            var item = hero switch
            {
                HeroId.Nutcracker => new HeldItem("Item_Trumpet", true, new Vector3(0f, 0.04f, 0.02f), new Vector3(0f, 0.07f, 0.4f)),
                HeroId.MouseKing => new HeldItem("Item_Cheese", false, new Vector3(0f, 0.02f, 0.17f), new Vector3(0f, 0.02f, 0.36f), new Vector3(0f, 90f, 0f), new Color(1f, 0.8f, 0.28f)),
                HeroId.SnowMaiden => new HeldItem("Item_CrystalWand", true, Vector3.zero, new Vector3(0f, 0.1f, 0.56f)),
                HeroId.DedMoroz => new HeldItem("Item_FrostStaff", false, new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0.99f, 0.05f)),
                HeroId.ChristmasTree => new HeldItem("Item_CandyCane", false, new Vector3(0f, 0f, 0.04f), new Vector3(0f, 0.55f, 0.04f), texture: ThirdParty + "/Props/kenney-holiday-kit/Textures/colormap.png"),
                _ => new HeldItem("Item_SnowShovel", true, new Vector3(0f, -0.04f, 0f), new Vector3(0f, 0.2f, 0.88f)),
            };

            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{ItemFolder}/{item.Model}.fbx");
            if (source != null)
            {
                var model = (GameObject)Object.Instantiate(source, weapon);
                model.name = item.Model;
                model.transform.localPosition = item.Offset;
                model.transform.localRotation = (item.Forward ? Quaternion.Euler(80f, 0f, 0f) : Quaternion.identity) * Quaternion.Euler(item.Euler);
                model.transform.localScale = Vector3.one;
                int index = 0;
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                {
                    var mats = renderer.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        string materialName = $"M_Item_{item.Model}_{index++}";
                        if (mats[i] != null && mats[i].name.StartsWith("Snowflake")) mats[i] = TintMaterial(materialName, new Color(0.78f, 0.93f, 1f));
                        else if (item.Tint.HasValue) mats[i] = TintMaterial(materialName, item.Tint.Value);
                        else if (!string.IsNullOrEmpty(item.Texture))
                        {
                            mats[i] = TintMaterial(materialName, Color.white);
                            mats[i].SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(item.Texture));
                            EditorUtility.SetDirty(mats[i]);
                        }
                        else mats[i] = ToonFrom(mats[i], materialName, null);
                    }
                    renderer.sharedMaterials = mats;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else Debug.LogWarning($"Missing held item {item.Model}");

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(weapon, false);
            muzzle.localPosition = item.Muzzle;
        }

        readonly struct HeldItem
        {
            public readonly string Model;
            public readonly bool Forward;
            public readonly Vector3 Offset;
            public readonly Vector3 Muzzle;
            public readonly Vector3 Euler;
            public readonly Color? Tint;
            public readonly string Texture;

            public HeldItem(string model, bool forward, Vector3 offset, Vector3 muzzle, Vector3 euler = default, Color? tint = null, string texture = null)
            {
                Texture = texture;
                Model = model;
                Forward = forward;
                Offset = offset;
                Muzzle = muzzle;
                Euler = euler;
                Tint = tint;
            }
        }

        [MenuItem("Christmas/Heroes/Rebuild Held Items")]
        public static void RebuildHeldItems()
        {
            foreach (HeroId hero in System.Enum.GetValues(typeof(HeroId)))
            {
                string path = $"{ModelFolder}/Model_{hero}.prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                var definition = AssetDatabase.LoadAssetAtPath<HeroDefinition>($"Assets/_Game/Data/Heroes/Hero_{hero}.asset");
                var root = PrefabUtility.LoadPrefabContents(path);
                var hold = root.GetComponentInChildren<WeaponHold>(true);
                if (hold != null)
                {
                    var hand = hold.transform.parent;
                    Object.DestroyImmediate(hold.gameObject);
                    BuildWeapon(hero, hand, definition != null ? definition.color : Color.white);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Held items rebuilt");
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material TintMaterial(string name, Color color) => PrototypeSceneBuilder.ToonMaterial(name, color);

        static Texture FindTexture(string folder, string materialName)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folder });
            if (guids.Length == 0) return null;
            string key = Normalize(materialName);
            Texture best = null;
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string file = Normalize(System.IO.Path.GetFileNameWithoutExtension(path));
                if (file.Contains("normal") || file.Contains("rough") || file.Contains("occlusion") || file.Contains("metal")) continue;
                if (best == null && guids.Length == 1) best = AssetDatabase.LoadAssetAtPath<Texture>(path);
                if (key.Length > 1 && file.Contains(key)) return AssetDatabase.LoadAssetAtPath<Texture>(path);
            }
            if (best == null)
            {
                foreach (var guid in guids)
                {
                    string file = Normalize(System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
                    if (file.Contains("base") || file.Contains("albedo") || file.Contains("diffuse") || file.Contains("color"))
                        return AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath(guid));
                }
            }
            return best;
        }

        static string Normalize(string value) => (value ?? "").ToLowerInvariant().Replace("ü", "u").Replace("ö", "o").Replace("ä", "a").Replace("-", "").Replace("_", "").Replace(" ", "").Replace(".", "").Replace("#", "").Replace("(instance)", "");

        static Material ToonFrom(Material source, string name, string modelFolder)
        {
            Texture texture = null;
            Color color = Color.white;
            if (source != null)
            {
                if (source.HasProperty("_BaseMap")) texture = source.GetTexture("_BaseMap");
                if (texture == null && source.HasProperty("_MainTex")) texture = source.GetTexture("_MainTex");
                if (source.HasProperty("_BaseColor")) color = source.GetColor("_BaseColor");
                else if (source.HasProperty("_Color")) color = source.GetColor("_Color");
            }
            if (texture == null) texture = FindTexture(modelFolder, source != null ? source.name : "");
            if (texture != null) color = Color.white;
            var material = PrototypeSceneBuilder.ToonMaterial(name, color);
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
