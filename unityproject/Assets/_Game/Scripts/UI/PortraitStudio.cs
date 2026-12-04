using System.Collections.Generic;
using Christmas.Heroes;
using UnityEngine;

namespace Christmas.UI
{
    public static class PortraitStudio
    {
        const int Resolution = 192;
        static readonly Dictionary<HeroId, Texture> Cache = new();

        public static Texture Get(HeroDefinition definition)
        {
            if (definition == null || definition.modelPrefab == null) return null;
            if (Cache.TryGetValue(definition.id, out var cached) && cached != null) return cached;

            var texture = new RenderTexture(Resolution, Resolution, 16, RenderTextureFormat.ARGB32) { name = $"Portrait_{definition.id}" };
            var stage = new GameObject("PortraitStage");
            stage.transform.position = new Vector3(0f, 600f, 0f);
            var model = Object.Instantiate(definition.modelPrefab, stage.transform);
            model.transform.localScale = Vector3.one * definition.modelScale;

            var animator = model.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Update(0.25f);
            }

            Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 focus = head != null ? head.position + Vector3.up * 0.05f : stage.transform.position + Vector3.up * 1.5f;

            var cameraGo = new GameObject("PortraitCamera");
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            camera.fieldOfView = 24f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 20f;
            camera.transform.position = focus + stage.transform.forward * 1.7f + Vector3.up * 0.1f + stage.transform.right * 0.25f;
            camera.transform.LookAt(focus);
            camera.targetTexture = texture;
            camera.Render();
            camera.targetTexture = null;

            Object.DestroyImmediate(cameraGo);
            Object.DestroyImmediate(stage);
            Cache[definition.id] = texture;
            return texture;
        }
    }
}
