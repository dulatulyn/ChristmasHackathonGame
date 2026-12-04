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

        bool Active => IsServer && IsSpawned && avatar != null && avatar.IsBot.Value;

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
            if (enemy != null) Fight();
        }

        void Think()
        {
            enemy = FindVisibleEnemy();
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
                if (other == avatar || other.Team.Value == avatar.Team.Value || !other.Health.IsAlive) continue;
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
