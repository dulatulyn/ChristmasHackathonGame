using UnityEngine;

namespace Christmas.Core
{
    [RequireComponent(typeof(Camera))]
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Vector3 shoulderOffset = new(0.7f, 1.7f, 0f);
        [SerializeField] float distance = 4.2f;
        [SerializeField] float sensitivity = 0.12f;
        [SerializeField] float minPitch = -55f;
        [SerializeField] float maxPitch = 70f;
        [SerializeField] float collisionRadius = 0.25f;
        [SerializeField] LayerMask collisionMask = ~0;

        public static ThirdPersonCamera Instance { get; private set; }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = 10f;
        public Transform Target { get; set; }
        public float FovOverride { get; set; }
        public Camera Camera { get; private set; }
        public Ray AimRay => new(transform.position, transform.forward);

        float defaultFov;
        float heightDrop;

        void Awake()
        {
            Instance = this;
            Camera = GetComponent<Camera>();
            defaultFov = Camera.fieldOfView;
        }

        void Update()
        {
            bool wantsLock = Target != null && !GameInput.GameplayBlocked;
            if (!wantsLock && Cursor.lockState == CursorLockMode.Locked) UnlockCursor();
            if (wantsLock && Cursor.lockState != CursorLockMode.Locked && GameInput.PointerPressed) LockCursor();
        }

        void LateUpdate()
        {
            var local = Heroes.HeroAvatar.Local;
            var moveState = local != null && Target == local.transform ? local.Motor.State.Value : Heroes.MoveState.Grounded;
            float kick = moveState == Heroes.MoveState.Dash ? 9f : moveState == Heroes.MoveState.Slide ? 6f : 0f;
            float fov = FovOverride > 0f ? FovOverride : defaultFov + kick;
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, fov, 1f - Mathf.Exp(-10f * Time.deltaTime));
            float targetDrop = moveState is Heroes.MoveState.Slide or Heroes.MoveState.Crouch ? 0.65f : 0f;
            heightDrop = Mathf.Lerp(heightDrop, targetDrop, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (Target == null) return;

            float look = FovOverride > 0f ? FovOverride / defaultFov : 1f;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = GameInput.Look * sensitivity * look;
                Yaw = Mathf.Repeat(Yaw + delta.x, 360f);
                Pitch = Mathf.Clamp(Pitch - delta.y, minPitch, maxPitch);
            }

            Quaternion rotation = Quaternion.Euler(Pitch, Yaw, 0f);
            Vector3 pivot = Target.position + Quaternion.Euler(0f, Yaw, 0f) * (shoulderOffset - Vector3.up * heightDrop);
            Vector3 back = rotation * Vector3.back;
            float actualDistance = distance;
            if (Physics.SphereCast(pivot, collisionRadius, back, out var hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                actualDistance = Mathf.Max(0.3f, hit.distance);
            }
            transform.SetPositionAndRotation(pivot + back * actualDistance, rotation);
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
