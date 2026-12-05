using System.Collections.Generic;
using Christmas.Core;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace Christmas.Heroes
{
    public enum MoveState : byte
    {
        Grounded,
        Air,
        Slide,
        Dash,
        Crouch,
    }

    [RequireComponent(typeof(CharacterController))]
    public class HeroMotor : NetworkBehaviour
    {
        [Header("Base")]
        [SerializeField] float gravity = -25f;
        [SerializeField] float acceleration = 60f;
        [SerializeField] float groundFriction = 14f;
        [SerializeField] float airControl = 0.35f;
        [SerializeField] float externalDamping = 5f;

        [Header("Jump")]
        [SerializeField] int airJumps = 1;
        [SerializeField] float airJumpMultiplier = 0.9f;
        [SerializeField] float coyoteTime = 0.12f;

        [Header("Wall Jump")]
        [SerializeField] float wallJumpPush = 8.5f;
        [SerializeField] float wallJumpHeight = 1.05f;
        [SerializeField] float wallProbe = 0.6f;
        [SerializeField] int maxWallJumps = 2;
        [SerializeField] float roofHeight = 3.2f;

        [Header("Ice")]
        [SerializeField] float iceAcceleration = 15f;
        [SerializeField] float iceFriction = 1.4f;
        [SerializeField] float iceSpeedCap = 1.45f;

        [Header("Climb")]
        [SerializeField] float climbReach = 2.5f;
        [SerializeField] float climbDuration = 0.42f;

        [Header("Dash")]
        [SerializeField] float dashSpeed = 21f;
        [SerializeField] float dashDuration = 0.24f;
        [SerializeField] float dashExitMultiplier = 1.55f;
        [SerializeField] float momentumTime = 0.55f;
        [SerializeField] float momentumFriction = 3.5f;
        [SerializeField] float momentumTurnRate = 4f;
        [SerializeField] int staminaCharges = 3;
        [SerializeField] float staminaRecharge = 1.7f;
        [SerializeField] int airDashes = 1;

        [Header("Slide")]
        [SerializeField] float slideBoost = 1.75f;
        [SerializeField] float slideFriction = 6f;
        [SerializeField] float slideMinTime = 0.3f;
        [SerializeField] float slideMaxTime = 1.25f;
        [SerializeField] float slideCooldown = 0.35f;
        [SerializeField] float slideJumpBoost = 1.15f;
        [SerializeField] float slideStartThreshold = 0.4f;

        [Header("Crouch")]
        [SerializeField] float crouchSpeedMultiplier = 0.5f;
        [SerializeField] float standingHeight = 1.8f;
        [SerializeField] float crouchHeight = 1.05f;

        public readonly NetworkVariable<MoveState> State = new(MoveState.Grounded, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        static readonly RaycastHit[] CeilingHits = new RaycastHit[8];
        static readonly Dictionary<Collider, bool> ForbiddenGround = new();

        CharacterController controller;
        HeroAvatar avatar;
        NetworkTransform networkTransform;
        Vector3 planarVelocity;
        Vector3 externalVelocity;
        float verticalVelocity;
        Vector3 pullTarget;
        float pullSpeed;
        float pullEndTime;
        float dashEndTime;
        float dashStartTime;
        float dashExitSpeed;
        Vector3 dashDirection;
        float charges = 3f;
        int airDashesLeft;
        int airJumpsLeft;
        float lastGroundedTime;
        float momentumUntil;
        float slideStartTime;
        float slideEndTime;
        float nextSlideTime;
        bool sliding;
        bool crouching;
        bool wasGrounded;
        Collider lastWall;
        Vector3 lastWallNormal;
        int wallJumpsUsed;
        bool awaitingPlacement;
        float spawnedAt;
        Collider groundCollider;
        Collider lastGround;
        bool climbing;
        float climbStart;
        Vector3 climbFrom;
        Vector3 climbUp;
        Vector3 climbTo;
        float nextClimbCheck;
        Vector3 lastSafePosition;
        bool hasSafePosition;

        public float SpeedMultiplier { get; set; } = 1f;
        public bool CanMove { get; set; } = true;
        public Vector2 BotMoveInput { get; set; }
        public float BotYaw { get; set; }
        public bool BotJump { get; set; }
        public bool BotDash { get; set; }
        public bool BotCrouch { get; set; }
        public bool IsGrounded => controller.isGrounded;
        public bool OnIce => controller.isGrounded && GameMode.IceSurface.Is(lastGround);
        public bool Climbing => climbing;
        public Vector3 Velocity => planarVelocity + externalVelocity + Vector3.up * verticalVelocity;
        public float Stamina => charges;
        public int MaxStamina => staminaCharges;
        public bool DashReady => charges >= 1f && (controller.isGrounded || airDashesLeft > 0);
        public event System.Action Dashed;
        public event System.Action SlideStarted;
        public event System.Action AirJumped;
        public event System.Action<Vector3, Vector3> WallJumped;
        public event System.Action Climbed;

        bool Mobile => CanMove && avatar.Health.IsAlive && !avatar.Status.Stunned.Value && !GameMode.MatchManager.MovementLocked;

        public float EffectiveSpeedMultiplier
        {
            get
            {
                float carry = avatar.Definition != null && GameMode.Gift.CountCarriedBy(avatar) > 0 ? avatar.Definition.carrySpeedMultiplier : 1f;
                float horse = GameMode.HorseSystem.IsRiding(avatar) ? GameMode.HorseSystem.SpeedBonus : 1f;
                return SpeedMultiplier * avatar.Status.MoveMultiplier.Value * avatar.Abilities.SpeedMultiplier * carry * horse;
            }
        }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            avatar = GetComponent<HeroAvatar>();
            networkTransform = GetComponent<NetworkTransform>();
        }

        public override void OnNetworkSpawn()
        {
            State.OnValueChanged += OnStateChanged;
            ApplyHeight(State.Value);
            awaitingPlacement = IsOwner && !IsServer;
            spawnedAt = Time.time;
        }

        public bool AwaitingPlacement => awaitingPlacement;

        public override void OnNetworkDespawn()
        {
            State.OnValueChanged -= OnStateChanged;
        }

        void OnStateChanged(MoveState previous, MoveState current)
        {
            if (!IsOwner) ApplyHeight(current);
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            Simulate(Time.deltaTime);
        }

        void Simulate(float dt)
        {
            if (!controller.enabled) return;
            if (awaitingPlacement)
            {
                if (Time.time - spawnedAt < 3f) return;
                awaitingPlacement = false;
                RecoverFromFall();
                return;
            }
            if (transform.position.y < -15f)
            {
                RecoverFromFall();
                return;
            }
            ReadIntent(out float yaw, out Vector2 move, out bool jump, out bool dash, out bool crouch);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            if (climbing)
            {
                SimulateClimb();
                Publish(MoveState.Air);
                return;
            }

            if (Time.time < pullEndTime && SimulatePull(dt))
            {
                Publish(MoveState.Air);
                return;
            }

            bool grounded = controller.isGrounded;
            if (grounded)
            {
                lastGroundedTime = Time.time;
                if (!wasGrounded)
                {
                    airDashesLeft = airDashes;
                    airJumpsLeft = airJumps;
                    lastWall = null;
                    wallJumpsUsed = 0;
                }
            }
            wasGrounded = grounded;

            var definition = avatar.Definition;
            float baseSpeed = (definition != null ? definition.moveSpeed : 5f) * EffectiveSpeedMultiplier;
            Vector3 wishDir = Vector3.ClampMagnitude(transform.rotation * new Vector3(move.x, 0f, move.y), 1f);

            charges = Mathf.Min(staminaCharges, charges + dt / Mathf.Max(0.1f, staminaRecharge));
            if (dash) TryDash(wishDir, grounded, baseSpeed);
            bool dashing = Time.time < dashEndTime;
            if (dashing)
            {
                float t = Mathf.Clamp01((Time.time - dashStartTime) / dashDuration);
                float eased = t * t * (3f - 2f * t);
                planarVelocity = dashDirection * Mathf.Lerp(dashSpeed, dashExitSpeed, eased);
            }

            UpdateSlideAndCrouch(grounded, crouch, wishDir, baseSpeed, dashing);

            if (dashing)
            {
                verticalVelocity = 0f;
            }
            else if (sliding)
            {
                float progress = Mathf.Clamp01((Time.time - slideStartTime) / slideMaxTime);
                float friction = GameMode.IceSurface.Is(lastGround) ? 0.8f : slideFriction * (0.4f + progress * 1.4f);
                planarVelocity = Vector3.MoveTowards(planarVelocity, Vector3.zero, friction * dt);
                if (wishDir.sqrMagnitude > 0.01f)
                    planarVelocity = Vector3.RotateTowards(planarVelocity, wishDir * planarVelocity.magnitude, 1.2f * dt, 0f);
            }
            else
            {
                float speed = baseSpeed * (crouching ? crouchSpeedMultiplier : 1f);
                Vector3 wish = wishDir * speed;
                bool momentum = Time.time < momentumUntil && planarVelocity.magnitude > speed;
                if (momentum)
                {
                    float current = planarVelocity.magnitude;
                    if (wishDir.sqrMagnitude > 0.01f)
                        planarVelocity = Vector3.RotateTowards(planarVelocity, wishDir * current, momentumTurnRate * dt, 0f);
                    planarVelocity = Vector3.MoveTowards(planarVelocity, planarVelocity.normalized * speed, momentumFriction * dt);
                }
                else if (grounded && GameMode.IceSurface.Is(lastGround))
                {
                    float cap = speed * iceSpeedCap;
                    if (wishDir.sqrMagnitude > 0.01f) planarVelocity += wishDir * (iceAcceleration * dt);
                    else planarVelocity = Vector3.MoveTowards(planarVelocity, Vector3.zero, iceFriction * dt);
                    if (planarVelocity.magnitude > cap) planarVelocity = Vector3.MoveTowards(planarVelocity, planarVelocity.normalized * cap, iceFriction * 3f * dt);
                }
                else if (grounded)
                {
                    bool overspeed = planarVelocity.magnitude > speed + 0.1f;
                    planarVelocity = Vector3.MoveTowards(planarVelocity, wish, (overspeed ? groundFriction : acceleration) * dt);
                }
                else
                {
                    Vector3 target = wish.sqrMagnitude < 0.01f ? planarVelocity
                        : planarVelocity.magnitude > speed ? wish.normalized * planarVelocity.magnitude
                        : wish;
                    planarVelocity = Vector3.MoveTowards(planarVelocity, target, acceleration * airControl * dt);
                }
            }

            if (grounded && !dashing && verticalVelocity < 0f) verticalVelocity = -2f;
            if (!dashing && !sliding && move.y > 0.5f && (jump || (!grounded && verticalVelocity < 3.5f)) && TryStartClimb(grounded))
            {
                Publish(MoveState.Air);
                return;
            }
            if (jump && !dashing)
            {
                bool canGroundJump = grounded || Time.time - lastGroundedTime < coyoteTime;
                if (canGroundJump && verticalVelocity <= 0.5f) Jump(definition, 1f);
                else if (TryWallJump(wishDir, definition)) { }
                else if (airJumpsLeft > 0)
                {
                    airJumpsLeft--;
                    Jump(definition, airJumpMultiplier);
                    AirJumped?.Invoke();
                }
            }

            if (!dashing) verticalVelocity += gravity * dt;
            externalVelocity = Vector3.Lerp(externalVelocity, Vector3.zero, 1f - Mathf.Exp(-externalDamping * dt));
            groundCollider = null;
            controller.Move(Velocity * dt);
            lastGround = controller.isGrounded ? groundCollider : null;
            if (controller.isGrounded && CheckFooting()) return;

            Publish(dashing ? MoveState.Dash
                : sliding ? MoveState.Slide
                : !controller.isGrounded ? MoveState.Air
                : crouching ? MoveState.Crouch
                : MoveState.Grounded);
        }

        bool TryWallJump(Vector3 wishDir, HeroDefinition definition)
        {
            if (wallJumpsUsed >= maxWallJumps || !FindWall(out var hit)) return false;
            Vector3 normal = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
            if (hit.collider == lastWall && Vector3.Dot(normal, lastWallNormal) > 0.7f) return false;
            lastWall = hit.collider;
            lastWallNormal = normal;

            Vector3 along = Vector3.ProjectOnPlane(planarVelocity, normal);
            Vector3 steer = wishDir.sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(wishDir, normal) * 2.5f : Vector3.zero;
            planarVelocity = normal * wallJumpPush + along * 0.7f + steer;
            float height = (definition != null ? definition.jumpHeight : 1.2f) * wallJumpHeight * (1f - 0.25f * wallJumpsUsed);
            verticalVelocity = Mathf.Sqrt(2f * -gravity * height);
            lastGroundedTime = -10f;
            momentumUntil = Time.time + momentumTime;
            if (wallJumpsUsed == 0) airJumpsLeft = airJumps;
            wallJumpsUsed++;
            EndSlide();
            WallJumped?.Invoke(hit.point, normal);
            return true;
        }

        bool FindWall(out RaycastHit best)
        {
            best = default;
            float bestDistance = float.MaxValue;
            Vector3 origin = transform.position + controller.center;
            float radius = controller.radius * 0.85f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                if (!Physics.SphereCast(origin, radius, direction, out var hit, wallProbe, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(hit.normal.y) > 0.35f) continue;
                if (hit.collider == controller || hit.collider.GetComponentInParent<HeroAvatar>() != null) continue;
                if (hit.distance < bestDistance)
                {
                    bestDistance = hit.distance;
                    best = hit;
                }
            }
            return bestDistance < float.MaxValue;
        }

        void TryDash(Vector3 wishDir, bool grounded, float baseSpeed)
        {
            if (charges < 1f || Time.time < dashEndTime) return;
            if (!grounded)
            {
                if (airDashesLeft <= 0) return;
                airDashesLeft--;
            }
            charges -= 1f;
            momentumUntil = Time.time + dashDuration + momentumTime;
            dashDirection = wishDir.sqrMagnitude > 0.01f ? wishDir.normalized : transform.forward;
            float carried = Mathf.Max(0f, Vector3.Dot(planarVelocity, dashDirection));
            dashExitSpeed = Mathf.Max(baseSpeed * dashExitMultiplier, carried);
            dashStartTime = Time.time;
            dashEndTime = Time.time + dashDuration;
            verticalVelocity = Mathf.Max(0f, verticalVelocity);
            EndSlide();
            Dashed?.Invoke();
        }

        void UpdateSlideAndCrouch(bool grounded, bool crouch, Vector3 wishDir, float baseSpeed, bool dashing)
        {
            float horizontalSpeed = planarVelocity.magnitude;

            if (sliding)
            {
                float elapsed = Time.time - slideStartTime;
                bool expired = Time.time > slideEndTime;
                bool released = !crouch && elapsed > slideMinTime;
                bool slow = horizontalSpeed < baseSpeed * 0.55f && elapsed > slideMinTime;
                if (expired || released || slow || !grounded) EndSlide();
            }
            else if (crouch && grounded && !dashing && Time.time >= nextSlideTime && horizontalSpeed > baseSpeed * slideStartThreshold)
            {
                sliding = true;
                slideStartTime = Time.time;
                slideEndTime = Time.time + slideMaxTime;
                Vector3 dir = horizontalSpeed > 0.1f ? planarVelocity.normalized : wishDir.sqrMagnitude > 0.01f ? wishDir : transform.forward;
                planarVelocity = dir * Mathf.Max(horizontalSpeed * 1.1f, baseSpeed * slideBoost);
                SlideStarted?.Invoke();
            }

            crouching = !sliding && crouch && grounded;
            bool drift = avatar.Abilities.State.Value == HeroState.Snowdrift;
            ApplyHeight(sliding || crouching || drift ? MoveState.Crouch : MoveState.Grounded);
        }

        void EndSlide()
        {
            if (!sliding) return;
            sliding = false;
            nextSlideTime = Time.time + slideCooldown;
        }

        void Jump(HeroDefinition definition, float multiplier)
        {
            float height = (definition != null ? definition.jumpHeight : 1.2f) * multiplier;
            verticalVelocity = Mathf.Sqrt(2f * -gravity * height);
            lastGroundedTime = -10f;
            if (Time.time < momentumUntil) momentumUntil = Time.time + momentumTime;
            if (sliding)
            {
                planarVelocity *= slideJumpBoost;
                EndSlide();
            }
            crouching = false;
        }

        void ApplyHeight(MoveState state)
        {
            bool low = state is MoveState.Slide or MoveState.Crouch;
            float height = low ? crouchHeight : standingHeight;
            if (Mathf.Approximately(controller.height, height)) return;
            if (!low && IsOwner && CeilingBlocked()) return;

            controller.height = height;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
            var model = avatar.ModelRoot;
            if (model != null && !avatar.HasCustomModel && avatar.Abilities.State.Value != HeroState.Snowdrift)
                model.localScale = new Vector3(1f, low ? crouchHeight / standingHeight : 1f, 1f);
        }

        bool CeilingBlocked()
        {
            Vector3 origin = transform.position + Vector3.up * crouchHeight * 0.5f;
            int count = Physics.SphereCastNonAlloc(origin, controller.radius * 0.9f, Vector3.up, CeilingHits, standingHeight - crouchHeight * 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!CeilingHits[i].collider.transform.IsChildOf(transform)) return true;
            }
            return false;
        }

        void Publish(MoveState state)
        {
            if (State.Value != state) State.Value = state;
        }

        void ReadIntent(out float yaw, out Vector2 move, out bool jump, out bool dash, out bool crouch)
        {
            if (avatar.AiControlled)
            {
                yaw = BotYaw;
                move = Mobile ? BotMoveInput : Vector2.zero;
                jump = Mobile && BotJump;
                dash = Mobile && BotDash;
                crouch = Mobile && BotCrouch;
                BotJump = false;
                BotDash = false;
                return;
            }

            var cam = ThirdPersonCamera.Instance;
            yaw = cam != null ? cam.Yaw : transform.eulerAngles.y;
            move = Mobile ? GameInput.Move : Vector2.zero;
            jump = Mobile && GameInput.JumpPressed;
            dash = Mobile && GameInput.DashPressed;
            crouch = Mobile && GameInput.CrouchHeld;
        }

        bool SimulatePull(float dt)
        {
            Vector3 toTarget = pullTarget - (transform.position + Vector3.up);
            if (toTarget.magnitude < 1.2f || !Mobile)
            {
                pullEndTime = 0f;
                planarVelocity = new Vector3(toTarget.x, 0f, toTarget.z).normalized * 4f;
                verticalVelocity = 5f;
                return false;
            }
            var flags = controller.Move(toTarget.normalized * pullSpeed * dt);
            if ((flags & CollisionFlags.Sides) != 0 && toTarget.magnitude < 3f) pullEndTime = 0f;
            return true;
        }

        public void StartPull(Vector3 target, float speed, float maxTime)
        {
            pullTarget = target;
            pullSpeed = speed;
            pullEndTime = Time.time + maxTime;
            verticalVelocity = 0f;
            EndSlide();
        }

        public void AddImpulse(Vector3 impulse)
        {
            verticalVelocity = Mathf.Max(verticalVelocity, 0f) + impulse.y;
            externalVelocity += new Vector3(impulse.x, 0f, impulse.z);
        }

        [Rpc(SendTo.Owner)]
        public void AddImpulseRpc(Vector3 impulse) => AddImpulse(impulse);

        [Rpc(SendTo.Owner)]
        public void PullRpc(Vector3 target, float speed, float maxTime) => StartPull(target, speed, maxTime);

        bool TryStartClimb(bool grounded)
        {
            if (Time.time < nextClimbCheck) return false;
            nextClimbCheck = Time.time + 0.08f;
            Vector3 forward = transform.forward;
            Vector3 feet = transform.position;
            Vector3 chest = feet + Vector3.up * 1.1f;
            float radius = controller.radius * 0.8f;
            if (!Physics.SphereCast(chest, radius, forward, out var wall, 0.75f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(wall.normal.y) > 0.35f || wall.collider.GetComponentInParent<HeroAvatar>() != null) return false;

            Vector3 inward = -Vector3.ProjectOnPlane(wall.normal, Vector3.up).normalized;
            Vector3 probe = new Vector3(wall.point.x, feet.y + climbReach + 0.3f, wall.point.z) + inward * 0.45f;
            if (!Physics.Raycast(probe, Vector3.down, out var top, climbReach + 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            if (top.normal.y < 0.75f || top.collider.GetComponentInParent<HeroAvatar>() != null) return false;
            float rise = top.point.y - feet.y;
            if (rise < (grounded ? 0.9f : 0.5f) || rise > climbReach) return false;
            if (top.point.y > roofHeight && IsForbidden(top.collider)) return false;

            Vector3 standBottom = top.point + Vector3.up * (controller.radius + 0.05f);
            Vector3 standTop = top.point + Vector3.up * (standingHeight - controller.radius);
            if (Physics.CheckCapsule(standBottom, standTop, controller.radius * 0.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;

            climbing = true;
            climbStart = Time.time;
            climbFrom = feet;
            climbUp = new Vector3(feet.x, top.point.y + 0.08f, feet.z);
            climbTo = top.point + Vector3.up * 0.06f + inward * 0.25f;
            planarVelocity = Vector3.zero;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            EndSlide();
            Climbed?.Invoke();
            ClimbFxRpc();
            return true;
        }

        void SimulateClimb()
        {
            float t = Mathf.Clamp01((Time.time - climbStart) / climbDuration);
            Vector3 target = t < 0.62f
                ? Vector3.Lerp(climbFrom, climbUp, Smooth(t / 0.62f))
                : Vector3.Lerp(climbUp, climbTo, Smooth((t - 0.62f) / 0.38f));
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = target;
            controller.enabled = wasEnabled;
            if (t < 1f) return;
            climbing = false;
            airJumpsLeft = airJumps;
            airDashesLeft = airDashes;
            wallJumpsUsed = 0;
            lastGroundedTime = Time.time;
            planarVelocity = transform.forward * 2f;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        [Rpc(SendTo.NotOwner)]
        void ClimbFxRpc() => Climbed?.Invoke();

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.6f) groundCollider = hit.collider;
        }

        bool CheckFooting()
        {
            if (groundCollider == null) return false;
            if (transform.position.y > roofHeight && IsForbidden(groundCollider))
            {
                if (hasSafePosition) Teleport(lastSafePosition, transform.rotation, false);
                else RecoverFromFall();
                return true;
            }
            if (groundCollider.GetComponentInParent<HeroAvatar>() == null)
            {
                lastSafePosition = transform.position;
                hasSafePosition = true;
            }
            return false;
        }

        static bool IsForbidden(Collider collider)
        {
            if (ForbiddenGround.TryGetValue(collider, out bool forbidden)) return forbidden;
            forbidden = false;
            for (var t = collider.transform; t != null; t = t.parent)
            {
                if (t.parent != null && t.parent.GetComponent<MapCombiner>() != null)
                {
                    forbidden = t.name is "Buildings" or "Bounds";
                    break;
                }
            }
            ForbiddenGround[collider] = forbidden;
            return forbidden;
        }

        void RecoverFromFall()
        {
            GameMode.SpawnLocator.Pick(avatar.Team.Value, avatar, out var target, out var rotation);
            Teleport(target + Vector3.up * 0.3f, rotation);
        }

        public void Teleport(Vector3 position, Quaternion rotation) => Teleport(position, rotation, true);

        public void Teleport(Vector3 position, Quaternion rotation, bool snapCamera)
        {
            awaitingPlacement = false;
            climbing = false;
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            pullEndTime = 0f;
            dashEndTime = 0f;
            charges = staminaCharges;
            planarVelocity = Vector3.zero;
            externalVelocity = Vector3.zero;
            verticalVelocity = 0f;
            EndSlide();

            if (networkTransform != null && networkTransform.CanCommitToTransform)
                networkTransform.Teleport(position, rotation, transform.localScale);
            else
                transform.SetPositionAndRotation(position, rotation);

            controller.enabled = wasEnabled && avatar.Health.IsAlive;
            if (!avatar.IsLocalHuman || ThirdPersonCamera.Instance == null) return;
            if (snapCamera) ThirdPersonCamera.Instance.SnapBehind(transform);
            else ThirdPersonCamera.Instance.Target = transform;
        }
    }
}
