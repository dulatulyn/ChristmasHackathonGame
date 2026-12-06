using UnityEngine;

namespace Christmas.Core
{
    [RequireComponent(typeof(Camera))]
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Vector3 shoulderOffset = new(0.7f, 1.7f, 0f);
        [SerializeField] float distance = 4.2f;
        [SerializeField] float minPitch = -55f;
        [SerializeField] float maxPitch = 70f;
        [SerializeField] float collisionRadius = 0.25f;
        [SerializeField] LayerMask collisionMask = ~0;
        [SerializeField] float detailCullDistance = 48f;
        [SerializeField] float ballExtraDistance = 3.4f;

        public static ThirdPersonCamera Instance { get; private set; }

        const string SensitivityKey = "settings.sensitivity";
        public const float DefaultSensitivity = 0.12f;
        static float cachedSensitivity = -1f;

        public static float Sensitivity
        {
            get
            {
                if (cachedSensitivity < 0f) cachedSensitivity = PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity);
                return cachedSensitivity;
            }
            set
            {
                cachedSensitivity = Mathf.Clamp(value, 0.02f, 0.6f);
                PlayerPrefs.SetFloat(SensitivityKey, cachedSensitivity);
            }
        }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 10f;
        public Transform Target { get; set; }
        public bool Cinematic { get; set; }
        public bool EmoteView { get; set; }
        float emoteBlend;
        public float FovOverride { get; set; }
        public Camera Camera { get; private set; }
        public Ray AimRay => new(transform.position, transform.forward);

        float defaultFov;
        float heightDrop;
        float extraDistance;

        void Awake()
        {
            Instance = this;
            Camera = GetComponent<Camera>();
            defaultFov = Camera.fieldOfView;
            if (!PostProcessingSupported())
            {
                UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(Camera).renderPostProcessing = false;
                Debug.LogWarning("Post-processing shader unavailable, rendering without post effects");
            }
            int detail = LayerMask.NameToLayer("Detail");
            if (detail >= 0)
            {
                var distances = new float[32];
                distances[detail] = detailCullDistance;
                Camera.layerCullDistances = distances;
            }
        }

        void Update()
        {
            bool wantsLock = Target != null && !GameInput.GameplayBlocked && !Cinematic;
            if (!wantsLock && Cursor.lockState == CursorLockMode.Locked) UnlockCursor();
            if (wantsLock && !TouchInput.Active && Cursor.lockState != CursorLockMode.Locked && GameInput.PointerPressed) LockCursor();
        }

        void LateUpdate()
        {
            if (Cinematic) return;
            var local = Heroes.HeroAvatar.Local;
            var moveState = local != null && Target == local.transform ? local.Motor.State.Value : Heroes.MoveState.Grounded;
            bool rolling = local != null && Target == local.transform && local.Abilities != null && local.Abilities.State.Value == Heroes.HeroState.GiantBall;
            float kick = moveState == Heroes.MoveState.Dash ? 9f : moveState == Heroes.MoveState.Slide ? 6f : 0f;
            if (rolling) kick += 5f;
            bool riding = local != null && Target == local.transform && GameMode.HorseSystem.IsRiding(local);
            extraDistance = Mathf.Lerp(extraDistance, rolling ? ballExtraDistance : riding ? 1.6f : 0f, 1f - Mathf.Exp(-4f * Time.deltaTime));
            float fov = FovOverride > 0f ? FovOverride : defaultFov + kick;
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, fov, 1f - Mathf.Exp(-10f * Time.deltaTime));
            float targetDrop = moveState is Heroes.MoveState.Slide or Heroes.MoveState.Crouch ? 0.65f : 0f;
            heightDrop = Mathf.Lerp(heightDrop, targetDrop, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (Target == null) return;

            float look = FovOverride > 0f ? FovOverride / defaultFov : 1f;
            if (Cursor.lockState == CursorLockMode.Locked || TouchInput.Active)
            {
                Vector2 delta = GameInput.Look * Sensitivity * look;
                Yaw = Mathf.Repeat(Yaw + delta.x, 360f);
                Pitch = Mathf.Clamp(Pitch - delta.y, minPitch, maxPitch);
            }
            if (local != null && Target == local.transform && local.AiControlled)
            {
                Yaw = Mathf.LerpAngle(Yaw, local.Motor.BotYaw, 1f - Mathf.Exp(-3f * Time.deltaTime));
                Pitch = Mathf.Lerp(Pitch, 12f, 1f - Mathf.Exp(-2f * Time.deltaTime));
            }

            emoteBlend = Mathf.MoveTowards(emoteBlend, EmoteView ? 1f : 0f, Time.deltaTime * 2.5f);
            float smooth = emoteBlend * emoteBlend * (3f - 2f * emoteBlend);
            float viewYaw = Yaw + 160f * smooth;
            float viewPitch = Mathf.Lerp(Pitch, 8f, smooth);
            Quaternion rotation = Quaternion.Euler(viewPitch, viewYaw, 0f);
            Vector3 shoulder = Vector3.Lerp(shoulderOffset, new Vector3(0f, 1.25f, 0f), smooth);
            Vector3 pivot = Target.position + Quaternion.Euler(0f, viewYaw, 0f) * (shoulder - Vector3.up * heightDrop) + Vector3.up * (extraDistance * 0.4f);
            Vector3 back = rotation * Vector3.back;
            float wanted = distance + extraDistance + smooth * 0.8f;
            float actualDistance = wanted;
            if (Physics.SphereCast(pivot, collisionRadius, back, out var hit, wanted, collisionMask, QueryTriggerInteraction.Ignore))
            {
                actualDistance = Mathf.Max(0.3f, hit.distance);
            }
            transform.SetPositionAndRotation(pivot + back * actualDistance, rotation);
        }

        static bool PostProcessingSupported()
        {
            var shader = Shader.Find("Hidden/Universal Render Pipeline/UberPost");
            return shader != null && shader.isSupported;
        }

        public void SnapBehind(Transform target)
        {
            Target = target;
            Yaw = target.eulerAngles.y;
            Pitch = 10f;
        }

        public static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
