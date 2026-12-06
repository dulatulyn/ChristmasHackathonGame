using Christmas.Audio;
using Christmas.Combat;
using Christmas.Core;
using Christmas.Heroes;
using Christmas.UI;
using UnityEngine;

namespace Christmas.GameMode
{
    public class HorseSystem : MonoBehaviour
    {
        public const float SpeedBonus = 1.55f;
        public const float SeatHeight = 0.42f;

        static readonly Color Wood = new(0.86f, 0.62f, 0.36f);
        static readonly Color DarkWood = new(0.55f, 0.34f, 0.18f);
        static readonly Color Red = new(0.78f, 0.12f, 0.14f);
        static readonly Color Gold = new(1f, 0.8f, 0.3f);
        static readonly Color Mane = new(0.97f, 0.96f, 0.93f);

        static HorseSystem instance;

        Transform model;
        Transform rocker;
        AudioSource rideLoop;
        bool wasActive;
        ulong lastRider = ulong.MaxValue;
        float rockAngle;
        float rockPhase;
        Vector3 lastPosition;

        public static bool IsRiding(HeroAvatar avatar)
        {
            var match = MatchManager.Instance;
            return avatar != null && match != null && match.IsSpawned && match.HorseActive.Value && match.HorseRider.Value == avatar.NetworkObjectId;
        }

        public static float RockAngle(HeroAvatar avatar) => instance != null ? instance.rockAngle : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Application.isBatchMode || instance != null) return;
            var go = new GameObject("HorseSystem");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HorseSystem>();
        }

        void Awake()
        {
            model = new GameObject("RockingHorse").transform;
            model.SetParent(transform, false);
            rocker = new GameObject("Rocker").transform;
            rocker.SetParent(model, false);
            Build(rocker);
            model.localScale = Vector3.one * 1.2f;
            model.gameObject.SetActive(false);
        }

        void Build(Transform root)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 9; i++)
                {
                    float angle = Mathf.Lerp(-38f, 38f, i / 8f) * Mathf.Deg2Rad;
                    var position = new Vector3(side * 0.27f, 1.45f - 1.4f * Mathf.Cos(angle), 1.4f * Mathf.Sin(angle));
                    Part(root, PrimitiveType.Cube, position, Quaternion.Euler(-angle * Mathf.Rad2Deg, 0f, 0f), new Vector3(0.1f, 0.07f, 0.28f), Red);
                }
                for (int end = -1; end <= 1; end += 2)
                    Part(root, PrimitiveType.Cylinder, new Vector3(side * 0.21f, 0.38f, end * 0.36f), Quaternion.Euler(end * 8f, 0f, side * -8f), new Vector3(0.09f, 0.27f, 0.09f), DarkWood);
            }
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.16f, 0.36f), Quaternion.identity, new Vector3(0.6f, 0.05f, 0.08f), DarkWood);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.16f, -0.36f), Quaternion.identity, new Vector3(0.6f, 0.05f, 0.08f), DarkWood);
            Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.8f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.44f, 0.46f, 0.44f), Wood);
            Part(root, PrimitiveType.Capsule, new Vector3(0f, 1.05f, 0.4f), Quaternion.Euler(35f, 0f, 0f), new Vector3(0.22f, 0.26f, 0.22f), Wood);
            Part(root, PrimitiveType.Capsule, new Vector3(0f, 1.27f, 0.57f), Quaternion.Euler(105f, 0f, 0f), new Vector3(0.21f, 0.2f, 0.24f), Wood);
            Part(root, PrimitiveType.Sphere, new Vector3(0f, 1.2f, 0.78f), Quaternion.identity, new Vector3(0.16f, 0.13f, 0.14f), DarkWood);
            for (int side = -1; side <= 1; side += 2)
            {
                Part(root, PrimitiveType.Cube, new Vector3(side * 0.07f, 1.43f, 0.5f), Quaternion.Euler(-15f, 0f, side * 12f), new Vector3(0.05f, 0.12f, 0.05f), DarkWood);
                Part(root, PrimitiveType.Sphere, new Vector3(side * 0.09f, 1.32f, 0.66f), Quaternion.identity, Vector3.one * 0.045f, Color.black);
                Part(root, PrimitiveType.Cylinder, new Vector3(side * 0.16f, 1.17f, 0.5f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.04f, 0.06f, 0.04f), Gold);
            }
            for (int i = 0; i < 5; i++)
                Part(root, PrimitiveType.Cube, new Vector3(0f, 1.38f - i * 0.09f, 0.48f - i * 0.09f), Quaternion.Euler(35f, 0f, 0f), new Vector3(0.06f, 0.12f, 0.08f), Mane);
            Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.86f, -0.55f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.12f, 0.2f, 0.12f), Mane);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 1.03f, -0.03f), Quaternion.identity, new Vector3(0.38f, 0.07f, 0.4f), Red);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 1.0f, -0.03f), Quaternion.identity, new Vector3(0.42f, 0.03f, 0.44f), Gold);
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var lib = FxLibrary.Instance;
            if (lib != null && lib.solid != null) renderer.sharedMaterial = lib.solid;
            CombatFx.Tint(renderer, color);
        }

        void Update()
        {
            var match = MatchManager.Instance;
            bool active = match != null && match.IsSpawned && match.HorseActive.Value;
            if (active != wasActive)
            {
                wasActive = active;
                model.gameObject.SetActive(active);
                if (active)
                {
                    lastPosition = match.HorsePosition.Value;
                    model.position = lastPosition;
                    GameAudio.Play(Sfx.HorseSpawn, lastPosition, 0.8f, 60f);
                    if (HeroAvatar.Local != null) Subtitles.Show("", UiText.Get("horse_spawned"), 3f, UiKit.Gold);
                }
                else
                {
                    GameAudio.Play(Sfx.HorseSpawn, model.position, 0.6f, 40f);
                    StopLoop();
                }
            }
            if (!active)
            {
                lastRider = ulong.MaxValue;
                return;
            }

            var rider = match.HorseRider.Value != ulong.MaxValue ? Health.FindAvatar(match.HorseRider.Value) : null;
            if (match.HorseRider.Value != lastRider)
            {
                lastRider = match.HorseRider.Value;
                StopLoop();
                if (rider != null)
                {
                    GameAudio.Play(Sfx.HorseNeigh, rider.transform.position, 0.8f, 40f);
                    rideLoop = GameAudio.AttachLoop(model, "horse_ride_loop", 0.55f, 30f);
                }
            }

            Vector3 position = rider != null ? rider.transform.position : match.HorsePosition.Value;
            float yaw = rider != null ? rider.transform.eulerAngles.y : match.HorseYaw.Value;
            float speed = (position - lastPosition).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
            lastPosition = position;
            model.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            float intensity = rider != null ? Mathf.Clamp01(speed / 4f) * 0.85f + 0.15f : 0.12f;
            rockPhase += Time.deltaTime * (rider != null ? 9f : 2.2f);
            rockAngle = Mathf.Sin(rockPhase) * 16f * intensity;
            rocker.localRotation = Quaternion.Euler(rockAngle, 0f, 0f);
            if (rideLoop != null) rideLoop.volume = (0.2f + intensity * 0.5f) * GameAudio.SfxLevel;

            HandleInput(match);
        }

        void HandleInput(MatchManager match)
        {
            var local = HeroAvatar.Local;
            if (local == null) return;
            if (!GameInput.InteractPressed) return;
            if (IsRiding(local)) match.RequestDismountRpc(local.NetworkObjectId);
            else if (match.CanMount(local)) match.RequestRideRpc(local.NetworkObjectId);
        }

        public static string Prompt()
        {
            var match = MatchManager.Instance;
            var local = HeroAvatar.Local;
            if (match == null || !match.IsSpawned || local == null) return null;
            if (IsRiding(local)) return UiText.Get("horse_dismount");
            return match.CanMount(local) ? UiText.Get("horse_prompt") : null;
        }

        void StopLoop()
        {
            if (rideLoop != null) Destroy(rideLoop.gameObject);
            rideLoop = null;
        }
    }
}
