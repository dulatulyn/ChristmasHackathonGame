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

        void Simulate(float dt)
        {
            ReadIntent(out float yaw, out Vector2 move, out bool jump);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var definition = avatar.Definition;
            float speed = (definition != null ? definition.moveSpeed : 5f) * SpeedMultiplier;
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
                move = CanMove ? BotMoveInput : Vector2.zero;
                jump = CanMove && BotJump;
                BotJump = false;
                return;
            }

            var cam = ThirdPersonCamera.Instance;
            yaw = cam != null ? cam.Yaw : transform.eulerAngles.y;
            move = CanMove ? GameInput.Move : Vector2.zero;
            jump = CanMove && GameInput.JumpPressed;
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
            controller.enabled = false;
            planarVelocity = Vector3.zero;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0f;

            if (networkTransform != null && networkTransform.CanCommitToTransform)
                networkTransform.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);

            controller.enabled = true;
            if (avatar.IsLocalHuman && ThirdPersonCamera.Instance != null) ThirdPersonCamera.Instance.SnapBehind(transform);
        }
    }
}
