using UnityEngine;

namespace Christmas.Heroes
{
    public class ArmDrop : MonoBehaviour
    {
        public Transform leftArm;
        public Transform rightArm;
        public float leftAngle = 45f;
        public float rightAngle = -30f;
        public float swing = 12f;

        Transform character;
        Vector3 lastPosition;
        float speed;

        void Start()
        {
            var avatar = GetComponentInParent<HeroAvatar>();
            character = avatar != null ? avatar.transform : transform;
            lastPosition = character.position;
        }

        void LateUpdate()
        {
            if (character == null) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 delta = character.position - lastPosition;
            delta.y = 0f;
            lastPosition = character.position;
            speed = Mathf.Lerp(speed, Mathf.Clamp01(delta.magnitude / dt / 5f), 1f - Mathf.Exp(-8f * dt));
            float wave = Mathf.Sin(Time.time * 10f) * swing * speed;
            Vector3 forward = character.forward;
            if (leftArm != null) leftArm.rotation = Quaternion.AngleAxis(leftAngle + wave, forward) * leftArm.rotation;
            if (rightArm != null) rightArm.rotation = Quaternion.AngleAxis(rightAngle + wave, forward) * rightArm.rotation;
        }
    }
}
