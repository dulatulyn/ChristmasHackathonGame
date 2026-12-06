using System;
using System.Collections.Generic;
using Christmas.Combat;
using Christmas.Core;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;

namespace Christmas.GameMode
{
    public struct SnowballSnapshot : INetworkSerializable, IEquatable<SnowballSnapshot>
    {
        public Vector3 P0, P1, P2;
        public float R0, R1, R2;

        public Vector3 Position(int i) => i == 0 ? P0 : i == 1 ? P1 : P2;
        public float Radius(int i) => i == 0 ? R0 : i == 1 ? R1 : R2;

        public void Set(int i, Vector3 position, float radius)
        {
            if (i == 0) { P0 = position; R0 = radius; }
            else if (i == 1) { P1 = position; R1 = radius; }
            else { P2 = position; R2 = radius; }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref P0);
            serializer.SerializeValue(ref P1);
            serializer.SerializeValue(ref P2);
            serializer.SerializeValue(ref R0);
            serializer.SerializeValue(ref R1);
            serializer.SerializeValue(ref R2);
        }

        public bool Equals(SnowballSnapshot other) =>
            P0 == other.P0 && P1 == other.P1 && P2 == other.P2 && R0 == other.R0 && R1 == other.R1 && R2 == other.R2;
    }

    public struct SnowWallState : INetworkSerializable, IEquatable<SnowWallState>
    {
        public int Id;
        public Vector3 Position;
        public float Yaw;
        public byte Team;
        public double Expires;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref Team);
            serializer.SerializeValue(ref Expires);
        }

        public bool Equals(SnowWallState other) => Id == other.Id && Position == other.Position && Yaw == other.Yaw && Team == other.Team && Expires == other.Expires;
    }

    public partial class MatchManager
    {
        public const int BallCount = 3;
        public const float BallStartRadius = 0.55f;
        public const float BallMaxRadius = 3.2f;
        public const float WallCooldown = 7f;
        public const float WallLifetime = 14f;
        public const float WallWidth = 3.2f;
        public const float WallHeight = 1.5f;
        public const float WallDepth = 0.7f;
        const float PushForce = 44f;
        const float PushWindow = 0.3f;
        const float GrowthFactor = 0.72f;
        const float SnowFriction = 2.3f;
        const float IceFriction = 0.35f;
        const float BallTopSpeed = 7f;
        const float SnowballRoundDuration = 180f;
        const float QuickSnowballDuration = 90f;

        public readonly NetworkVariable<SnowballSnapshot> Balls = new();
        public readonly NetworkList<SnowWallState> Walls = new();

        class ServerBall
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Volume;
            public float Radius;
            public float Idle;
        }

        struct PushIntent
        {
            public int Ball;
            public Vector3 Direction;
            public float Time;
        }

        readonly ServerBall[] serverBalls = { new(), new(), new() };
        readonly Dictionary<ulong, PushIntent> pushIntents = new();
        readonly Dictionary<ulong, double> wallReady = new();
        readonly Dictionary<ulong, float> ballHitReady = new();
        readonly List<int> ownWalls = new();
        readonly RaycastHit[] ballHits = new RaycastHit[16];
        int nextWallId = 1;

        public static bool IsSnowball => Instance != null && Instance.Mode.Value == GameModeKind.Snowball;
        public float SnowballDuration => Quick.Value ? QuickSnowballDuration : SnowballRoundDuration;

        static float VolumeOf(float radius) => 4f / 3f * Mathf.PI * radius * radius * radius;
        static float RadiusOf(float volume) => Mathf.Pow(volume * 3f / (4f * Mathf.PI), 1f / 3f);

        public int PushersOf(int ball)
        {
            int count = 0;
            foreach (var pair in pushIntents)
                if (pair.Value.Ball == ball && Time.time - pair.Value.Time < PushWindow) count++;
            return count;
        }

        void ServerResetSnowballs()
        {
            var field = SnowField.Instance;
            var snapshot = new SnowballSnapshot();
            for (int i = 0; i < BallCount; i++)
            {
                var ball = serverBalls[i];
                Vector3 start = field != null ? field.BasePosition(i) : Vector3.zero;
                if (field != null) start = Vector3.MoveTowards(start, field.Center, 4.5f);
                ball.Volume = VolumeOf(BallStartRadius);
                ball.Radius = BallStartRadius;
                ball.Velocity = Vector3.zero;
                ball.Idle = 0f;
                ball.Position = new Vector3(start.x, (field != null ? field.Center.y : 0f) + ball.Radius, start.z);
                snapshot.Set(i, ball.Position, ball.Radius);
            }
            Balls.Value = snapshot;
            pushIntents.Clear();
            wallReady.Clear();
            if (Walls != null) Walls.Clear();
            if (field != null) field.ResetSnow();
        }

        public void ServerPush(HeroAvatar avatar, int ball, Vector3 direction)
        {
            if (!IsServer || avatar == null || ball < 0 || ball >= BallCount) return;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            pushIntents[avatar.NetworkObjectId] = new PushIntent { Ball = ball, Direction = direction.normalized, Time = Time.time };
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
        public void PushRpc(ulong avatarId, int ball, Vector3 direction, RpcParams rpcParams = default)
        {
            var avatar = Health.FindAvatar(avatarId);
            if (avatar == null || avatar.OwnerClientId != rpcParams.Receive.SenderClientId) return;
            ServerPush(avatar, ball, direction);
        }

        public bool CanBuildWall(HeroAvatar avatar, out float remaining)
        {
            remaining = 0f;
            if (avatar == null) return false;
            if (wallReadyLocal.TryGetValue(avatar.NetworkObjectId, out double ready)) remaining = Mathf.Max(0f, (float)(ready - Now));
            return remaining <= 0f;
        }

        readonly Dictionary<ulong, double> wallReadyLocal = new();

        public void RequestWall(HeroAvatar avatar)
        {
            if (avatar == null || !CanBuildWall(avatar, out _)) return;
            Vector3 forward = avatar.transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 position = avatar.transform.position + forward * 2.4f;
            wallReadyLocal[avatar.NetworkObjectId] = Now + WallCooldown;
            BuildWallRpc(avatar.NetworkObjectId, position, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
        }

        [Rpc(SendTo.Server)]
        public void BuildWallRpc(ulong avatarId, Vector3 position, float yaw, RpcParams rpcParams = default)
        {
            var avatar = Health.FindAvatar(avatarId);
            if (avatar == null || (!avatar.IsBot.Value && avatar.OwnerClientId != rpcParams.Receive.SenderClientId)) return;
            ServerBuildWall(avatar, position, yaw);
        }

        public bool ServerBuildWall(HeroAvatar avatar, Vector3 position, float yaw)
        {
            var field = SnowField.Instance;
            if (!IsServer || field == null || !IsSnowball || !avatar.Health.IsAlive) return false;
            if (Phase.Value is not (MatchPhase.Playing or MatchPhase.Warmup)) return false;
            double now = Now;
            if (wallReady.TryGetValue(avatar.NetworkObjectId, out double ready) && now < ready - 0.3) return false;
            if ((position - avatar.transform.position).sqrMagnitude > 25f || !field.Inside(position) || field.OnLake(position)) return false;
            position.y = field.Center.y;
            wallReady[avatar.NetworkObjectId] = now + WallCooldown;
            int owned = 0;
            for (int i = Walls.Count - 1; i >= 0; i--)
            {
                if (Walls[i].Team != (byte)avatar.Team.Value) continue;
                owned++;
                if (owned >= 3) Walls.RemoveAt(i);
            }
            Walls.Add(new SnowWallState { Id = nextWallId++, Position = position, Yaw = yaw, Team = (byte)avatar.Team.Value, Expires = now + WallLifetime });
            return true;
        }

        void ServerBreakWall(int id)
        {
            for (int i = Walls.Count - 1; i >= 0; i--)
                if (Walls[i].Id == id) Walls.RemoveAt(i);
        }

        void TickSnowball(double now)
        {
            var field = SnowField.Instance;
            if (field == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            field.Tick(dt);

            for (int i = Walls.Count - 1; i >= 0; i--)
                if (now >= Walls[i].Expires) Walls.RemoveAt(i);

            bool simulate = Phase.Value is MatchPhase.Playing or MatchPhase.Warmup;
            if (!simulate) return;

            for (int i = 0; i < BallCount; i++) SimulateBall(i, field, dt);
            CollideBalls();
            HitHeroes();

            var snapshot = new SnowballSnapshot();
            for (int i = 0; i < BallCount; i++)
            {
                var ball = serverBalls[i];
                snapshot.Set(i, ball.Position, ball.Radius);
            }
            Balls.Value = snapshot;
        }

        void SimulateBall(int index, SnowField field, float dt)
        {
            var ball = serverBalls[index];
            Vector3 force = Vector3.zero;
            int pushers = 0;
            foreach (var pair in pushIntents)
            {
                var intent = pair.Value;
                if (intent.Ball != index || Time.time - intent.Time > PushWindow) continue;
                var pusher = Health.FindAvatar(pair.Key);
                if (pusher == null || !pusher.Health.IsAlive) continue;
                Vector3 offset = ball.Position - pusher.transform.position;
                offset.y = 0f;
                if (offset.magnitude > ball.Radius + 1.6f) continue;
                force += intent.Direction;
                pushers++;
            }

            float mass = 1f + ball.Volume * 0.3f;
            ball.Velocity += force * (PushForce / mass) * dt;
            bool onLake = field.OnLake(ball.Position);
            ball.Velocity *= Mathf.Exp(-(onLake ? IceFriction : SnowFriction) * dt);
            ball.Velocity.y = 0f;
            if (ball.Velocity.magnitude > BallTopSpeed) ball.Velocity = ball.Velocity.normalized * BallTopSpeed;

            Vector3 delta = ball.Velocity * dt;
            float distance = delta.magnitude;
            if (distance > 0.0001f)
            {
                Vector3 direction = delta / distance;
                int count = Physics.SphereCastNonAlloc(ball.Position, ball.Radius * 0.9f, direction, ballHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float allowed = distance;
                Vector3 normal = Vector3.zero;
                for (int h = 0; h < count; h++)
                {
                    var hit = ballHits[h];
                    if (hit.collider.GetComponentInParent<HeroAvatar>() != null) continue;
                    if (hit.collider.GetComponentInParent<SnowballBody>() != null) continue;
                    if (hit.distance <= 0f && hit.point == Vector3.zero) continue;
                    var wall = hit.collider.GetComponentInParent<SnowWallBody>();
                    if (wall != null && ball.Velocity.magnitude > 2.2f && ball.Radius > 1f)
                    {
                        ServerBreakWall(wall.Id);
                        ball.Velocity *= 0.6f;
                        continue;
                    }
                    Vector3 n = hit.normal;
                    n.y = 0f;
                    if (n.sqrMagnitude < 0.01f) continue;
                    if (hit.distance < allowed)
                    {
                        allowed = Mathf.Max(0f, hit.distance - 0.02f);
                        normal = n.normalized;
                    }
                }
                ball.Position += direction * allowed;
                if (normal != Vector3.zero)
                {
                    float into = Vector3.Dot(ball.Velocity, normal);
                    if (into < 0f) ball.Velocity -= normal * into * 1.3f;
                }
            }

            Vector3 local = ball.Position - field.Center;
            local.y = 0f;
            float limit = field.radius - ball.Radius - 0.4f;
            if (local.magnitude > limit)
            {
                Vector3 n = local.normalized;
                ball.Position = field.Center + n * limit;
                float outward = Vector3.Dot(ball.Velocity, n);
                if (outward > 0f) ball.Velocity -= n * outward * 1.4f;
            }

            float speed = ball.Velocity.magnitude;
            if (!onLake && distance > 0.002f)
            {
                Vector3 contact = new(ball.Position.x, field.Center.y, ball.Position.z);
                float removed = field.Carve(contact, Mathf.Clamp(ball.Radius * 0.7f, 0.45f, 2.4f));
                ball.Volume += removed * GrowthFactor;
            }

            ball.Idle = speed < 0.35f && Phase.Value == MatchPhase.Playing ? ball.Idle + dt : 0f;
            if (ball.Idle > 2.5f) ball.Volume -= ball.Volume * 0.012f * dt;
            float warm = field.WarmAt(ball.Position);
            if (warm > 0f) ball.Volume -= (ball.Volume * 0.08f + 0.1f) * warm * dt;

            float minVolume = VolumeOf(BallStartRadius * 0.85f);
            ball.Volume = Mathf.Clamp(ball.Volume, minVolume, VolumeOf(BallMaxRadius));
            ball.Radius = RadiusOf(ball.Volume);
            ball.Position.y = field.Center.y + ball.Radius;
        }

        void CollideBalls()
        {
            for (int a = 0; a < BallCount; a++)
            for (int b = a + 1; b < BallCount; b++)
            {
                var first = serverBalls[a];
                var second = serverBalls[b];
                Vector3 offset = second.Position - first.Position;
                offset.y = 0f;
                float distance = offset.magnitude;
                float min = first.Radius + second.Radius;
                if (distance >= min || distance < 0.001f) continue;
                Vector3 n = offset / distance;
                float massA = 1f + first.Volume * 0.3f;
                float massB = 1f + second.Volume * 0.3f;
                float overlap = min - distance;
                first.Position -= n * overlap * massB / (massA + massB);
                second.Position += n * overlap * massA / (massA + massB);
                float relative = Vector3.Dot(second.Velocity - first.Velocity, n);
                if (relative >= 0f) continue;
                float impulse = -(1.3f) * relative / (1f / massA + 1f / massB);
                first.Velocity -= n * impulse / massA;
                second.Velocity += n * impulse / massB;
            }
        }

        void HitHeroes()
        {
            for (int i = 0; i < BallCount; i++)
            {
                var ball = serverBalls[i];
                float speed = ball.Velocity.magnitude;
                if (speed < 1.6f) continue;
                Team owner = TeamExtensions.SnowTeams[i];
                foreach (var avatar in HeroAvatar.All)
                {
                    if (avatar == null || !avatar.Health.IsAlive) continue;
                    Vector3 offset = avatar.transform.position - ball.Position;
                    offset.y = 0f;
                    if (offset.magnitude > ball.Radius + 0.45f) continue;
                    if (Vector3.Dot(ball.Velocity, offset) < 0.35f * speed * offset.magnitude) continue;
                    if (ballHitReady.TryGetValue(avatar.NetworkObjectId, out float ready) && Time.time < ready) continue;
                    ballHitReady[avatar.NetworkObjectId] = Time.time + 0.8f;
                    Vector3 away = offset.sqrMagnitude > 0.01f ? offset.normalized : ball.Velocity.normalized;
                    Vector3 push = (away + ball.Velocity.normalized * 0.6f).normalized;
                    if (avatar.Team.Value == owner)
                    {
                        avatar.Motor.AddImpulseRpc(push * 3f + Vector3.up * 1.5f);
                        continue;
                    }
                    avatar.Motor.AddImpulseRpc(push * (4f + speed * 1.2f) + Vector3.up * 4f);
                    var info = new DamageInfo
                    {
                        Amount = Mathf.Clamp(speed * ball.Radius * 7f, 12f, 80f),
                        Point = avatar.transform.position + Vector3.up,
                        Direction = push,
                    };
                    avatar.Health.ServerApplyDamage(info);
                }
            }
        }

        void OnServerImpact(Vector3 point, float radius, float amount, HeroAvatar attacker)
        {
            if (!IsSnowball || amount <= 0f) return;
            for (int i = 0; i < BallCount; i++)
            {
                var ball = serverBalls[i];
                if (attacker != null && attacker.Team.Value == TeamExtensions.SnowTeams[i]) continue;
                float distance = Vector3.Distance(point, ball.Position) - ball.Radius;
                if (distance > radius + 0.35f) continue;
                ball.Volume = Mathf.Max(VolumeOf(BallStartRadius * 0.85f), ball.Volume - amount * 0.006f);
                ball.Radius = RadiusOf(ball.Volume);
            }
        }

        int BiggestBall(out bool tie)
        {
            int best = 0;
            tie = false;
            var snapshot = Balls.Value;
            for (int i = 1; i < BallCount; i++)
            {
                float radius = snapshot.Radius(i);
                float top = snapshot.Radius(best);
                if (Mathf.Abs(radius - top) < 0.005f) tie = true;
                else if (radius > top)
                {
                    best = i;
                    tie = false;
                }
            }
            return best;
        }

        void EndSnowball()
        {
            int best = BiggestBall(out bool tie);
            MatchWinner.Value = tie ? Team.None : TeamExtensions.SnowTeams[best];
            MatchWinnerName.Value = default;
            SetPhase(MatchPhase.MatchOver, MatchOverDuration);
        }
    }
}
