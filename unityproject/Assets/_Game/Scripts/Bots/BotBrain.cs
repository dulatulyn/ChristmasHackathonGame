using Christmas.Combat;
using Christmas.Core;
using Christmas.GameMode;
using Christmas.Heroes;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace Christmas.Bots
{
    public class BotBrain : NetworkBehaviour
    {
        const float ThinkInterval = 0.35f;
        const float SightRange = 32f;
        const float RepathInterval = 0.6f;

        enum Goal
        {
            Roam,
            CollectGift,
            DeliverGift,
            Steal,
            Fight,
        }

        HeroAvatar avatar;
        NavMeshPath path;
        Vector3[] corners = new Vector3[32];
        int cornerCount;
        int cornerIndex;
        Vector3 destination;
        float nextThink;
        float nextRepath;
        float nextAbility;
        float nextDash;
        float strafeSign = 1f;
        float nextStrafeFlip;
        float aimError;
        Goal goal;
        HeroAvatar enemy;

        bool Active => IsServer && IsSpawned && avatar != null && avatar.AiControlled;

        void Awake()
        {
            avatar = GetComponent<HeroAvatar>();
            path = new NavMeshPath();
        }

        void Update()
        {
            if (!Active || avatar.Definition == null) return;
            if (!avatar.Health.IsAlive)
            {
                avatar.Motor.BotMoveInput = Vector2.zero;
                return;
            }

            if (Time.time >= nextThink)
            {
                nextThink = Time.time + ThinkInterval * Random.Range(0.8f, 1.2f);
                Think();
            }

            Steer();
            if (pushBall >= 0) PushStep();
            if (enemy != null) Fight();
        }

        void Think()
        {
            enemy = FindVisibleEnemy();
            if (MatchManager.IsSnowball)
            {
                SnowballThink();
                return;
            }
            int carried = Gift.CountCarriedBy(avatar);
            int capacity = avatar.Definition.giftCapacity;
            var ownZone = GiftZone.For(avatar.Team.Value);
            var enemyZone = GiftZone.For(avatar.Team.Value.Opponent());

            if (carried > 0 && (carried >= capacity || NearestFreeGift(18f) == null) && ownZone != null)
            {
                SetGoal(Goal.DeliverGift, ownZone.transform.position);
                return;
            }

            var gift = NearestFreeGift(float.MaxValue);
            if (gift != null && (enemy == null || Vector3.Distance(transform.position, gift.RestPosition.Value) < 10f))
            {
                SetGoal(Goal.CollectGift, gift.RestPosition.Value);
                return;
            }

            if (enemy != null)
            {
                SetGoal(Goal.Fight, enemy.transform.position);
                return;
            }

            if (enemyZone != null && Gift.CountInZone(enemyZone.team) > 0 && carried < capacity)
            {
                SetGoal(Goal.Steal, enemyZone.transform.position + Random.insideUnitSphere.WithY(0f) * 1.5f);
                return;
            }

            if (goal != Goal.Roam || Vector3.Distance(transform.position, destination) < 3f)
                SetGoal(Goal.Roam, new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-35f, 35f)));
        }

        int pushBall = -1;
        int plannedBall = -1;
        Vector3 pushDirection = Vector3.forward;
        float nextPushPlan;
        float nextWall;

        void SnowballThink()
        {
            var match = MatchManager.Instance;
            var field = SnowField.Instance;
            pushBall = -1;
            int own = avatar.Team.Value.SnowIndex();
            if (match == null || field == null || own < 0) return;

            float enemyDistance = enemy != null ? Vector3.Distance(transform.position, enemy.transform.position) : float.MaxValue;
            if (enemyDistance < 9f)
            {
                if (Time.time >= nextWall && Random.value < 0.35f)
                {
                    nextWall = Time.time + Random.Range(12f, 20f);
                    Vector3 toEnemy = enemy.transform.position - transform.position;
                    toEnemy.y = 0f;
                    if (toEnemy.sqrMagnitude > 0.01f)
                        match.ServerBuildWall(avatar, transform.position + toEnemy.normalized * 2.4f, Mathf.Atan2(toEnemy.x, toEnemy.z) * Mathf.Rad2Deg);
                }
                if (enemyDistance < 5f || Random.value < 0.3f)
                {
                    SetGoal(Goal.Fight, enemy.transform.position);
                    return;
                }
            }

            bool harass = IsHarasser(own);
            int ball = harass ? BiggestEnemyBall(own) : own;
            Vector3 center = SnowballView.BallPosition(ball, out float radius);
            if (radius <= 0f) return;
            if (ball != plannedBall || Time.time >= nextPushPlan)
            {
                plannedBall = ball;
                nextPushPlan = Time.time + Random.Range(2f, 3.5f);
                pushDirection = harass ? TowardWarmth(center, field) : BestSnowDirection(center, radius, field);
            }

            Vector3 approach = center - pushDirection * (radius + 0.7f);
            Vector3 toApproach = approach - transform.position;
            toApproach.y = 0f;
            Vector3 toBall = center - transform.position;
            toBall.y = 0f;
            if (toApproach.magnitude < 1.3f || (toBall.magnitude < radius + 1.2f && Vector3.Dot(toBall.normalized, pushDirection) > 0.55f))
            {
                pushBall = ball;
                return;
            }
            if (toBall.magnitude < toApproach.magnitude + 0.5f && Vector3.Dot(toBall, toApproach) > 0f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, pushDirection).normalized;
                if (Vector3.Dot(side, transform.position - center) < 0f) side = -side;
                approach = center + side * (radius + 1.7f) - pushDirection * (radius * 0.5f);
            }
            SetGoal(Goal.Roam, approach);
        }

        bool IsHarasser(int own)
        {
            ulong lowest = ulong.MaxValue;
            bool human = false;
            foreach (var other in HeroAvatar.All)
            {
                if (other == null || other.Team.Value != avatar.Team.Value) continue;
                if (!other.IsBot.Value) human = true;
                else lowest = System.Math.Min(lowest, other.NetworkObjectId);
            }
            if (human || avatar.NetworkObjectId == lowest) return false;
            SnowballView.BallPosition(own, out float radius);
            if (radius > 1.4f) return false;
            return Mathf.Repeat(Time.time + avatar.NetworkObjectId * 7f, 40f) < 18f;
        }

        static int BiggestEnemyBall(int own)
        {
            int best = (own + 1) % MatchManager.BallCount;
            float top = -1f;
            for (int i = 0; i < MatchManager.BallCount; i++)
            {
                if (i == own) continue;
                SnowballView.BallPosition(i, out float radius);
                if (radius > top)
                {
                    top = radius;
                    best = i;
                }
            }
            return best;
        }

        Vector3 BestSnowDirection(Vector3 center, float radius, SnowField field)
        {
            Vector3 best = pushDirection;
            float bestScore = float.MinValue;
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f + Random.Range(-10f, 10f);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                float score = field.SnowAlong(center, dir, 7f + radius, radius * 1.4f);
                score -= field.WarmAt(center + dir * (radius + 4f)) * 2f;
                if (field.OnLake(center + dir * (radius + 3f))) score -= 0.5f;
                if (Physics.SphereCast(center, radius * 0.85f, dir, out var hit, radius + 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<HeroAvatar>() == null && hit.collider.GetComponentInParent<SnowballBody>() == null) score -= 1.5f;
                Vector3 local = center - field.Center;
                local.y = 0f;
                if (local.magnitude > field.radius * 0.7f) score += Vector3.Dot(dir, -local.normalized) * 0.6f;
                score += Vector3.Dot(dir, pushDirection) * 0.25f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = dir;
            }
            return best;
        }

        static Vector3 TowardWarmth(Vector3 center, SnowField field)
        {
            Vector3 best = (field.Center - center).WithY(0f);
            float bestDistance = float.MaxValue;
            foreach (var fire in field.bonfires)
            {
                if (fire == null) continue;
                Vector3 offset = (fire.position - center).WithY(0f);
                if (offset.magnitude >= bestDistance) continue;
                bestDistance = offset.magnitude;
                best = offset;
            }
            return best.sqrMagnitude > 0.01f ? best.normalized : Vector3.forward;
        }

        float avoidSign = 1f;
        float nextAvoidFlip;

        Vector3 DirectSteer(Vector3 target)
        {
            Vector3 flat = (target - transform.position).WithY(0f);
            if (flat.sqrMagnitude < 0.25f) return Vector3.zero;
            Vector3 dir = flat.normalized;
            Vector3 origin = transform.position + Vector3.up * 0.9f;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                if (!Physics.SphereCast(origin, 0.45f, dir, out var hit, 1.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return dir;
                if (hit.collider.GetComponentInParent<HeroAvatar>() != null) return dir;
                dir = Quaternion.Euler(0f, 45f * avoidSign, 0f) * dir;
            }
            if (Time.time >= nextAvoidFlip)
            {
                avoidSign = -avoidSign;
                nextAvoidFlip = Time.time + 1.5f;
            }
            return dir;
        }

        void PushStep()
        {
            var match = MatchManager.Instance;
            if (match == null) return;
            Vector3 center = SnowballView.BallPosition(pushBall, out float radius);
            Vector3 toBall = (center - transform.position).WithY(0f);
            if (toBall.magnitude > radius + 2.2f)
            {
                pushBall = -1;
                return;
            }
            Vector3 dir = (pushDirection + toBall.normalized * 0.6f).normalized;
            var motor = avatar.Motor;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            if (enemy == null) motor.BotYaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, yaw, 540f * Time.deltaTime);
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, motor.BotYaw, 0f)) * dir;
            motor.BotMoveInput = new Vector2(local.x, local.z);
            match.ServerPush(avatar, pushBall, dir);
        }

        void SetGoal(Goal next, Vector3 target)
        {
            bool changed = next != goal || (target - destination).sqrMagnitude > 4f;
            goal = next;
            destination = target;
            if (changed || Time.time >= nextRepath) Repath();
        }

        void Repath()
        {
            nextRepath = Time.time + RepathInterval;
            cornerCount = 0;
            cornerIndex = 0;
            if (!NavMesh.SamplePosition(transform.position, out var from, 3f, NavMesh.AllAreas)) return;
            if (!NavMesh.SamplePosition(destination, out var to, 4f, NavMesh.AllAreas)) return;
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path)) return;
            cornerCount = path.GetCornersNonAlloc(corners);
            cornerIndex = cornerCount > 1 ? 1 : 0;
        }

        void Steer()
        {
            var motor = avatar.Motor;
            Vector3 moveDir = Vector3.zero;

            if (cornerCount > 0 && cornerIndex < cornerCount)
            {
                Vector3 corner = corners[cornerIndex];
                Vector3 flat = corner - transform.position;
                flat.y = 0f;
                if (flat.magnitude < 0.9f && cornerIndex < cornerCount - 1) cornerIndex++;
                moveDir = flat.sqrMagnitude > 0.04f ? flat.normalized : Vector3.zero;
            }
            else if (MatchManager.IsSnowball)
            {
                moveDir = DirectSteer(destination);
            }
            if (Time.time >= nextRepath) Repath();

            float yaw;
            if (enemy != null)
            {
                Vector3 toEnemy = enemy.transform.position - transform.position;
                yaw = Mathf.Atan2(toEnemy.x, toEnemy.z) * Mathf.Rad2Deg;
                if (goal == Goal.Fight)
                {
                    float distance = toEnemy.magnitude;
                    float ideal = Mathf.Clamp(avatar.Definition.primary.range * 0.45f, 6f, 16f);
                    Vector3 approach = distance > ideal ? moveDir : distance < ideal * 0.6f ? -toEnemy.normalized : Vector3.zero;
                    Vector3 strafe = Vector3.Cross(Vector3.up, toEnemy.normalized) * strafeSign;
                    moveDir = (approach + strafe * 0.8f).normalized;
                    if (Time.time >= nextStrafeFlip)
                    {
                        strafeSign = -strafeSign;
                        nextStrafeFlip = Time.time + Random.Range(0.8f, 2f);
                    }
                }
            }
            else
            {
                yaw = moveDir.sqrMagnitude > 0.01f ? Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
            }

            yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, yaw, 540f * Time.deltaTime);
            motor.BotYaw = yaw;
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * moveDir;
            motor.BotMoveInput = new Vector2(local.x, local.z);

            if (Time.time >= nextDash && moveDir.sqrMagnitude > 0.1f && (enemy != null || goal == Goal.DeliverGift))
            {
                nextDash = Time.time + Random.Range(2.5f, 6f);
                motor.BotDash = true;
            }
        }

        void Fight()
        {
            if (!enemy.Health.IsAlive)
            {
                enemy = null;
                return;
            }

            Vector3 target = enemy.transform.position + Vector3.up * 1.1f;
            float distance = Vector3.Distance(transform.position, enemy.transform.position);
            aimError = Mathf.Lerp(aimError, Random.Range(0f, 1f), 0.1f);
            Vector3 aim = target + Random.insideUnitSphere * (0.25f + distance * 0.035f) * aimError;

            var weapon = avatar.Weapon;
            var stats = weapon.CurrentStats;
            if (stats != null && distance <= stats.range && !avatar.Abilities.BlocksWeapon) weapon.TryFire(aim);

            var abilities = avatar.Abilities;
            if (abilities.State.Value == HeroState.Laser) abilities.ServerSetBeamTarget(target);

            if (Time.time < nextAbility) return;
            nextAbility = Time.time + Random.Range(1.5f, 4f);
            if (abilities.UltReady && distance < 20f && abilities.TryActivate(AbilitySlot.Ultimate, target)) return;
            var slot = Random.value < 0.5f ? AbilitySlot.Ability1 : AbilitySlot.Ability2;
            float range = avatar.Definition.GetAbility(slot).range;
            if (range <= 0f || distance <= range * 1.1f) abilities.TryActivate(slot, target);
        }

        HeroAvatar FindVisibleEnemy()
        {
            HeroAvatar best = null;
            float bestDistance = SightRange;
            Vector3 eye = avatar.AimOrigin.position;
            foreach (var other in HeroAvatar.All)
            {
                if (!avatar.IsEnemyOf(other) || !other.Health.IsAlive) continue;
                Vector3 target = other.transform.position + Vector3.up * 1.1f;
                float distance = Vector3.Distance(eye, target);
                if (distance > bestDistance) continue;
                if (CombatUtil.Raycast(eye, (target - eye).normalized, distance, avatar, out var hit) && CombatUtil.AvatarFrom(hit.collider) != other) continue;
                best = other;
                bestDistance = distance;
            }
            return best;
        }

        Gift NearestFreeGift(float maxDistance)
        {
            Gift best = null;
            float bestDistance = maxDistance;
            foreach (var gift in Gift.All)
            {
                if (gift.State.Value != GiftState.Free || gift.RestPosition.Value.y > 1.5f) continue;
                float distance = Vector3.Distance(transform.position, gift.RestPosition.Value);
                if (distance >= bestDistance) continue;
                best = gift;
                bestDistance = distance;
            }
            return best;
        }
    }
}
