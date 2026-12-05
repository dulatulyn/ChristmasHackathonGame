using UnityEngine;

namespace Christmas.Heroes
{
    public class HeroAnimator : MonoBehaviour
    {
        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int MoveXId = Animator.StringToHash("MoveX");
        public static readonly int MoveYId = Animator.StringToHash("MoveY");
        public static readonly int GroundedId = Animator.StringToHash("Grounded");
        public static readonly int CrouchId = Animator.StringToHash("Crouch");
        public static readonly int SlideId = Animator.StringToHash("Slide");
        public static readonly int DashId = Animator.StringToHash("Dash");
        public static readonly int DeadId = Animator.StringToHash("Dead");
        public static readonly int VerticalId = Animator.StringToHash("Vertical");
        public static readonly int ShootId = Animator.StringToHash("Shoot");
        public static readonly int ReloadId = Animator.StringToHash("Reload");
        public static readonly int CastId = Animator.StringToHash("Cast");
        public static readonly int HitId = Animator.StringToHash("Hit");
        public static readonly int LocoSpeedId = Animator.StringToHash("LocoSpeed");

        enum Trick
        {
            None,
            Flip,
            Spin,
            Roll,
        }

        const float PivotHeight = 0.9f;

        HeroAvatar avatar;
        Animator animator;
        Vector3 lastPosition;
        Vector3 smoothedVelocity;
        float verticalVelocity;
        float previousVertical;
        Quaternion lean = Quaternion.identity;
        MoveState previousState = MoveState.Grounded;
        float airTime;
        float hopPhase;

        Trick trick;
        float trickStart;
        float trickDuration;
        float trickSign = 1f;
        Vector3 rollAxis = Vector3.forward;

        float squashStart = -10f;
        float squashDuration = 0.2f;
        Vector3 squashAmount;

        HeroFreeze freeze;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void OnEnable()
        {
            avatar.ModelChanged += OnModelChanged;
            avatar.Weapon.FiredVisual += OnFired;
            avatar.Weapon.ReloadStarted += OnReload;
            avatar.Abilities.Cast += OnCast;
            avatar.Health.Damaged += OnDamaged;
            avatar.Motor.AirJumped += OnAirJumped;
            avatar.Motor.WallJumped += OnWallJumped;
            avatar.Motor.Climbed += OnClimbed;
            lastPosition = transform.position;
            OnModelChanged();
        }

        void OnDisable()
        {
            avatar.ModelChanged -= OnModelChanged;
            avatar.Weapon.FiredVisual -= OnFired;
            avatar.Weapon.ReloadStarted -= OnReload;
            avatar.Abilities.Cast -= OnCast;
            avatar.Health.Damaged -= OnDamaged;
            avatar.Motor.AirJumped -= OnAirJumped;
            avatar.Motor.WallJumped -= OnWallJumped;
            avatar.Motor.Climbed -= OnClimbed;
        }

        float climbStartTime = -10f;

        void OnClimbed()
        {
            climbStartTime = Time.time;
            trick = Trick.None;
            var emotes = GetComponent<Emotes.HeroEmotes>();
            if (emotes != null && IsHumanoid) emotes.PlayClimb(0.45f);
            Squash(new Vector3(-0.08f, 0.14f, -0.08f), 0.4f);
        }

        void OnModelChanged() => animator = avatar.ModelAnimator;

        bool HasRig => animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
        bool IsHumanoid => HasRig && animator.isHuman;

        void LateUpdate()
        {
            if (freeze == null) freeze = GetComponent<HeroFreeze>();
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 velocity = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
            if (velocity.sqrMagnitude > 2500f) velocity = Vector3.zero;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, 1f - Mathf.Exp(-12f * dt));
            previousVertical = verticalVelocity;
            verticalVelocity = Mathf.Lerp(verticalVelocity, velocity.y, 1f - Mathf.Exp(-30f * dt));

            float moveSpeed = avatar.Definition != null ? Mathf.Max(1f, avatar.Definition.moveSpeed) : 5f;
            Vector3 planar = new(smoothedVelocity.x, 0f, smoothedVelocity.z);
            Vector3 local = transform.InverseTransformDirection(planar) / moveSpeed;
            var state = avatar.Motor.State.Value;
            float ratio = planar.magnitude / moveSpeed;

            DetectEvents(state, local);

            if (HasRig)
            {
                animator.SetFloat(SpeedId, ratio);
                animator.SetFloat(LocoSpeedId, Mathf.Clamp(1.45f * Mathf.Max(1f, ratio), 1.2f, 2.2f));
                animator.SetFloat(MoveXId, Mathf.Clamp(local.x, -1.5f, 1.5f), 0.08f, dt);
                animator.SetFloat(MoveYId, Mathf.Clamp(local.z, -1.5f, 1.5f), 0.08f, dt);
                animator.SetFloat(VerticalId, verticalVelocity);
                animator.SetBool(GroundedId, state != MoveState.Air);
                animator.SetBool(CrouchId, state == MoveState.Crouch);
                animator.SetBool(SlideId, state == MoveState.Slide);
                animator.SetBool(DashId, state == MoveState.Dash);
                animator.SetBool(DeadId, false);
            }

            ApplyPose(state, local, ratio, dt);
            previousState = state;
        }

        void DetectEvents(MoveState state, Vector3 local)
        {
            if (avatar.Health.IsDead.Value)
            {
                trick = Trick.None;
                return;
            }

            bool wasAir = previousState == MoveState.Air;
            if (state == MoveState.Air) airTime += Time.deltaTime;

            if (state == MoveState.Air && !wasAir && previousState != MoveState.Dash && verticalVelocity > 2f)
                Squash(new Vector3(-0.1f, 0.16f, -0.1f), 0.22f);

            if (wasAir && state != MoveState.Air && state != MoveState.Dash)
            {
                if (airTime > 0.25f) Squash(new Vector3(0.14f, -0.2f, 0.14f), 0.24f);
                airTime = 0f;
            }
            if (state != MoveState.Air && state != MoveState.Dash) airTime = 0f;

            if (state == MoveState.Dash && previousState != MoveState.Dash)
            {
                if (wasAir || airTime > 0.05f)
                {
                    Vector3 dir = new(local.x, 0f, local.z);
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    dir.Normalize();
                    rollAxis = dir;
                    trickSign = local.x > 0.2f ? -1f : 1f;
                    StartTrick(Trick.Roll, 0.42f);
                }
                else
                {
                    Squash(new Vector3(-0.08f, -0.1f, 0.18f), 0.28f);
                }
            }

            if (!avatar.IsOwner && state == MoveState.Air && airTime > 0.15f && verticalVelocity - previousVertical > 3.5f)
                StartTrick(Trick.Flip, 0.46f);
        }

        void OnAirJumped()
        {
            trickSign = 1f;
            StartTrick(Trick.Flip, 0.46f);
        }

        void OnWallJumped(Vector3 point, Vector3 normal)
        {
            Vector3 away = transform.InverseTransformDirection(normal);
            trickSign = away.x >= 0f ? 1f : -1f;
            StartTrick(Trick.Spin, 0.4f);
        }

        void StartTrick(Trick kind, float duration)
        {
            if (avatar.Health.IsDead.Value) return;
            trick = kind;
            trickStart = Time.time;
            trickDuration = duration;
        }

        void Squash(Vector3 amount, float duration)
        {
            squashAmount = amount;
            squashStart = Time.time;
            squashDuration = duration;
        }

        void ApplyPose(MoveState state, Vector3 local, float ratio, float dt)
        {
            var model = avatar.ModelRoot;
            if (model == null) return;

            bool rigid = !HasRig;
            bool humanoid = IsHumanoid;
            float pitch = 0f;
            float roll = 0f;

            if (state == MoveState.Dash)
            {
                pitch = Mathf.Clamp(local.z, -1f, 1f) * (rigid ? 26f : 18f);
                roll = -Mathf.Clamp(local.x, -1f, 1f) * 16f;
            }
            else if (state == MoveState.Slide)
            {
                pitch = humanoid ? -10f : rigid ? -68f : -28f;
                roll = -Mathf.Clamp(local.x, -1f, 1f) * 10f;
            }
            else if (state == MoveState.Air && !humanoid)
            {
                pitch = Mathf.Clamp(-verticalVelocity * 1.6f, -14f, 16f) + Mathf.Clamp(local.z, -1f, 1f) * 8f;
            }
            else if (ratio > 1.15f)
            {
                pitch = Mathf.Clamp(local.z - 1f, -0.5f, 1f) * 8f;
                roll = -Mathf.Clamp(local.x, -1f, 1f) * 6f;
            }
            else if (rigid && ratio > 0.15f)
            {
                pitch = Mathf.Clamp(local.z, -1f, 1f) * 7f;
            }

            float climbT = (Time.time - climbStartTime) / 0.45f;
            if (climbT >= 0f && climbT < 1f) pitch = Mathf.Sin(climbT * Mathf.PI) * (humanoid ? 10f : 38f);
            float riding = GameMode.HorseSystem.IsRiding(avatar) ? 1f : 0f;
            lean = Quaternion.Slerp(lean, Quaternion.Euler(pitch, 0f, roll), 1f - Mathf.Exp(-12f * dt));

            Quaternion sway = Quaternion.identity;
            Vector3 hop = Vector3.zero;
            if (rigid && avatar.HasCustomModel)
            {
                bool moving = ratio > 0.15f && state is MoveState.Grounded or MoveState.Crouch;
                hopPhase += dt * (moving ? 13f * Mathf.Clamp(ratio, 0.6f, 1.6f) : 0f);
                if (!moving) hopPhase = Mathf.MoveTowards(hopPhase, Mathf.Round(hopPhase / Mathf.PI) * Mathf.PI, dt * 6f);
                float wave = Mathf.Sin(hopPhase);
                hop = moving ? new Vector3(0f, Mathf.Abs(wave) * 0.17f, 0f) : Vector3.zero;
                sway = moving ? Quaternion.Euler(0f, wave * 6f, wave * 9f) : Quaternion.identity;
            }

            Quaternion trickRotation = Quaternion.identity;
            if (trick != Trick.None)
            {
                float t = Mathf.Clamp01((Time.time - trickStart) / trickDuration);
                float eased = 1f - Mathf.Pow(1f - t, 2.2f);
                float angle = eased * 360f;
                trickRotation = trick switch
                {
                    Trick.Flip => Quaternion.AngleAxis(angle * trickSign, Vector3.right),
                    Trick.Spin => Quaternion.AngleAxis(angle * trickSign, Vector3.up),
                    Trick.Roll => Quaternion.AngleAxis(angle * trickSign, rollAxis),
                    _ => Quaternion.identity,
                };
                if (t >= 1f) trick = Trick.None;
            }

            Vector3 scale = Vector3.one;
            float squashT = (Time.time - squashStart) / squashDuration;
            if (squashT < 1f)
            {
                float k = Mathf.Sin(squashT * Mathf.PI) * (1f - squashT * 0.4f);
                scale += squashAmount * k;
            }

            Vector3 pivot = Vector3.up * PivotHeight;
            if (riding > 0f)
            {
                float rock = GameMode.HorseSystem.RockAngle(avatar);
                sway = Quaternion.Euler(rock, 0f, 0f);
                hop = Vector3.up * (GameMode.HorseSystem.SeatHeight + Mathf.Abs(Mathf.Sin(rock * Mathf.Deg2Rad * 3f)) * 0.05f);
            }
            model.localRotation = trickRotation * lean * sway;
            model.localPosition = pivot - trickRotation * pivot + hop - Vector3.up * (freeze != null ? freeze.Drop : 0f);
            model.localScale = scale;
        }

        void OnFired()
        {
            if (animator != null) animator.SetTrigger(ShootId);
        }

        void OnReload()
        {
            if (animator != null) animator.SetTrigger(ReloadId);
        }

        void OnCast(AbilitySlot slot)
        {
            if (animator != null) animator.SetTrigger(CastId);
        }

        void OnDamaged(float amount)
        {
            if (animator != null && amount >= 15f) animator.SetTrigger(HitId);
        }
    }
}
