using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Christmas.Core
{
    public class AdaptiveQuality : MonoBehaviour
    {
        [SerializeField] float lowFps = 42f;
        [SerializeField] float highFps = 57f;
        [SerializeField] float minScale = 0.6f;
        [SerializeField] float window = 1.5f;

        float elapsed;
        int frames;
        float fps;
        bool show;
        GUIStyle style;

        public static bool CaptureMode { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode) return;
            CaptureMode = (Application.absoluteURL ?? "").Contains("capture=1") || CommandLine.Has("-capture");
            if (CaptureMode) Time.captureFramerate = 30;
            var go = new GameObject("AdaptiveQuality");
            DontDestroyOnLoad(go);
            go.AddComponent<AdaptiveQuality>();
        }

        void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            frames++;
            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame) show = !show;
            if (elapsed < window) return;

            fps = frames / elapsed;
            elapsed = 0f;
            frames = 0;
            if (Application.isEditor || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return;
            if (CaptureMode)
            {
                asset.renderScale = 1f;
                return;
            }

            float scale = asset.renderScale;
            if (fps < lowFps) scale -= 0.1f;
            else if (fps > highFps) scale += 0.05f;
            asset.renderScale = Mathf.Clamp(scale, minScale, 1f);
        }

        void OnGUI()
        {
            if (!show) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            float scale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset ? asset.renderScale : 1f;
            GUI.color = Color.black;
            GUI.Label(new Rect(14, 14, 360, 30), $"FPS {fps:F0}   scale {scale:F2}", style);
            GUI.color = Color.yellow;
            GUI.Label(new Rect(12, 12, 360, 30), $"FPS {fps:F0}   scale {scale:F2}", style);
        }
    }
}
