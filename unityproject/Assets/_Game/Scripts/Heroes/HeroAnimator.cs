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

        HeroAvatar avatar;
        Animator animator;
        Vector3 lastPosition;
        Vector3 smoothedVelocity;
        Quaternion lean = Quaternion.identity;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void OnEnable()
        {
            avatar.ModelChanged += OnModelChanged;
            avatar.Weapon.FiredVisual += OnFired;
            avatar.Weapon.ReloadStarted += OnReload;
            avatar.Abilities.Cast += OnCast;
            avatar.Health.Damaged += OnDamaged;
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
        }

        void OnModelChanged() => animator = avatar.ModelAnimator;

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 velocity = (transform.position - lastPosition) / dt;
            lastPosition = transform.position;
            if (velocity.sqrMagnitude > 2500f) velocity = Vector3.zero;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, 1f - Mathf.Exp(-12f * dt));

            float moveSpeed = avatar.Definition != null ? Mathf.Max(1f, avatar.Definition.moveSpeed) : 5f;
            Vector3 planar = new(smoothedVelocity.x, 0f, smoothedVelocity.z);
            Vector3 local = transform.InverseTransformDirection(planar) / moveSpeed;
            var state = avatar.Motor.State.Value;
            float ratio = planar.magnitude / moveSpeed;

            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                ApplyLean(state, local, ratio, dt);
                ApplyToyHop(state, ratio);
                return;
            }

            animator.SetFloat(SpeedId, ratio);
            animator.SetFloat(LocoSpeedId, Mathf.Clamp(1.45f * Mathf.Max(1f, ratio), 1.2f, 2.2f));
            animator.SetFloat(MoveXId, Mathf.Clamp(local.x, -1.5f, 1.5f), 0.08f, dt);
            animator.SetFloat(MoveYId, Mathf.Clamp(local.z, -1.5f, 1.5f), 0.08f, dt);
            animator.SetFloat(VerticalId, smoothedVelocity.y);
            animator.SetBool(GroundedId, state != MoveState.Air);
            animator.SetBool(CrouchId, state == MoveState.Crouch);
            animator.SetBool(SlideId, state == MoveState.Slide);
            animator.SetBool(DashId, state == MoveState.Dash);
            animator.SetBool(DeadId, avatar.Health.IsDead.Value);
            ApplyLean(state, local, ratio, dt);
        }

        float hopPhase;

        void ApplyToyHop(MoveState state, float ratio)
        {
            var model = avatar.ModelRoot;
            if (model == null || !avatar.HasCustomModel) return;
            bool moving = ratio > 0.15f && state != MoveState.Air;
            hopPhase += Time.deltaTime * (moving ? 13f * Mathf.Clamp(ratio, 0.6f, 1.6f) : 0f);
            float hop = moving ? Mathf.Abs(Mathf.Sin(hopPhase)) * 0.16f : 0f;
            float waddle = moving ? Mathf.Sin(hopPhase) * 7f : 0f;
            model.localPosition = new Vector3(0f, hop, 0f);
            model.localRotation = model.localRotation * Quaternion.Euler(0f, 0f, waddle);
        }

        void ApplyLean(MoveState state, Vector3 local, float ratio, float dt)
        {
            var model = avatar.ModelRoot;
            if (model == null) return;
            float pitch = 0f;
            float roll = 0f;
            if (state == MoveState.Dash)
            {
                pitch = Mathf.Clamp(local.z, -1f, 1f) * 16f;
                roll = -Mathf.Clamp(local.x, -1f, 1f) * 14f;
            }
            else if (state == MoveState.Slide)
            {
                pitch = -10f;
            }
            else if (ratio > 1.15f)
            {
                pitch = Mathf.Clamp(local.z - 1f, -0.5f, 1f) * 8f;
                roll = -Mathf.Clamp(local.x, -1f, 1f) * 6f;
            }
            var target = Quaternion.Euler(pitch, 0f, roll);
            lean = Quaternion.Slerp(lean, target, 1f - Mathf.Exp(-10f * dt));
            model.localRotation = lean;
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
