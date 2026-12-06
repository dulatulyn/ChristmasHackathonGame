using System.IO;
using Christmas.Heroes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Christmas.EditorTools
{
    public static class HeldItemPreview
    {
        const string ModelFolder = "Assets/_Game/Prefabs/Heroes/Models";

        [MenuItem("Christmas/Heroes/Render Held Item Preview")]
        public static void Render()
        {
            string output = Path.Combine(Application.dataPath, "..", "Temp", "held_items.png");
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-previewOut") output = args[i + 1];

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);

            var heroes = (HeroId[])System.Enum.GetValues(typeof(HeroId));
            const int Cell = 520;
            var image = new Texture2D(Cell * 3, Cell * 2, TextureFormat.RGB24, false);
            var target = new RenderTexture(Cell, Cell, 24);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.2f, 0.28f);
            camera.fieldOfView = 34f;
            camera.targetTexture = target;
            for (int i = 0; i < heroes.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/Model_{heroes[i]}.prefab");
                if (prefab == null) continue;
                var instance = (GameObject)Object.Instantiate(prefab);
                var animator = instance.GetComponentInChildren<Animator>();
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    AnimationClip idle = null;
                    foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    {
                        if (clip == null) continue;
                        if (clip.name.Contains("Idle") && (idle == null || clip.name.Length < idle.name.Length)) idle = clip;
                    }
                    if (idle != null) idle.SampleAnimation(animator.gameObject, 0.3f);
                }
                foreach (var drop in instance.GetComponentsInChildren<MonoBehaviour>())
                    if (drop != null && drop.GetType().Name == "ArmDrop") drop.SendMessage("LateUpdate", SendMessageOptions.DontRequireReceiver);
                foreach (var hold in instance.GetComponentsInChildren<WeaponHold>())
                    hold.transform.rotation = instance.transform.rotation * Quaternion.Euler(hold.eulerOffset);
                camera.transform.position = new Vector3(2.6f, 1.5f, 3.4f);
                camera.transform.LookAt(new Vector3(0.15f, 1.05f, 0f));
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Cell, Cell), (i % 3) * Cell, (1 - i / 3) * Cell);
                RenderTexture.active = null;
                Object.DestroyImmediate(instance);
            }
            image.Apply();
            File.WriteAllBytes(output, image.EncodeToPNG());
            Debug.Log($"Held item preview -> {output}");
        }

        public static void RebuildAndRender()
        {
            HeroModelBuilder.RebuildHeldItems();
            Render();
        }

        public static void RenderField()
        {
            string output = Path.Combine(Application.dataPath, "..", "Temp", "field.png");
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-previewOut") output = args[i + 1];
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.5f, 0.6f);
            var town = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Map/ChristmasTown.prefab");
            Object.Instantiate(town);
            Vector3 center = SnowFieldBuilder.FieldOffset;
            var image = new Texture2D(1600, 800, TextureFormat.RGB24, false);
            var target = new RenderTexture(800, 800, 24);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.1f, 0.12f, 0.2f);
            camera.farClipPlane = 400f;
            camera.targetTexture = target;
            camera.fieldOfView = 60f;
            camera.transform.position = center + new Vector3(0f, 95f, -0.1f);
            camera.transform.LookAt(center);
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 800, 800), 0, 0);
            camera.transform.position = center + new Vector3(-30f, 14f, -38f);
            camera.transform.LookAt(center + new Vector3(4f, 0f, 6f));
            camera.Render();
            image.ReadPixels(new Rect(0, 0, 800, 800), 800, 0);
            RenderTexture.active = null;
            image.Apply();
            File.WriteAllBytes(output, image.EncodeToPNG());
            Debug.Log($"Field preview -> {output}");
        }
    }
}