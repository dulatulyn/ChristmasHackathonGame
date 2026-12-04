using Christmas.Core;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Christmas.Heroes
{
    [RequireComponent(typeof(CharacterController))]
    public class HeroMotor : NetworkBehaviour
    {
        [SerializeField] float gravity = -25f;
        [SerializeField] float acceleration = 60f;
        [SerializeField] float airControl = 0.35f;
        [SerializeField] float externalDamping = 5f;

        CharacterController controller;
        HeroAvatar avatar;
        NetworkTransform networkTransform;
        Vector3 planarVelocity;
        Vector3 pullTarget;
        float pullSpeed;
        float pullEndTime;
        Vector3 externalVelocity;
        float verticalVelocity;

        public float SpeedMultiplier { get; set; } = 1f;
        public bool CanMove { get; set; } = true;
        public Vector2 BotMoveInput { get; set; }
        public float BotYaw { get; set; }
        public bool BotJump { get; set; }
        public bool IsGrounded => controller.isGrounded;
        public Vector3 Velocity => planarVelocity + externalVelocity + Vector3.up * verticalVelocity;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            avatar = GetComponent<HeroAvatar>();
            networkTransform = GetComponent<NetworkTransform>();
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            Simulate(Time.deltaTime);
        }

        bool Mobile => CanMove && avatar.Health.IsAlive && !avatar.Status.Stunned.Value && !GameMode.MatchManager.MovementLocked;

        public float EffectiveSpeedMultiplier
        {
            get
            {
                float carry = avatar.Definition != null && GameMode.Gift.CountCarriedBy(avatar) > 0 ? avatar.Definition.carrySpeedMultiplier : 1f;
                return SpeedMultiplier * avatar.Status.MoveMultiplier.Value * avatar.Abilities.SpeedMultiplier * carry;
            }
        }

        public void StartPull(Vector3 target, float speed, float maxTime)
        {
            pullTarget = target;
            pullSpeed = speed;
            pullEndTime = Time.time + maxTime;
            verticalVelocity = 0f;
        }

        void Simulate(float dt)
        {
            if (!controller.enabled) return;
            ReadIntent(out float yaw, out Vector2 move, out bool jump);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (Time.time < pullEndTime && SimulatePull(dt)) return;

            var definition = avatar.Definition;
            float speed = (definition != null ? definition.moveSpeed : 5f) * EffectiveSpeedMultiplier;
            Vector3 wish = transform.rotation * new Vector3(move.x, 0f, move.y);
            wish = Vector3.ClampMagnitude(wish, 1f) * speed;

            float accel = controller.isGrounded ? acceleration : acceleration * airControl;
            planarVelocity = Vector3.MoveTowards(planarVelocity, wish, accel * dt);

            if (controller.isGrounded)
            {
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                if (jump) verticalVelocity = Mathf.Sqrt(2f * -gravity * (definition != null ? definition.jumpHeight : 1.2f));
            }

            verticalVelocity += gravity * dt;
            externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, 1f - Mathf.Exp(-externalDamping * dt));
            controller.Move(Velocity * dt);
        }

        void ReadIntent(out float yaw, out Vector2 move, out bool jump)
        {
            if (avatar.IsBot.Value)
            {
                yaw = BotYaw;
                move = Mobile ? BotMoveInput : Vector2.zero;
                jump = Mobile && BotJump;
                BotJump = false;
                return;
            }

            var cam = ThirdPersonCamera.Instance;
            yaw = cam != null ? cam.Yaw : transform.eulerAngles.y;
            move = Mobile ? GameInput.Move : Vector2.zero;
            jump = Mobile && GameInput.JumpPressed;
        }

        bool SimulatePull(float dt)
        {
            Vector3 toTarget = pullTarget - (transform.position + Vector3.up);
            if (toTarget.magnitude < 1.2f || !Mobile)
            {
                pullEndTime = 0f;
                planarVelocity = new Vector3(toTarget.x, 0f, toTarget.z).normalized * 3f;
                verticalVelocity = 4f;
                return false;
            }
            Vector3 velocity = toTarget.normalized * pullSpeed;
            var flags = controller.Move(velocity * dt);
            if ((flags & CollisionFlags.Sides) != 0 && toTarget.magnitude < 3f) pullEndTime = 0f;
            return true;
        }

        public void AddImpulse(Vector3 impulse)
        {
            verticalVelocity = Mathf.Max(verticalVelocity, 0f) + impulse.y;
            externalVelocity += new Vector3(impulse.x, 0f, impulse.z);
        }

        [Rpc(SendTo.Owner)]
        public void AddImpulseRpc(Vector3 impulse) => AddImpulse(impulse);

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            pullEndTime = 0f;
            planarVelocity = Vector3.zero;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0f;

            if (networkTransform != null && networkTransform.CanCommitToTransform)
                networkTransform.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);

            controller.enabled = wasEnabled && avatar.Health.IsAlive;
            if (avatar.IsLocalHuman && ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.SnapBehind(transform);
        }
    }
}
