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
    }
}
