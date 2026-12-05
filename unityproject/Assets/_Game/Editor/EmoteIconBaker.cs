using System.IO;
using Christmas.Emotes;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class EmoteIconBaker
    {
        const string ModelPath = "Assets/_Game/Prefabs/Heroes/Models/Model_MouseKing.prefab";
        const string IconFolder = "Assets/_Game/Resources/Icons";
        const int Size = 256;
        const int Layer = 31;

        [MenuItem("Christmas/Emotes/Bake Emote Icons")]
        public static void Bake()
        {
            var library = AssetDatabase.LoadAssetAtPath<EmoteLibrary>("Assets/_Game/Resources/EmoteLibrary.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (library == null || prefab == null)
            {
                Debug.LogWarning("Emote icon bake: library or model missing");
                return;
            }

            var model = Object.Instantiate(prefab);
            model.transform.position = new Vector3(0f, -400f, 0f);
            model.transform.rotation = Quaternion.identity;
            var white = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            white.SetColor("_BaseColor", Color.white);
            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var proxies = new System.Collections.Generic.List<(SkinnedMeshRenderer source, Mesh mesh, Transform proxy)>();
            foreach (var renderer in skinned)
            {
                var proxy = new GameObject("Proxy");
                proxy.layer = Layer;
                var mesh = new Mesh();
                proxy.AddComponent<MeshFilter>().sharedMesh = mesh;
                var proxyRenderer = proxy.AddComponent<MeshRenderer>();
                var materials = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (int i = 0; i < materials.Length; i++) materials[i] = white;
                proxyRenderer.sharedMaterials = materials;
                proxies.Add((renderer, mesh, proxy.transform));
            }
            var animator = model.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;

            var cameraGo = new GameObject("IconCamera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1.3f;
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 20f;
            camera.transform.position = model.transform.position + new Vector3(0f, 0.95f, 6f);
            camera.transform.LookAt(model.transform.position + new Vector3(0f, 0.95f, 0f));
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;

            GameDataGenerator.EnsureFolder(IconFolder);
            int baked = 0;
            foreach (var entry in library.emotes)
            {
                if (entry.clip == null) continue;
                Texture2D best = null;
                int bestWidth = -1;
                foreach (float fraction in new[] { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f })
                {
                    entry.clip.SampleAnimation(animator.gameObject, entry.clip.length * fraction);
                    foreach (var (source, mesh, proxy) in proxies)
                    {
                        source.BakeMesh(mesh, true);
                        proxy.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                    }
                    var texture = Capture(camera, target, out int width);
                    if (width > bestWidth)
                    {
                        if (best != null) Object.DestroyImmediate(best);
                        best = texture;
                        bestWidth = width;
                    }
                    else Object.DestroyImmediate(texture);
                }
                File.WriteAllBytes($"{IconFolder}/emote_{entry.key}.png", best.EncodeToPNG());
                Object.DestroyImmediate(best);
                baked++;
            }

            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraGo);
            foreach (var (_, mesh, proxy) in proxies)
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(proxy.gameObject);
            }
            Object.DestroyImmediate(model);
            Object.DestroyImmediate(white);
            AssetDatabase.Refresh();
            foreach (var entry in library.emotes)
            {
                if (AssetImporter.GetAtPath($"{IconFolder}/emote_{entry.key}.png") is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = Size;
                    importer.SaveAndReimport();
                }
            }
            Debug.Log($"Emote icons baked: {baked}");
        }

        static Texture2D Capture(Camera camera, RenderTexture target, out int width)
        {
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var read = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = previous;
            var pixels = read.GetPixels32();
            int minX = Size, maxX = -1;
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int i = y * Size + x;
                    bool solid = pixels[i].r + pixels[i].g + pixels[i].b > 380;
                    pixels[i] = solid ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                    if (!solid) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                }
            }
            int minY = Size, maxY = -1;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (pixels[y * Size + x].a > 0)
                    {
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
            width = maxX - minX;
            if (maxX < 0)
            {
                read.SetPixels32(pixels);
                read.Apply();
                return read;
            }
            int shiftX = Size / 2 - (minX + maxX) / 2;
            int shiftY = Size / 2 - (minY + maxY) / 2;
            var centered = new Color32[pixels.Length];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    int sx = x - shiftX;
                    int sy = y - shiftY;
                    centered[y * Size + x] = sx >= 0 && sx < Size && sy >= 0 && sy < Size ? pixels[sy * Size + sx] : new Color32(255, 255, 255, 0);
                }
            }
            read.SetPixels32(centered);
            read.Apply();
            return read;
        }

        [MenuItem("Christmas/Emotes/Restore Movement Clips")]
        public static void ApplyMovement()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/_Game/Art/Animation/HeroAnimator.controller");
            if (controller == null)
            {
                Debug.LogWarning("HeroAnimator controller missing");
                return;
            }
            var map = new System.Collections.Generic.Dictionary<string, (string clip, float speed)>
            {
                ["SlideStart"] = ("Slide_Start", 1.6f),
                ["Slide"] = ("Slide_Loop", 1f),
                ["JumpStart"] = ("Jump_Start", 2.2f),
                ["Air"] = ("Jump_Loop", 1f),
                ["Land"] = ("Jump_Land", 2.2f),
            };
            var clips = new System.Collections.Generic.Dictionary<string, AnimationClip>();
            foreach (var source in new[] { "Assets/ThirdParty/Quaternius/UAL1_Standard.fbx", "Assets/ThirdParty/Quaternius/UAL2_Standard.fbx" })
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(source))
                    if (asset is AnimationClip c && !c.name.StartsWith("__")) clips.TryAdd(c.name, c);
            int applied = 0;
            foreach (var child in controller.layers[0].stateMachine.states)
            {
                if (!map.TryGetValue(child.state.name, out var entry)) continue;
                if (!clips.TryGetValue(entry.clip, out var clip)) continue;
                child.state.motion = clip;
                child.state.speed = entry.speed;
                applied++;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"Movement clips restored: {applied}");
        }
    }
}
