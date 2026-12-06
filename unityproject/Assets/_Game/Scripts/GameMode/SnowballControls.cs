using Christmas.Core;
using Christmas.Heroes;
using UnityEngine;

namespace Christmas.GameMode
{
    public class SnowballControls : MonoBehaviour
    {
        public const float ContactGap = 1.0f;

        HeroAvatar avatar;
        float nextSend;

        public static int PushingBall { get; private set; } = -1;

        void Awake() => avatar = GetComponent<HeroAvatar>();

        void Update()
        {
            if (!avatar.IsSpawned || !avatar.IsOwner || avatar.AiControlled) return;
            var match = MatchManager.Instance;
            if (match == null || !match.IsSpawned || !MatchManager.IsSnowball || !avatar.Health.IsAlive)
            {
                PushingBall = -1;
                return;
            }

            if (GameInput.InteractPressed && !GameInput.GameplayBlocked) match.RequestWall(avatar);

            Vector2 input = GameInput.GameplayBlocked ? Vector2.zero : GameInput.Move;
            var cam = ThirdPersonCamera.Instance;
            float yaw = cam != null ? cam.Yaw : transform.eulerAngles.y;
            Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
            PushingBall = FindBall(transform.position, direction, out _);
            if (PushingBall < 0 || Time.time < nextSend) return;
            nextSend = Time.time + 0.1f;
            match.PushRpc(avatar.NetworkObjectId, PushingBall, direction);
        }

        public static int FindBall(Vector3 position, Vector3 direction, out float gap)
        {
            gap = float.MaxValue;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.04f) return -1;
            direction.Normalize();
            int best = -1;
            for (int i = 0; i < MatchManager.BallCount; i++)
            {
                Vector3 center = SnowballView.BallPosition(i, out float radius);
                Vector3 offset = center - position;
                offset.y = 0f;
                float distance = offset.magnitude - radius;
                if (distance > ContactGap || distance >= gap) continue;
                if (offset.sqrMagnitude > 0.01f && Vector3.Dot(offset.normalized, direction) < 0.35f) continue;
                gap = distance;
                best = i;
            }
            return best;
        }
    }
}
