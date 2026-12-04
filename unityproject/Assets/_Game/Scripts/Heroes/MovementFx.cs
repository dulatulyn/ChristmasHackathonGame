using Christmas.Combat;
using UnityEngine;

namespace Christmas.Heroes
{
    public class MovementFx : MonoBehaviour
    {
        static readonly Color SnowPuff = new(0.92f, 0.95f, 1f, 0.85f);

        HeroAvatar avatar;
        float nextSpray;
        bool wasGrounded = true;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void OnEnable()
        {
            avatar.Motor.State.OnValueChanged += OnStateChanged;
            avatar.Motor.AirJumped += OnAirJumped;
            avatar.Motor.WallJumped += OnWallJumped;
        }

        void OnDisable()
        {
            avatar.Motor.State.OnValueChanged -= OnStateChanged;
            avatar.Motor.AirJumped -= OnAirJumped;
            avatar.Motor.WallJumped -= OnWallJumped;
        }

        void OnAirJumped()
        {
            FxPool.Puff(transform.position + Vector3.up * 0.1f, 12, SnowPuff, 0.7f, 3f, 0.1f);
            if (avatar.Definition != null) FxPool.Sparks(transform.position + Vector3.up * 0.3f, 8, avatar.Definition.color, 4f);
        }

        void OnWallJumped(Vector3 point, Vector3 normal)
        {
            FxPool.Puff(point + normal * 0.15f, 16, SnowPuff, 0.8f, 3.5f, 0.15f);
            if (avatar.Definition != null) FxPool.Sparks(point + normal * 0.2f, 10, avatar.Definition.color, 5f);
        }

        void OnStateChanged(MoveState previous, MoveState current)
        {
            Vector3 feet = transform.position + Vector3.up * 0.2f;
            switch (current)
            {
                case MoveState.Dash:
                    FxPool.Puff(feet + Vector3.up * 0.4f, 16, SnowPuff, 0.9f, 4.5f, 0.3f);
                    if (avatar.Definition != null) FxPool.Sparks(feet + Vector3.up * 0.9f, 10, avatar.Definition.color, 5f);
                    break;
                case MoveState.Slide:
                    FxPool.Puff(feet, 10, SnowPuff, 0.8f, 3f, 0.6f);
                    break;
            }

            bool grounded = current != MoveState.Air;
            if (grounded && !wasGrounded) FxPool.Puff(feet, 8, SnowPuff, 0.7f, 2.5f, 0.2f);
            wasGrounded = grounded;
        }

        void Update()
        {
            var state = avatar.Motor.State.Value;
            if (state != MoveState.Slide && state != MoveState.Dash) return;
            if (Time.time < nextSpray) return;
            nextSpray = Time.time + (state == MoveState.Slide ? 0.035f : 0.02f);
            Vector3 back = -transform.forward * 0.4f;
            FxPool.Puff(transform.position + back + Vector3.up * 0.15f, 1, SnowPuff, state == MoveState.Slide ? 0.55f : 0.7f, 2f, 0.9f);
        }
    }
}
